using System.Diagnostics;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// Follows a face from picture to picture.
    /// First it searches the whole picture. Once a face is found, it only looks at a square
    /// "region of interest" (ROI) around it. The face then fills more of the 128x128 network
    /// input, so the eye positions become more precise.
    /// </summary>
    public class FaceTracker
    {
        readonly BlazeFaceDetector detector;
        readonly Stopwatch watch = new Stopwatch();
        Rect roi;
        bool hasRoi;

        public bool useRoi = true;
        public float roiScale = 2.5f;       // ROI side = roiScale * face size

        public FaceDetection Face { get; private set; }
        public bool HasFace { get; private set; }
        public Rect Region => roi;
        public float LastMilliseconds { get; private set; }
        public int FramesProcessed { get; private set; }
        public int FramesWithFace { get; private set; }

        public FaceTracker(BlazeFaceDetector detector) { this.detector = detector; }

        public void Reset()
        {
            hasRoi = false;
            HasFace = false;
            FramesProcessed = FramesWithFace = 0;
        }

        public bool Process(CameraFrame frame)
        {
            watch.Restart();
            FramesProcessed++;

            bool found = false;
            FaceDetection face = default;
            if (useRoi && hasRoi) found = detector.Detect(frame, roi, out face);
            if (!found)
            {
                hasRoi = false;
                roi = FullFrameSquare(frame);
                found = detector.Detect(frame, roi, out face);
            }

            HasFace = found;
            if (found)
            {
                Face = face;
                FramesWithFace++;
                UpdateRoi(face);
            }
            LastMilliseconds = (float)watch.Elapsed.TotalMilliseconds;
            return found;
        }

        /// <summary>The smallest square that contains the whole picture (black bars fill the rest).</summary>
        static Rect FullFrameSquare(CameraFrame f)
        {
            float side = Mathf.Max(f.width, f.height);
            return new Rect((f.width - side) / 2f, (f.height - side) / 2f, side, side);
        }

        void UpdateRoi(FaceDetection face)
        {
            float side = Mathf.Max(face.box.width, face.box.height) * roiScale;
            Vector2 c = face.box.center;
            // Centre the crop on the face every time. The network makes a small error that depends on
            // where the face lies inside the crop. If the face is always in the middle, that error
            // stays constant, and calibration removes it. (We first kept the crop still for as long
            // as possible; measured errors were about twice as large.)
            roi = new Rect(c.x - side / 2f, c.y - side / 2f, side, side);
            hasRoi = true;
        }
    }
}
