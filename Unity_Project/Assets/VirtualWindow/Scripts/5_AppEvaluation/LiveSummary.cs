using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>Turns the measurements of a live session into a few understandable numbers.</summary>
    public class LiveSummary
    {
        class Part
        {
            public int frames, found;
            public double first = -1, last, longestGap, lastSeen = -1;
            public readonly List<Vector3> raw = new List<Vector3>(), smooth = new List<Vector3>();
            public readonly List<float> plainZ = new List<float>(), yaw = new List<float>();
        }

        readonly Dictionary<string, Part> parts = new Dictionary<string, Part>();
        readonly List<string> order = new List<string>();

        /// <summary>Positions in millimetres.</summary>
        public void Add(string step, double time, bool found, Vector3 raw, Vector3 smooth, float plainZ, float yaw)
        {
            if (step == "flash" || step == "calibrate") return;
            if (!parts.TryGetValue(step, out Part p)) { parts[step] = p = new Part(); order.Add(step); }
            if (p.first < 0) p.first = time;
            p.last = time;
            p.frames++;
            if (!found) return;
            if (p.lastSeen >= 0) p.longestGap = System.Math.Max(p.longestGap, time - p.lastSeen);
            p.lastSeen = time;
            p.found++;
            p.raw.Add(raw); p.smooth.Add(smooth); p.plainZ.Add(plainZ); p.yaw.Add(yaw);
        }

        public string Table()
        {
            var b = new StringBuilder("step,camera_fps,detected_percent,longest_gap_s,raw_sd_x_mm,raw_sd_y_mm,raw_sd_z_mm,smooth_sd_x_mm,smooth_sd_y_mm,smooth_sd_z_mm,raw_step_mm,smooth_step_mm,range_x_mm,range_y_mm,range_z_mm,range_z_no_yaw_fix_mm,range_yaw_deg\n");
            foreach (string name in order)
            {
                Part p = parts[name];
                Vector3 r = Deviation(p.raw), s = Deviation(p.smooth);
                b.AppendLine(Csv.Row(name, (p.frames - 1) / System.Math.Max(0.001, p.last - p.first), 100f * p.found / p.frames, p.longestGap,
                    r.x, r.y, r.z, s.x, s.y, s.z, Step(p.raw), Step(p.smooth),
                    Range(Axis(p.raw, 0)), Range(Axis(p.raw, 1)), Range(Axis(p.raw, 2)), Range(p.plainZ), Range(p.yaw)));
            }
            return b.ToString();
        }

        static List<float> Axis(List<Vector3> v, int axis) => v.ConvertAll(p => p[axis]);

        /// <summary>Distance between the 5 % and 95 % values: the range without rare extremes.</summary>
        static float Range(List<float> v) => LatencyMeter.Percentile(v, 0.95f) - LatencyMeter.Percentile(v, 0.05f);

        static Vector3 Deviation(List<Vector3> v)
        {
            if (v.Count == 0) return Vector3.zero;
            Vector3 mean = Vector3.zero, s = Vector3.zero;
            foreach (Vector3 p in v) mean += p / v.Count;
            foreach (Vector3 p in v) s += Vector3.Scale(p - mean, p - mean) / v.Count;
            return new Vector3(Mathf.Sqrt(s.x), Mathf.Sqrt(s.y), Mathf.Sqrt(s.z));
        }

        /// <summary>Typical change from one picture to the next (RMS): this is what the eye sees as shaking.</summary>
        static float Step(List<Vector3> v)
        {
            float s = 0;
            for (int i = 1; i < v.Count; i++) s += (v[i] - v[i - 1]).sqrMagnitude;
            return Mathf.Sqrt(s / Mathf.Max(1, v.Count - 1));
        }

        /// <summary>
        /// For every black/white change: how long until the webcam brightness has moved half-way
        /// from the old to the new level? Changes that are too weak, or that go the wrong way (a white
        /// screen must make the picture brighter), are skipped. If more than a third is skipped, the
        /// webcam did not really see the screen light and no median is reported.
        /// </summary>
        public static string FlashDelays(List<double> flashes, List<(double time, float level, bool white)> samples)
        {
            var b = new StringBuilder("change,old_level,new_level,delay_ms\n");
            var delays = new List<float>();
            int tried = 0;
            for (int i = 1; i < flashes.Count; i++)
            {
                double start = flashes[i], end = i + 1 < flashes.Count ? flashes[i + 1] : start + 0.8;
                float before = MeanBetween(samples, start - 0.25, start), after = MeanBetween(samples, end - 0.25, end);
                float half = (before + after) / 2;
                float delay = -1;
                tried++;
                bool nowWhite = i % 2 == 0;                 // change 0 turned the screen white
                if (Mathf.Abs(after - before) >= 3f && after > before == nowWhite)
                    foreach (var s in samples)
                        if (s.time > start && s.time < end && (after > before ? s.level >= half : s.level <= half)) { delay = (float)((s.time - start) * 1000); break; }
                if (delay >= 0) delays.Add(delay);
                b.AppendLine(Csv.Row(i, before, after, delay));
            }
            b.AppendLine(Csv.Row("median", "", "", delays.Count * 3 >= tried * 2 ? LatencyMeter.Percentile(delays, 0.5f) : -1));
            b.AppendLine(Csv.Row("usable changes", "", tried, delays.Count));
            return b.ToString();
        }

        static float MeanBetween(List<(double time, float level, bool white)> s, double a, double b)
        {
            float sum = 0; int n = 0;
            foreach (var p in s) if (p.time > a && p.time <= b) { sum += p.level; n++; }
            return n > 0 ? sum / n : 0;
        }
    }
}
