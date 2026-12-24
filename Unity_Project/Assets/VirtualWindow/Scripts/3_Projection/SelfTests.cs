using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Random = System.Random;

namespace VirtualWindow
{
    /// <summary>
    /// Automatic checks of the mathematics. Each check compares our code with an independent answer.
    /// Run with: VirtualWindow.exe -selftest -out folder
    /// </summary>
    public class SelfTests
    {
        readonly AppController app;
        readonly StringBuilder log = new StringBuilder();
        readonly Random random = new Random(42);
        int passed, failed;

        public SelfTests(AppController app) { this.app = app; }

        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

        void Check(string name, float error, float limit, string unit)
        {
            bool ok = error <= limit;
            if (ok) passed++; else failed++;
            log.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0}  {1}: {2:0.######} {4} (limit {3:0.######})", ok ? "PASS" : "FAIL", name, error, limit, unit));
        }

        public IEnumerator Run()
        {
            app.Paused = true;
            yield return null;
            app.ForceWindowSize(new Vector2(0.345f, 0.194f));
            try
            {
                Overlap(); Projection(); Pose(); Calibration(); Yaw(); Filters(); Detector();
            }
            catch (Exception e) { failed++; log.AppendLine("FAIL  exception: " + e); }
            log.AppendLine($"TOTAL: {passed} passed, {failed} failed");
            File.WriteAllText(Path.Combine(CommandLine.OutputFolder, "selftest.txt"), log.ToString());
            Application.Quit(failed == 0 ? 0 : 1);
        }

        // ---- Module 1: detection ----
        void Overlap()
        {
            Check("IoU of identical boxes is 1", Mathf.Abs(BlazeFaceDetector.Overlap(new Rect(0, 0, 2, 2), new Rect(0, 0, 2, 2)) - 1), 1e-6f, "");
            Check("IoU of half-shifted boxes is 1/3", Mathf.Abs(BlazeFaceDetector.Overlap(new Rect(0, 0, 2, 2), new Rect(1, 0, 2, 2)) - 1f / 3f), 1e-6f, "");
            Check("IoU of separate boxes is 0", BlazeFaceDetector.Overlap(new Rect(0, 0, 1, 1), new Rect(5, 5, 1, 1)), 0, "");
        }

        void Detector()
        {
            var sim = new SimulatedCamera(app.testPortrait, new CalibrationProfile(), app.WindowSize.y);
            app.Tracker.Reset();
            Check("Face found in test portrait", app.Tracker.Process(sim.Render(new Vector3(0, 0, -0.5f), 0)) ? 0 : 1, 0, "missing");
            Check("No face reported on empty wall", app.Tracker.Process(sim.Render(new Vector3(0, 0, -0.5f), 0, false)) ? 1 : 0, 0, "false faces");
        }

        // ---- Module 2: head pose ----
        CalibrationProfile RandomProfile() => new CalibrationProfile
        {
            focalPixels = R(450, 750),
            cameraRotation = Quaternion.Euler(R(-12, 12), R(-6, 6), 0),
            viewerDistance = R(0.4f, 0.7f)
        };

        /// <summary>Draws one 3D point into the camera picture (the opposite of our estimator).</summary>
        static Vector2 ToPixel(Vector3 worldPoint, CalibrationProfile p, float screenHeight)
        {
            Vector3 c = Quaternion.Inverse(p.cameraRotation) * (worldPoint - p.CameraPosition(screenHeight));
            return new Vector2(320 + c.x / c.z * p.focalPixels, 240 + c.y / c.z * p.focalPixels);
        }

        void Pose()
        {
            float worst = 0;
            for (int i = 0; i < 500; i++)
            {
                CalibrationProfile p = RandomProfile();
                Vector3 eye = new Vector3(R(-0.2f, 0.2f), R(-0.1f, 0.1f), R(-0.9f, -0.35f));
                Vector3 c = Quaternion.Inverse(p.cameraRotation) * (eye - p.CameraPosition(0.194f));
                Vector2 px = ToPixel(eye, p, 0.194f);
                float eyePixels = p.focalPixels * p.eyeSeparation / -c.z;
                var est = new HeadPoseEstimator(p, 0.194f);
                Vector3 back = p.CameraPosition(0.194f) + p.cameraRotation * est.PixelToCamera(px, eyePixels, 640, 480);
                worst = Mathf.Max(worst, Vector3.Distance(back, eye) * 1000);
            }
            Check("3D position -> pixels -> 3D position, worst of 500", worst, 0.01f, "mm");
        }

        void Calibration()
        {
            float worstF = 0, worstPos = 0;
            for (int i = 0; i < 500; i++)
            {
                CalibrationProfile truth = RandomProfile();
                Vector3 eye = new Vector3(0, 0, -truth.viewerDistance);
                Vector3 c = Quaternion.Inverse(truth.cameraRotation) * (eye - truth.CameraPosition(0.194f));
                Vector2 px = ToPixel(eye, truth, 0.194f);
                float eyePixels = truth.focalPixels * truth.eyeSeparation / -c.z;
                var found = new CalibrationProfile { viewerDistance = truth.viewerDistance };
                Calibrator.Solve(px.x - 320, px.y - 240, eyePixels, 0.194f, found);
                worstF = Mathf.Max(worstF, Mathf.Abs(found.focalPixels - truth.focalPixels) / truth.focalPixels * 100);
                Vector3 back = found.CameraPosition(0.194f) + found.cameraRotation * new HeadPoseEstimator(found, 0.194f).PixelToCamera(px, eyePixels, 640, 480);
                worstPos = Mathf.Max(worstPos, Vector3.Distance(back, eye) * 1000);
            }
            Check("Calibration recovers focal length, worst of 500", worstF, 0.01f, "%");
            Check("Calibrated seat position is correct, worst of 500", worstPos, 0.01f, "mm");
        }

        /// <summary>A small 3D face (two eyes and a nose) is turned; the distance must not change.</summary>
        void Yaw()
        {
            var p = new CalibrationProfile();
            float worstOn = 0, worstOff = 0;
            Vector3 centre = new Vector3(0, p.CameraPosition(0.194f).y, -0.5f);     // straight in front of the lens
            for (int a = -30; a <= 30; a += 5)
            {
                Quaternion turn = Quaternion.Euler(0, a, 0);
                float s = p.eyeSeparation;
                // The viewer looks along +z, so the nose is in front of the eyes towards +z.
                Vector3 right = centre + turn * new Vector3(s / 2, 0, 0), left = centre + turn * new Vector3(-s / 2, 0, 0);
                Vector3 nose = centre + turn * new Vector3(0, -0.035f, s * HeadPoseEstimator.NoseDepthRatio);
                // In the camera picture the person's right eye is on the left side.
                var f = new FaceDetection { rightEye = ToPixel(right, p, 0.194f), leftEye = ToPixel(left, p, 0.194f), nose = ToPixel(nose, p, 0.194f) };
                var e = new HeadPoseEstimator(p, 0.194f);
                worstOn = Mathf.Max(worstOn, Mathf.Abs(e.Estimate(f, 640, 480).z - centre.z) * 1000);
                e.compensateYaw = false;
                worstOff = Mathf.Max(worstOff, Mathf.Abs(e.Estimate(f, 640, 480).z - centre.z) * 1000);
            }
            Check("Depth error while turning the head +-30 deg, compensated", worstOn, 15f, "mm");
            log.AppendLine($"INFO  the same without compensation: {worstOff:F1} mm");
            if (worstOff <= worstOn) { failed++; log.AppendLine("FAIL  compensation does not help"); }
        }

        void Filters()
        {
            var f = new OneEuroFilter(1.2f, 25f);
            float y = 0;
            for (int i = 0; i < 200; i++) y = f.Update(0.3f, 1f / 30f);
            Check("Filter keeps a constant value", Mathf.Abs(y - 0.3f), 1e-5f, "m");

            f.Reset();
            var input = new List<float>(); var output = new List<float>();
            for (int i = 0; i < 600; i++)
            {
                float x = R(-0.002f, 0.002f);
                float o = f.Update(x, 1f / 30f);
                if (i > 60) { input.Add(x); output.Add(o); }
            }
            Check("Filter shrinks noise to less than half", Deviation(output) / Deviation(input), 0.5f, "x");

            var h = new HeadPoseFilter();
            Vector3 p = new Vector3(0, 0, -0.5f);
            for (int i = 0; i < 30; i++) h.AddMeasurement(p, i / 30.0);
            h.AddMeasurement(new Vector3(0.6f, 0, -0.5f), 30 / 30.0);
            Check("One impossible jump is ignored", Vector3.Distance(h.Evaluate(1.0), p) * 1000, 0.01f, "mm");
            for (int i = 31; i < 40; i++) h.AddMeasurement(new Vector3(0.6f, 0, -0.5f), i / 30.0);
            Check("A lasting move is accepted", Vector3.Distance(h.Evaluate(39 / 30.0), new Vector3(0.6f, 0, -0.5f)) * 1000, 1f, "mm");
            Check("View returns to the centre after losing the face", Vector3.Distance(h.Evaluate(5), h.restPosition) * 1000, 0.01f, "mm");
        }

        static float Deviation(List<float> v)
        {
            float m = 0, s = 0;
            foreach (float x in v) m += x / v.Count;
            foreach (float x in v) s += (x - m) * (x - m) / v.Count;
            return Mathf.Sqrt(s);
        }

        // ---- Module 3: projection ----
        void Projection()
        {
            float worst = 0, corner = 0, point = 0;
            VirtualScreen s = VirtualScreen.Centred(new Vector2(0.345f, 0.194f));
            for (int i = 0; i < 1000; i++)
            {
                Vector3 eye = new Vector3(R(-0.3f, 0.3f), R(-0.2f, 0.2f), R(-1f, -0.25f));
                Matrix4x4 m = OffAxisProjection.Build(s, eye, 0.05f, 100f);
                float k = 0.05f / -eye.z;
                Matrix4x4 u = Matrix4x4.Frustum((-0.1725f - eye.x) * k, (0.1725f - eye.x) * k, (-0.097f - eye.y) * k, (0.097f - eye.y) * k, 0.05f, 100f);
                for (int c = 0; c < 16; c++) worst = Mathf.Max(worst, Mathf.Abs(m[c] - u[c]) / Mathf.Max(1, Mathf.Abs(u[c])));

                app.window.SetScreenSize(new Vector2(0.345f, 0.194f));
                app.window.mode = ViewMode.OffAxis;
                app.window.SetEye(eye);
                Vector3 v = app.window.Cam.WorldToViewportPoint(s.bottomLeft), w = app.window.Cam.WorldToViewportPoint(s.bottomRight + s.topLeft - s.bottomLeft);
                corner = Mathf.Max(corner, Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(w.x - 1), Mathf.Abs(w.y - 1));

                Vector3 p = new Vector3(R(-0.2f, 0.2f), R(-0.1f, 0.1f), R(-0.1f, 2f));
                Vector2 a = app.window.Cam.WorldToViewportPoint(p), b = s.TrueScreenPosition(eye, p);
                point = Mathf.Max(point, Mathf.Abs(a.x - b.x) * 1920, Mathf.Abs(a.y - b.y) * 1080);
            }
            Check("Our matrix equals Unity's Matrix4x4.Frustum, worst of 1000", worst, 1e-5f, "relative");
            Check("Screen corners stay at picture corners, worst of 1000", corner * 1920, 0.05f, "px");
            Check("Points agree with ray-plane geometry, worst of 1000", point, 0.05f, "px");

            Matrix4x4 centred = OffAxisProjection.Build(s, new Vector3(0, 0, -0.5f), 0.05f, 100f);
            Matrix4x4 normal = Matrix4x4.Perspective(2 * Mathf.Atan(0.097f / 0.5f) * Mathf.Rad2Deg, 0.345f / 0.194f, 0.05f, 100f);
            float d = 0;
            for (int c = 0; c < 16; c++) d = Mathf.Max(d, Mathf.Abs(centred[c] - normal[c]));
            Check("A centred eye gives an ordinary camera", d, 1e-4f, "");
        }
    }
}
