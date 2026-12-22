using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace NebulaInstaller;

public enum GamePlatform
{
    Steam,
    Epic
}

static public class AUInstalling
{
    public static bool IsVanillaAmongUsDirectory(string path)
    {
        return !Directory.Exists(path + Path.DirectorySeparatorChar + "BepInEx");
    }

    public static bool CurrentDirectoryHasAmongUsExe()
    {
        return File.Exists("Among Us.exe");
    }
    public static string? GetAmongUsDirectoryPath(string? initialDirectory = null)
    {
        initialDirectory ??= SteamHelper.FindAmongUsDirectory() ?? FindEpicAmongUsDirectory() ?? Directory.GetCurrentDirectory();
        var dialog = new OpenFileDialog();
        dialog.Title = "Among Us.exeを選択してください。";
        dialog.Filter = "Game File|Among Us.exe";
        dialog.InitialDirectory = initialDirectory;
        if (dialog.ShowDialog() == true)
        {
            return Path.GetDirectoryName(dialog.FileName);
        }
        else
        {
            return null;
        }
    }
    public static string? GetCopyToDirectoryPath()
    {
        OpenFolderDialog dialog = new();
        dialog.Multiselect = false;
        dialog.Title = "NoSのインストール先を選択してください。";
        if (dialog.ShowDialog() == true)
        {
            return dialog.FolderName;
        }
        else
        {
            return null;
        }
    }

    //Epic Games Launcherのインストール情報からAmong Usのインストール先を探します。
    public static string? FindEpicAmongUsDirectory()
    {
        List<string> manifestDirectories = [];
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Epic Games\EpicGamesLauncher");
            if (key?.GetValue("AppDataPath") is string appData) manifestDirectories.Add(Path.Combine(appData, "Manifests"));
        }
        catch { }
        manifestDirectories.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests"));

        foreach (var directory in manifestDirectories.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(directory)) continue;
            foreach (var file in Directory.GetFiles(directory, "*.item"))
            {
                try
                {
                    using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
                    var root = json.RootElement;
                    if (!root.TryGetProperty("DisplayName", out var name) || name.GetString() != "Among Us") continue;
                    if (!root.TryGetProperty("InstallLocation", out var location)) continue;
                    var path = location.GetString();
                    if (path != null && File.Exists(Path.Combine(path, "Among Us.exe"))) return Path.GetFullPath(path);
                }
                catch { }
            }
        }
        return null;
    }

    //見つかったAmong Usを列挙します。
    public static IEnumerable<(string path, GamePlatform platform)> FindAmongUs()
    {
        var steam = SteamHelper.FindAmongUsDirectory();
        if (steam != null) yield return (steam, GamePlatform.Steam);
        var epic = FindEpicAmongUsDirectory();
        if (epic != null) yield return (epic, GamePlatform.Epic);
    }

    public static GamePlatform GuessPlatform(string vanillaDirectoryPath)
    {
        if (Directory.Exists(vanillaDirectoryPath + Path.DirectorySeparatorChar + ".egstore"))
            return GamePlatform.Epic;
        if (vanillaDirectoryPath.Contains("Epic Games", StringComparison.OrdinalIgnoreCase))
            return GamePlatform.Epic;
        if (vanillaDirectoryPath.Contains("steamapps", StringComparison.OrdinalIgnoreCase))
            return GamePlatform.Steam;

        return GamePlatform.Steam;
    }

    public static string? GetModDirectoryPathFromVanilla(string vanillaDirectoryPath)
    {
        var parent = Directory.GetParent(vanillaDirectoryPath)?.FullName;
        if (parent == null) return null;

        string path = parent + Path.DirectorySeparatorChar + "Among Us NoS";
        if (!Directory.Exists(path)) return path;
        int num = 2;
        while(Directory.Exists(path + " " + num))
        {
            num++;
        }
        return path + " " + num;
    }

    public record InstallProgress(string Phase, string FileName, long DoneBytes, long TotalBytes);

    static public async Task CoInstall(string vanillaDirectoryPath, string installToDirectoryPath, GamePlatform platform, IProgress<InstallProgress> progress)
    {
        string zipResourceName = "NebulaInstaller.Resources.Nebula.zip";

        await Task.Run(() =>
        {
            var vanillaFiles = Directory.GetFiles(vanillaDirectoryPath, "*", SearchOption.AllDirectories);
            using var archive = new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream(zipResourceName)!);
            long total = vanillaFiles.Sum(f => new FileInfo(f).Length) + archive.Entries.Sum(e => e.Length);
            long done = 0;

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            string phase = "";
            string fileName = "";
            void Report(bool force = false)
            {
                if (!force && stopwatch.ElapsedMilliseconds < 50) return;
                stopwatch.Restart();
                progress.Report(new(phase, fileName, done, total));
            }

            byte[] buffer = new byte[1 << 20];
            void CopyStream(Stream from, Stream to)
            {
                int read;
                while ((read = from.Read(buffer, 0, buffer.Length)) > 0)
                {
                    to.Write(buffer, 0, read);
                    done += read;
                    Report();
                }
            }

            phase = "Among Usをコピーしています";
            Directory.CreateDirectory(installToDirectoryPath);
            foreach (var file in vanillaFiles)
            {
                var relative = Path.GetRelativePath(vanillaDirectoryPath, file);
                fileName = relative;
                Report(true);
                var destination = Path.Combine(installToDirectoryPath, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                using var from = File.OpenRead(file);
                using var to = File.Create(destination);
                CopyStream(from, to);
            }

            phase = "Nebula on the Shipを展開しています";
            var root = Path.GetFullPath(installToDirectoryPath + Path.DirectorySeparatorChar);
            foreach (var entry in archive.Entries)
            {
                var destination = Path.GetFullPath(Path.Combine(root, entry.FullName));
                if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
                {
                    Directory.CreateDirectory(destination);
                    continue;
                }
                fileName = entry.FullName;
                Report(true);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                using var from = entry.Open();
                using var to = File.Create(destination);
                CopyStream(from, to);
            }

            phase = "完了しました";
            fileName = "";
            Report(true);
        });
    }
}
