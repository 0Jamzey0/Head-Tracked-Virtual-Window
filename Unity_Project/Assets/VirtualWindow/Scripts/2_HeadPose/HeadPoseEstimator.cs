using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// Turns two eye positions in a flat picture into one 3D position in front of the screen.
    /// Idea: the further away you are, the closer together your eyes look in the picture.
    /// </summary>
    public class HeadPoseEstimator
    {
        // Nose tip sticks out about 0.45 eye separations in front of the eye line.
        public const float NoseDepthRatio = 0.45f;
        const float MaxYawDegrees = 45f;

        public CalibrationProfile profile;
        public float screenHeight;
        public bool compensateYaw = true;

        public float LastYawDegrees { get; private set; }

        public HeadPoseEstimator(CalibrationProfile profile, float screenHeight)
        {
            this.profile = profile;
            this.screenHeight = screenHeight;
        }

        /// <summary>Position of the point between the eyes, in screen coordinates (metres).</summary>
        public Vector3 Estimate(FaceDetection face, int imageWidth, int imageHeight)
        {
            float eyePixels = CorrectedEyeDistance(face);
            Vector3 inCamera = PixelToCamera(face.EyeCentre, eyePixels, imageWidth, imageHeight);
            return profile.CameraPosition(screenHeight) + profile.cameraRotation * inCamera;
        }

        /// <summary>
        /// Similar triangles: depth = focal length * real eye distance / eye distance in pixels.
        /// The camera looks at the viewer, so its picture's right side is the viewer's left side.
        /// </summary>
        public Vector3 PixelToCamera(Vector2 eyeCentre, float eyePixels, int w, int h)
        {
            float depth = profile.focalPixels * profile.eyeSeparation / Mathf.Max(eyePixels, 1f);
            float x = (eyeCentre.x - w / 2f) / profile.focalPixels;
            float y = (eyeCentre.y - h / 2f) / profile.focalPixels;
            return new Vector3(-x * depth, -y * depth, -depth);
        }

        /// <summary>
        /// Turning the head also brings the eyes closer together in the picture, which would look
        /// like moving away. The nose shifts sideways when the head turns, so we use it to
        /// estimate the turn angle (yaw) and undo the shrinking.
        /// </summary>
        float CorrectedEyeDistance(FaceDetection face)
        {
            float d = face.EyeDistance;
            if (!compensateYaw) { LastYawDegrees = 0; return d; }
            float yaw = Mathf.Atan((NoseRatio(face) - profile.neutralNoseRatio) / NoseDepthRatio);
            float limit = MaxYawDegrees * Mathf.Deg2Rad;
            yaw = Mathf.Clamp(yaw, -limit, limit);
            LastYawDegrees = yaw * Mathf.Rad2Deg;
            return d / Mathf.Cos(yaw);
        }

        /// <summary>Sideways nose offset measured along the eye line, divided by the eye distance.</summary>
        public static float NoseRatio(FaceDetection face)
        {
            Vector2 eyeLine = face.leftEye - face.rightEye;
            float d = Mathf.Max(eyeLine.magnitude, 1e-3f);
            return Vector2.Dot(face.nose - face.EyeCentre, eyeLine / d) / d;
        }
    }
}
