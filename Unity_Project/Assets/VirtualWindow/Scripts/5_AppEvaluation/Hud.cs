using UnityEngine;

namespace VirtualWindow
{
    /// <summary>On-screen information: status, live numbers, camera preview and key help.</summary>
    [RequireComponent(typeof(AppController))]
    public class Hud : MonoBehaviour
    {
        public bool visible = true, showHelp = true, showPreview = true, showSpeed = true;
        AppController app;
        GUIStyle text, title, centre;
        Texture2D panel;

        void Awake() { app = GetComponent<AppController>(); }

        void Update()
        {
            if (app.Paused) return;
            if (Input.GetKeyDown(KeyCode.H)) visible = !visible;
            if (Input.GetKeyDown(KeyCode.F1)) showHelp = !showHelp;
            if (Input.GetKeyDown(KeyCode.P)) showPreview = !showPreview;
        }

        void CreateStyles()
        {
            panel = new Texture2D(1, 1);
            panel.SetPixel(0, 0, new Color(0.03f, 0.05f, 0.09f, 0.78f));
            panel.Apply();
            text = new GUIStyle(GUI.skin.label) { fontSize = 19, richText = true, wordWrap = true };
            text.normal.textColor = new Color(0.9f, 0.94f, 1f);
            title = new GUIStyle(text) { fontSize = 25, fontStyle = FontStyle.Bold };
            centre = new GUIStyle(title) { alignment = TextAnchor.MiddleCenter, fontSize = 30 };
        }

        public static string ModeName(ViewMode m) => m == ViewMode.OffAxis ? "Off-axis window (ours)"
            : m == ViewMode.FixedCamera ? "Baseline: fixed camera" : "Baseline: camera follows, no skew";

        void OnGUI()
        {
            if (!visible || app.Tracker == null) return;
            if (text == null) CreateStyles();
            // Design for a 1080-pixel-high screen, then scale to the real one.
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            float sw = Screen.width / s;

            DrawStatus();
            if (showPreview && app.Preview != null && app.Mode != InputMode.Mouse) DrawPreview(sw);
            if (showHelp) DrawHelp();
            if (app.Calibrator.Running) DrawCalibration(sw);
        }

        void DrawStatus()
        {
            GUI.DrawTexture(new Rect(24, 24, 470, 300), panel);
            GUI.Label(new Rect(42, 32, 440, 36), "Head-Tracked Virtual Window", title);
            Vector3 e = app.window.Eye * 100f;
            string state = app.Mode == InputMode.Mouse ? "mouse control"
                : app.Filter.State == TrackingState.Tracking ? "<color=#7CFC9A>tracking</color>" : $"<color=#FFB070>{app.Filter.State}</color>";
            float ms = LatencyMeter.Recent(app.Latency.frame);
            GUI.Label(new Rect(42, 72, 440, 216),
                $"Input: {app.Mode} ({state})\n" +
                $"View: {ModeName(app.window.mode)}\n" +
                $"Scene: {SceneLibrary.Title(app.scenes.Current)}\n" +
                $"Eye (cm): x {e.x:F1}   y {e.y:F1}   distance {-e.z:F1}\n" +
                $"Smoothing: {(app.Filter.smoothing ? "on" : "off")}{(app.Filter.predictionSeconds > 0 ? " + prediction" : "")}   Calibrated: {(app.Mode == InputMode.Simulated || app.Mode == InputMode.Mouse ? "not needed" : app.Profile.calibrated ? "yes" : "NO - press C")}\n" +
                (!showSpeed ? "" : $"FPS {(ms > 0 ? 1000f / ms : 0):F0}   tracking {LatencyMeter.Recent(app.Latency.tracking):F1} ms   latency {LatencyMeter.Recent(app.Latency.pipeline):F1} ms\n") +
                $"Screen {app.Profile.screenDiagonalInches:F1}\"  (window {app.WindowSize.x * 100:F1} x {app.WindowSize.y * 100:F1} cm)", text);
            if (app.Mode == InputMode.Webcam && app.Filter.State == TrackingState.Tracking && app.Filter.CameraInterval > 0.05f)
                GUI.Label(new Rect(42, 362, 700, 60), $"<color=#FFB070>The webcam gives only {1f / app.Filter.CameraInterval:F0} pictures per second. Add more light.</color>", text);
            if (app.Notice != "") GUI.Label(new Rect(42, 330, 700, 60), app.Notice, text);
            else if (app.Calibrator.Message != "" && !app.Calibrator.Running) GUI.Label(new Rect(42, 284, 446, 60), app.Calibrator.Message, text);
        }

        void DrawPreview(float sw)
        {
            const float w = 300;
            float h = w * app.Preview.height / app.Preview.width;
            Rect r = new Rect(sw - w - 24, 24, w, h);
            GUI.DrawTexture(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), panel);
            // Negative texture width = mirrored, which feels natural, like looking into a mirror.
            GUI.DrawTextureWithTexCoords(r, app.Preview, new Rect(1, 0, -1, 1));
            if (!app.Tracker.HasFace) return;
            float k = w / (app.Preview.width * 4);
            FaceDetection f = app.Tracker.Face;
            Dot(r, f.rightEye, k, Color.green); Dot(r, f.leftEye, k, Color.green);
            Dot(r, f.nose, k, Color.yellow);
        }

        static void Dot(Rect r, Vector2 p, float k, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.xMax - p.x * k - 4, r.y + p.y * k - 4, 8, 8), Texture2D.whiteTexture);
            GUI.color = old;
        }

        void DrawHelp()
        {
            GUI.DrawTexture(new Rect(24, 760, 470, 296), panel);
            GUI.Label(new Rect(42, 770, 440, 280),
                "<b>1 2 3</b>  choose scene\n<b>Tab</b>  our method / baselines\n<b>C</b>  calibrate (sit centred, " +
                $"{app.Profile.viewerDistance * 100:F0} cm away)\n<b>M</b>  webcam / simulated / mouse\n<b>F</b>  smoothing   <b>T</b>  prediction\n<b>+ -</b>  screen diagonal\n" +
                "<b>P</b>  preview   <b>S</b>  screenshot   <b>X</b>  flip webcam\n<b>H</b>  hide panels   <b>F1</b>  hide this help\n<b>Esc</b>  quit", text);
        }

        void DrawCalibration(float sw)
        {
            Rect r = new Rect(sw / 2 - 420, 430, 840, 190);
            GUI.DrawTexture(r, panel);
            GUI.Label(new Rect(r.x, r.y + 14, r.width, 110),
                $"Calibrating: look at the screen centre,\n{app.Profile.viewerDistance * 100:F0} cm away, and hold still" +
                (app.Tracker.HasFace ? $"   (now about {Calibrator.RoughDistance(app.Tracker.Face.EyeDistance, 640) * 100:F0} cm)" : "   (no face seen)"), centre);
            GUI.DrawTexture(new Rect(r.x + 60, r.y + 142, (r.width - 120) * app.Calibrator.Progress, 18), Texture2D.whiteTexture);
        }
    }
}
