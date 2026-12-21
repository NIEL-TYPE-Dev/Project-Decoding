using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PhantomThief
{
    public static class MuseumBuild
    {
        private const string ScenePath = "Assets/PhantomThief/Scenes/Museum.unity";
        private const string DataPath = "Assets/PhantomThief/Data/Stages-v0.22.json";

        public static void Development() => Build(true);
        public static void Windows() => Build(false);

        // Batch entry point without -quit. The driver exits after all requested rounds.
        public static void PlayMode()
        {
            var args = Environment.GetCommandLineArgs();
            if (!Application.isBatchMode || Array.IndexOf(args, "-museumTest") < 0)
                throw new InvalidOperationException("PlayMode requires -batchmode -museumTest.");
            OpenMuseum(Array.IndexOf(args, "-museumCases") >= 0);
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
        }

        private static void OpenMuseum(bool regression = false)
        {
            if (regression) RegressionTests.Run();
            else ModelTests.Run();
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 0 || scenes[0].path != ScenePath || !scenes[0].enabled)
                throw new InvalidOperationException("Museum must be the first enabled build scene.");
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var game = UnityEngine.Object.FindAnyObjectByType<MuseumGame>();
            if (!game || game.gameObject.scene != scene || !Camera.main ||
                new SerializedObject(game).FindProperty("stageData").objectReferenceValue != AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath))
                throw new InvalidOperationException("Museum or its stage data reference is missing.");
        }

        private static void Build(bool development)
        {
            OpenMuseum();
            string folder = $"Builds/v{PlayerSettings.bundleVersion}/" + (development ? "Test" : "Windows");
            Directory.CreateDirectory(folder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = folder + "/PhantomThief.exe",
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = development ? new[] { "MUSEUM_PLAYTEST" } : Array.Empty<string>(),
                options = development ? BuildOptions.Development : BuildOptions.None
            });
            var summary = report.summary;
            Debug.Log($"Museum build {summary.result} | {summary.totalErrors} errors | {summary.totalWarnings} warnings | {summary.totalTime}");
            if (summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed.");
        }
    }
}
