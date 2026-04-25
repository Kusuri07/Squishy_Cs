using System.IO;
using UnityEngine;

namespace Squishy
{
    /// <summary>
    /// Minimal runtime HUD (IMGUI). Hidden automatically when the controller
    /// is in view-only mode. Reasonable out-of-box feedback for testing;
    /// replace with uGUI / UI Toolkit for a polished build.
    /// </summary>
    public class SquishyHUD : MonoBehaviour
    {
        public SquishyController Controller;
        public string DefaultSaveFileName = "squishy-project.json";

        string statusMessage = "";
        float statusExpiresAt;

        void Reset() { Controller = GetComponent<SquishyController>(); }

        void Awake()
        {
            if (Controller == null) Controller = GetComponent<SquishyController>();
        }

        void OnGUI()
        {
            if (Controller == null || Controller.ViewOnly) return;

            const int pad = 10;
            var rect = new Rect(pad, pad, 220, 180);
            GUILayout.BeginArea(rect, GUI.skin.box);

            GUILayout.Label("Squishy");

            if (GUILayout.Button("메시 초기화 (R)"))
                Controller.ResetMesh();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Substeps", GUILayout.Width(70));
            int steps = (int)GUILayout.HorizontalSlider(Controller.NumSubsteps, 1, 40);
            if (steps != Controller.NumSubsteps) Controller.NumSubsteps = steps;
            GUILayout.Label(Controller.NumSubsteps.ToString(), GUILayout.Width(30));
            GUILayout.EndHorizontal();

            if (GUILayout.Button("💾 내보내기 (JSON)"))
                SaveProject();

            if (GUILayout.Button("📂 불러오기 (JSON)"))
                LoadProject();

            if (Time.realtimeSinceStartup < statusExpiresAt && !string.IsNullOrEmpty(statusMessage))
                GUILayout.Label(statusMessage);

            GUILayout.EndArea();

            if (Input.GetKeyDown(KeyCode.R)) Controller.ResetMesh();
        }

        void SaveProject()
        {
            string dir = Application.persistentDataPath;
            string path = Path.Combine(dir, DefaultSaveFileName);
            try
            {
                ProjectIO.SaveToFile(Controller, path);
                SetStatus("저장됨: " + path);
                Debug.Log("[Squishy] Saved: " + path);
            }
            catch (System.Exception e)
            {
                SetStatus("저장 실패: " + e.Message);
                Debug.LogError(e);
            }
        }

        void LoadProject()
        {
            string dir = Application.persistentDataPath;
            string path = Path.Combine(dir, DefaultSaveFileName);
            var project = ProjectIO.LoadFromFile(path, out var image);
            if (project == null)
            {
                SetStatus("파일 없음: " + path);
                return;
            }
            Controller.ApplyProject(project, image);
            SetStatus("불러옴: " + path);
        }

        void SetStatus(string msg)
        {
            statusMessage = msg;
            statusExpiresAt = Time.realtimeSinceStartup + 4f;
        }
    }
}
