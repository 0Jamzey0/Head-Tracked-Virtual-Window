using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// One Euro Filter (Casiez, Roussel and Vogel, CHI 2012), written by us from the paper.
    /// Slow movement: smooth a lot, so the picture does not shake.
    /// Fast movement: smooth little, so the picture does not lag behind.
    /// </summary>
    public class OneEuroFilter
    {
        public float minCutoff;   // Hz. Lower = steadier when the head is still.
        public float beta;        // Higher = less delay when the head moves fast.
        const float SpeedCutoff = 1.0f;

        float value, speed;
        bool started;

        public float Value => value;
        public float Speed => speed;

        public OneEuroFilter(float minCutoff, float beta) { this.minCutoff = minCutoff; this.beta = beta; }

        public void Reset() { started = false; speed = 0; }

        public float Update(float x, float dt)
        {
            if (!started) { started = true; value = x; speed = 0; return x; }
            dt = Mathf.Max(dt, 1e-3f);
            speed = Mathf.Lerp(speed, (x - value) / dt, Alpha(SpeedCutoff, dt));
            float cutoff = minCutoff + beta * Mathf.Abs(speed);
            value = Mathf.Lerp(value, x, Alpha(cutoff, dt));
            return value;
        }

        /// <summary>How much of the new measurement to accept (0 = nothing, 1 = everything).</summary>
        static float Alpha(float cutoff, float dt)
        {
            float tau = 1f / (2f * Mathf.PI * cutoff);
            return 1f / (1f + tau / dt);
        }
    }
}
