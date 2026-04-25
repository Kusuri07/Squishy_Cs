using System;
using System.IO;
using UnityEngine;

namespace Squishy
{
    /// <summary>
    /// JSON save / load compatible with the web app's project files.
    /// Image bytes are embedded as a data URL, so a single .json is
    /// fully self-contained.
    /// </summary>
    public static class ProjectIO
    {
        /// <summary>Serialise the current controller state to a project file on disk.</summary>
        public static void SaveToFile(SquishyController controller, string path)
        {
            if (controller == null) throw new ArgumentNullException(nameof(controller));
            var project = BuildProject(controller);
            string json = JsonUtility.ToJson(project, false);
            File.WriteAllText(path, json);
        }

        /// <summary>Build an in-memory ProjectData snapshot of the controller.</summary>
        public static ProjectData BuildProject(SquishyController controller)
        {
            var project = new ProjectData
            {
                app = "elastic-2d",
                version = ProjectData.CurrentVersion,
                savedAt = DateTime.UtcNow.ToString("o"),
                imageName = controller.SourceTexture != null ? controller.SourceTexture.name : null,
                regions = controller.Regions != null
                    ? new System.Collections.Generic.List<RegionData>(controller.Regions)
                    : new System.Collections.Generic.List<RegionData>(),
                settings = new ProjectData.Settings
                {
                    numSubsteps = controller.NumSubsteps,
                    dragPct = 40,
                    customVal = 50,
                    part = "custom",
                }
            };
            project.image = EncodeTextureAsDataUrl(controller.SourceTexture);
            return project;
        }

        /// <summary>Load a project file from disk. Returns null on error.</summary>
        public static ProjectData LoadFromFile(string path, out Texture2D image)
        {
            image = null;
            if (!File.Exists(path)) return null;
            string json;
            try { json = File.ReadAllText(path); }
            catch (Exception e) { Debug.LogError("Squishy: read failed: " + e.Message); return null; }

            ProjectData project;
            try { project = JsonUtility.FromJson<ProjectData>(json); }
            catch (Exception e) { Debug.LogError("Squishy: JSON parse failed: " + e.Message); return null; }

            if (project == null || project.app != "elastic-2d")
            {
                Debug.LogError("Squishy: not a valid project file.");
                return null;
            }

            image = DecodeDataUrlToTexture(project.image);
            if (image != null && !string.IsNullOrEmpty(project.imageName))
                image.name = project.imageName;
            return project;
        }

        // ───────── helpers ─────────

        public static string EncodeTextureAsDataUrl(Texture2D tex)
        {
            if (tex == null) return null;
            Texture2D readable = EnsureReadable(tex, out bool createdCopy);
            try
            {
                byte[] png = readable.EncodeToPNG();
                string b64 = Convert.ToBase64String(png);
                return "data:image/png;base64," + b64;
            }
            finally
            {
                if (createdCopy) UnityEngine.Object.Destroy(readable);
            }
        }

        public static Texture2D DecodeDataUrlToTexture(string dataUrl)
        {
            if (string.IsNullOrEmpty(dataUrl)) return null;
            int comma = dataUrl.IndexOf(',');
            string b64 = comma >= 0 ? dataUrl.Substring(comma + 1) : dataUrl;
            byte[] bytes;
            try { bytes = Convert.FromBase64String(b64); }
            catch (Exception e) { Debug.LogError("Squishy: base64 decode failed: " + e.Message); return null; }

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes)) { UnityEngine.Object.Destroy(tex); return null; }
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        static Texture2D EnsureReadable(Texture2D src, out bool createdCopy)
        {
            if (src.isReadable) { createdCopy = false; return src; }

            // Copy via RenderTexture so non-readable imported textures still export.
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
            copy.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            createdCopy = true;
            return copy;
        }
    }
}
