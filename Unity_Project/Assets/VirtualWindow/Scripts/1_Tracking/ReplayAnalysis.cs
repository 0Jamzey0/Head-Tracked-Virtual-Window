using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// Sends a recorded webcam session through the tracker again, as fast as possible, and writes
    /// everything the detector saw. Useful to compare settings on exactly the same pictures.
    /// Run with: VirtualWindow.exe -replay folder_with_session -out folder
    /// </summary>
    public class ReplayAnalysis
    {
        readonly AppController app;
        public ReplayAnalysis(AppController app) { this.app = app; }

        public IEnumerator Run()
        {
            app.Paused = true;
            string input = CommandLine.Value("-replay", ".");
            string profile = Path.Combine(input, "live_calibration.json");
            if (File.Exists(profile)) app.SetProfile(JsonUtility.FromJson<CalibrationProfile>(File.ReadAllText(profile)));
            var source = new ReplaySource(Path.Combine(input, "session"));
            var b = new StringBuilder("file,time_s,step,face,score,box_x,box_y,box_w,box_h,right_eye_x,right_eye_y,left_eye_x,left_eye_y,nose_x,nose_y,mouth_x,mouth_y,raw_x_cm,raw_y_cm,raw_z_cm,yaw_deg\n");
            for (int i = 0; i < source.entries.Count; i++)
            {
                CameraFrame f = source.Load(i);
                bool found = app.Tracker.Process(f);
                FaceDetection d = found ? app.Tracker.Face : default;
                Vector3 p = found ? app.Estimator.Estimate(d, f.width, f.height) * 100 : Vector3.zero;
                b.AppendLine(Csv.Row(source.entries[i].file, f.time, source.entries[i].step, found ? 1 : 0, d.score, d.box.x, d.box.y, d.box.width, d.box.height,
                    d.rightEye.x, d.rightEye.y, d.leftEye.x, d.leftEye.y, d.nose.x, d.nose.y, d.mouth.x, d.mouth.y, p.x, p.y, p.z, app.Estimator.LastYawDegrees));
                if (i % 10 == 0) yield return null;
            }
            source.Dispose();
            File.WriteAllText(Path.Combine(CommandLine.OutputFolder, "replay_log.csv"), b.ToString());
            Application.Quit(0);
        }
    }
}
