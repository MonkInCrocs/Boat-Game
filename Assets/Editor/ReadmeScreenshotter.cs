using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using BoatGame.Boat;
using BoatGame.UI;

namespace BoatGame.EditorTools
{
    public static class ReadmeScreenshotter
    {
        private const string PrefKeyMode = "ReadmeSS_Mode";

        [MenuItem("Boat Game/Capture Web Screenshots")]
        public static void CaptureWeb() => StartCapture("WEB");

        [MenuItem("Boat Game/Capture Mobile Screenshots")]
        public static void CaptureMobile() => StartCapture("MOBILE");

        private static void StartCapture(string mode)
        {
            if (EditorApplication.isPlaying) return;

            var hud = UnityEngine.Object.FindAnyObjectByType<SailingHUD>();
            if (hud != null)
            {
                hud.forceMobileUI = (mode == "MOBILE");
                EditorUtility.SetDirty(hud);
            }

            if (mode == "MOBILE")
                SetGameViewSize(720, 1280, "Mobile Portrait 720x1280");
            else
                SetGameViewSize(1280, 720, "Web HD 1280x720");

            EditorPrefs.SetString(PrefKeyMode, mode);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void RegisterHook()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode)
                {
                    string mode = EditorPrefs.GetString(PrefKeyMode, "");
                    if (!string.IsNullOrEmpty(mode))
                    {
                        EditorPrefs.DeleteKey(PrefKeyMode);
                        var go = new GameObject("ReadmeScreenshotRunner");
                        go.AddComponent<ScreenshotRunner>().Begin(mode);
                    }
                }
                else if (state == PlayModeStateChange.EnteredEditMode)
                {
                    var hud = UnityEngine.Object.FindAnyObjectByType<SailingHUD>();
                    if (hud != null && hud.forceMobileUI)
                    {
                        hud.forceMobileUI = false;
                        EditorUtility.SetDirty(hud);
                    }
                }
            };
        }

        private static void SetGameViewSize(int width, int height, string label)
        {
            try
            {
                var gvType = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
                var gv = EditorWindow.GetWindow(gvType);
                var sizesType = typeof(Editor).Assembly.GetType("UnityEditor.GameViewSizes");
                var singleType = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                var sizesInstance = singleType.GetProperty("instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
                var group = sizesType.GetProperty("currentGroup").GetValue(sizesInstance);
                var groupType = group.GetType();
                int total = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
                var getSize = groupType.GetMethod("GetGameViewSize");

                int foundIdx = -1;
                for (int i = 0; i < total; i++)
                {
                    var s = getSize.Invoke(group, new object[] { i });
                    int w = (int)s.GetType().GetProperty("width").GetValue(s);
                    int h = (int)s.GetType().GetProperty("height").GetValue(s);
                    if (w == width && h == height) { foundIdx = i; break; }
                }
                if (foundIdx < 0)
                {
                    var gvsType = typeof(Editor).Assembly.GetType("UnityEditor.GameViewSize");
                    var gvsSizeType = typeof(Editor).Assembly.GetType("UnityEditor.GameViewSizeType");
                    var newSize = Activator.CreateInstance(gvsType, Enum.Parse(gvsSizeType, "FixedResolution"), width, height, label);
                    groupType.GetMethod("AddCustomSize").Invoke(group, new object[] { newSize });
                    foundIdx = total;
                }
                gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(gv, foundIdx);
                gv.Repaint();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ReadmeScreenshotter] GameView size note: {ex.Message}");
            }
        }

        private class ScreenshotRunner : MonoBehaviour
        {
            public void Begin(string mode) => StartCoroutine(RunRoutine(mode));

            private IEnumerator RunRoutine(string mode)
            {
                string prefix = mode == "MOBILE" ? "mobile" : "web";
                string ssDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "screenshots"));
                Directory.CreateDirectory(ssDir);

                yield return new WaitForSecondsRealtime(0.4f);

                if (mode == "WEB")
                    yield return CaptureFile(Path.Combine(ssDir, "web_callsign.png"));

                ClickButton("SkipNameBtn");
                yield return WaitForActive("BoatBtn_2", 14f);
                yield return new WaitForSecondsRealtime(0.25f);

                yield return CaptureFile(Path.Combine(ssDir, $"{prefix}_boat_select.png"));

                if (mode == "WEB")
                {
                    ClickButton("BoatScoreboardBtn");
                    yield return WaitForActive("CloseLbBtn", 3f);
                    yield return new WaitForSecondsRealtime(2.0f);
                    yield return CaptureFile(Path.Combine(ssDir, "web_scoreboard.png"));
                    ClickButton("CloseLbBtn");
                    yield return new WaitForSecondsRealtime(0.25f);
                }

                ClickButton("BoatBtn_2"); // Class40
                yield return WaitForActive("ConfirmCourseBtn", 3f);
                yield return new WaitForSecondsRealtime(0.25f);

                yield return CaptureFile(Path.Combine(ssDir, $"{prefix}_course_select.png"));

                ClickButton("ConfirmCourseBtn");
                yield return WaitForActive("StartRaceBtn", 3f);
                yield return new WaitForSecondsRealtime(0.25f);

                yield return CaptureFile(Path.Combine(ssDir, $"{prefix}_instructions.png"));

                ClickButton("StartRaceBtn");
                yield return new WaitForSecondsRealtime(1.2f);

                var boat = FindAnyObjectByType<SailboatPhysics>();
                if (boat != null)
                {
                    boat.hasExternalThrottleInput = true;
                    boat.externalThrottleTarget = 0.85f;
                    boat.hasExternalWheelInput = true;
                    boat.externalWheelTargetNormalized = 0.25f;
                }
                yield return new WaitForSecondsRealtime(1.0f);

                yield return CaptureFile(Path.Combine(ssDir, $"{prefix}_hud.png"));
                yield return new WaitForSecondsRealtime(0.2f);

                Debug.Log($"README_SS_DONE:{mode}");
                EditorApplication.isPlaying = false;
            }

            private static IEnumerator WaitForActive(string goName, float timeoutSec)
            {
                float t = 0f;
                while (t < timeoutSec)
                {
                    if (GameObject.Find(goName) != null) yield break;
                    yield return new WaitForSecondsRealtime(0.15f);
                    t += 0.15f;
                }
            }

            private static IEnumerator CaptureFile(string fullPath)
            {
                ScreenCapture.CaptureScreenshot(fullPath);
                yield return new WaitForEndOfFrame();
                yield return new WaitForSecondsRealtime(0.15f);
            }

            private static void ClickButton(string goName)
            {
                var go = GameObject.Find(goName);
                if (go != null)
                {
                    var btn = go.GetComponent<Button>();
                    if (btn != null) btn.onClick.Invoke();
                }
            }
        }
    }
}
