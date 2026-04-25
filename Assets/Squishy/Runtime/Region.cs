using System;
using System.Collections.Generic;
using UnityEngine;

namespace Squishy
{
    public enum RegionShape { Circle, Rect, Polygon }

    [Serializable]
    public struct UV
    {
        public float u;
        public float v;
        public UV(float u, float v) { this.u = u; this.v = v; }
    }

    /// <summary>
    /// Runtime + JSON-serializable region definition.
    /// Mirrors the shape schema used by the web version
    /// (circle / rect / polygon) — polygon supersedes the web "path" shape
    /// (bezier curves are not supported in this port; polyline hit-test is
    /// identical).
    /// </summary>
    [Serializable]
    public class RegionData
    {
        // Discriminator: "circle" | "rect" | "polygon"
        public string shape = "circle";

        // Circle fields (UV space, 0..1)
        public float cx, cy, r;

        // Rect fields (UV space)
        public float x, y, w, h;

        // Polygon fields
        public List<UV> points = new List<UV>();

        // Compliance
        public float edgeC = Presets.BG_EDGE_C;
        public float restC = Presets.BG_REST_C;

        // Display / editor
        public string color = "#ffffff";
        public string label = "";
        public string preset = "custom";

        // Per-region drag length cap (percent of shorter world dim, 10..100)
        public float maxDragPct = 40f;

        public RegionShape ShapeEnum
        {
            get
            {
                switch (shape)
                {
                    case "rect":    return RegionShape.Rect;
                    case "polygon": return RegionShape.Polygon;
                    default:        return RegionShape.Circle;
                }
            }
            set
            {
                switch (value)
                {
                    case RegionShape.Rect:    shape = "rect";    break;
                    case RegionShape.Polygon: shape = "polygon"; break;
                    default:                  shape = "circle";  break;
                }
            }
        }

        public Color UnityColor
        {
            get { ColorUtility.TryParseHtmlString(color, out var c); return c.a == 0 ? Color.white : c; }
            set { color = "#" + ColorUtility.ToHtmlStringRGB(value); }
        }

        public bool Contains(float u, float v)
        {
            switch (ShapeEnum)
            {
                case RegionShape.Circle:
                {
                    float du = u - cx, dv = v - cy;
                    return du * du + dv * dv <= r * r;
                }
                case RegionShape.Rect:
                    return u >= x && u <= x + w && v >= y && v <= y + h;
                case RegionShape.Polygon:
                    return points != null && points.Count >= 3 && PointInPolygon(points, u, v);
            }
            return false;
        }

        public static bool PointInPolygon(List<UV> poly, float u, float v)
        {
            bool inside = false;
            int n = poly.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                var pi = poly[i];
                var pj = poly[j];
                bool intersect = ((pi.v > v) != (pj.v > v)) &&
                                 (u < (pj.u - pi.u) * (v - pi.v) / (pj.v - pi.v + 1e-30f) + pi.u);
                if (intersect) inside = !inside;
            }
            return inside;
        }
    }

    public static class RegionQuery
    {
        /// <summary>
        /// Returns per-vertex (edgeC, restC) for a point in UV space.
        /// Rules match getVertexCompliance in the web version:
        /// 0 (rigid) always wins; otherwise take the most elastic (largest) value.
        /// </summary>
        public static void GetVertexCompliance(float u, float v, IList<RegionData> regions,
            out float edgeC, out float restC)
        {
            edgeC = Presets.BG_EDGE_C;
            restC = Presets.BG_REST_C;
            if (regions == null) return;
            for (int i = 0; i < regions.Count; i++)
            {
                var r = regions[i];
                if (r == null) continue;
                if (!r.Contains(u, v)) continue;
                edgeC = (r.edgeC == 0f || edgeC == 0f) ? 0f : Mathf.Max(edgeC, r.edgeC);
                restC = (r.restC == 0f || restC == 0f) ? 0f : Mathf.Max(restC, r.restC);
            }
        }

        /// <summary>Returns the topmost region index containing (u,v), or -1.</summary>
        public static int FindRegionAt(float u, float v, IList<RegionData> regions)
        {
            if (regions == null) return -1;
            for (int i = regions.Count - 1; i >= 0; i--)
            {
                if (regions[i] != null && regions[i].Contains(u, v)) return i;
            }
            return -1;
        }
    }
}
