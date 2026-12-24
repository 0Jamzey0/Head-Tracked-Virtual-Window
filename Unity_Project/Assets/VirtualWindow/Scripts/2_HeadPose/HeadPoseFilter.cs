using UnityEngine;

namespace VirtualWindow
{
    public enum TrackingState { NoFace, Tracking, Holding, Returning }

    /// <summary>
    /// Cleans the raw 3D head position before it reaches the camera:
    /// removes impossible jumps, smooths each axis, predicts a few milliseconds ahead,
    /// and behaves calmly when the face disappears.
    /// </summary>
    public class HeadPoseFilter
    {
        const float MaxSpeed = 4f;          // m/s, faster than a seated person moves
        const float HoldSeconds = 0.5f;     // keep the last view this long after losing the face
        const float ReturnSeconds = 1.0f;   // then glide back to the centre view

        readonly OneEuroFilter fx, fy, fz;
        Vector3 filtered, lastRaw;
        double lastTime = -1, lastShown = -1;
        Vector3 shown;
        int rejected;

        public bool smoothing = true;
        public float predictionSeconds = 0f;    // 0 = off; removes delay but adds shaking
        public Vector3 restPosition = new Vector3(0, 0, -0.5f);

        public TrackingState State { get; private set; } = TrackingState.NoFace;
        public Vector3 Raw => lastRaw;
        public int RejectedCount { get; private set; }
        /// <summary>Average time between camera pictures, in seconds.</summary>
        public float CameraInterval { get; private set; } = 1f / 30f;

        public HeadPoseFilter(float minCutoff = 1.2f, float beta = 25f)
        {
            fx = new OneEuroFilter(minCutoff, beta);
            fy = new OneEuroFilter(minCutoff, beta);
            fz = new OneEuroFilter(minCutoff * 0.6f, beta * 0.5f); // depth is the noisiest axis
        }

        public void Reset()
        {
            fx.Reset(); fy.Reset(); fz.Reset();
            lastTime = lastShown = -1;
            rejected = 0;
            RejectedCount = 0;
            State = TrackingState.NoFace;
        }

        public void AddMeasurement(Vector3 raw, double time)
        {
            bool fresh = lastTime < 0 || time - lastTime > HoldSeconds + ReturnSeconds;
            float dt = fresh ? 1f / 30f : (float)(time - lastTime);
            if (!fresh && dt < 0.3f) CameraInterval = Mathf.Lerp(CameraInterval, dt, 0.1f);

            // One wild value is ignored; three in a row mean the person really is somewhere else.
            if (!fresh && Vector3.Distance(raw, lastRaw) > MaxSpeed * dt + 0.03f && rejected < 2)
            {
                rejected++;
                RejectedCount++;
                return;
            }
            if (fresh || rejected >= 2) { fx.Reset(); fy.Reset(); fz.Reset(); }
            rejected = 0;

            filtered = new Vector3(fx.Update(raw.x, dt), fy.Update(raw.y, dt), fz.Update(raw.z, dt));
            lastRaw = raw;
            lastTime = time;
        }

        /// <summary>
        /// Eye position to use for drawing at the moment "now". The screen is drawn more often than
        /// the camera delivers pictures (60 against 8 to 30 per second). Without help the view would
        /// move in steps, so it glides towards the newest position, faster for faster cameras.
        /// </summary>
        public Vector3 Evaluate(double now)
        {
            Vector3 target = Target(now);
            if (!smoothing || lastShown < 0) shown = target;
            else
            {
                float glide = Mathf.Clamp(CameraInterval * 0.5f, 0.005f, 0.06f);
                shown = Vector3.Lerp(shown, target, 1f - Mathf.Exp(-(float)(now - lastShown) / glide));
            }
            lastShown = now;
            return shown;
        }

        Vector3 Target(double now)
        {
            if (lastTime < 0) { State = TrackingState.NoFace; return restPosition; }
            float age = (float)(now - lastTime);

            if (age < HoldSeconds)
            {
                State = age < 0.15f ? TrackingState.Tracking : TrackingState.Holding;
                if (!smoothing) return lastRaw;
                Vector3 velocity = new Vector3(fx.Speed, fy.Speed, fz.Speed);
                return filtered + velocity * predictionSeconds;
            }

            float t = Mathf.Clamp01((age - HoldSeconds) / ReturnSeconds);
            State = t < 1f ? TrackingState.Returning : TrackingState.NoFace;
            return Vector3.Lerp(filtered, restPosition, Mathf.SmoothStep(0, 1, t));
        }
    }
}
