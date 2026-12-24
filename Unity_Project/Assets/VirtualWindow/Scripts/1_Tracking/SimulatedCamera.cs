using System.Threading.Tasks;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// A pretend webcam. It draws a portrait photo exactly where a real camera would see it for a
    /// chosen head position. Because WE choose the position, we know the correct answer and can
    /// measure the tracking error, which is impossible with a normal webcam alone.
    /// </summary>
    public class SimulatedCamera
    {
        // Pupil positions in the 512x512 test portrait (y down), read by hand from a 10x enlargement.
        static readonly Vector2 PortraitRightEye = new Vector2(203.3f, 100.6f);
        static readonly Vector2 PortraitLeftEye = new Vector2(246.3f, 102.9f);

        public const int Width = 640, Height = 480;
        readonly Color32[] photo;
        readonly int photoW, photoH;
        readonly sbyte[] noiseTable = new sbyte[1 << 16];
        readonly System.Random random;

        /// <summary>The "real" camera. The tracker is not told these values; calibration must find them.</summary>
        public readonly CalibrationProfile truth;
        readonly float screenHeight;

        public float brightness = 1f;   // 1 = normal room, 0.1 = very dark
        public float noise = 2f;        // strength of the random grain, in grey levels (0..255)

        public SimulatedCamera(Texture2D portrait, CalibrationProfile truth, float screenHeight, int seed = 1)
        {
            photo = portrait.GetPixels32();
            photoW = portrait.width;
            photoH = portrait.height;
            this.truth = truth;
            this.screenHeight = screenHeight;
            random = new System.Random(seed);
            for (int i = 0; i < noiseTable.Length; i++)
            {
                // Box-Muller: turns two even random numbers into one bell-shaped (Gaussian) one.
                double g = System.Math.Sqrt(-2 * System.Math.Log(1 - random.NextDouble())) * System.Math.Cos(2 * System.Math.PI * random.NextDouble());
                noiseTable[i] = (sbyte)Mathf.Clamp((float)(g * 32), -127, 127);     // 32 = one standard deviation
            }
        }

        /// <summary>Draws the picture for an eye position given in screen coordinates (metres).</summary>
        public CameraFrame Render(Vector3 eye, double time, bool faceVisible = true, CameraFrame reuse = null)
        {
            CameraFrame f = reuse ?? new CameraFrame { pixels = new Color32[Width * Height], width = Width, height = Height };
            f.time = time;

            // The exact opposite of HeadPoseEstimator: 3D position -> pixel position and size.
            Vector3 c = Quaternion.Inverse(truth.cameraRotation) * (eye - truth.CameraPosition(screenHeight));
            float depth = -c.z;
            float u = Width / 2f - c.x / depth * truth.focalPixels;
            float v = Height / 2f - c.y / depth * truth.focalPixels;
            float eyePixels = truth.focalPixels * truth.eyeSeparation / depth;

            Vector2 middle = (PortraitRightEye + PortraitLeftEye) * 0.5f;
            float scale = Vector2.Distance(PortraitRightEye, PortraitLeftEye) / eyePixels;  // photo pixels per camera pixel
            int noiseStart = random.Next(1 << 16);
            float gain = brightness, grain = noise / 32f;

            Parallel.For(0, Height, y =>
            {
                int row = (Height - 1 - y) * Width;
                float py = middle.y + (y - v) * scale;
                int k = noiseStart + y * 7919;
                for (int x = 0; x < Width; x++)
                {
                    float r = 120, g = 125, b = 130;                        // plain grey wall
                    float px = middle.x + (x - u) * scale;
                    if (faceVisible && px >= 0 && py >= 0 && px < photoW - 1 && py < photoH - 1)
                    {
                        int x0 = (int)px, y0 = (int)py;
                        float fx = px - x0, fy = py - y0;
                        int i = (photoH - 1 - y0) * photoW + x0;
                        Color32 p = photo[i], q = photo[i + 1], s = photo[i - photoW], t = photo[i - photoW + 1];
                        float wp = (1 - fx) * (1 - fy), wq = fx * (1 - fy), ws = (1 - fx) * fy, wt = fx * fy;
                        r = p.r * wp + q.r * wq + s.r * ws + t.r * wt;
                        g = p.g * wp + q.g * wq + s.g * ws + t.g * wt;
                        b = p.b * wp + q.b * wq + s.b * ws + t.b * wt;
                    }
                    f.pixels[row + x] = new Color32(
                        Level(r * gain + noiseTable[k++ & 0xFFFF] * grain),
                        Level(g * gain + noiseTable[k++ & 0xFFFF] * grain),
                        Level(b * gain + noiseTable[k++ & 0xFFFF] * grain), 255);
                }
            });
            return f;
        }

        static byte Level(float v) => v <= 0 ? (byte)0 : v >= 255 ? (byte)255 : (byte)(v + 0.5f);
    }

    /// <summary>
    /// Plays simulated pictures in real time, like a 30 Hz webcam. One movement cycle is drawn in
    /// advance so that drawing the pictures does not disturb the speed measurements.
    /// </summary>
    public class SimulatedSource : ICameraSource
    {
        const double Period = 1.0 / 30.0;
        readonly CameraFrame[] frames;
        double next = -1;
        int index;

        public string Name => "simulated camera";
        public bool IsReady => true;

        public SimulatedSource(Texture2D portrait, CalibrationProfile truth, float screenHeight, int count = 90)
        {
            var cam = new SimulatedCamera(portrait, truth, screenHeight);
            frames = new CameraFrame[count];
            for (int i = 0; i < count; i++) frames[i] = cam.Render(Path(i / (float)count, truth.viewerDistance), 0);
        }

        /// <summary>A smooth closed loop: left-right, a little up-down and forward-backward.</summary>
        public static Vector3 Path(float cycle, float distance)
        {
            float a = cycle * 2 * Mathf.PI;
            return new Vector3(0.12f * Mathf.Sin(a), 0.03f * Mathf.Sin(2 * a), -distance + 0.06f * Mathf.Sin(a + 1f));
        }

        public bool TryGetFrame(double now, out CameraFrame frame)
        {
            frame = null;
            if (next < 0) next = now;
            if (now < next) return false;
            next += Period;
            if (now - next > 0.2) next = now;       // after a long pause, do not rush to catch up
            frame = frames[index++ % frames.Length];
            frame.time = now;
            return true;
        }

        public void Dispose() { }
    }
}
