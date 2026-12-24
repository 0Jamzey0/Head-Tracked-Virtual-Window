using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.InferenceEngine;

namespace VirtualWindow.EditorTools
{
    /// <summary>Creates the materials and the main scene, and builds the Windows program.</summary>
    public static class ProjectSetup
    {
        const string Root = "Assets/VirtualWindow/";
        const string ScenePath = Root + "Main.unity";

        [MenuItem("Virtual Window/1. Recreate main scene")]
        public static void CreateScene()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Root + "TestData/astronaut.png");
            if (!importer.isReadable || importer.npotScale != TextureImporterNPOTScale.None || importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.isReadable = true;                 // the simulated camera reads its pixels
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            Template("VW_Lit", "Standard");
            Template("VW_Grid", "VirtualWindow/GridDepth");
            Template("VW_Unlit", "VirtualWindow/UnlitColor");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Virtual Window Camera", typeof(Camera), typeof(VirtualWindowCamera)) { tag = "MainCamera" };
            camera.transform.position = new Vector3(0, 0, -0.5f);
            camera.GetComponent<Camera>().allowHDR = false;
            var sceneRoot = new GameObject("Scene Library", typeof(SceneLibrary));
            var app = new GameObject("App", typeof(AppController), typeof(Hud)).GetComponent<AppController>();
            app.faceModel = AssetDatabase.LoadAssetAtPath<ModelAsset>(Root + "Models/blaze_face_short_range.onnx");
            app.anchors = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "Models/anchors.csv");
            app.testPortrait = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "TestData/astronaut.png");
            app.window = camera.GetComponent<VirtualWindowCamera>();
            app.scenes = sceneRoot.GetComponent<SceneLibrary>();
            if (app.faceModel == null || app.anchors == null || app.testPortrait == null) throw new System.Exception("A required asset is missing.");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.companyName = "MVR Team";
            PlayerSettings.productName = "Head-Tracked Virtual Window";
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.runInBackground = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            QualitySettings.shadowResolution = ShadowResolution.High;
            AssetDatabase.SaveAssets();
        }

        static void Template(string name, string shader)
        {
            Directory.CreateDirectory(Root + "Resources");
            string path = Root + "Resources/" + name + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            Shader s = Shader.Find(shader);
            if (s == null) throw new System.Exception("Shader not found: " + shader);
            AssetDatabase.CreateAsset(new Material(s), path);
        }

        [MenuItem("Virtual Window/2. Build Windows program")]
        public static void Build()
        {
            CreateScene();
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Build");
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(folder, "VirtualWindow.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            Debug.Log($"BUILD RESULT: {report.summary.result}, errors: {report.summary.totalErrors}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
