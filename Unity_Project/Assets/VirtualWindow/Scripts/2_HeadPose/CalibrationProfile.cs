using System;
using System.IO;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// Everything the program must know about the real desk: how big the screen is, where the
    /// webcam sits, how strongly the webcam lens zooms, and how the webcam is tilted.
    /// Lengths are in metres. Origin = centre of the screen, x right, y up, z INTO the screen,
    /// so the viewer sits at negative z.
    /// </summary>
    [Serializable]
    public class CalibrationProfile
    {
        public float screenDiagonalInches = 15.6f;
        public float cameraAboveScreen = 0.01f;     // gap between top screen edge and lens
        public float viewerDistance = 0.50f;        // where the viewer sits while calibrating
        public float eyeSeparation = 0.063f;        // average adult distance between the pupils
        public float focalPixels = 554f;            // 640 px wide picture, about 60 degrees
        public Quaternion cameraRotation = Quaternion.identity;
        public float neutralNoseRatio = 0f;         // nose position when looking straight ahead
        public bool flipWebcam = false;             // true for webcams that deliver a mirrored picture
        public bool calibrated = false;

        /// <summary>Physical width and height of the full display, from its diagonal.</summary>
        public Vector2 ScreenSize(float aspect)
        {
            float d = screenDiagonalInches * 0.0254f;
            float h = d / Mathf.Sqrt(aspect * aspect + 1f);
            return new Vector2(h * aspect, h);
        }

        public Vector3 CameraPosition(float screenHeight) => new Vector3(0, screenHeight / 2f + cameraAboveScreen, 0);

        static string FilePath => Path.Combine(Application.persistentDataPath, "calibration.json");

        public void Save() => File.WriteAllText(FilePath, JsonUtility.ToJson(this, true));

        public static CalibrationProfile Load()
        {
            try
            {
                if (File.Exists(FilePath)) return JsonUtility.FromJson<CalibrationProfile>(File.ReadAllText(FilePath));
            }
            catch (Exception e) { Debug.LogWarning("Calibration file ignored: " + e.Message); }
            return new CalibrationProfile();
        }
    }
}
