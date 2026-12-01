using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 过场生成器版本变化后自动重建，避免每次手动点击菜单。
/// 使用源码时间戳作为版本，生成资源导致的普通刷新不会重复触发。
/// </summary>
[InitializeOnLoad]
public static class IntroAutoBuild
{
    const string Source = "Assets/Editor/IntroCutsceneBuilder.cs";
    const string VersionFile = "Library/intro_autobuild.version";

    static IntroAutoBuild()
    {
        EditorApplication.delayCall += TryBuild;
    }

    static void TryBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(Source)) return;

        string version = File.GetLastWriteTimeUtc(Source).Ticks.ToString();
        if (File.Exists(VersionFile) && File.ReadAllText(VersionFile) == version) return;

        // 先写版本，构建失败也不会在每次刷新时无限重试；查看日志后修改源码可再次触发。
        File.WriteAllText(VersionFile, version);
        Debug.Log("[IntroAutoBuild] 检测到过场生成器更新，自动重建……");
        IntroCutsceneBuilder.Build();
    }
}
