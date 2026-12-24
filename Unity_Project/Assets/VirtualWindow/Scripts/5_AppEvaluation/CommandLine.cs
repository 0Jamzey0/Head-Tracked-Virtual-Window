using System;
using System.IO;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>
    /// Starts automatic jobs from the command line, for example:
    /// VirtualWindow.exe -evaluate -out C:\Results
    /// </summary>
    public static class CommandLine
    {
        public static string Value(string name, string fallback)
        {
            string[] a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback;
        }

        public static bool Has(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        public static string OutputFolder
        {
            get
            {
                string f = Value("-out", Path.Combine(Application.persistentDataPath, "Results"));
                Directory.CreateDirectory(f);
                return f;
            }
        }

        /// <summary>Returns true if a job was requested, so the normal start is skipped.</summary>
        public static bool Dispatch(AppController app)
        {
            if (Has("-selftest")) app.StartCoroutine(new SelfTests(app).Run());
            else if (Has("-evaluate")) app.StartCoroutine(new TrackingEvaluation(app).Run());
            else if (Has("-benchmark")) app.StartCoroutine(new Benchmark(app).Run());
            else if (Has("-screenshots")) app.StartCoroutine(new ScreenshotMaker(app).Run());
            else if (Has("-replay")) app.StartCoroutine(new ReplayAnalysis(app).Run());
            else if (Has("-demo")) app.gameObject.AddComponent<DemoDirector>();
            else if (Has("-live")) app.gameObject.AddComponent<LiveSession>();
            else return false;
            return true;
        }
    }
}
