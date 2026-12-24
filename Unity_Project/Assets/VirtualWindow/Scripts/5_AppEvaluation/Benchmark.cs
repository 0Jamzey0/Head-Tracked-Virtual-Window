using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// Speed test of the running program: 12 seconds in each scene with a 30 Hz picture source.
    /// Run with: VirtualWindow.exe -benchmark -out folder
    /// </summary>
    public class Benchmark
    {
        readonly AppController app;
        public Benchmark(AppController app) { this.app = app; }

        public IEnumerator Run()
        {
            string folder = CommandLine.OutputFolder;
            app.SetMode(InputMode.Simulated);
            var b = new StringBuilder("scene,frames,mean_fps,frame_p50_ms,frame_p95_ms,tracking_mean_ms,tracking_p95_ms,latency_mean_ms,latency_p95_ms\n");
            foreach (SceneId id in new[] { SceneId.DepthRoom, SceneId.FloatingTargets, SceneId.OutdoorView })
            {
                app.ShowScene(id);
                yield return new WaitForSecondsRealtime(3);         // ignore loading time
                app.Latency.Reset();
                yield return new WaitForSecondsRealtime(12);
                LatencyMeter l = app.Latency;
                b.AppendLine(Csv.Row(SceneLibrary.Title(id), l.frame.Count, 1000f / LatencyMeter.Recent(l.frame, 9999),
                    LatencyMeter.Percentile(l.frame, 0.5f), LatencyMeter.Percentile(l.frame, 0.95f),
                    LatencyMeter.Recent(l.tracking, 9999), LatencyMeter.Percentile(l.tracking, 0.95f),
                    LatencyMeter.Recent(l.pipeline, 9999), LatencyMeter.Percentile(l.pipeline, 0.95f)));
            }
            File.WriteAllText(Path.Combine(folder, "performance.csv"), b.ToString());
            File.WriteAllText(Path.Combine(folder, "system.txt"),
                $"Unity {Application.unityVersion}\nCPU: {SystemInfo.processorType} ({SystemInfo.processorCount} threads)\nGPU: {SystemInfo.graphicsDeviceName}\n" +
                $"RAM: {SystemInfo.systemMemorySize} MB\nOS: {SystemInfo.operatingSystem}\nResolution: {Screen.width}x{Screen.height}, vsync on\n");
            Application.Quit(0);
        }
    }
}
