using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Debug = UnityEngine.Debug;

public static class BuildScript
{
    private const string BuildInfoPath = "Assets/Resources/build_info.txt";
    private const int GitHashLength = 12;
    private const string TapFunTitle = "FLIP OVER";

    [MenuItem("Build/Build Windows", false, 101)]
    public static void BuildWindows()
    {
        Build(BuildTarget.StandaloneWindows64);
    }

    [MenuItem("Build/Build TapFun", false, 102)]
    public static void BuildTapFun() => Build(BuildTarget.StandaloneWindows64, tapFun: true);

    [MenuItem("Build/Build macOS", false, 201)]
    public static void BuildMacOS()
    {
        Build(BuildTarget.StandaloneOSX);
    }

    [MenuItem("Build/Android/Test APK", false, 301)]
    public static void BuildAndroidApk() => BuildAndroid(false);

    [MenuItem("Build/Android/Release AAB", false, 302)]
    public static void BuildAndroidBundle() => BuildAndroid(true);

    [MenuItem("Build/iOS/Xcode Project", false, 401)]
    public static void BuildIOS() => Build(BuildTarget.iOS);

    private static void BuildAndroid(bool bundle)
    {
        var previousBundle = EditorUserBuildSettings.buildAppBundle;
        var previousExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
        var customSigning = PlayerSettings.Android.useCustomKeystore;
        var previousKeystore = PlayerSettings.Android.keystoreName;
        var previousAlias = PlayerSettings.Android.keyaliasName;
        var storePassword = PlayerSettings.Android.keystorePass;
        var aliasPassword = PlayerSettings.Android.keyaliasPass;
        try
        {
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            EditorUserBuildSettings.buildAppBundle = bundle;
            PlayerSettings.Android.useCustomKeystore = bundle;
            if (bundle)
                ConfigureUploadKey();

            Build(BuildTarget.Android);
        }
        finally
        {
            EditorUserBuildSettings.buildAppBundle = previousBundle;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = previousExport;
            PlayerSettings.Android.useCustomKeystore = customSigning;
            PlayerSettings.Android.keystoreName = previousKeystore;
            PlayerSettings.Android.keyaliasName = previousAlias;
            PlayerSettings.Android.keystorePass = storePassword;
            PlayerSettings.Android.keyaliasPass = aliasPassword;
        }
    }

    private static void ConfigureUploadKey()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var directory = Path.Combine(home, ".android", "Nitromite");
        PlayerSettings.Android.keystoreName = Path.Combine(directory, "flipover.keystore");
        PlayerSettings.Android.keyaliasName = "flipover";

#if UNITY_EDITOR_WIN
        if (File.Exists(Path.Combine(directory, "flipover.dpapi")))
        {
            // Read only through a private pipe. Never put the password in arguments or logs.
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                Arguments = "-NoProfile -NonInteractive -Command \"$ErrorActionPreference='Stop'; " +
                            "$s=Get-Content -LiteralPath (Join-Path $HOME '.android/Nitromite/flipover.dpapi') | ConvertTo-SecureString; " +
                            "[Console]::Write([Net.NetworkCredential]::new('', $s).Password)\"",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            var password = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
                throw new InvalidOperationException("Windows could not unlock the FLIP OVER upload key.");

            PlayerSettings.Android.keystorePass = password;
            PlayerSettings.Android.keyaliasPass = password;
            return;
        }
#endif
        if (UnityEngine.Application.isBatchMode)
        {
            PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASS");
            PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("ANDROID_KEYALIAS_PASS");
        }
    }

    private static void Build(BuildTarget buildTarget, bool tapFun = false)
    {
        var gitHash = GetGitHash();
        var buildPath = GetBuildPath(buildTarget, gitHash, tapFun);

        var fullBuildPath = Path.IsPathRooted(buildPath) ? buildPath : Path.Combine(ProjectPath, buildPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullBuildPath));

        var scenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .ToArray();

        var targetGroup = BuildPipeline.GetBuildTargetGroup(buildTarget);
        var namedTarget = NamedBuildTarget.FromBuildTargetGroup(targetGroup);
        var previousBackend = PlayerSettings.GetScriptingBackend(namedTarget);
        var originalInfo = File.ReadAllBytes(BuildInfoPath);
        BuildReport report;
        try
        {
            PlayerSettings.SetScriptingBackend(namedTarget, ScriptingImplementation.IL2CPP);
            File.WriteAllText(BuildInfoPath, gitHash);
            AssetDatabase.ImportAsset(BuildInfoPath);
            BuildPlayerOptions options = default;
            options.scenes = scenes;
            options.locationPathName = fullBuildPath;
            options.target = buildTarget;
            options.targetGroup = targetGroup;
            if (tapFun)
                options.extraScriptingDefines = new[] { "TAPFUN", "DISABLESTEAMWORKS" };
            report = BuildPipeline.BuildPlayer(options);
        }
        finally
        {
            PlayerSettings.SetScriptingBackend(namedTarget, previousBackend);
            File.WriteAllBytes(BuildInfoPath, originalInfo);
            AssetDatabase.ImportAsset(BuildInfoPath);
            // A failed batch build can exit before Unity flushes the restored settings.
            if (UnityEngine.Application.isBatchMode && previousBackend != ScriptingImplementation.IL2CPP)
                AssetDatabase.SaveAssets();
        }
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new Exception($"Build failed: {report.summary.result}");
        }

        if (buildTarget == BuildTarget.StandaloneWindows || buildTarget == BuildTarget.StandaloneWindows64)
        {
            CreateWindowsZip(report.summary.outputPath, tapFun);
        }
        else if (buildTarget == BuildTarget.StandaloneOSX)
        {
            CreateMacOSZip(report.summary.outputPath);
        }

        if (!UnityEngine.Application.isBatchMode)
            OpenBuildFolder(buildTarget, report.summary.outputPath);
        Debug.Log($"Build Succeeded: {report.summary.outputPath}");
    }

    private static string ProjectPath => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));

    private static string GetGitHash()
    {
        var process = Process.Start(new ProcessStartInfo
        {
            FileName = "git",
            Arguments = $"rev-parse --short={GitHashLength} HEAD",
            WorkingDirectory = ProjectPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        });

        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            throw new Exception(error.Trim());
        }

        return output.Trim();
    }

    private static string GetBuildPath(BuildTarget buildTarget, string gitHash, bool tapFun)
    {
        var args = Environment.GetCommandLineArgs();
        var buildPathIndex = Array.IndexOf(args, "-buildPath");
        if (tapFun)
        {
            var outputRoot = buildPathIndex >= 0 ? args[buildPathIndex + 1] : "Builds/TapFun";
            var package = $"{TapFunTitle}_TapFun_{DateTime.Now:yyyyMMdd}_{PlayerSettings.bundleVersion}_{gitHash}";
            return Path.Combine(outputRoot, package, TapFunTitle, $"{TapFunTitle}.exe");
        }

        if (buildPathIndex >= 0)
        {
            return args[buildPathIndex + 1];
        }

        var projectName = PlayerSettings.productName;
        var folderName = $"{projectName}_{DateTime.Now:yyyyMMdd}_{PlayerSettings.bundleVersion}_{gitHash}";
        return buildTarget switch
        {
            BuildTarget.Android => $"Builds/Android/{folderName}/{projectName}." +
                                   (EditorUserBuildSettings.buildAppBundle ? "aab" : "apk"),
            BuildTarget.iOS => $"Builds/iOS/{folderName}/Xcode",
            BuildTarget.StandaloneOSX => $"Builds/macOS/{folderName}/{projectName}.app",
            BuildTarget.StandaloneWindows => $"Builds/Windows/{folderName}/{projectName}.exe",
            BuildTarget.StandaloneWindows64 => $"Builds/Windows/{folderName}/{projectName}.exe",
            BuildTarget.WebGL => $"Builds/WebGL/{folderName}",
            _ => $"Builds/{buildTarget}/{folderName}/{projectName}",
        };
    }

    private static void CreateMacOSZip(string appPath)
    {
        if (UnityEngine.Application.platform != UnityEngine.RuntimePlatform.OSXEditor)
        {
            throw new PlatformNotSupportedException("Creating a macOS distribution ZIP requires macOS and ditto.");
        }

        var buildFolderPath = Path.GetDirectoryName(appPath);
        var zipPath = $"{buildFolderPath}.zip";

        if (File.Exists(zipPath))
        {
            File.Delete(zipPath);
        }

        var process = Process.Start(new ProcessStartInfo
        {
            FileName = "/usr/bin/ditto",
            Arguments = $"--norsrc -c -k --keepParent {QuoteArgument(appPath)} {QuoteArgument(zipPath)}",
            WorkingDirectory = buildFolderPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        });

        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            throw new Exception($"Failed to create macOS ZIP: {error.Trim()}");
        }

        Debug.Log($"macOS ZIP created: {zipPath}\n{output.Trim()}");
    }

    private static void CreateWindowsZip(string exePath, bool tapFun)
    {
        var buildFolderPath = Path.GetDirectoryName(exePath);
        var zipPath = tapFun ? $"{Path.GetDirectoryName(buildFolderPath)}.zip" : $"{buildFolderPath}.zip";

        if (File.Exists(zipPath))
        {
            File.Delete(zipPath);
        }

        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            foreach (var file in Directory.EnumerateFiles(buildFolderPath, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(buildFolderPath, file).Replace('\\', '/');
                if (relative.Contains("DoNotShip/") ||
                    relative.Contains("_BackUpThisFolder_ButDontShipItWithYourGame/") ||
                    (tapFun && Path.GetFileName(file) == "steam_api64.dll"))
                    continue;

                var entry = tapFun ? $"{TapFunTitle}/{relative}" : relative;
                archive.CreateEntryFromFile(file, entry, CompressionLevel.Optimal);
            }
        }

        Debug.Log($"Windows ZIP created: {zipPath}");
    }

    private static string QuoteArgument(string value)
    {
        return $"\"{value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";
    }

    private static void OpenBuildFolder(BuildTarget buildTarget, string outputPath)
    {
        var buildFolderPath = buildTarget == BuildTarget.WebGL ? outputPath : Path.GetDirectoryName(outputPath);
        EditorUtility.RevealInFinder(buildFolderPath);
    }
}
