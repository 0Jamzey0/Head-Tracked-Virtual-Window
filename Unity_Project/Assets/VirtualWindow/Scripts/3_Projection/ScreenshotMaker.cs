using System.Collections;
using System.IO;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// Saves comparison pictures of every scene, method and eye position.
    /// Run with: VirtualWindow.exe -screenshots -out folder
    /// </summary>
    public class ScreenshotMaker
    {
        const int W = 1280, H = 720;
        readonly AppController app;
        public ScreenshotMaker(AppController app) { this.app = app; }

        public IEnumerator Run()
        {
            string folder = CommandLine.OutputFolder;
            app.Paused = true;
            app.ForceWindowSize(new Vector2(0.345f, 0.194f));
            var eyes = new (string name, Vector3 eye)[]
            {
                ("left", new Vector3(-0.16f, 0, -0.5f)), ("centre", new Vector3(0, 0, -0.5f)), ("right", new Vector3(0.16f, 0, -0.5f)),
                ("up", new Vector3(0, 0.12f, -0.5f)), ("near", new Vector3(0, 0, -0.3f)), ("far", new Vector3(0, 0, -0.8f)),
            };
            foreach (SceneId id in new[] { SceneId.DepthRoom, SceneId.FloatingTargets, SceneId.OutdoorView })
            {
                app.ShowScene(id);
                yield return null;
                yield return null;
                foreach (ViewMode m in new[] { ViewMode.OffAxis, ViewMode.FixedCamera, ViewMode.NaiveFollow })
                {
                    app.window.mode = m;
                    foreach (var e in eyes)
                    {
                        if (m != ViewMode.OffAxis && e.name != "left" && e.name != "right") continue;
                        app.window.SetEye(e.eye);
                        Save(app.window.Cam, Path.Combine(folder, $"{id}_{m}_{e.name}.png"));
                    }
                }
                app.window.mode = ViewMode.OffAxis;
            }

            // One picture of the complete program with its information panels.
            app.ShowScene(SceneId.DepthRoom);
            app.Paused = false;
            app.SetMode(InputMode.Simulated);
            yield return new WaitForSecondsRealtime(3.4f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Program_with_panels.png"));
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(0);
        }

        static void Save(Camera cam, string path)
        {
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(W, H, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.Destroy(t);
            rt.Release();
        }
    }
}
