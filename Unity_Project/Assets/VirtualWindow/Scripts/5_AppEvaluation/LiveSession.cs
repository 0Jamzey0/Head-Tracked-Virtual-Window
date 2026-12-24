using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// Guided test (about three minutes) with a real person and the real webcam. It tells the person what to
    /// do, writes every measurement to a table, and records the pictures so the test can be replayed.
    /// Run with: VirtualWindow.exe -live -out folder
    /// </summary>
    public class LiveSession : MonoBehaviour
    {
        AppController app;
        string folder, instruction = "", step = "wait";
        float remaining;
        SessionRecorder recorder;
        readonly StringBuilder log = new StringBuilder("time_s,step,face,raw_x_cm,raw_y_cm,raw_z_cm,smooth_x_cm,smooth_y_cm,smooth_z_cm,yaw_deg,z_without_yaw_fix_cm,tracking_ms\n");
        readonly LiveSummary summary = new LiveSummary();
        GUIStyle big, small;

        // Flash test: the screen turns black and white, and the webcam sees the light change.
        bool flashing, white;
        double flashShown = -1;
        readonly List<(double time, float level, bool white)> brightness = new List<(double, float, bool)>();
        readonly List<double> flashTimes = new List<double>();

        void Start()
        {
            app = GetComponent<AppController>();
            folder = CommandLine.OutputFolder;
            app.FrameProcessed += OnFrame;
            // "-rehearse" runs the same procedure with the simulated camera and nobody present.
            app.SetMode(CommandLine.Has("-rehearse") ? InputMode.Simulated : InputMode.Webcam);
            GetComponent<Hud>().showHelp = false;
            StartCoroutine(Run());
        }

        void OnFrame(CameraFrame f, bool found, Vector3 raw)
        {
            if (step == "wait") return;
            Vector3 s = app.Filter.Evaluate(AppController.Now) * 100;
            Vector3 r = raw * 100;
            float yaw = app.Estimator.LastYawDegrees, plainZ = 0;
            if (found)
            {
                app.Estimator.compensateYaw = false;
                plainZ = app.Estimator.Estimate(app.Tracker.Face, f.width, f.height).z * 100;
                app.Estimator.compensateYaw = true;
            }
            log.AppendLine(Csv.Row(f.time, step, found ? 1 : 0, r.x, r.y, r.z, s.x, s.y, s.z, yaw, plainZ, app.Tracker.LastMilliseconds));
            summary.Add(step, f.time, found, raw * 1000, s * 10, plainZ * 10, yaw);
            if (flashing) brightness.Add((f.time, MeanLevel(f), white));
            else recorder.Add(f, step);
        }

        static float MeanLevel(CameraFrame f)
        {
            long s = 0; int n = 0;
            for (int i = 0; i < f.pixels.Length; i += 37) { s += f.pixels[i].g; n++; }
            return s / (float)n;
        }

        IEnumerator Do(string name, string text, float seconds)
        {
            instruction = text;
            step = "wait";
            for (remaining = 2.5f; remaining > 0; remaining -= Time.unscaledDeltaTime) yield return null;   // time to read
            step = name;
            for (remaining = CommandLine.Has("-rehearse") ? 3 : seconds; remaining > 0; remaining -= Time.unscaledDeltaTime) yield return null;
            step = "wait";
        }

        IEnumerator Run()
        {
            instruction = "Sit centred, eyes 50 cm from the screen, bright light on your face.\nPress SPACE to start (Esc cancels).";
            while (!Input.GetKeyDown(KeyCode.Space) && !CommandLine.Has("-rehearse")) yield return null;
            recorder = new SessionRecorder(Path.Combine(folder, "session"));
            app.Latency.Reset();

            for (int attempt = 0; attempt < 8; attempt++)
            {
                for (remaining = 4; remaining > 0; remaining -= Time.unscaledDeltaTime)
                {
                    float cm = app.Tracker.HasFace ? Calibrator.RoughDistance(app.Tracker.Face.EyeDistance, 640) * 100 : 0;
                    instruction = $"CALIBRATION: eyes 50 cm from the screen (now about {cm:F0} cm), look at the centre, hold still" +
                        (attempt > 0 ? "  -  once more: wrong distance or too much movement" : "");
                    yield return null;
                }
                step = "calibrate";
                app.Profile.calibrated = false;
                app.Calibrator.Begin();
                float limit = Time.unscaledTime + 10;
                while (app.Calibrator.Running && Time.unscaledTime < limit) yield return null;
                app.Calibrator.Cancel();
                step = "wait";
                if (app.Profile.calibrated) break;
            }

            yield return Do("still", "Hold your head completely STILL", 10);
            yield return Do("sideways", "SLIDE your whole upper body LEFT and RIGHT, keep facing the screen (do not turn)", 10);
            app.ShowScene(SceneId.FloatingTargets);
            yield return Do("vertical", "Raise and lower your whole body UP and DOWN, keep facing the screen", 8);
            yield return Do("depth", "Lean slowly CLOSER, then FURTHER away, keep facing the screen", 10);
            app.ShowScene(SceneId.DepthRoom);
            yield return Do("turn", "Stay in place and only TURN your head slowly left and right", 8);
            yield return Do("cover", "COVER your face with both hands for 3 seconds, then uncover it", 8);
            app.ShowScene(SceneId.OutdoorView);
            yield return Do("free", "Move freely: lean left, right, up, closer - like at a real window", 14);
            SaveSpeed();

            instruction = "Last step: sit CLOSE to the screen. It will flash slowly for 20 seconds.\n(If flashing light is a problem for you, press Esc now.)";
            for (remaining = 5; remaining > 0; remaining -= Time.unscaledDeltaTime) yield return null;
            yield return FlashTest();

            instruction = "Finished, thank you! Saving...";
            yield return null;
            yield return null;
            File.WriteAllText(Path.Combine(folder, "live_log.csv"), log.ToString());
            File.WriteAllText(Path.Combine(folder, "live_summary.csv"), summary.Table());
            File.WriteAllText(Path.Combine(folder, "live_calibration.json"), JsonUtility.ToJson(app.Profile, true));
            recorder.Finish();
            File.WriteAllText(Path.Combine(folder, "live_done.txt"), "ok");
            Application.Quit(0);
        }

        void SaveSpeed()
        {
            LatencyMeter l = app.Latency;
            File.WriteAllText(Path.Combine(folder, "live_performance.csv"),
                "mean_fps,tracking_mean_ms,tracking_p95_ms,latency_mean_ms,latency_p95_ms,camera\n" +
                Csv.Row(1000f / LatencyMeter.Recent(l.frame, 9999), LatencyMeter.Recent(l.tracking, 9999), LatencyMeter.Percentile(l.tracking, 0.95f),
                    LatencyMeter.Recent(l.pipeline, 9999), LatencyMeter.Percentile(l.pipeline, 0.95f), app.Source.Name) + "\n");
        }

        /// <summary>
        /// Measures the delays we cannot see from inside the program (display + webcam + USB):
        /// change the screen, then wait until the webcam picture gets brighter or darker.
        /// </summary>
        IEnumerator FlashTest()
        {
            step = "flash";
            flashing = true;
            var end = new WaitForEndOfFrame();
            for (int i = 0; i < 24; i++)
            {
                white = !white;
                yield return end;
                flashTimes.Add(AppController.Now);
                // Irregular pauses, below 1.3 changes per second.
                float pause = 0.8f + 0.05f * (i * 7 % 5);
                for (float t = 0; t < pause; t += Time.unscaledDeltaTime) yield return null;
            }
            flashing = false;
            step = "wait";

            var b = new StringBuilder("time_s,mean_level,screen_white\n");
            foreach (var p in brightness) b.AppendLine(Csv.Row(p.time, p.level, p.white ? 1 : 0));
            File.WriteAllText(Path.Combine(folder, "flash_brightness.csv"), b.ToString());
            var d = new StringBuilder("flash_time_s\n");
            foreach (double t in flashTimes) d.AppendLine(Csv.Row(t));
            File.WriteAllText(Path.Combine(folder, "flash_times.csv"), d.ToString());
            File.WriteAllText(Path.Combine(folder, "flash_latency.csv"), LiveSummary.FlashDelays(flashTimes, brightness));
        }

        void OnGUI()
        {
            GUI.depth = -10;
            if (flashing)
            {
                GUI.color = white ? Color.white : Color.black;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                return;
            }
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                small = new GUIStyle(big) { fontSize = 28, fontStyle = FontStyle.Normal };
            }
            float w = Screen.width / s;
            GUI.color = new Color(0, 0, 0, 0.75f);
            GUI.DrawTexture(new Rect(w / 2 - 620, 850, 1240, 190), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(w / 2 - 600, 858, 1200, 120), instruction, big);
            GUI.Label(new Rect(w / 2 - 600, 982, 1200, 50), step == "wait" ? "get ready..." : $"{Mathf.CeilToInt(Mathf.Max(0, remaining))} s", small);
        }
    }
}
