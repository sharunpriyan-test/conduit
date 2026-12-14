using System;
using System.IO;
using HolidayMaintenance;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

internal static class VentBuild
{
    private const string ScenePath = "Assets/TheVent/HolidayCallout.unity";
    private const string NoticesPath = "Assets/TheVent/Resources/Vent/Notices";

    [MenuItem("conduit/Build Windows x64")]
    internal static void BuildWindows()
    {
        Prepare();
        string[] args = Environment.GetCommandLineArgs();
        int outputFlag = Array.IndexOf(args, "-ventOutput");
        string output = outputFlag >= 0 && outputFlag + 1 < args.Length
            ? args[outputFlag + 1]
            : Path.GetFullPath("Releases/Windows/conduit.exe");
        string buildFolder = Path.GetDirectoryName(Path.GetFullPath(output));
        Directory.CreateDirectory(buildFolder);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.StrictMode
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Windows build failed: " + report.summary.result);
        File.WriteAllText(Path.Combine(buildFolder, "Fresh Playtest.cmd"),
            "@echo off\r\nstart \"\" \"%~dp0" + Path.GetFileName(output) + "\" -vent-playtest\r\n");
        File.Copy("README.txt", Path.Combine(buildFolder, "Read Me.txt"), overwrite: true);
        string notices = Path.Combine(buildFolder, "Third Party Notices");
        Directory.CreateDirectory(notices);
        foreach (string notice in Directory.EnumerateFiles(NoticesPath, "*.txt"))
            File.Copy(notice, Path.Combine(notices, Path.GetFileName(notice)), overwrite: true);
        Debug.Log($"VENT BUILD | {report.summary.totalSize:N0} bytes | {output}");
    }

    [MenuItem("conduit/Prepare Project")]
    internal static void Prepare()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("conduit", typeof(VentGame));
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.companyName = "conduit";
        PlayerSettings.productName = "conduit";
        PlayerSettings.bundleVersion = "0.2.13";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Standalone, ManagedStrippingLevel.Low);

        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        SerializedProperty shaders = settings.FindProperty("m_AlwaysIncludedShaders");
        Shader standard = Shader.Find("Standard");
        bool exists = false;
        for (int i = 0; i < shaders.arraySize; i++)
            exists |= shaders.GetArrayElementAtIndex(i).objectReferenceValue == standard;
        if (!exists)
        {
            shaders.InsertArrayElementAtIndex(shaders.arraySize);
            shaders.GetArrayElementAtIndex(shaders.arraySize - 1).objectReferenceValue = standard;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
        AssetDatabase.SaveAssets();
    }
}
