using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Squishy;

namespace Squishy.EditorTools
{
    /// <summary>
    /// Inspector + Scene-view tooling for SquishyController. Lets you draw
    /// regions directly on top of the SourceTexture without a separate
    /// editor window — equivalent to the web app's region editor screen.
    /// </summary>
    [CustomEditor(typeof(SquishyController))]
    public class SquishyControllerEditor : Editor
    {
        SquishyController ctrl;
        int selected = -1;
        Tool activeTool = Tool.None;

        enum Tool { None, AddCircle, AddRect, AddPolygon, EditVerts }

        static readonly string[] PresetKeys;
        static readonly string[] PresetLabels;

        static SquishyControllerEditor()
        {
            var keys = new List<string>();
            var labels = new List<string>();
            foreach (var kv in Presets.All)
            {
                keys.Add(kv.Key);
                labels.Add($"{kv.Value.Label} ({kv.Key})");
            }
            PresetKeys = keys.ToArray();
            PresetLabels = labels.ToArray();
        }

        void OnEnable()
        {
            ctrl = (SquishyController)target;
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Region Editor", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(ctrl.SourceTexture == null))
            {
                GUILayout.BeginHorizontal();
                ToolButton("+ Circle",  Tool.AddCircle);
                ToolButton("+ Rect",    Tool.AddRect);
                ToolButton("+ Polygon", Tool.AddPolygon);
                ToolButton("Edit Verts",Tool.EditVerts);
                GUILayout.EndHorizontal();

                if (ctrl.SourceTexture == null)
                    EditorGUILayout.HelpBox("Assign a SourceTexture to draw regions.", MessageType.Info);
                else
                    EditorGUILayout.HelpBox(ToolHint(), MessageType.None);
            }

            EditorGUILayout.Space();
            DrawRegionList();

            if (GUI.changed)
            {
                EditorUtility.SetDirty(ctrl);
                if (Application.isPlaying) ctrl.RefreshRegions();
            }
        }

        void ToolButton(string label, Tool tool)
        {
            GUI.color = activeTool == tool ? new Color(0.6f, 0.9f, 1f) : Color.white;
            if (GUILayout.Button(label)) activeTool = activeTool == tool ? Tool.None : tool;
            GUI.color = Color.white;
        }

        string ToolHint()
        {
            switch (activeTool)
            {
                case Tool.AddCircle:  return "Scene View에서 드래그하여 원 그리기";
                case Tool.AddRect:    return "Scene View에서 드래그하여 사각형 그리기";
                case Tool.AddPolygon: return "Scene View에서 클릭하여 꼭짓점 추가 · Enter로 완료 · Esc로 취소";
                case Tool.EditVerts:  return "선택된 폴리곤의 꼭짓점을 드래그하여 이동";
                default:              return "도구를 선택하거나 아래 목록에서 영역을 편집하세요.";
            }
        }

        void DrawRegionList()
        {
            var regions = ctrl.Regions;
            EditorGUILayout.LabelField($"Regions ({regions.Count})");
            for (int i = 0; i < regions.Count; i++)
            {
                var r = regions[i];
                if (r == null) continue;
                using (new EditorGUILayout.VerticalScope(GUI.skin.box))
                {
                    GUILayout.BeginHorizontal();
                    bool sel = GUILayout.Toggle(selected == i, "", GUILayout.Width(16));
                    if (sel) selected = i;
                    else if (selected == i) selected = -1;

                    EditorGUILayout.LabelField($"[{i}] {r.shape}", GUILayout.Width(90));
                    r.label = EditorGUILayout.TextField(r.label ?? "");
                    if (GUILayout.Button("×", GUILayout.Width(22)))
                    {
                        Undo.RecordObject(ctrl, "Delete Region");
                        regions.RemoveAt(i);
                        GUILayout.EndHorizontal();
                        break;
                    }
                    GUILayout.EndHorizontal();

                    int presetIdx = System.Array.IndexOf(PresetKeys, r.preset ?? "custom");
                    if (presetIdx < 0) presetIdx = PresetKeys.Length - 1;
                    int newIdx = EditorGUILayout.Popup("Preset", presetIdx, PresetLabels);
                    if (newIdx != presetIdx)
                    {
                        r.preset = PresetKeys[newIdx];
                        if (Presets.TryGet(r.preset, out var p))
                        {
                            r.edgeC = p.EdgeC;
                            r.restC = p.RestC;
                            r.UnityColor = p.Color;
                        }
                    }

                    r.edgeC = EditorGUILayout.FloatField("edgeC", r.edgeC);
                    r.restC = EditorGUILayout.FloatField("restC", r.restC);
                    r.maxDragPct = EditorGUILayout.Slider("maxDrag %", r.maxDragPct, 5f, 100f);
                    r.UnityColor = EditorGUILayout.ColorField("Color", r.UnityColor);
                }
            }
        }

        // ────────────────────────────────────────────────────
        // Scene View — drawing + gizmos
        // ────────────────────────────────────────────────────

        Vector2 dragStartUV;
        bool    dragging;
        List<UV> polygonBuffer;

        void OnSceneGUI()
        {
            if (ctrl == null || ctrl.SourceTexture == null) return;

            // Always draw existing regions as overlays.
            DrawAllRegionOverlays();

            // Draw the background image quad outline so users know where UV=0..1 is.
            DrawImageBounds();

            switch (activeTool)
            {
                case Tool.AddCircle: HandleDragShape(RegionShape.Circle); break;
                case Tool.AddRect:   HandleDragShape(RegionShape.Rect);   break;
                case Tool.AddPolygon: HandlePolygonClicks(); break;
                case Tool.EditVerts: HandleEditVerts(); break;
            }
        }

        Vector3 UvToWorld(float u, float v)
        {
            float wx = (u - 0.5f) * ctrl.WorldWidthOrCompute();
            float wy = (0.5f - v) * ctrl.WorldHeightOrCompute();
            return ctrl.transform.TransformPoint(new Vector3(wx, wy, 0f));
        }

        Vector2 WorldToUv(Vector3 world)
        {
            var local = ctrl.transform.InverseTransformPoint(world);
            float u = local.x / ctrl.WorldWidthOrCompute() + 0.5f;
            float v = 0.5f - local.y / ctrl.WorldHeightOrCompute();
            return new Vector2(u, v);
        }

        void DrawImageBounds()
        {
            Handles.color = new Color(1, 1, 1, 0.3f);
            var a = UvToWorld(0, 0);
            var b = UvToWorld(1, 0);
            var c = UvToWorld(1, 1);
            var d = UvToWorld(0, 1);
            Handles.DrawSolidRectangleWithOutline(
                new[] { a, b, c, d },
                new Color(0, 0, 0, 0.05f),
                new Color(1, 1, 1, 0.6f));
        }

        void DrawAllRegionOverlays()
        {
            if (ctrl.Regions == null) return;
            for (int i = 0; i < ctrl.Regions.Count; i++)
            {
                var r = ctrl.Regions[i];
                if (r == null) continue;
                Handles.color = i == selected
                    ? new Color(r.UnityColor.r, r.UnityColor.g, r.UnityColor.b, 0.85f)
                    : new Color(r.UnityColor.r, r.UnityColor.g, r.UnityColor.b, 0.45f);
                switch (r.ShapeEnum)
                {
                    case RegionShape.Circle: DrawCircleRegion(r); break;
                    case RegionShape.Rect:   DrawRectRegion(r);   break;
                    case RegionShape.Polygon: DrawPolygonRegion(r); break;
                }
            }
        }

        void DrawCircleRegion(RegionData r)
        {
            var c = UvToWorld(r.cx, r.cy);
            var n = ctrl.transform.forward;
            // r is in UV space; convert to world average of axes
            float rx = r.r * ctrl.WorldWidthOrCompute();
            float ry = r.r * ctrl.WorldHeightOrCompute();
            float rAvg = 0.5f * (rx + ry);
            Handles.DrawWireDisc(c, n, rAvg);
        }

        void DrawRectRegion(RegionData r)
        {
            var a = UvToWorld(r.x, r.y);
            var b = UvToWorld(r.x + r.w, r.y);
            var c = UvToWorld(r.x + r.w, r.y + r.h);
            var d = UvToWorld(r.x, r.y + r.h);
            Handles.DrawPolyLine(a, b, c, d, a);
        }

        void DrawPolygonRegion(RegionData r)
        {
            if (r.points == null || r.points.Count < 2) return;
            for (int k = 0; k < r.points.Count; k++)
            {
                var p0 = r.points[k];
                var p1 = r.points[(k + 1) % r.points.Count];
                Handles.DrawLine(UvToWorld(p0.u, p0.v), UvToWorld(p1.u, p1.v));
            }
        }

        void HandleDragShape(RegionShape shape)
        {
            Event e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);

            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when e.button == 0:
                    if (TryMouseToUv(e, out var uv))
                    {
                        dragStartUV = uv;
                        dragging = true;
                        GUIUtility.hotControl = id;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    e.Use();
                    SceneView.RepaintAll();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    if (TryMouseToUv(e, out var endUv))
                    {
                        CreateShapeFromDrag(shape, dragStartUV, endUv);
                        dragging = false;
                        activeTool = Tool.None;
                    }
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
                case EventType.Repaint when dragging:
                    if (TryGetCurrentMouseUv(out var curUv))
                    {
                        Handles.color = new Color(0.4f, 0.9f, 1f, 0.8f);
                        if (shape == RegionShape.Rect)
                        {
                            var a = UvToWorld(dragStartUV.x, dragStartUV.y);
                            var b = UvToWorld(curUv.x,       dragStartUV.y);
                            var c = UvToWorld(curUv.x,       curUv.y);
                            var d = UvToWorld(dragStartUV.x, curUv.y);
                            Handles.DrawPolyLine(a, b, c, d, a);
                        }
                        else
                        {
                            var center = UvToWorld(dragStartUV.x, dragStartUV.y);
                            var radW = Vector3.Distance(UvToWorld(curUv.x, curUv.y), center);
                            Handles.DrawWireDisc(center, ctrl.transform.forward, radW);
                        }
                    }
                    break;
            }
        }

        bool TryGetCurrentMouseUv(out Vector2 uv)
        {
            var e = Event.current;
            return TryMouseToUv(e, out uv);
        }

        bool TryMouseToUv(Event e, out Vector2 uv)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            Plane plane = new Plane(ctrl.transform.forward, ctrl.transform.position);
            if (plane.Raycast(ray, out float enter))
            {
                var world = ray.GetPoint(enter);
                uv = WorldToUv(world);
                return true;
            }
            uv = default;
            return false;
        }

        void CreateShapeFromDrag(RegionShape shape, Vector2 a, Vector2 b)
        {
            Undo.RecordObject(ctrl, "Add Region");
            var r = new RegionData();
            r.ShapeEnum = shape;
            r.preset = "custom";
            if (Presets.TryGet("custom", out var p))
            {
                r.edgeC = p.EdgeC; r.restC = p.RestC; r.UnityColor = p.Color;
            }
            if (shape == RegionShape.Circle)
            {
                r.cx = a.x; r.cy = a.y;
                r.r = Vector2.Distance(a, b);
            }
            else if (shape == RegionShape.Rect)
            {
                r.x = Mathf.Min(a.x, b.x); r.y = Mathf.Min(a.y, b.y);
                r.w = Mathf.Abs(b.x - a.x); r.h = Mathf.Abs(b.y - a.y);
            }
            ctrl.Regions.Add(r);
            selected = ctrl.Regions.Count - 1;
            EditorUtility.SetDirty(ctrl);
            if (Application.isPlaying) ctrl.RefreshRegions();
        }

        void HandlePolygonClicks()
        {
            Event e = Event.current;
            if (polygonBuffer == null) polygonBuffer = new List<UV>();

            // Preview line from last point to cursor
            if (polygonBuffer.Count > 0 && TryGetCurrentMouseUv(out var curUv))
            {
                var last = polygonBuffer[polygonBuffer.Count - 1];
                Handles.color = new Color(0.4f, 0.9f, 1f, 0.8f);
                Handles.DrawLine(UvToWorld(last.u, last.v), UvToWorld(curUv.x, curUv.y));
                for (int k = 0; k + 1 < polygonBuffer.Count; k++)
                {
                    var p0 = polygonBuffer[k]; var p1 = polygonBuffer[k + 1];
                    Handles.DrawLine(UvToWorld(p0.u, p0.v), UvToWorld(p1.u, p1.v));
                }
            }

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                if (TryMouseToUv(e, out var uv))
                {
                    polygonBuffer.Add(new UV(uv.x, uv.y));
                    e.Use();
                }
            }
            else if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
            {
                if (polygonBuffer.Count >= 3)
                {
                    Undo.RecordObject(ctrl, "Add Polygon");
                    var r = new RegionData { shape = "polygon", preset = "custom" };
                    if (Presets.TryGet("custom", out var p))
                    {
                        r.edgeC = p.EdgeC; r.restC = p.RestC; r.UnityColor = p.Color;
                    }
                    r.points = new List<UV>(polygonBuffer);
                    ctrl.Regions.Add(r);
                    selected = ctrl.Regions.Count - 1;
                    EditorUtility.SetDirty(ctrl);
                    if (Application.isPlaying) ctrl.RefreshRegions();
                }
                polygonBuffer.Clear();
                activeTool = Tool.None;
                e.Use();
            }
            else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                polygonBuffer.Clear();
                activeTool = Tool.None;
                e.Use();
            }

            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
        }

        void HandleEditVerts()
        {
            if (selected < 0 || selected >= ctrl.Regions.Count) return;
            var r = ctrl.Regions[selected];
            if (r.ShapeEnum != RegionShape.Polygon) return;

            EditorGUI.BeginChangeCheck();
            for (int k = 0; k < r.points.Count; k++)
            {
                var p = r.points[k];
                var wp = UvToWorld(p.u, p.v);
                float handleSize = HandleUtility.GetHandleSize(wp) * 0.08f;
                var newWp = Handles.FreeMoveHandle(wp, handleSize, Vector3.zero, Handles.DotHandleCap);
                if ((newWp - wp).sqrMagnitude > 0f)
                {
                    var uv = WorldToUv(newWp);
                    r.points[k] = new UV(uv.x, uv.y);
                }
            }
            if (EditorGUI.EndChangeCheck())
            {
                EditorUtility.SetDirty(ctrl);
                if (Application.isPlaying) ctrl.RefreshRegions();
            }
        }
    }

    /// <summary>Editor-only helper so SquishyController can expose world dims
    /// even before Play (when the runtime Build() hasn't run yet).</summary>
    internal static class SquishyControllerEditorExt
    {
        public static float WorldWidthOrCompute(this SquishyController c)
        {
            if (c.WorldWidth > 0f) return c.WorldWidth;
            if (c.SourceTexture == null) return c.WorldLong;
            float aspect = (float)c.SourceTexture.width / Mathf.Max(1, c.SourceTexture.height);
            return aspect >= 1f ? c.WorldLong : c.WorldLong * aspect;
        }

        public static float WorldHeightOrCompute(this SquishyController c)
        {
            if (c.WorldHeight > 0f) return c.WorldHeight;
            if (c.SourceTexture == null) return c.WorldLong;
            float aspect = (float)c.SourceTexture.width / Mathf.Max(1, c.SourceTexture.height);
            return aspect >= 1f ? c.WorldLong / aspect : c.WorldLong;
        }
    }
}
