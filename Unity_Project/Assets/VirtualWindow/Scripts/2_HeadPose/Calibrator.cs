using System.Collections.Generic;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// The viewer sits at a known distance, centred in front of the screen, for about two seconds.
    /// Because we then KNOW where the eyes are, we can work backwards and find the two unknowns:
    /// the webcam's focal length and its tilt.
    /// </summary>
    public class Calibrator
    {
        public const int SamplesNeeded = 45;
        readonly List<float> u = new List<float>(), v = new List<float>(), d = new List<float>(), nose = new List<float>();

        public bool Running { get; private set; }
        public float Progress => u.Count / (float)SamplesNeeded;
        public string Message { get; private set; } = "";

        public void Begin()
        {
            u.Clear(); v.Clear(); d.Clear(); nose.Clear();
            Running = true;
            Message = "Hold still...";
        }

        public void Cancel() { Running = false; }

        /// <summary>Adds one picture. Returns true when calibration has just finished successfully.</summary>
        public bool AddSample(FaceDetection face, int w, int h, float screenHeight, CalibrationProfile profile)
        {
            if (!Running) return false;
            u.Add(face.EyeCentre.x - w / 2f);
            v.Add(face.EyeCentre.y - h / 2f);
            d.Add(face.EyeDistance);
            nose.Add(HeadPoseEstimator.NoseRatio(face));
            if (u.Count < SamplesNeeded) return false;

            Running = false;
            float eyePixels = Median(d);
            if (Spread(d) > 0.08f * eyePixels || Spread(u) > 0.35f * eyePixels)
            {
                Message = "You moved too much - press C to try again.";
                return false;
            }
            // Webcam lenses see roughly 45 to 85 degrees. A result outside that range means the viewer
            // was not sitting at the agreed distance, so we refuse it instead of storing nonsense.
            var trial = new CalibrationProfile { viewerDistance = profile.viewerDistance, eyeSeparation = profile.eyeSeparation, cameraAboveScreen = profile.cameraAboveScreen };
            if (!Solve(Median(u), Median(v), eyePixels, screenHeight, trial) || trial.focalPixels < 0.55f * w || trial.focalPixels > 1.25f * w)
            {
                Message = $"You seem to be about {RoughDistance(eyePixels, w) * 100:F0} cm away. Please sit at {profile.viewerDistance * 100:F0} cm and try again (C).";
                return false;
            }
            profile.focalPixels = trial.focalPixels;
            profile.cameraRotation = trial.cameraRotation;
            profile.calibrated = true;
            profile.neutralNoseRatio = Median(nose);
            Message = $"Calibrated (focal length {profile.focalPixels:F0} px)";
            return true;
        }

        /// <summary>Distance guess for a typical 60 degree webcam. Only a hint for the user.</summary>
        public static float RoughDistance(float eyePixels, int imageWidth) => 0.866f * imageWidth * 0.063f / Mathf.Max(eyePixels, 1f);

        /// <summary>
        /// L = true distance from lens to eyes. Pythagoras in the camera gives
        /// f^2 + u^2 + v^2 = (L * eyePixels / eyeSeparation)^2, so f follows directly.
        /// The rotation is whatever turns the measured direction into the true direction.
        /// </summary>
        public static bool Solve(float u, float v, float eyePixels, float screenHeight, CalibrationProfile p)
        {
            Vector3 eye = new Vector3(0, 0, -p.viewerDistance);
            Vector3 trueRay = eye - p.CameraPosition(screenHeight);
            float hyp = trueRay.magnitude * eyePixels / p.eyeSeparation;
            float f2 = hyp * hyp - u * u - v * v;
            if (f2 < 100f * 100f || f2 > 5000f * 5000f) return false;

            p.focalPixels = Mathf.Sqrt(f2);
            Vector3 seenRay = new Vector3(-u / p.focalPixels, -v / p.focalPixels, -1f);
            p.cameraRotation = Quaternion.FromToRotation(seenRay, trueRay);
            p.calibrated = true;
            return true;
        }

        /// <summary>The middle value after sorting. One bad picture cannot spoil it, unlike an average.</summary>
        public static float Median(List<float> values)
        {
            var s = new List<float>(values);
            s.Sort();
            int m = s.Count / 2;
            return s.Count % 2 == 1 ? s[m] : 0.5f * (s[m - 1] + s[m]);
        }

        /// <summary>Range that contains the middle 80 % of the values.</summary>
        static float Spread(List<float> values)
        {
            var s = new List<float>(values);
            s.Sort();
            return s[(int)(s.Count * 0.9f)] - s[(int)(s.Count * 0.1f)];
        }
    }
}
