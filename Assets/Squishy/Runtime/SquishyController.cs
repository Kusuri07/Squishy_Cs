using System.Collections.Generic;
using UnityEngine;

namespace Squishy
{
    /// <summary>
    /// Main runtime entry point. Attach to a GameObject in the scene, assign
    /// SourceTexture (or load a project via ProjectIO.Load), then hit Play.
    /// Equivalent of the web app's startSimulation + bootAutoLoad combined.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SquishyController : MonoBehaviour
    {
        [Header("Source")]
        [Tooltip("Image displayed on the soft-body mesh. Can be swapped at runtime via LoadTexture().")]
        public Texture2D SourceTexture;

        [Tooltip("Regions define per-UV (0..1) compliance overrides and drag caps.")]
        public List<RegionData> Regions = new List<RegionData>();

        [Header("Simulation")]
        [Tooltip("Resolution of the generated grid mesh on the longer axis.")]
        [Range(16, 128)] public int SegmentsLong = 64;
        [Range(1, 40)]   public int NumSubsteps  = 10;

        [Tooltip("Longer side of the mesh in world units.")]
        public float WorldLong = 2f;

        [Header("Mode")]
        [Tooltip("If true, all editor/HUD UI is hidden and only the drag interaction is available.\n" +
                 "Overridden by URL ?view=1 (WebGL) or -view command-line arg.")]
        public bool ViewOnly;

        [Header("Mode auto-detection")]
        public bool AllowUrlOverride = true;

        [Header("Rendering")]
        public Color BackgroundTint = Color.white;
        public bool DoubleSided = true;

        public Camera TargetCamera;

        // --- runtime state ---
        Mesh runtimeMesh;
        SoftBody2D body;
        Grabber2D grabber;
        Material material;
        MeshFilter filter;
        MeshRenderer rend;
        int segX, segY;

        public float WorldWidth  { get; private set; }
        public float WorldHeight { get; private set; }

        /// <summary>Exposed for other systems (Grabber, HUD) to read the live region list.</summary>
        public IList<RegionData> GetRegions() => Regions;

        void Start()
        {
            ResolveViewOnlyFromEnvironment();
        }

        void Update()
        {
            if (body == null) return;
            if (Application.isPlaying)
            {
                body.Simulate(Time.deltaTime, NumSubsteps);
                if (runtimeMesh != null)
                {
                    runtimeMesh.vertices = body.Positions;
                    runtimeMesh.RecalculateBounds();
                }
                grabber?.Tick();
            }
        }

        void OnEnable()
        {
            if (filter == null) filter = GetComponent<MeshFilter>();
            if (rend   == null) rend   = GetComponent<MeshRenderer>();
            if (TargetCamera == null) TargetCamera = Camera.main;
            if (SourceTexture != null) Build(SourceTexture);
        }

        void OnDisable()
        {
            grabber?.ForceRelease();
        }

        void OnDestroy()
        {
            if (runtimeMesh != null)
            {
                if (Application.isPlaying) Destroy(runtimeMesh); else DestroyImmediate(runtimeMesh);
            }
            if (material != null)
            {
                if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
            }
        }

        // ────────────────────────────────────────────────────
        // Public API
        // ────────────────────────────────────────────────────

        /// <summary>Rebuild everything with a new texture (keeping current Regions).</summary>
        public void LoadTexture(Texture2D tex)
        {
            SourceTexture = tex;
            if (tex != null) Build(tex);
        }

        /// <summary>Apply a loaded project — replaces texture, regions, and settings.</summary>
        public void ApplyProject(ProjectData project, Texture2D image)
        {
            if (project == null) return;
            Regions = project.regions ?? new List<RegionData>();
            if (project.settings != null) NumSubsteps = Mathf.Clamp(project.settings.numSubsteps, 1, 40);
            LoadTexture(image);
        }

        /// <summary>Release grab (if any), reset all vertices to rest, clear velocity.</summary>
        public void ResetMesh()
        {
            body?.ResetToRest();
        }

        /// <summary>Call after editing the Regions list while play-mode is running.</summary>
        public void RefreshRegions()
        {
            body?.RefreshCompliance(Regions);
        }

        // ────────────────────────────────────────────────────
        // Build / teardown
        // ────────────────────────────────────────────────────

        void Build(Texture2D tex)
        {
            if (tex == null) return;

            float aspect = (float)tex.width / Mathf.Max(1, tex.height);
            float wLong  = Mathf.Max(0.01f, WorldLong);
            WorldWidth   = aspect >= 1f ? wLong : wLong * aspect;
            WorldHeight  = aspect >= 1f ? wLong / aspect : wLong;

            // Choose grid density so cells stay roughly square
            if (aspect >= 1f) { segX = SegmentsLong; segY = Mathf.Max(2, Mathf.RoundToInt(SegmentsLong / aspect)); }
            else              { segY = SegmentsLong; segX = Mathf.Max(2, Mathf.RoundToInt(SegmentsLong * aspect)); }

            var meshData = GridMesh.Generate(WorldWidth, WorldHeight, segX, segY);

            if (runtimeMesh == null)
            {
                runtimeMesh = new Mesh { name = "SquishyMesh" };
                runtimeMesh.MarkDynamic();
                filter.sharedMesh = runtimeMesh;
            }
            runtimeMesh.Clear();
            runtimeMesh.indexFormat = meshData.NV > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            runtimeMesh.vertices  = meshData.Positions;
            runtimeMesh.uv        = meshData.TexUV;
            runtimeMesh.triangles = meshData.Triangles;
            runtimeMesh.RecalculateBounds();

            EnsureMaterial();
            // URP Unlit uses _BaseMap / _BaseColor; built-in Unlit uses _MainTex / _Color.
            // SetTexture / SetColor silently ignore unknown properties, so set both.
            if (material.HasProperty("_BaseMap"))   material.SetTexture("_BaseMap", tex);
            if (material.HasProperty("_MainTex"))   material.SetTexture("_MainTex", tex);
            material.mainTexture = tex;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", BackgroundTint);
            if (material.HasProperty("_Color"))     material.SetColor("_Color",     BackgroundTint);

            body    = new SoftBody2D(meshData, Regions);
            grabber = new Grabber2D(this, body, TargetCamera, transform, WorldWidth, WorldHeight);
        }

        void EnsureMaterial()
        {
            if (material != null) return;
            Shader shader =
                Shader.Find("Universal Render Pipeline/Unlit") ??
                Shader.Find("Unlit/Texture") ??
                Shader.Find("Sprites/Default");
            material = new Material(shader) { name = "SquishyRuntimeMaterial" };
            if (DoubleSided && material.HasProperty("_Cull"))
                material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            rend.sharedMaterial = material;
        }

        void ResolveViewOnlyFromEnvironment()
        {
            if (!AllowUrlOverride) return;

#if UNITY_WEBGL && !UNITY_EDITOR
            string absUrl = Application.absoluteURL;
            if (!string.IsNullOrEmpty(absUrl))
            {
                int q = absUrl.IndexOf('?');
                if (q >= 0)
                {
                    string query = absUrl.Substring(q + 1);
                    foreach (var kv in query.Split('&'))
                    {
                        if (kv == "view" || kv == "view=1") { ViewOnly = true; break; }
                        if (kv == "edit" || kv == "edit=1") { ViewOnly = false; break; }
                    }
                }
            }
#else
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-view") { ViewOnly = true; break; }
                if (args[i] == "-edit") { ViewOnly = false; break; }
            }
#endif
        }
    }
}
