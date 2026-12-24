using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace VirtualWindow
{
    /// <summary>Saves webcam pictures and their times, so a live test can be repeated exactly later.</summary>
    public class SessionRecorder
    {
        readonly string folder;
        readonly List<string> index = new List<string>();
        readonly List<Task> writing = new List<Task>();
        int count;

        public SessionRecorder(string folder)
        {
            this.folder = folder;
            Directory.CreateDirectory(folder);
        }

        public void Add(CameraFrame f, string step)
        {
            string file = $"{count++:D5}.jpg";
            index.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1:F4},{2}", file, f.time, step));
            var copy = (Color32[])f.pixels.Clone();
            uint w = (uint)f.width, h = (uint)f.height;
            // Compressing on another thread keeps the live picture smooth.
            writing.Add(Task.Run(() => File.WriteAllBytes(Path.Combine(folder, file),
                ImageConversion.EncodeArrayToJPG(copy, GraphicsFormat.R8G8B8A8_SRGB, w, h, 0, 88))));
        }

        public void Finish()
        {
            Task.WaitAll(writing.ToArray());
            File.WriteAllLines(Path.Combine(folder, "index.csv"), index);
        }
    }

    /// <summary>Plays a recorded session. It looks exactly like a camera to the rest of the program.</summary>
    public class ReplaySource : ICameraSource
    {
        public struct Entry { public string file; public double time; public string step; }
        public readonly List<Entry> entries = new List<Entry>();
        readonly string folder;
        readonly Texture2D texture = new Texture2D(2, 2);
        readonly CameraFrame frame = new CameraFrame();
        int next;
        double offset;

        public string Name => "recorded webcam session";
        public bool IsReady => entries.Count > 0;

        public ReplaySource(string folder)
        {
            this.folder = folder;
            foreach (string line in File.ReadAllLines(Path.Combine(folder, "index.csv")))
            {
                string[] v = line.Split(',');
                entries.Add(new Entry { file = v[0], time = double.Parse(v[1], CultureInfo.InvariantCulture), step = v[2] });
            }
        }

        /// <summary>Starts playing at the first picture of a step; "now" is the current clock.</summary>
        public void SeekToStep(string step, double now) => SeekToIndex(entries.FindIndex(e => e.step == step), now);

        public void SeekToIndex(int i, double now)
        {
            next = Mathf.Max(0, i);
            offset = now - entries[next].time;
        }

        public CameraFrame Load(int i)
        {
            texture.LoadImage(File.ReadAllBytes(Path.Combine(folder, entries[i].file)));
            frame.pixels = texture.GetPixels32();
            frame.width = texture.width;
            frame.height = texture.height;
            frame.time = entries[i].time;
            return frame;
        }

        public bool TryGetFrame(double now, out CameraFrame result)
        {
            result = null;
            int newest = -1;
            while (next < entries.Count && entries[next].time + offset <= now) newest = next++;
            if (newest < 0) return false;
            result = Load(newest);
            result.time = entries[newest].time + offset;
            return true;
        }

        public void Dispose() => UnityEngine.Object.Destroy(texture);
    }
}
