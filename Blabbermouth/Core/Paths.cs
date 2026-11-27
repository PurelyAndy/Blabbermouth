using System;
using System.IO;

namespace Blabbermouth.Core;

public static class Paths
{
    public const string ApplicationName = "Blabbermouth";

    public static string RoamingDirectory => field ??= Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        ApplicationName);

    public static string LocalDirectory => field ??= Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        ApplicationName);

    public static string CacheDirectory => field ??= OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ApplicationName, "Cache")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ApplicationName, "Cache");

    public static string TempDirectory => field ??= Path.Combine(CacheDirectory, "Temp");

    public static string SettingsFile => Path.Combine(RoamingDirectory, "settings.csv");
    public static string DownloadedModelsDirectory => Path.Combine(LocalDirectory, "downloaded-models");
    public static string LogDirectory => Path.Combine(LocalDirectory, "logs");

    public static string UserProfileDirectory =>
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static string WindowsProgramFilesDirectory =>
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

    public static string VsCodeExtensionsDirectory =>
        Path.Combine(UserProfileDirectory, ".vscode", "extensions");

    public static string VsCodeInsidersExtensionsDirectory =>
        Path.Combine(UserProfileDirectory, ".vscode-insiders", "extensions");

    public static void EnsureDirectory(string directory)
    {
        Directory.CreateDirectory(directory);
    }
}

