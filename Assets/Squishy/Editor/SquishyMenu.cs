using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Squishy;

namespace Squishy.EditorTools
{
    public static class SquishyMenu
    {
        [MenuItem("GameObject/Squishy/Create Squishy Object", false, 10)]
        public static void CreateSquishyObject(MenuCommand menuCommand)
        {
            var go = new GameObject("Squishy");
            go.AddComponent<SquishyController>();
            go.AddComponent<SquishyHUD>();

            // Ensure a 2D-friendly camera exists.
            if (Camera.main == null)
            {
                var camGo = new GameObject("Main Camera");
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 1.5f;
                cam.transform.position = new Vector3(0, 0, -10);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.07f, 0.09f, 0.16f); // matches web bg
                camGo.tag = "MainCamera";
                Undo.RegisterCreatedObjectUndo(camGo, "Create Main Camera");
            }

            GameObjectUtility.SetParentAndAlign(go, menuCommand.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create Squishy Object");
            Selection.activeObject = go;
        }
    }
}
