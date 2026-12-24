# Head-Tracked Virtual Window

Multimedia & Virtual Reality, Final Project 2026-2027 (topic 07), Prof. Omar Fahmy

A normal webcam finds the viewer's eyes. The 3D picture is then redrawn so that the laptop screen
behaves like a real window: move left and you see more of the right side, move closer and you see more.

| Student | ID | Responsible for |
|---|---|---|
| Ali Essam | 221005093 | Module 1: camera sources, face detection, face tracking |
| Abdelrahman Ayman Abdelrahman | 221005844 | Module 2: 3D head position, calibration, smoothing, tracking evaluation |
| Osama Mohamed Moharram | 221006341 | Module 3: off-axis projection, baselines, perspective validation, self-tests |
| Salah El Din Mostafa Ahmed | 221004454 | Module 4: 3D scenes, meshes, shaders, demo video |
| Youssef Ahmed Ali | 221005328 | Module 5: application control, user interface, latency measurement, live test |

**Demo video** (also in this package as `Demo.mp4`):

https://github.com/user-attachments/assets/d4840bad-2664-45c2-9233-30aa51031552

| In this package | Content |
|---|---|
| [`Paper.pdf`](Paper.pdf) | Report, 4 pages, IEEE format |
| [`Demo.mp4`](Demo.mp4) | Demonstration video, 92 seconds |
| [`Presentation.pptx`](Presentation.pptx) | 16 slides with speaker notes |
| [`Unity_Project/`](Unity_Project) | Complete Unity project (Assets, Packages, ProjectSettings) |
| [`Assets/`](Assets) | External model and test picture with their sources and licences |
| [`Results/`](Results) | All measurements, tables and screenshots |

From GitHub: *Code > Download ZIP* and extract it, or `git clone`. Everything is included, no Git LFS is needed.

## 1. Requirements

- Windows 10 or 11 (64 bit) and a webcam. Without a webcam, the simulated and mouse modes still work.
- **Unity 6000.0.31f1** (install it with Unity Hub; no extra module is needed on Windows).
- Internet connection the first time the project is opened: Unity downloads the package
  `com.unity.ai.inference` 2.2.2 automatically. This is listed in `Unity_Project/Packages/manifest.json`.

## 2. Setup

1. Copy `Unity_Project` to a short path such as `C:\VirtualWindow`. (Very long paths can break Unity imports.)
2. Unity Hub > *Add* > *Add project from disk* > choose that folder. Open it. The first import takes some minutes.
3. Open the scene `Assets/VirtualWindow/Main.unity`.
4. For a quick look press **Play**. For the correct illusion use the built program in full screen:
   menu **Virtual Window > 2. Build Windows program**, then start `Build\VirtualWindow.exe`.

If Windows asks, allow desktop apps to use the camera (Settings > Privacy & security > Camera).

## 3. Usage

1. Put light on your face. In a dark room webcams become slow (ours dropped to 8 pictures per second).
2. Press `+` or `-` until the shown screen diagonal matches your screen (default 15.6 inch).
3. Sit centred, eyes 50 cm from the screen and level with its middle. Press **C**, look at the centre and hold still.
   If the program refuses, it says why (wrong distance or movement). Press **C** again.
4. Move your head. Close one eye for the strongest effect, because the picture is not stereo.

| Key | Action |
|---|---|
| 1, 2, 3 | Depth Room, Floating Targets, Outdoor View |
| Tab | Our off-axis method / fixed camera / camera follows without skew |
| C | Calibrate (webcam only; the simulated camera and the mouse do not need it) |
| M | Webcam / simulated camera / mouse (mouse wheel = distance) |
| F, T | Smoothing on or off, prediction on or off |
| X | Flip the webcam picture, for webcams that deliver a mirrored image |
| + , - | Screen diagonal |
| P, H, F1 | Camera preview, all panels, help |
| S, Esc | Screenshot (the program shows where it is saved), quit |

**Is left/right inverted?** No. Moving left shows more of the *right* side, and moving up shows more of the
*floor*, exactly as at a real window.

## 4. Architecture

```
 webcam / simulated / recorded picture        1_Tracking     WebcamSource, SimulatedCamera, SessionRecording
        |
 face and eye positions in pixels             1_Tracking     BlazeFaceDetector, FaceTracker
        |
 3D eye position in metres                    2_HeadPose     HeadPoseEstimator, Calibrator, CalibrationProfile
        |
 smooth 3D eye position                       2_HeadPose     OneEuroFilter, HeadPoseFilter
        |
 skewed camera (off-axis projection)          3_Projection   OffAxisProjection, VirtualWindowCamera
        |
 3D scene on the screen                       4_Scenes       SceneLibrary, MeshFactory, MaterialFactory, shaders
```

`5_AppEvaluation/AppController` runs this chain every frame, `Hud` shows the information.
Coordinates: metres, origin = centre of the screen, x right, y up, z into the screen (the viewer is at negative z).

| Folder in `Assets/VirtualWindow` | Content |
|---|---|
| `Scripts/1_Tracking` ... `5_AppEvaluation` | One folder per module and responsible student |
| `Shaders`, `Resources` | Two own shaders and their material templates |
| `Models` | BlazeFace network and its anchor table |
| `TestData` | Portrait used by the simulated camera |
| `Editor/ProjectSetup.cs` | Creates the scene and builds the program (menu *Virtual Window*) |

## 5. Reproduce the results

Build the program (step 2.4) and open PowerShell in the `Build` folder. Run **one line at a time and wait until the
program window has closed by itself** before you start the next one:

```powershell
.\VirtualWindow.exe -screen-fullscreen 0 -screen-width 640 -screen-height 360 -selftest -out C:\VWResults
.\VirtualWindow.exe -screen-fullscreen 0 -screen-width 640 -screen-height 360 -evaluate -out C:\VWResults
.\VirtualWindow.exe -benchmark -out C:\VWResults
.\VirtualWindow.exe -screenshots -out C:\VWResults
.\VirtualWindow.exe -live -out C:\VWResults
```

| Option | What it does | Time | Files |
|---|---|---|---|
| `-selftest` | 18 checks of the mathematics and the detector | 10 s | `selftest.txt` |
| `-evaluate` | Simulated tracking tests, lighting, lost face, perspective error | 1.5 min | `tracking_summary.csv`, `lighting.csv`, `perspective_*.csv`, ... |
| `-benchmark` | Frame rate and latency in all scenes | 50 s | `performance.csv`, `system.txt` |
| `-screenshots` | Pictures of all scenes, methods and eye positions | 15 s | `*.png` |
| `-live` | Guided webcam test with a person | about 3 min | `live_*.csv`, `flash_*.csv`, `live_calibration.json`, `session\` |

**Warning:** the last 20 seconds of `-live` turn the screen black and white about once per second.
Press Esc if flashing light is a problem for you. **Privacy:** `-live` saves the webcam pictures in `session\` on your
computer; delete that folder if you do not want to keep them.

Accuracy values are identical on every run (fixed random seeds). Speed values depend on the computer.
The output folder of a `-live` run can be analysed again with `-replay folder`.
`Demo.mp4` was drawn by the program itself (`-demo folder`, picture by picture) and joined with FFmpeg. It uses our
recorded live session. That full recording is personal data and is not included, so the video cannot be made again
from this package alone. All measured numbers are included, and a few webcam pictures appear in the video, the paper
and the slides with the person's permission.

## 6. Main results

| Measurement | Result |
|---|---|
| Perspective error in rendered pictures (1920x1080) | **0.25 px**; fixed camera 134 px; camera without skew 580 px |
| Tracking error, simulated camera with known positions | **0.6 mm** still at 50 cm, **7-11 mm** moving |
| Effect of ROI tracking | error lower in all 8 tests, for example 21.8 to 6.5 mm |
| Frame rate and program latency (simulated 30 Hz input) | 60 fps, about 11 ms |
| Live webcam test | face found 100 % while still; program 18 ms; webcam + display 211 ms (median) |

Details and all raw data: `Results/README.md`. Limitations: see `Paper.pdf`, section V.

## 7. External components

| Component | Source | Licence |
|---|---|---|
| Unity 6000.0.31f1, Inference Engine 2.2.2, Burst, Collections, Mathematics | Unity Technologies | Unity licence terms |
| BlazeFace short-range model and anchors | Google MediaPipe; ONNX version from huggingface.co/unity/inference-engine-blaze-face | Apache 2.0 |
| Basic shapes (cube, sphere, cylinder, quad) and the Standard shader | Built into Unity | Unity licence terms |
| FFmpeg, only to join the pictures of `Demo.mp4` | ffmpeg.org | not included in this package |
| Portrait of astronaut Eileen Collins | NASA, taken from the scikit-image project | Public domain |

Published methods that are implemented in this project's own code: One Euro filter (Casiez et al., 2012), generalized
perspective projection (Kooima), idea of the floating targets (Johnny Chung Lee, 2007).
The scenes, all textures, the ring, cone and disc meshes and two shaders (`GridDepth`, `UnlitColor`) are the project's
own code. No 3D models, scenes or asset packs were downloaded.

## 8. AI disclosure

Claude (Anthropic), an AI assistant, was used to help write the program code and tests and to draft the documents
(paper, README, presentation and video captions). All reported numbers come from the program's own test outputs
in `Results/`.
