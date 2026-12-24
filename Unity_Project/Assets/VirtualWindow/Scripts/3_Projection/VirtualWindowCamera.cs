using UnityEngine;

namespace VirtualWindow
{
    public enum ViewMode
    {
        OffAxis,        // our method: moves the camera AND skews the view volume
        FixedCamera,    // baseline 1: an ordinary 3D picture that ignores the viewer
        NaiveFollow     // baseline 2: moves the camera but keeps an ordinary symmetric view
    }

    /// <summary>Applies the viewer's eye position to the Unity camera.</summary>
    [RequireComponent(typeof(Camera))]
    public class VirtualWindowCamera : MonoBehaviour
    {
        public ViewMode mode = ViewMode.OffAxis;
        public float near = 0.05f;
        public float far = 200f;
        public float restDistance = 0.5f;

        Camera cam;
        public Camera Cam => cam != null ? cam : cam = GetComponent<Camera>();
        public VirtualScreen Screen { get; private set; } = VirtualScreen.Centred(new Vector2(0.345f, 0.194f));
        public Vector3 Eye { get; private set; }

        public void SetScreenSize(Vector2 metres) => Screen = VirtualScreen.Centred(metres);

        public void SetEye(Vector3 eye)
        {
            eye.z = Mathf.Min(eye.z, -0.15f);      // never let the eye touch or cross the glass
            Eye = eye;
            Vector3 rest = Screen.Centre - Screen.Forward * restDistance;

            // The camera always faces the screen squarely; only its position changes.
            transform.rotation = Quaternion.LookRotation(Screen.Forward, Screen.Up);
            transform.position = mode == ViewMode.FixedCamera ? rest : eye;
            Cam.nearClipPlane = near;
            Cam.farClipPlane = far;
            Vector3 matrixEye = mode == ViewMode.OffAxis ? eye : rest;
            Cam.projectionMatrix = OffAxisProjection.Build(Screen, matrixEye, near, far);
        }
    }
}
