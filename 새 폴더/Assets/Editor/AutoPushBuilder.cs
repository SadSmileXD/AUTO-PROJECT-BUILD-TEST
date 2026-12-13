using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

[InitializeOnLoad]
public static class AutoPushBuilder
{
    // 프로젝트 루트 경로에 생성될 트리거 파일명
    private static readonly string TriggerFilePath = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "auto_build.trigger");

    static AutoPushBuilder()
    {
        EditorApplication.update += CheckTriggerFile;
    }

    // 에디터가 열려 있을 때 트리거 파일 감지
    private static void CheckTriggerFile()
    {
        if (!File.Exists(TriggerFilePath)) return;

        try
        {
            File.Delete(TriggerFilePath);
            Debug.Log("[AutoPushBuilder] Git Push 감지 - 에디터 내부 자동 빌드를 시작합니다.");
            ExecuteBuild();
        }
        catch (Exception e)
        {
            Debug.LogError($"[AutoPushBuilder] 트리거 처리 실패: {e.Message}");
        }
    }

    // CLI 배치 모드 및 에디터 내부 공통 빌드 진입점
    public static void ExecuteBuild()
    {
        string version = IncrementPatchVersion();
        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmm");
        string outputRoot = Path.Combine(Directory.GetCurrentDirectory(), "Builds");
        string folderName = $"{Application.productName}_v{version}_{timestamp}";
        string buildFolder = Path.Combine(outputRoot, folderName);

        if (!Directory.Exists(buildFolder))
            Directory.CreateDirectory(buildFolder);

        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            Debug.LogError("[AutoPushBuilder] Build Settings에 활성화된 씬이 없습니다.");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }

        string exePath = Path.Combine(buildFolder, $"{Application.productName}.exe");

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);

        if (report.summary.result == BuildResult.Succeeded)
        {
            string zipPath = $"{buildFolder}.zip";
            if (File.Exists(zipPath)) File.Delete(zipPath);
            ZipFile.CreateFromDirectory(buildFolder, zipPath);

            Debug.Log($"[AutoPushBuilder] 자동 빌드 및 압축 완료: {zipPath}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        else
        {
            Debug.LogError($"[AutoPushBuilder] 빌드 실패: {report.summary.result}");
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    private static string IncrementPatchVersion()
    {
        string[] parts = PlayerSettings.bundleVersion.Split('.');
        if (parts.Length >= 3 && int.TryParse(parts[2], out int patch))
        {
            parts[2] = (patch + 1).ToString();
            PlayerSettings.bundleVersion = string.Join(".", parts);
        }
        else
        {
            PlayerSettings.bundleVersion = "0.1.0";
        }
        AssetDatabase.SaveAssets();
        return PlayerSettings.bundleVersion;
    }
}