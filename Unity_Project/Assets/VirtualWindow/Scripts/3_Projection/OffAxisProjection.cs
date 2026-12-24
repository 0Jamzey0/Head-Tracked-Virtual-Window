using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// The flat rectangle of the real screen, described by three of its corners (metres).
    /// Bottom-left, bottom-right and top-left are enough: the fourth corner follows.
    /// </summary>
    public struct VirtualScreen
    {
        public Vector3 bottomLeft, bottomRight, topLeft;

        public static VirtualScreen Centred(Vector2 size) => new VirtualScreen
        {
            bottomLeft = new Vector3(-size.x / 2, -size.y / 2, 0),
            bottomRight = new Vector3(size.x / 2, -size.y / 2, 0),
            topLeft = new Vector3(-size.x / 2, size.y / 2, 0),
        };

        public Vector3 Right => (bottomRight - bottomLeft).normalized;
        public Vector3 Up => (topLeft - bottomLeft).normalized;
        public Vector3 Forward => Vector3.Cross(Right, Up);   // points INTO the screen
        public float Width => Vector3.Distance(bottomRight, bottomLeft);
        public float Height => Vector3.Distance(topLeft, bottomLeft);
        public Vector3 Centre => (bottomRight + topLeft) * 0.5f;

        /// <summary>
        /// Where on the screen (0..1, 0..1) must a 3D point be drawn so that it looks right from
        /// the eye? Draw a straight line from the eye to the point; the answer is where the line
        /// crosses the screen. This uses NO projection matrix, so it can check the matrix.
        /// </summary>
        public Vector2 TrueScreenPosition(Vector3 eye, Vector3 point)
        {
            Vector3 ray = point - eye;
            float t = Vector3.Dot(bottomLeft - eye, Forward) / Vector3.Dot(ray, Forward);
            Vector3 hit = eye + t * ray - bottomLeft;
            return new Vector2(Vector3.Dot(hit, Right) / Width, Vector3.Dot(hit, Up) / Height);
        }
    }

    /// <summary>
    /// Generalised (off-axis) perspective projection, after R. Kooima, "Perspective Projection for VR".
    /// A normal camera has a symmetric view: as much to the left as to the right. A window does
    /// not: if you stand at its left side, you see more of what is on the right. The view volume
    /// must therefore be skewed so that its edges always pass exactly through the screen edges.
    /// </summary>
    public static class OffAxisProjection
    {
        /// <summary>Builds the skewed projection matrix for an eye in front of a screen.</summary>
        public static Matrix4x4 Build(VirtualScreen s, Vector3 eye, float near, float far)
        {
            Vector3 toLeftBottom = s.bottomLeft - eye;
            float d = Vector3.Dot(toLeftBottom, s.Forward);       // eye to screen distance

            // Edges of the screen as seen from the eye, scaled to the near plane (similar triangles).
            float k = near / d;
            float left = Vector3.Dot(s.Right, toLeftBottom) * k;
            float right = Vector3.Dot(s.Right, s.bottomRight - eye) * k;
            float bottom = Vector3.Dot(s.Up, toLeftBottom) * k;
            float top = Vector3.Dot(s.Up, s.topLeft - eye) * k;
            return Frustum(left, right, bottom, top, near, far);
        }

        /// <summary>The standard frustum matrix (OpenGL convention, which Unity expects here).</summary>
        public static Matrix4x4 Frustum(float l, float r, float b, float t, float n, float f)
        {
            var m = Matrix4x4.zero;
            m[0, 0] = 2f * n / (r - l);
            m[1, 1] = 2f * n / (t - b);
            m[0, 2] = (r + l) / (r - l);      // horizontal skew: zero when the eye is centred
            m[1, 2] = (t + b) / (t - b);      // vertical skew: zero when the eye is centred
            m[2, 2] = -(f + n) / (f - n);
            m[2, 3] = -2f * f * n / (f - n);
            m[3, 2] = -1f;                    // division by depth: far things look smaller
            return m;
        }
    }
}
