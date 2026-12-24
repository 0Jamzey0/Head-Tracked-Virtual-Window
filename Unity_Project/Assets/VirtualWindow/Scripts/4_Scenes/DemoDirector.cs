using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// Makes the demonstration video. It plays a fixed list of chapters, draws a caption for each
    /// one, and saves every picture. Time runs in exact steps of 1/30 s, so the video is smooth
    /// even on a slow computer, and it is the same on every run.
    /// Run with: VirtualWindow.exe -demo folder_with_session -out folder
    /// </summary>
    public class DemoDirector : MonoBehaviour
    {
        const int Fps = 30;
        AppController app;
        Hud hud;
        ReplaySource session;
        string folder, caption = "", card = "", cardTitle = "";
        int saved;
        Camera[] extra;
        GUIStyle captionStyle, titleStyle, cardStyle, labelStyle;

        void Start()
        {
            app = GetComponent<AppController>();
            hud = GetComponent<Hud>();
            folder = CommandLine.OutputFolder;
            hud.showHelp = false;
            hud.showSpeed = false;      // speed numbers mean nothing while a video is being made
            Time.captureFramerate = Fps;
            app.LockWindowSize = true;
            app.ForceWindowSize(new Vector2(0.345f, 0.194f));
            StartCoroutine(Run());
        }

        static string Lines(string file) => File.ReadAllText(Path.Combine(CommandLine.Value("-demo", "."), file)).Replace("\r", "");

        IEnumerator Run()
        {
            // 1. Title
            app.Paused = true;
            hud.visible = false;
            cardTitle = "Head-Tracked Virtual Window";
            card = Lines("card_title.txt");
            yield return Chapter(6, "", SceneId.DepthRoom, t => app.window.SetEye(Path01(t / 6f)));
            card = cardTitle = "";

            // 2. The problem
            hud.visible = true;
            session = new ReplaySource(System.IO.Path.Combine(CommandLine.Value("-demo", "."), "session"));
            var start = JsonUtility.FromJson<CalibrationProfile>(Lines("live_calibration.json"));
            app.SetProfile(start);
            app.SetMode(InputMode.Replay, session);
            app.Paused = false;
            app.window.mode = ViewMode.FixedCamera;
            yield return Live(8, "sideways", SceneId.DepthRoom, "The problem: an ordinary 3D picture ignores where the viewer is. The head moves, the picture does not.");

            // 3. Calibration, using the last 45 calibration pictures (the successful attempt)
            app.window.mode = ViewMode.OffAxis;
            app.SetProfile(new CalibrationProfile());
            app.Filter.Reset();
            int last = session.entries.FindLastIndex(e => e.step == "calibrate");
            session.SeekToIndex(last - Calibrator.SamplesNeeded + 1, AppController.Now + 1);
            app.ShowScene(SceneId.DepthRoom);
            app.Calibrator.Begin();
            yield return Chapter(7.5f, "Calibration: the viewer sits 50 cm away. The program finds the webcam's zoom and tilt by itself.", null, null);

            // 4. Our method with the real recorded head movement
            yield return Live(10, "sideways", SceneId.DepthRoom, "Our method: head position from the webcam controls a skewed (off-axis) camera. The room behaves like a real box behind the glass.");
            yield return Live(8, "vertical", SceneId.FloatingTargets, "Moving up and down: targets at different depths shift by different amounts. Those in front of the screen move the opposite way.");
            yield return Live(13, "free", SceneId.OutdoorView, "Free movement: objects from 5 cm to 90 m away. Getting closer to the window shows more of the landscape.");
            yield return Live(8, "cover", SceneId.DepthRoom, "Face covered: the view waits, glides back to the centre, and continues when the face returns.");

            // 5. The three methods next to each other, same simulated head path
            app.Paused = true;
            hud.visible = false;
            SplitScreen(true);
            yield return Chapter(13, "Same head path, three methods. Only the off-axis window keeps the frame fixed AND shows correct depth.", SceneId.DepthRoom, t =>
            {
                Vector3 eye = Path01(t / 6.5f);
                foreach (Camera c in extra) c.GetComponent<VirtualWindowCamera>().SetEye(eye);
            });
            SplitScreen(false);

            // 6. Results and credits
            cardTitle = "Measured results";
            card = Lines("card_results.txt");
            yield return Chapter(12, "", SceneId.FloatingTargets, t => app.window.SetEye(Path01(t / 12f)));
            cardTitle = "Credits";
            card = Lines("card_credits.txt");
            yield return Chapter(7, "", SceneId.OutdoorView, t => app.window.SetEye(Path01(t / 12f)));

            File.WriteAllText(System.IO.Path.Combine(folder, "frames.txt"), saved.ToString());
            Application.Quit(0);
        }

        static Vector3 Path01(float cycle) => new Vector3(0.15f * Mathf.Sin(cycle * 2 * Mathf.PI), 0.04f * Mathf.Sin(cycle * 4 * Mathf.PI), -0.5f + 0.06f * Mathf.Cos(cycle * 2 * Mathf.PI));

        IEnumerator Live(float seconds, string step, SceneId scene, string text)
        {
            app.Filter.Reset();
            session.SeekToStep(step, AppController.Now);
            yield return Chapter(seconds, text, scene, null);
        }

        IEnumerator Chapter(float seconds, string text, SceneId? scene, Action<float> perFrame)
        {
            caption = text;
            if (scene.HasValue) app.ShowScene(scene.Value);
            var end = new WaitForEndOfFrame();
            for (int i = 0; i < seconds * Fps; i++)
            {
                perFrame?.Invoke(i / (float)Fps);
                yield return end;
                Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(System.IO.Path.Combine(folder, $"f{saved++:D5}.jpg"), t.EncodeToJPG(93));
                Destroy(t);
                yield return null;
            }
        }

        void SplitScreen(bool on)
        {
            // The main camera draws nothing during the comparison, it only clears the picture to black.
            app.window.Cam.cullingMask = on ? 0 : ~0;
            app.window.Cam.backgroundColor = Color.black;
            if (!on) { foreach (Camera c in extra) Destroy(c.gameObject); extra = null; return; }
            var modes = new[] { ViewMode.FixedCamera, ViewMode.NaiveFollow, ViewMode.OffAxis };
            extra = new Camera[3];
            for (int i = 0; i < 3; i++)
            {
                var o = new GameObject("Comparison " + modes[i], typeof(Camera), typeof(VirtualWindowCamera));
                extra[i] = o.GetComponent<Camera>();
                extra[i].clearFlags = CameraClearFlags.SolidColor;
                extra[i].backgroundColor = Color.black;
                extra[i].depth = 1;         // drawn after the main camera
                extra[i].rect = new Rect(i / 3f + 0.004f, 0.36f, 1 / 3f - 0.008f, 1 / 3f - 0.008f);
                var w = o.GetComponent<VirtualWindowCamera>();
                w.mode = modes[i];
                w.SetScreenSize(app.WindowSize);
            }
        }

        void OnGUI()
        {
            GUI.depth = -5;
            float s = Screen.height / 1080f, w = Screen.width / s;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            if (captionStyle == null)
            {
                captionStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
                captionStyle.normal.textColor = Color.white;
                titleStyle = new GUIStyle(captionStyle) { fontSize = 74, fontStyle = FontStyle.Bold };
                cardStyle = new GUIStyle(captionStyle) { fontSize = 36, alignment = TextAnchor.UpperCenter };
                labelStyle = new GUIStyle(captionStyle) { fontSize = 32, fontStyle = FontStyle.Bold };
            }
            if (extra != null)
            {
                DrawTopView(w);
                for (int i = 0; i < 3; i++)
                    GUI.Label(new Rect(w / 3 * i, 236, w / 3, 60), i == 0 ? "Baseline: fixed camera" : i == 1 ? "Baseline: camera follows, no skew" : "<color=#7CFC9A>Off-axis window (ours)</color>", labelStyle);
            }
            if (card != "")
            {
                Fill(new Rect(0, 0, w, 1080), new Color(0.02f, 0.04f, 0.08f, 0.80f));
                GUI.Label(new Rect(60, 130, w - 120, 110), cardTitle, titleStyle);
                GUI.Label(new Rect(100, 290, w - 200, 760), card, cardStyle);
            }
            if (caption != "")
            {
                Fill(new Rect(0, 950, w, 130), new Color(0, 0, 0, 0.78f));
                GUI.Label(new Rect(60, 952, w - 120, 126), caption, captionStyle);
            }
        }

        /// <summary>Small map seen from above: the white bar is the screen, the green dot is the head.</summary>
        void DrawTopView(float w)
        {
            const float pixelsPerMetre = 330f, screenY = 742f;
            Vector3 e = extra[0].GetComponent<VirtualWindowCamera>().Eye;
            Fill(new Rect(w / 2 - app.WindowSize.x / 2 * pixelsPerMetre, screenY, app.WindowSize.x * pixelsPerMetre, 5), Color.white);
            Fill(new Rect(w / 2 + e.x * pixelsPerMetre - 11, screenY - e.z * pixelsPerMetre - 11, 22, 22), new Color(0.49f, 0.99f, 0.6f));
            GUI.Label(new Rect(w / 2 + 130, screenY - 20, 420, 50), "screen (seen from above)", labelStyle);
            GUI.Label(new Rect(w / 2 + 130, screenY + 140, 420, 50), "viewer's head", labelStyle);
        }

        static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
