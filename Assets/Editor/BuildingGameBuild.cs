using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// WebGL 发布入口：配置静态网页友好的发布选项并构建到工作区的 Builds/WebGL。
/// 菜单：Tools / Building Game / Configure WebGL Settings 与 Build WebGL。
/// </summary>
public static class BuildingGameBuild
{
    private const string MainScenePath = "Assets/Scenes/MainScene.unity";
    private const string TemplateId = "PROJECT:BuildingGame";
    private const string TemplateIndexPath = "Assets/WebGLTemplates/BuildingGame/index.html";
    private const string OutputRelativePath = "Builds/WebGL";

    public static string OutputDirectory
    {
        get { return Path.GetFullPath(Path.Combine(ProjectRoot, OutputRelativePath)); }
    }

    private static string ProjectRoot
    {
        get { return Path.GetDirectoryName(Application.dataPath); }
    }

    [MenuItem("Tools/Building Game/Configure WebGL Settings")]
    public static void ConfigureWebGLSettings()
    {
        if (!File.Exists(Path.Combine(ProjectRoot, TemplateIndexPath)))
            throw new InvalidOperationException("缺少 WebGL 模板：" + TemplateIndexPath);

        // 静态托管尽量免配置：Gzip + JS 解压回退无需服务器设置 Content-Encoding。
        PlayerSettings.WebGL.compressionFormat = UnityEditor.WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.threadsSupport = false;
        PlayerSettings.WebGL.exceptionSupport = UnityEditor.WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.template = TemplateId;

        AssetDatabase.SaveAssets();
        Debug.Log("[BuildingGame] WebGL 发布设置已应用：Gzip + DecompressionFallback，DataCaching=true，Threads=false，模板=" + TemplateId);
    }

    [MenuItem("Tools/Building Game/Build WebGL")]
    public static void BuildWebGL()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先退出 Play Mode，再执行 WebGL 构建。");
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            throw new InvalidOperationException("Unity 正在编译或导入资源，请等待完成后再构建。");

        if (!File.Exists(Path.Combine(ProjectRoot, MainScenePath)))
            throw new InvalidOperationException("缺少主场景：" + MainScenePath);

        ConfigureWebGLSettings();
        EnsureMainSceneInBuild();

        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            throw new InvalidOperationException("当前 Unity 未安装 WebGL Build Support。请通过 Unity Hub 安装对应 2022.3.62f3c1 模块。");

        EditorSceneManager.SaveOpenScenes();

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
        {
            Debug.Log("[BuildingGame] 正在切换到 WebGL 构建目标，首次切换会触发重新导入和编译。");
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                throw new InvalidOperationException("无法切换当前构建目标到 WebGL。");
        }

        PrepareOutputDirectory();

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { MainScenePath },
            locationPathName = OutputDirectory,
            target = BuildTarget.WebGL,
            options = BuildOptions.StrictMode
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report == null || report.summary.result != BuildResult.Succeeded)
        {
            string reason = report == null ? "没有返回 BuildReport" : report.summary.result.ToString();
            throw new InvalidOperationException("WebGL 构建失败：" + reason + "。请查看 Unity Console 的完整错误。");
        }

        Debug.Log(string.Format(
            "[BuildingGame] WebGL 构建成功：{0}；总大小 {1:0.0} MB；耗时 {2:0.0} 秒；入口 {3}",
            report.summary.result, report.summary.totalSize / (1024f * 1024f),
            report.summary.totalTime.TotalSeconds, Path.Combine(OutputDirectory, "index.html")));
    }

    private static void EnsureMainSceneInBuild()
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (scenes[i].path == MainScenePath && scenes[i].enabled) return;
        }

        var updated = new System.Collections.Generic.List<EditorBuildSettingsScene>(scenes);
        updated.Add(new EditorBuildSettingsScene(MainScenePath, true));
        EditorBuildSettings.scenes = updated.ToArray();
    }

    private static void PrepareOutputDirectory()
    {
        string output = OutputDirectory;
        string root = Path.GetFullPath(ProjectRoot);
        if (!output.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("输出目录必须位于工程工作区内：" + output);

        if (Directory.Exists(output)) Directory.Delete(output, true);
        Directory.CreateDirectory(output);
    }
}

