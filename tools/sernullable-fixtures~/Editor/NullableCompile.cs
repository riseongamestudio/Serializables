using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Player;

public static class NullableCompile {
    public static void Run() {
        foreach (var target in new[] { BuildTarget.Android, BuildTarget.iOS }) {
            var folder = Path.Combine(NullableCapture.Output, "Compile-" + target);
            Directory.CreateDirectory(folder);
            var result = PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings {
                target = target, group = BuildPipeline.GetBuildTargetGroup(target), extraScriptingDefines = new[] { "ODIN_INSPECTOR" }
            }, folder);
            if (!result.assemblies.Any(path => Path.GetFileName(path) is "RiseOn.Serializables.dll")) throw new Exception("Missing Serializables assembly for " + target);
            File.WriteAllLines(folder + "/assemblies.txt", result.assemblies);
        }
    }
}