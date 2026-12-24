using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.InferenceEngine;
using UnityEngine;

namespace VirtualWindow
{
    public enum InputMode { Webcam, Simulated, Mouse, Replay }

    /// <summary>
    /// The conductor. Every frame it runs the chain
    /// camera picture -> face -> 3D head position -> smoothing -> skewed camera -> picture on screen.
    /// </summary>
    public class AppController : MonoBehaviour
    {
        [Header("Set by the project setup script")]
        public ModelAsset faceModel;
        public TextAsset anchors;
        public Texture2D testPortrait;
        public VirtualWindowCamera window;
        public SceneLibrary scenes;

        public CalibrationProfile Profile { get; private set; }
        public FaceTracker Tracker { get; private set; }
        public HeadPoseEstimator Estimator { get; private set; }
        public HeadPoseFilter Filter { get; private set; }
        public Calibrator Calibrator { get; } = new Calibrator();
        public LatencyMeter Latency { get; } = new LatencyMeter();
        public ICameraSource Source { get; private set; }
        public InputMode Mode { get; private set; }
        public Vector2 WindowSize { get; private set; }
        public Texture2D Preview { get; private set; }
        public bool LockWindowSize { get; set; }    // the video and tests use one fixed size
        public bool Paused { get; set; }            // tests switch the normal loop off
        public string Notice { get; private set; } = "";

        /// <summary>Raised for each new camera picture, after it has been processed.</summary>
        public event Action<CameraFrame, bool, Vector3> FrameProcessed;

        BlazeFaceDetector detector;
        float mouseDistance = 0.5f;
        int previewSkip;
        double sourceOpened;            // when the present camera was started
        const string NoPictures = "The webcam does not deliver pictures. Close other camera apps, or press M for another input.";

        /// <summary>Clock for everything. It follows recorded time when a video is being made.</summary>
        public static double Now => Time.captureDeltaTime > 0 ? Time.timeAsDouble : Time.realtimeSinceStartupAsDouble;

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 1;
            Profile = CalibrationProfile.Load();
            detector = new BlazeFaceDetector(faceModel, anchors);
            Tracker = new FaceTracker(detector);
            Filter = new HeadPoseFilter();
            WindowSize = MeasureWindow();
            Estimator = new HeadPoseEstimator(Profile, WindowSize.y);
            ApplyWindowSize();
        }

        void Start()
        {
            StartCoroutine(MeasureEndOfFrame());
            if (!CommandLine.Has("-screen-width") && !Application.isEditor)
                Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            if (CommandLine.Dispatch(this)) return;         // automatic test, benchmark or video mode
            SetMode(WebCamTexture.devices.Length > 0 ? InputMode.Webcam : InputMode.Mouse);
        }

        /// <summary>Real size of the visible window: display size times the used fraction of it.</summary>
        Vector2 MeasureWindow()
        {
            float dw = Mathf.Max(Display.main.systemWidth, 1), dh = Mathf.Max(Display.main.systemHeight, 1);
            Vector2 display = Profile.ScreenSize(dw / dh);
            if (Screen.fullScreen) return display;      // full screen always covers the whole display
            return new Vector2(display.x * Mathf.Min(1f, Screen.width / dw), display.y * Mathf.Min(1f, Screen.height / dh));
        }

        void ApplyWindowSize()
        {
            window.SetScreenSize(WindowSize);
            window.restDistance = Profile.viewerDistance;
            Estimator.screenHeight = WindowSize.y;
            Filter.restPosition = new Vector3(0, 0, -Profile.viewerDistance);
            scenes.Build(scenes.Current, WindowSize, window.Cam);
        }

        /// <summary>Used by tests, which need the same size on every computer.</summary>
        public void ForceWindowSize(Vector2 metres) { WindowSize = metres; ApplyWindowSize(); }

        public void SetMode(InputMode mode, ICameraSource source = null)
        {
            Source?.Dispose();
            Source = source;
            Mode = mode;
            Notice = "";
            sourceOpened = Now;
            if (mode == InputMode.Webcam) Source = new WebcamSource { flipHorizontal = Profile.flipWebcam };
            else if (mode == InputMode.Simulated && source == null) Source = new SimulatedSource(testPortrait, Profile, WindowSize.y);
            Calibrator.Cancel();
            Tracker.Reset();
            Filter.Reset();
            Latency.Reset();
        }

        public void SetProfile(CalibrationProfile p)
        {
            Profile = p;
            Estimator.profile = p;
        }

        void Update()
        {
            if (Paused) return;
            HandleKeys();
            if (!LockWindowSize)
            {
                Vector2 size = MeasureWindow();
                if ((size - WindowSize).sqrMagnitude > 1e-8f) { WindowSize = size; ApplyWindowSize(); }
            }

            if (Mode == InputMode.Mouse)
            {
                mouseDistance = Mathf.Clamp(mouseDistance - Input.mouseScrollDelta.y * 0.03f, 0.25f, 1.2f);
                Vector2 m = new Vector2(Input.mousePosition.x / Screen.width - 0.5f, Input.mousePosition.y / Screen.height - 0.5f);
                window.SetEye(new Vector3(m.x * 0.5f, m.y * 0.3f, -mouseDistance));
                return;
            }

            if (Source != null && Source.TryGetFrame(Now, out CameraFrame frame)) Process(frame);
            else if (Mode == InputMode.Webcam && Source != null && !Source.IsReady && Now - sourceOpened > 8)
                Notice = NoPictures;
            window.SetEye(Filter.Evaluate(Now));
        }

        public void Process(CameraFrame frame)
        {
            if (Notice == NoPictures) Notice = "";      // the camera was only slow to start
            Latency.PictureArrived(Now);
            bool found = Tracker.Process(frame);
            Vector3 raw = Vector3.zero;
            if (found)
            {
                if (Calibrator.AddSample(Tracker.Face, frame.width, frame.height, WindowSize.y, Profile))
                {
                    if (Mode == InputMode.Webcam) Profile.Save();   // never store a simulated or replayed one
                    Filter.Reset();
                }
                raw = Estimator.Estimate(Tracker.Face, frame.width, frame.height);
                Filter.AddMeasurement(raw, frame.time);
            }
            Latency.Processed(Tracker.LastMilliseconds);
            if (previewSkip++ % 3 == 0) UpdatePreview(frame);
            FrameProcessed?.Invoke(frame, found, raw);
        }

        /// <summary>Small camera picture for the corner of the screen (every fourth pixel is enough).</summary>
        void UpdatePreview(CameraFrame f)
        {
            int w = f.width / 4, h = f.height / 4;
            if (Preview == null || Preview.width != w || Preview.height != h) Preview = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = f.pixels[y * 4 * f.width + x * 4];
            Preview.SetPixels32(px);
            Preview.Apply();
        }

        void HandleKeys()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) ShowScene(SceneId.DepthRoom);
            if (Input.GetKeyDown(KeyCode.Alpha2)) ShowScene(SceneId.FloatingTargets);
            if (Input.GetKeyDown(KeyCode.Alpha3)) ShowScene(SceneId.OutdoorView);
            if (Input.GetKeyDown(KeyCode.Tab)) window.mode = (ViewMode)(((int)window.mode + 1) % 3);
            if (Input.GetKeyDown(KeyCode.C))
            {
                // The simulated viewer keeps moving and its camera values are known, so only the webcam is calibrated.
                Notice = Mode == InputMode.Webcam ? "" : "Calibration is only needed for the webcam.";
                if (Mode == InputMode.Webcam) Calibrator.Begin();
            }
            if (Input.GetKeyDown(KeyCode.F)) Filter.smoothing = !Filter.smoothing;
            if (Input.GetKeyDown(KeyCode.T)) Filter.predictionSeconds = Filter.predictionSeconds > 0 ? 0 : 0.03f;
            if (Input.GetKeyDown(KeyCode.X))
            {
                Profile.flipWebcam = !Profile.flipWebcam;
                Profile.calibrated = false;         // the sideways tilt changes sign, so calibrate again
                Profile.Save();
                SetMode(Mode);
            }
            if (Input.GetKeyDown(KeyCode.M)) SetMode((InputMode)(((int)Mode + 1) % 3));
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) ChangeDiagonal(0.1f);
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) ChangeDiagonal(-0.1f);
            if (Input.GetKeyDown(KeyCode.S)) SaveScreenshot();
            if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit();
        }

        public void ShowScene(SceneId id) => scenes.Build(id, WindowSize, window.Cam);

        void ChangeDiagonal(float inches)
        {
            Profile.screenDiagonalInches = Mathf.Clamp(Profile.screenDiagonalInches + inches, 5f, 60f);
            Profile.Save();
        }

        void SaveScreenshot()
        {
            string path = Path.Combine(Application.persistentDataPath, $"screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png");
            ScreenCapture.CaptureScreenshot(path);
            Notice = "Screenshot saved: " + path;
        }

        IEnumerator MeasureEndOfFrame()
        {
            var wait = new WaitForEndOfFrame();
            while (true)
            {
                yield return wait;
                Latency.FrameFinished(Now, Time.unscaledDeltaTime);
            }
        }

        void OnDestroy()
        {
            Source?.Dispose();
            detector?.Dispose();
        }
    }

    /// <summary>
    /// Speed measurements of the running program.
    /// Pipeline latency = from the moment a camera picture reaches Unity until the finished 3D
    /// picture that uses it has been drawn. Camera and display delays are NOT included here.
    /// </summary>
    public class LatencyMeter
    {
        const int Keep = 3000;
        public readonly List<float> pipeline = new List<float>(), tracking = new List<float>(), frame = new List<float>();
        double arrived = -1;

        public void Reset() { pipeline.Clear(); tracking.Clear(); frame.Clear(); arrived = -1; }
        public void PictureArrived(double now) => arrived = now;
        public void Processed(float ms) => Add(tracking, ms);

        public void FrameFinished(double now, float delta)
        {
            Add(frame, delta * 1000f);
            if (arrived < 0) return;
            Add(pipeline, (float)((now - arrived) * 1000));
            arrived = -1;
        }

        static void Add(List<float> list, float v)
        {
            if (list.Count >= Keep) list.RemoveAt(0);
            list.Add(v);
        }

        /// <summary>Mean of the last n values.</summary>
        public static float Recent(List<float> l, int n = 30)
        {
            if (l.Count == 0) return 0;
            float s = 0;
            int from = Mathf.Max(0, l.Count - n);
            for (int i = from; i < l.Count; i++) s += l[i];
            return s / (l.Count - from);
        }

        /// <summary>Value that is larger than the given share (0..1) of all measurements.</summary>
        public static float Percentile(List<float> l, float share)
        {
            if (l.Count == 0) return 0;
            var s = new List<float>(l);
            s.Sort();
            return s[Mathf.Clamp(Mathf.RoundToInt(share * (s.Count - 1)), 0, s.Count - 1)];
        }
    }
}
