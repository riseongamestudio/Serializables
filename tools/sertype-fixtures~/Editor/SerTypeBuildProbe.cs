using System;
using System.IO;
using System.Linq;
using RiseOn.Serializables;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Player;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
public static class SerTypeBuildProbe {
    private static string Output => Environment.GetEnvironmentVariable("SERTYPE_PROBE_OUTPUT") ?? throw new InvalidOperationException("Set SERTYPE_PROBE_OUTPUT.");
    public static void Setup() {
        EditorSettings.serializationMode = SerializationMode.ForceText;
        Directory.CreateDirectory("Assets/Resources");
        var asset = ScriptableObject.CreateInstance<SerTypeProbeAsset>();
        var assembly = AppDomain.CurrentDomain.GetAssemblies().Single(item => item.GetName().Name == "RiseOn.Serializables.ProbeTypes");
        asset.type = new SerType(assembly.GetType("RiseOn.Serializables.ProbeTypes.OnlyViaSerType", true));
        AssetDatabase.CreateAsset(asset, "Assets/Resources/SerTypeOnly.asset");
        var package = ScriptableObject.CreateInstance<SerTypeProbeAsset>();
        package.packageOnly = new SerType(assembly.GetType("RiseOn.Serializables.ProbeTypes.OnlyViaPackageAsset", true));
        AssetDatabase.CreateAsset(package, "Packages/com.riseon.serializables/PackageOnlyProbe.asset");
        AssetDatabase.SaveAssets();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var source = new GameObject("Base");
        var host = source.AddComponent<SerTypeProbeHost>();
        host.selected = asset.type;
        host.layered = JsonUtility.FromJson<SerType>("{\"localName\":\"OnlyViaLayeredOverride\",\"namespaceName\":\"OldNamespace\",\"assemblyName\":\"OldAssembly\"}");
        host.types.Add(asset.type);
        var prefab = PrefabUtility.SaveAsPrefabAsset(source, "Assets/Base.prefab");
        UnityEngine.Object.DestroyImmediate(source);
        var first = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        host = first.GetComponent<SerTypeProbeHost>();
        host.selected = new SerType(assembly.GetType("RiseOn.Serializables.ProbeTypes.OnlyViaPrefabOverride", true));
        host.layered = JsonUtility.FromJson<SerType>("{\"localName\":\"OnlyViaLayeredOverride\",\"namespaceName\":\"RiseOn.Serializables.ProbeTypes\",\"assemblyName\":\"OldAssembly\"}");
        PrefabUtility.RecordPrefabInstancePropertyModifications(host);
        prefab = PrefabUtility.SaveAsPrefabAsset(first, "Assets/First.prefab");
        UnityEngine.Object.DestroyImmediate(first);
        var second = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        host = second.GetComponent<SerTypeProbeHost>();
        host.layered = new SerType(assembly.GetType("RiseOn.Serializables.ProbeTypes.OnlyViaLayeredOverride", true));
        host.types[0] = new SerType(assembly.GetType("RiseOn.Serializables.ProbeTypes.OnlyViaListOverride", true));
        PrefabUtility.RecordPrefabInstancePropertyModifications(host);
        prefab = PrefabUtility.SaveAsPrefabAsset(second, "Assets/Second.prefab");
        UnityEngine.Object.DestroyImmediate(second);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        host = instance.GetComponent<SerTypeProbeHost>();
        host.selected = new SerType(assembly.GetType("RiseOn.Serializables.ProbeTypes.OnlyViaSceneOverride", true));
        PrefabUtility.RecordPrefabInstancePropertyModifications(host);
        EditorSceneManager.SaveScene(scene, "Assets/SerTypeProbe.unity");
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.riseon.sertypeprobe");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.High);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.Android.useCustomKeystore = false;
        PlayerSettings.stripEngineCode = true;
        AssetDatabase.Refresh();
        Debug.Log("SerType probe setup complete");
    }
    public static void Build() {
        EditorUserBuildSettings.buildAppBundle = false;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { "Assets/SerTypeProbe.unity" }, target = BuildTarget.Android,
            locationPathName = Path.Combine(Output, "SerTypeProbe.apk"), options = BuildOptions.None
        });
        File.WriteAllText(Path.Combine(Output, "build-result.txt"), $"{report.summary.result} errors={report.summary.totalErrors} warnings={report.summary.totalWarnings} size={report.summary.totalSize}");
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Android build failed");
    }
    public static void CompilePlayers() {
        foreach (var target in new[] { BuildTarget.Android, BuildTarget.iOS }) {
            var group = BuildPipeline.GetBuildTargetGroup(target);
            var folder = Path.Combine(Output, "Compile-" + target);
            Directory.CreateDirectory(folder);
            var result = PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings { target = target, group = group, extraScriptingDefines = new[] { "ODIN_INSPECTOR" } }, folder);
            if (!result.assemblies.Any(path => Path.GetFileName(path) == "RiseOn.Serializables.dll")) throw new Exception("Missing player assembly");
            File.WriteAllLines(Path.Combine(Output, "compile-" + target + ".txt"), result.assemblies);
        }
    }
}