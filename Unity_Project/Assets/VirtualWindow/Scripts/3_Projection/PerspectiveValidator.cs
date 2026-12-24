using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// Measures perspective consistency: is every 3D point drawn exactly where a real window
    /// would show it? The error is given in pixels of a 1920x1080 screen.
    /// </summary>
    public class PerspectiveValidator
    {
        const int W = 1920, H = 1080;
        const int TestLayer = 31;
        readonly VirtualWindowCamera window;

        public PerspectiveValidator(VirtualWindowCamera window) { this.window = window; }

        public struct Stats { public float mean, rms, max; public int count; }

        /// <summary>Eye positions covering the area a seated viewer can reach.</summary>
        public static List<Vector3> EyeGrid()
        {
            var eyes = new List<Vector3>();
            foreach (float z in new[] { -0.35f, -0.5f, -0.7f })
                foreach (float y in new[] { -0.08f, 0f, 0.08f })
                    foreach (float x in new[] { -0.2f, -0.1f, 0f, 0.1f, 0.2f })
                        eyes.Add(new Vector3(x, y, z));
            return eyes;
        }

        /// <summary>Compares the camera's answer with the pure geometry answer.</summary>
        public Stats Analytic(ViewMode mode, float depth)
        {
            var errors = new List<float>();
            ViewMode old = window.mode;
            window.mode = mode;
            foreach (Vector3 eye in EyeGrid())
            {
                window.SetEye(eye);
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        Vector3 p = new Vector3(i * 0.06f, j * 0.04f, depth);
                        Vector3 v = window.Cam.WorldToViewportPoint(p);
                        errors.Add(PixelDistance(v, window.Screen.TrueScreenPosition(eye, p)));
                    }
            }
            window.mode = old;
            return Summarise(errors);
        }

        /// <summary>
        /// End-to-end check: really renders a small white square, finds its centre in the
        /// finished picture, and compares that with geometry. This tests the whole Unity path.
        /// </summary>
        public Stats Rendered(ViewMode mode, StringBuilder csv)
        {
            var errors = new List<float>();
            Camera cam = window.Cam;
            int oldMask = cam.cullingMask;
            CameraClearFlags oldFlags = cam.clearFlags;
            Color oldColour = cam.backgroundColor;
            ViewMode oldMode = window.mode;

            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
            marker.layer = TestLayer;
            marker.transform.localScale = Vector3.one * 0.006f;
            marker.GetComponent<Renderer>().sharedMaterial = MaterialFactory.Unlit(Color.white);

            window.mode = mode;
            cam.cullingMask = 1 << TestLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.targetTexture = rt;

            foreach (Vector3 eye in new[] { new Vector3(0, 0, -0.5f), new Vector3(-0.15f, 0, -0.5f), new Vector3(0.15f, 0.05f, -0.45f),
                                            new Vector3(0.08f, -0.06f, -0.65f), new Vector3(-0.1f, 0.08f, -0.4f) })
                foreach (float z in new[] { -0.08f, 0f, 0.15f, 0.4f })
                {
                    Vector3 p = new Vector3(0.03f, 0.02f, z);
                    window.SetEye(eye);
                    marker.transform.position = p;
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                    RenderTexture.active = null;
                    if (!Centroid(tex.GetPixels32(), out Vector2 seen)) continue;
                    Vector2 truth = window.Screen.TrueScreenPosition(eye, p);
                    float e = Vector2.Distance(seen, new Vector2(truth.x * W, truth.y * H));
                    errors.Add(e);
                    csv?.AppendLine(Csv.Row(mode, eye.x, eye.y, eye.z, z, seen.x, seen.y, truth.x * W, truth.y * H, e));
                }

            cam.targetTexture = null;
            cam.cullingMask = oldMask;
            cam.clearFlags = oldFlags;
            cam.backgroundColor = oldColour;
            window.mode = oldMode;
            Object.DestroyImmediate(marker);
            Object.DestroyImmediate(tex);
            rt.Release();
            return Summarise(errors);
        }

        static bool Centroid(Color32[] px, out Vector2 centre)
        {
            double sx = 0, sy = 0, n = 0;
            for (int i = 0; i < px.Length; i++)
            {
                if (px[i].r < 128) continue;
                sx += i % W + 0.5; sy += i / W + 0.5; n++;
            }
            centre = n > 0 ? new Vector2((float)(sx / n), (float)(sy / n)) : Vector2.zero;
            return n > 0;
        }

        static float PixelDistance(Vector2 a, Vector2 b) => new Vector2((a.x - b.x) * W, (a.y - b.y) * H).magnitude;

        public static Stats Summarise(List<float> e)
        {
            var s = new Stats { count = e.Count };
            foreach (float v in e) { s.mean += v; s.rms += v * v; s.max = Mathf.Max(s.max, v); }
            if (e.Count > 0) { s.mean /= e.Count; s.rms = Mathf.Sqrt(s.rms / e.Count); }
            return s;
        }
    }
}
