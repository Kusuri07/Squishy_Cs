using System.IO;
using UnityEditor;
using UnityEngine;
using Squishy;

namespace Squishy.EditorTools
{
    /// <summary>
    /// Menu utility: pick a JSON project file (exported by the web app or
    /// this Unity port) and apply it to the selected SquishyController.
    /// Menu: "Tools → Squishy → Import Project JSON..."
    /// </summary>
    public static class ProjectImportWindow
    {
        [MenuItem("Tools/Squishy/Import Project JSON...")]
        public static void ImportProject()
        {
            var sel = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponent<SquishyController>()
                : null;

            if (sel == null)
            {
                EditorUtility.DisplayDialog("Squishy",
                    "Select a GameObject with a SquishyController first.", "OK");
                return;
            }

            string path = EditorUtility.OpenFilePanel("Import Squishy Project", "", "json");
            if (string.IsNullOrEmpty(path)) return;

            var project = ProjectIO.LoadFromFile(path, out var image);
            if (project == null) return;

            Undo.RecordObject(sel, "Import Squishy Project");
            sel.ApplyProject(project, image);
            EditorUtility.SetDirty(sel);
            Debug.Log($"[Squishy] Imported {path} ({project.regions?.Count ?? 0} regions)");
        }

        [MenuItem("Tools/Squishy/Export Project JSON...")]
        public static void ExportProject()
        {
            var sel = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponent<SquishyController>()
                : null;

            if (sel == null || sel.SourceTexture == null)
            {
                EditorUtility.DisplayDialog("Squishy",
                    "Select a SquishyController with a SourceTexture assigned.", "OK");
                return;
            }

            string defaultName = (sel.SourceTexture.name ?? "squishy") + ".json";
            string path = EditorUtility.SaveFilePanel("Export Squishy Project",
                "", defaultName, "json");
            if (string.IsNullOrEmpty(path)) return;

            try
            {
                ProjectIO.SaveToFile(sel, path);
                Debug.Log($"[Squishy] Exported {path}");
            }
            catch (System.Exception e)
            {
                EditorUtility.DisplayDialog("Squishy Export failed", e.Message, "OK");
            }
        }
    }
}
