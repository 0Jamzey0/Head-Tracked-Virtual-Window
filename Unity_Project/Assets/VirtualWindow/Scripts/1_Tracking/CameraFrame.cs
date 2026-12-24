using System;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>One picture from a camera, plus the moment it arrived.</summary>
    public class CameraFrame
    {
        public Color32[] pixels;   // Unity order: first pixel is the BOTTOM-left one
        public int width;
        public int height;
        public double time;        // seconds, same clock the application uses

        /// <summary>Reads a pixel using image coordinates (x to the right, y DOWN from the top).</summary>
        public Color32 Get(int x, int yDown) => pixels[(height - 1 - yDown) * width + x];
    }

    /// <summary>
    /// Anything that can deliver camera pictures. The rest of the program does not care
    /// whether they come from a real webcam, a simulation or a recorded session.
    /// </summary>
    public interface ICameraSource : IDisposable
    {
        string Name { get; }
        bool IsReady { get; }
        /// <summary>Returns true only when a NEW picture is available.</summary>
        bool TryGetFrame(double now, out CameraFrame frame);
    }
}
