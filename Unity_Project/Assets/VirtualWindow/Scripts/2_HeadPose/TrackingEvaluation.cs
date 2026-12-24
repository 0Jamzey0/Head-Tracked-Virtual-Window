using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// Repeatable accuracy test. The simulated camera moves a portrait along known paths, the
    /// complete tracking chain estimates the position, and both are compared picture by picture.
    /// Run with: VirtualWindow.exe -evaluate -out folder   (add -quick for the main table only)
    /// </summary>
    public class TrackingEvaluation
    {
        const float Fps = 30f;
        static readonly Vector2 Window = new Vector2(0.345f, 0.194f);
        readonly AppController app;
        readonly string folder = CommandLine.OutputFolder;

        public TrackingEvaluation(AppController app) { this.app = app; }

        class Scenario
        {
            public string name;
            public float seconds = 8, brightness = 1, noise = 2;
            public Func<float, Vector3> path;
            public Func<float, bool> visible = t => true;
        }

        static float Wave(float t, float hz) => Mathf.Sin(2 * Mathf.PI * hz * t);

        static List<Scenario> Scenarios() => new List<Scenario>
        {
            new Scenario { name = "Still", path = t => new Vector3(0.02f, 0.01f, -0.5f) },
            new Scenario { name = "Still far", path = t => new Vector3(0.02f, 0.01f, -0.8f) },
            new Scenario { name = "Side to side", path = t => new Vector3(0.12f * Wave(t, 0.25f), 0, -0.5f) },
            new Scenario { name = "Up and down", path = t => new Vector3(0, 0.05f * Wave(t, 0.25f), -0.5f) },
            new Scenario { name = "Near and far", path = t => new Vector3(0, 0, -0.55f + 0.15f * Wave(t, 0.2f)) },
            new Scenario { name = "Fast side to side", path = t => new Vector3(0.12f * Wave(t, 0.8f), 0, -0.5f) },
            new Scenario { name = "Combined path", path = t => new Vector3(0.10f * Wave(t, 0.3f), 0.04f * Wave(t, 0.45f), -0.55f + 0.08f * Wave(t, 0.2f)) },
            new Scenario { name = "Chin cut off", seconds = 6, path = t => new Vector3(0.05f * Wave(t, 0.25f), -0.10f, -0.5f) },   // face at the picture edge
            new Scenario { name = "Combined dark noisy", brightness = 0.25f, noise = 10, path = t => new Vector3(0.10f * Wave(t, 0.3f), 0.04f * Wave(t, 0.45f), -0.55f + 0.08f * Wave(t, 0.2f)) },
        };

        class Result
        {
            public readonly List<Vector3> truth = new List<Vector3>(), raw = new List<Vector3>(), smooth = new List<Vector3>();
            public int frames, found;
            public float ms;
        }

        /// <summary>The hidden "real" set-up. The program has to discover it by calibrating.</summary>
        static CalibrationProfile HiddenTruth() => new CalibrationProfile
        {
            focalPixels = 575f,
            cameraRotation = Quaternion.Euler(-4f, 2f, 0),      // webcam looks slightly down and sideways
        };

        public IEnumerator Run()
        {
            app.Paused = true;
            yield return null;
            app.ForceWindowSize(Window);
            CalibrationProfile truth = HiddenTruth();
            var sim = new SimulatedCamera(app.testPortrait, truth, Window.y);

            // 1. Calibrate exactly as a user would.
            var profile = new CalibrationProfile();
            app.SetProfile(profile);
            app.Tracker.Reset();
            app.Calibrator.Begin();
            CameraFrame frame = null;
            for (int i = 0; i < 200 && app.Calibrator.Running; i++)
            {
                frame = sim.Render(new Vector3(0, 0, -profile.viewerDistance), i / Fps, true, frame);
                if (app.Tracker.Process(frame)) app.Calibrator.AddSample(app.Tracker.Face, frame.width, frame.height, Window.y, profile);
            }
            var cal = new StringBuilder("quantity,true,estimated\n");
            cal.AppendLine(Csv.Row("focal length (px)", truth.focalPixels, profile.focalPixels));
            cal.AppendLine(Csv.Row("pitch (deg)", Signed(truth.cameraRotation.eulerAngles.x), Signed(profile.cameraRotation.eulerAngles.x)));
            cal.AppendLine(Csv.Row("yaw (deg)", Signed(truth.cameraRotation.eulerAngles.y), Signed(profile.cameraRotation.eulerAngles.y)));
            cal.AppendLine(Csv.Row("calibrated", 1, profile.calibrated ? 1 : 0));
            Write("calibration.csv", cal);
            yield return null;

            // 2. All movement scenarios, with and without our region-of-interest step.
            var summary = new StringBuilder("scenario,roi,frames,detected_percent,rmse_raw_mm,rmse_smooth_mm,jitter_raw_mm,jitter_smooth_mm,lag_raw_ms,lag_smooth_ms,screen_error_px,processing_ms\n");
            foreach (bool roi in CommandLine.Has("-quick") ? new[] { true } : new[] { true, false })
                foreach (Scenario s in Scenarios())
                {
                    Result r = Simulate(s, sim, roi);
                    if (r.truth.Count == 0)     // the face was never found, so there is no error to report
                        summary.AppendLine(Csv.Row(s.name, roi ? "on" : "off", r.frames, 0, "n/a", "n/a", "n/a", "n/a", "n/a", "n/a", "n/a", r.ms));
                    else summary.AppendLine(Csv.Row(s.name, roi ? "on" : "off", r.frames, 100f * r.found / r.frames,
                        Rmse(r.truth, r.raw), Rmse(r.truth, r.smooth), Jitter(r.truth, r.raw), Jitter(r.truth, r.smooth),
                        LagMs(r.truth, r.raw), LagMs(r.truth, r.smooth), ScreenError(r.truth, r.smooth), r.ms));
                    if (roi) SaveSeries(s.name, r);
                    yield return null;
                }
            Write("tracking_summary.csv", summary);
            if (CommandLine.Has("-quick")) { Application.Quit(0); yield break; }

            // 3. How dark may the room be?
            var light = new StringBuilder("brightness,detected_percent,rmse_smooth_mm,jitter_smooth_mm\n");
            foreach (float b in new[] { 1f, 0.5f, 0.25f, 0.12f, 0.06f, 0.03f })
            {
                Result r = Simulate(new Scenario { seconds = 6, brightness = b, noise = 6, path = t => new Vector3(0.10f * Wave(t, 0.3f), 0.03f * Wave(t, 0.45f), -0.5f) }, sim, true);
                light.AppendLine(Csv.Row(b, 100f * r.found / r.frames, r.found > 0 ? (object)Rmse(r.truth, r.smooth) : "n/a", r.found > 0 ? (object)Jitter(r.truth, r.smooth) : "n/a"));
                yield return null;
            }
            Write("lighting.csv", light);

            // 4. The face disappears for two seconds and comes back.
            var lost = new StringBuilder("time_s,true_x_cm,used_x_cm,state\n");
            app.Tracker.Reset(); app.Filter.Reset();
            for (int i = 0; i < 6 * Fps; i++)
            {
                float t = i / Fps;
                Vector3 eye = new Vector3(0.10f, 0, -0.5f);
                bool visible = t < 2f || t > 4f;
                frame = sim.Render(eye, t, visible, frame);
                if (app.Tracker.Process(frame)) app.Filter.AddMeasurement(app.Estimator.Estimate(app.Tracker.Face, frame.width, frame.height), t);
                Vector3 used = app.Filter.Evaluate(t);
                lost.AppendLine(Csv.Row(t, eye.x * 100, used.x * 100, app.Filter.State));
            }
            Write("face_lost.csv", lost);
            yield return null;

            // 5. Perspective consistency.
            var validator = new PerspectiveValidator(app.window);
            var persp = new StringBuilder("method,depth_m,mean_px,rms_px,max_px,points\n");
            foreach (ViewMode m in new[] { ViewMode.OffAxis, ViewMode.FixedCamera, ViewMode.NaiveFollow })
                foreach (float z in new[] { -0.1f, 0f, 0.1f, 0.3f, 1f, 5f })
                {
                    PerspectiveValidator.Stats st = validator.Analytic(m, z);
                    persp.AppendLine(Csv.Row(m, z, st.mean, st.rms, st.max, st.count));
                }
            Write("perspective_analytic.csv", persp);
            var pixels = new StringBuilder("method,eye_x,eye_y,eye_z,depth,seen_x,seen_y,true_x,true_y,error_px\n");
            var pixelSummary = new StringBuilder("method,mean_px,rms_px,max_px,points\n");
            foreach (ViewMode m in new[] { ViewMode.OffAxis, ViewMode.FixedCamera, ViewMode.NaiveFollow })
            {
                PerspectiveValidator.Stats st = validator.Rendered(m, pixels);
                pixelSummary.AppendLine(Csv.Row(m, st.mean, st.rms, st.max, st.count));
                yield return null;
            }
            Write("perspective_rendered.csv", pixels);
            Write("perspective_rendered_summary.csv", pixelSummary);
            File.WriteAllText(Path.Combine(folder, "evaluation_done.txt"), "ok");
            Application.Quit(0);
        }

        Result Simulate(Scenario s, SimulatedCamera sim, bool roi)
        {
            var r = new Result();
            sim.brightness = s.brightness;
            sim.noise = s.noise;
            app.Tracker.Reset();
            app.Tracker.useRoi = roi;
            app.Filter.Reset();
            CameraFrame frame = null;
            for (int i = 0; i < s.seconds * Fps; i++)
            {
                float t = i / Fps;
                Vector3 eye = s.path(t);
                frame = sim.Render(eye, t, s.visible(t), frame);
                r.frames++;
                bool ok = app.Tracker.Process(frame);
                r.ms += app.Tracker.LastMilliseconds / (s.seconds * Fps);
                if (!ok) continue;
                r.found++;
                Vector3 raw = app.Estimator.Estimate(app.Tracker.Face, frame.width, frame.height);
                app.Filter.AddMeasurement(raw, t);
                if (t < 1f) continue;                   // give the filter one second to settle
                r.truth.Add(eye); r.raw.Add(raw); r.smooth.Add(app.Filter.Evaluate(t));
            }
            app.Tracker.useRoi = true;
            sim.brightness = 1; sim.noise = 2;
            return r;
        }

        /// <summary>Root mean square 3D error in millimetres.</summary>
        static float Rmse(List<Vector3> truth, List<Vector3> est)
        {
            double s = 0;
            for (int i = 0; i < truth.Count; i++) s += (truth[i] - est[i]).sqrMagnitude;
            return Mathf.Sqrt((float)(s / Mathf.Max(1, truth.Count))) * 1000f;
        }

        /// <summary>
        /// Shaking: how much the error changes from one picture to the next (RMS, mm).
        /// A constant offset or slow drift does not count, because the eye does not see it as shaking.
        /// </summary>
        static float Jitter(List<Vector3> truth, List<Vector3> est)
        {
            double s = 0;
            for (int i = 1; i < truth.Count; i++) s += ((est[i] - truth[i]) - (est[i - 1] - truth[i - 1])).sqrMagnitude;
            return Mathf.Sqrt((float)(s / Mathf.Max(1, truth.Count - 1))) * 1000f;
        }

        /// <summary>Delay in ms: the time shift that makes the estimated path fit the true path best.</summary>
        static float LagMs(List<Vector3> truth, List<Vector3> est)
        {
            Vector3 mt = Mean(truth), me = Mean(est);
            float travel = 0;
            foreach (Vector3 p in truth) travel = Mathf.Max(travel, Vector3.Distance(p, mt));
            if (travel < 0.01f) return 0;               // a still head has no measurable delay
            float best = float.MaxValue, bestShift = 0;
            for (float shift = 0; shift <= 6f; shift += 0.05f)     // in pictures
            {
                double s = 0; int n = 0;
                for (int i = 7; i < truth.Count; i++)
                {
                    float k = i - shift; int a = (int)k;
                    Vector3 old = Vector3.Lerp(truth[a], truth[Mathf.Min(a + 1, truth.Count - 1)], k - a);
                    s += ((est[i] - me) - (old - mt)).sqrMagnitude; n++;
                }
                float e = (float)(s / Mathf.Max(1, n));
                if (e < best) { best = e; bestShift = shift; }
            }
            return bestShift * 1000f / Fps;
        }

        static Vector3 Mean(List<Vector3> v)
        {
            Vector3 m = Vector3.zero;
            foreach (Vector3 p in v) m += p / v.Count;
            return m;
        }

        /// <summary>Mean picture error (px, 1920x1080) for a point 30 cm behind the glass, caused by tracking errors.</summary>
        static float ScreenError(List<Vector3> truth, List<Vector3> est)
        {
            VirtualScreen s = VirtualScreen.Centred(Window);
            Vector3 p = new Vector3(0, 0, 0.3f);
            float sum = 0;
            for (int i = 0; i < truth.Count; i++)
            {
                Vector2 d = s.TrueScreenPosition(truth[i], p) - s.TrueScreenPosition(est[i], p);
                sum += new Vector2(d.x * 1920, d.y * 1080).magnitude;
            }
            return sum / Mathf.Max(1, truth.Count);
        }

        void SaveSeries(string name, Result r)
        {
            var b = new StringBuilder("time_s,true_x_cm,true_y_cm,true_z_cm,raw_x_cm,raw_y_cm,raw_z_cm,smooth_x_cm,smooth_y_cm,smooth_z_cm\n");
            for (int i = 0; i < r.truth.Count; i++)
            {
                Vector3 a = r.truth[i] * 100, c = r.raw[i] * 100, d = r.smooth[i] * 100;
                b.AppendLine(Csv.Row(1 + i / Fps, a.x, a.y, a.z, c.x, c.y, c.z, d.x, d.y, d.z));
            }
            Directory.CreateDirectory(Path.Combine(folder, "series"));
            Write("series/" + name.ToLower().Replace(' ', '_') + ".csv", b);
        }

        void Write(string file, StringBuilder text) => File.WriteAllText(Path.Combine(folder, file), text.ToString());

        static float Signed(float degrees) => degrees > 180 ? degrees - 360 : degrees;
    }
}
