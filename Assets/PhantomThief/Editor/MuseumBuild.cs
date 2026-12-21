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
        private const string DataPath = "Assets/PhantomThief/Data/Stages-v0.13.json";

        public static void Development() => Build(true);
        public static void Windows() => Build(false);

        // Batch entry point without -quit. The test driver exits after all four routes.
        public static void PlayMode()
        {
            if (!Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), "-museumTest") < 0)
                throw new InvalidOperationException("PlayMode requires -batchmode -museumTest.");
            OpenMuseum();
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
        }

        private static void OpenMuseum()
        {
            ModelTests.Run();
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
