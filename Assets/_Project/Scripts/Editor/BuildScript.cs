using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ZapFlow.Editor;

public static class BuildScript
{
    public const string Output = "Build/Web";

    [MenuItem("Tools/Zap Flow Visualizer/Web 版をビルド")]
    public static void BuildWeb()
    {
        ProjectSetup.Apply();
        if (Directory.Exists(Output)) Directory.Delete(Output, true); // 名前にハッシュが付くので、前の版が残らないようにする
        // 作った PC のフォルダ名が、配る物に残らないようにする
        var root = Path.GetFullPath(".");
        PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.WebGL, new[] { $"-pathmap:\"{root}\"=ZapFlow" });
        BuildReport report;
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { SceneBuilder.ScenePath }, locationPathName = Output, target = BuildTarget.WebGL });
        }
        finally { PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.WebGL, new string[0]); AssetDatabase.SaveAssets(); }
        Debug.Log($"[ZF] build {report.summary.result} {report.summary.totalSize / 1024 / 1024}MB {report.summary.totalTime.TotalSeconds:F0}s errors={report.summary.totalErrors}");
        if (report.summary.result is not BuildResult.Succeeded) throw new BuildFailedException("Web 版のビルドに失敗しました");
        CheckPrivate(root);
        File.Copy("THIRD-PARTY-NOTICES.txt", Path.Combine(Output, "THIRD-PARTY-NOTICES.txt"), true);
        Directory.CreateDirectory(Path.Combine(Output, "Licenses"));
        foreach (var file in Directory.GetFiles("Licenses")) File.Copy(file, Path.Combine(Output, "Licenses", Path.GetFileName(file)), true);
    }

    /// <summary>1回の起動で、シーンの生成からビルドまで行う。</summary>
    public static void SceneAndBuild() { SceneBuilder.Build(); BuildWeb(); }

    /// <summary>作った PC のフォルダ名が残っていたら、配布できないので失敗させる。</summary>
    static void CheckPrivate(string root)
    {
        foreach (var file in Directory.EnumerateFiles(Output, "*", SearchOption.AllDirectories))
        {
            var text = Encoding.GetEncoding("iso-8859-1").GetString(File.ReadAllBytes(file)); // 1バイトを1文字として見る
            foreach (var path in new[] { root, root.Replace('\\', '/') })
                if (Regex.IsMatch(text, Regex.Escape(path), RegexOptions.IgnoreCase)) throw new BuildFailedException($"作った PC のフォルダ名が残っています: {Path.GetFileName(file)}");
        }
    }
}
