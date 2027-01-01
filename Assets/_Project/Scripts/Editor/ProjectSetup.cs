using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace ZapFlow.Editor;

public static class ProjectSetup
{
    public const string Title = "Zap Flow Visualizer";

    public static void Apply()
    {
        PlayerSettings.companyName = "ZapFlowVisualizer";
        PlayerSettings.productName = Title;
        PlayerSettings.bundleVersion = "0.1.0";
        PlayerSettings.runInBackground = true;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.WebGL, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.WebGL, ApiCompatibilityLevel.NET_Standard);
        // リフレクションを使うライブラリ（VContainer / MessagePipe）が削られないようにする
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Minimal);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        // GitHub Pages 向け。圧縮は Pages に任せ、更新の直後に新旧のファイルが混ざらないよう名前にハッシュを付ける
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.WebGL.nameFilesAsHashes = true;
        PlayerSettings.WebGL.threadsSupport = false;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.template = "PROJECT:ZapFlow";
        AssetDatabase.SaveAssets();
    }
}
