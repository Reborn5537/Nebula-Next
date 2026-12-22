using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace NebulaInstaller;

//SteamのVDF(KeyValues)テキストを、元の書式を保ったまま読み書きするための最小限の解析器。
internal class VdfDocument
{
    public record Block(string Path, int Depth, int OpenBrace, int CloseBrace);
    public record Value(string Path, int Depth, int LineStart, int LineEnd, int ValueStart, int ValueEnd, string Text);

    public string Text { get; }
    public List<Block> Blocks { get; } = [];
    public List<Value> Values { get; } = [];

    public VdfDocument(string text)
    {
        Text = text;
        Parse();
    }

    static public string Escape(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"");
    static public string Unescape(string text) => Regex.Replace(text, @"\\(.)", m => m.Groups[1].Value switch { "n" => "\n", "t" => "\t", var c => c });

    private void Parse()
    {
        List<(string key, int open)> stack = [];
        string? pendingKey = null;
        int pendingKeyStart = 0;
        int i = 0;
        string CurrentPath() => string.Join("/", stack.Select(s => s.key));

        while (i < Text.Length)
        {
            char c = Text[i];
            if (c == '/' && i + 1 < Text.Length && Text[i + 1] == '/')
            {
                while (i < Text.Length && Text[i] != '\n') i++;
                continue;
            }
            if (c == '"')
            {
                int start = i + 1;
                int j = start;
                while (j < Text.Length && Text[j] != '"')
                {
                    if (Text[j] == '\\') j++;
                    j++;
                }
                string token = Unescape(Text.Substring(start, j - start));
                if (pendingKey == null)
                {
                    pendingKey = token;
                    pendingKeyStart = i;
                }
                else
                {
                    int lineStart = Text.LastIndexOf('\n', pendingKeyStart) + 1;
                    int lineEnd = Text.IndexOf('\n', j);
                    lineEnd = lineEnd < 0 ? Text.Length : lineEnd + 1;
                    Values.Add(new(CurrentPath() + "/" + pendingKey, stack.Count, lineStart, lineEnd, start, j, token));
                    pendingKey = null;
                }
                i = j + 1;
                continue;
            }
            if (c == '{')
            {
                stack.Add((pendingKey ?? "", i));
                pendingKey = null;
            }
            else if (c == '}')
            {
                if (stack.Count > 0)
                {
                    var path = CurrentPath();
                    var open = stack[^1].open;
                    stack.RemoveAt(stack.Count - 1);
                    Blocks.Add(new(path, stack.Count + 1, open, i));
                }
            }
            i++;
        }
    }

    public Block? FindBlock(string path) => Blocks.FirstOrDefault(b => b.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
    public Value? FindValue(string path) => Values.FirstOrDefault(v => v.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
    public IEnumerable<Block> ChildBlocks(string path) => Blocks.Where(b => b.Path.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase) && b.Path.IndexOf('/', path.Length + 1) < 0);

    static public string LastKey(string path) => path[(path.LastIndexOf('/') + 1)..];
}

static public class SteamHelper
{
    public const string AmongUsAppId = "945360";
    private const long SteamId64Base = 76561197960265728L;
    private const string AppBlockPath = "UserLocalConfigStore/Software/Valve/Steam/apps/" + AmongUsAppId;
    private const string LaunchOptionsPath = AppBlockPath + "/LaunchOptions";

    static public string? GetSteamDirectory()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (key?.GetValue("SteamPath") is string path && Directory.Exists(path)) return Path.GetFullPath(path);
        }
        catch { }
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
            if (key?.GetValue("InstallPath") is string path && Directory.Exists(path)) return Path.GetFullPath(path);
        }
        catch { }
        return null;
    }

    static private bool HasAmongUsExe(string? directory) => directory != null && File.Exists(Path.Combine(directory, "Among Us.exe"));

    //SteamのライブラリからAmong Usのインストール先を探します。
    static public string? FindAmongUsDirectory()
    {
        var steam = GetSteamDirectory();
        if (steam != null)
        {
            try
            {
                var librariesFile = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                List<string> libraries = [];
                if (File.Exists(librariesFile))
                {
                    var vdf = new VdfDocument(File.ReadAllText(librariesFile));
                    foreach (var library in vdf.ChildBlocks("libraryfolders"))
                    {
                        var path = vdf.FindValue(library.Path + "/path")?.Text;
                        if (path == null) continue;
                        if (vdf.FindValue(library.Path + "/apps/" + AmongUsAppId) != null) libraries.Insert(0, path);
                        else libraries.Add(path);
                    }
                }
                if (libraries.Count == 0) libraries.Add(steam);

                foreach (var library in libraries)
                {
                    var manifest = Path.Combine(library, "steamapps", "appmanifest_" + AmongUsAppId + ".acf");
                    if (!File.Exists(manifest)) continue;
                    var installDir = new VdfDocument(File.ReadAllText(manifest)).FindValue("AppState/installdir")?.Text;
                    if (installDir == null) continue;
                    var directory = Path.Combine(library, "steamapps", "common", installDir);
                    if (HasAmongUsExe(directory)) return directory;
                }
            }
            catch { }
        }

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App " + AmongUsAppId);
            if (key?.GetValue("InstallLocation") is string path && HasAmongUsExe(path)) return path;
        }
        catch { }

        return null;
    }

    //最後にログインしたSteamアカウントのlocalconfig.vdfを返します。
    static public string? GetMostRecentLocalConfigPath()
    {
        var steam = GetSteamDirectory();
        if (steam == null) return null;
        try
        {
            var loginUsers = Path.Combine(steam, "config", "loginusers.vdf");
            if (File.Exists(loginUsers))
            {
                var vdf = new VdfDocument(File.ReadAllText(loginUsers));
                foreach (var user in vdf.ChildBlocks("users"))
                {
                    if (vdf.FindValue(user.Path + "/MostRecent")?.Text != "1") continue;
                    if (!long.TryParse(VdfDocument.LastKey(user.Path), out var steamId64)) continue;
                    var path = GetLocalConfigPath(steam, (steamId64 - SteamId64Base).ToString());
                    if (File.Exists(path)) return path;
                }
            }
        }
        catch { }

        var all = GetAllLocalConfigPaths().ToArray();
        return all.Length == 1 ? all[0] : null;
    }

    static private string GetLocalConfigPath(string steam, string accountId) => Path.Combine(steam, "userdata", accountId, "config", "localconfig.vdf");

    static public IEnumerable<string> GetAllLocalConfigPaths()
    {
        var steam = GetSteamDirectory();
        if (steam == null) yield break;
        var userdata = Path.Combine(steam, "userdata");
        if (!Directory.Exists(userdata)) yield break;
        foreach (var directory in Directory.GetDirectories(userdata))
        {
            var path = Path.Combine(directory, "config", "localconfig.vdf");
            if (File.Exists(path)) yield return path;
        }
    }

    static public string? GetLaunchOptions(string localConfigPath)
    {
        try
        {
            return new VdfDocument(File.ReadAllText(localConfigPath)).FindValue(LaunchOptionsPath)?.Text;
        }
        catch
        {
            return null;
        }
    }

    //起動オプションを書き換えます。nullまたは空文字列を渡すと起動オプションを取り除きます。
    static public bool SetLaunchOptions(string localConfigPath, string? launchOptions)
    {
        try
        {
            var text = File.ReadAllText(localConfigPath);
            var vdf = new VdfDocument(text);
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            string Indent(int depth) => new('\t', depth);
            bool remove = string.IsNullOrEmpty(launchOptions);
            string escaped = VdfDocument.Escape(launchOptions ?? "");

            string? result = null;
            var current = vdf.FindValue(LaunchOptionsPath);
            if (current != null)
            {
                result = remove
                    ? text.Remove(current.LineStart, current.LineEnd - current.LineStart)
                    : text.Substring(0, current.ValueStart) + escaped + text.Substring(current.ValueEnd);
            }
            else if (remove)
            {
                return true;
            }
            else
            {
                var appBlock = vdf.FindBlock(AppBlockPath);
                if (appBlock != null)
                {
                    int insertAt = text.LastIndexOf('\n', appBlock.CloseBrace) + 1;
                    result = text.Insert(insertAt, Indent(appBlock.Depth) + "\"LaunchOptions\"\t\t\"" + escaped + "\"" + newline);
                }
                else
                {
                    var appsBlock = vdf.FindBlock(AppBlockPath[..AppBlockPath.LastIndexOf('/')]);
                    if (appsBlock == null) return false;
                    int insertAt = text.LastIndexOf('\n', appsBlock.CloseBrace) + 1;
                    int depth = appsBlock.Depth;
                    result = text.Insert(insertAt,
                        Indent(depth) + "\"" + AmongUsAppId + "\"" + newline +
                        Indent(depth) + "{" + newline +
                        Indent(depth + 1) + "\"LaunchOptions\"\t\t\"" + escaped + "\"" + newline +
                        Indent(depth) + "}" + newline);
                }
            }

            File.Copy(localConfigPath, localConfigPath + ".nos_backup", true);
            File.WriteAllText(localConfigPath, result, new UTF8Encoding(false));
            return true;
        }
        catch
        {
            return false;
        }
    }

    static private readonly Regex NoSLaunchOptionsRegex = new(@"^\s*""([^""]*Among Us\.exe)""\s+%command%\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);

    //このインストーラが設定した起動オプションであれば、元の起動オプションを取り出します。
    static public bool TryGetOriginalLaunchOptions(string? launchOptions, out string original)
    {
        original = "";
        if (launchOptions == null) return false;
        var match = NoSLaunchOptionsRegex.Match(launchOptions);
        if (!match.Success) return false;
        original = match.Groups[2].Value.Trim();
        return true;
    }

    //NoSを起動する起動オプションを作ります。元の起動オプションと組み合わせられない場合はnullを返します。
    static public string? BuildNoSLaunchOptions(string nosDirectory, string? currentLaunchOptions)
    {
        string original = currentLaunchOptions?.Trim() ?? "";
        if (TryGetOriginalLaunchOptions(original, out var restored)) original = restored;
        if (original.Contains("%command%", StringComparison.OrdinalIgnoreCase)) return null;

        string options = "\"" + Path.Combine(nosDirectory, "Among Us.exe") + "\" %command%";
        return original.Length > 0 ? options + " " + original : options;
    }

    //NoSを起動するよう設定されているlocalconfig.vdfを列挙します。
    static public IEnumerable<string> GetLocalConfigsLaunchingNoS() => GetAllLocalConfigPaths().Where(path => TryGetOriginalLaunchOptions(GetLaunchOptions(path), out _));

    static public bool IsSteamRunning()
    {
        var processes = Process.GetProcessesByName("steam");
        bool running = processes.Length > 0;
        foreach (var p in processes) p.Dispose();
        return running;
    }

    static private string? GetSteamExePath()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (key?.GetValue("SteamExe") is string exe && File.Exists(exe)) return Path.GetFullPath(exe);
        }
        catch { }
        var steam = GetSteamDirectory();
        if (steam == null) return null;
        var path = Path.Combine(steam, "steam.exe");
        return File.Exists(path) ? path : null;
    }

    //Steamを終了させ、終了を待ちます。終了できなかった場合はfalseを返します。
    static public async Task<bool> ShutdownSteam(TimeSpan timeout)
    {
        var exe = GetSteamExePath();
        if (exe == null) return false;
        try
        {
            Process.Start(new ProcessStartInfo(exe, "-shutdown") { UseShellExecute = false })?.Dispose();
        }
        catch
        {
            return false;
        }
        return await WaitForSteamExit(timeout);
    }

    static public async Task<bool> WaitForSteamExit(TimeSpan timeout)
    {
        var limit = DateTime.Now + timeout;
        while (DateTime.Now < limit)
        {
            if (!IsSteamRunning()) return true;
            await Task.Delay(500);
        }
        return !IsSteamRunning();
    }

    static public bool StartSteam()
    {
        var exe = GetSteamExePath();
        if (exe == null) return false;
        try
        {
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true })?.Dispose();
            return true;
        }
        catch
        {
            return false;
        }
    }

    static public void LaunchViaSteam(ulong gameId)
    {
        Process.Start(new ProcessStartInfo("steam://rungameid/" + gameId) { UseShellExecute = true })?.Dispose();
    }

    static public string? GetMostRecentUserConfigDirectory()
    {
        var path = GetMostRecentLocalConfigPath();
        return path == null ? null : Path.GetDirectoryName(path);
    }

    //NoSを起動するよう設定されている(以前の版で起動オプションを書き換えた場合を含む)アカウントがあればtrueを返します。
    static public bool AnyAccountLaunchesNoS() =>
        GetAllLocalConfigPaths().Any(path => SteamShortcuts.HasNoSShortcut(Path.GetDirectoryName(path)!) || TryGetOriginalLaunchOptions(GetLaunchOptions(path), out _));

    //全アカウントからNoSの登録を取り除きます。以前の版で書き換えた起動オプションも元に戻します。
    static public bool RevertAll()
    {
        bool succeeded = true;
        foreach (var config in GetAllLocalConfigPaths().ToArray())
        {
            succeeded &= SteamShortcuts.RemoveNoSShortcut(Path.GetDirectoryName(config)!);
            if (TryGetOriginalLaunchOptions(GetLaunchOptions(config), out var original)) succeeded &= SetLaunchOptions(config, original);
        }
        return succeeded;
    }
}
