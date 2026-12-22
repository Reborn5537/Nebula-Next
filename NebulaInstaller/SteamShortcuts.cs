using System.IO;
using System.Reflection;
using System.Text;

namespace NebulaInstaller;

//SteamのバイナリVDF。知らない型の値もそのまま書き戻せるよう、生のバイト列で保持する。
internal class BinaryVdfNode
{
    public const byte TypeMap = 0x00, TypeString = 0x01, TypeInt32 = 0x02, TypeFloat32 = 0x03, TypePointer = 0x04, TypeWideString = 0x05, TypeColor = 0x06, TypeUInt64 = 0x07, TypeEnd = 0x08, TypeInt64 = 0x0A;

    public byte Type;
    public string Key = "";
    public string? StringValue;
    public byte[]? RawValue;
    public List<BinaryVdfNode> Children = [];

    public BinaryVdfNode? Child(string key) => Children.FirstOrDefault(c => c.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
    public string? GetString(string key) => Child(key)?.StringValue;

    public void SetString(string key, string value)
    {
        var node = Child(key);
        if (node == null) Children.Add(node = new() { Key = key });
        node.Type = TypeString;
        node.StringValue = value;
        node.RawValue = null;
    }

    public void SetInt32(string key, int value)
    {
        var node = Child(key);
        if (node == null) Children.Add(node = new() { Key = key });
        node.Type = TypeInt32;
        node.RawValue = BitConverter.GetBytes(value);
        node.StringValue = null;
    }

    public void SetMap(string key)
    {
        if (Child(key) == null) Children.Add(new() { Key = key, Type = TypeMap });
    }

    static private string ReadCString(BinaryReader reader)
    {
        List<byte> bytes = [];
        byte b;
        while ((b = reader.ReadByte()) != 0) bytes.Add(b);
        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    static private void WriteCString(BinaryWriter writer, string text)
    {
        writer.Write(Encoding.UTF8.GetBytes(text));
        writer.Write((byte)0);
    }

    static private void ReadChildren(BinaryReader reader, BinaryVdfNode parent)
    {
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            byte type = reader.ReadByte();
            if (type == TypeEnd) return;
            var node = new BinaryVdfNode { Type = type, Key = ReadCString(reader) };
            switch (type)
            {
                case TypeMap: ReadChildren(reader, node); break;
                case TypeString: node.StringValue = ReadCString(reader); break;
                case TypeWideString:
                    {
                        List<byte> bytes = [];
                        while (true)
                        {
                            var pair = reader.ReadBytes(2);
                            bytes.AddRange(pair);
                            if (pair[0] == 0 && pair[1] == 0) break;
                        }
                        node.RawValue = bytes.ToArray();
                        break;
                    }
                case TypeInt32: case TypeFloat32: case TypePointer: case TypeColor: node.RawValue = reader.ReadBytes(4); break;
                case TypeUInt64: case TypeInt64: node.RawValue = reader.ReadBytes(8); break;
                default: throw new InvalidDataException("Unknown binary VDF type: " + type);
            }
            parent.Children.Add(node);
        }
    }

    static private void WriteChildren(BinaryWriter writer, BinaryVdfNode parent)
    {
        foreach (var node in parent.Children)
        {
            writer.Write(node.Type);
            WriteCString(writer, node.Key);
            if (node.Type == TypeMap) WriteChildren(writer, node);
            else if (node.Type == TypeString) WriteCString(writer, node.StringValue ?? "");
            else writer.Write(node.RawValue ?? []);
        }
        writer.Write(TypeEnd);
    }

    static public BinaryVdfNode Read(byte[] data)
    {
        var root = new BinaryVdfNode { Type = TypeMap };
        using var reader = new BinaryReader(new MemoryStream(data));
        ReadChildren(reader, root);
        return root;
    }

    public byte[] Write()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true)) WriteChildren(writer, this);
        return stream.ToArray();
    }
}

//Steamの「Steam以外のゲーム」としてNoSを登録します。
static public class SteamShortcuts
{
    public const string ShortcutName = "Among Us NoS";

    static private string ShortcutsPath(string userConfigDirectory) => Path.Combine(userConfigDirectory, "shortcuts.vdf");
    static private string GridDirectory(string userConfigDirectory) => Path.Combine(userConfigDirectory, "grid");

    static private readonly uint[] crcTable = Enumerable.Range(0, 256).Select(n =>
    {
        uint c = (uint)n;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    static private uint Crc32(string text)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (var b in Encoding.UTF8.GetBytes(text)) crc = crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    //Steamが従来から用いている、Steam以外のゲームのIDの求め方。
    static private uint CalcAppId(string exe, string name) => Crc32(exe + name) | 0x80000000u;

    static private BinaryVdfNode ReadShortcuts(string userConfigDirectory)
    {
        var path = ShortcutsPath(userConfigDirectory);
        BinaryVdfNode root = File.Exists(path) ? BinaryVdfNode.Read(File.ReadAllBytes(path)) : new() { Type = BinaryVdfNode.TypeMap };
        root.SetMap("shortcuts");
        return root;
    }

    static private void WriteShortcuts(string userConfigDirectory, BinaryVdfNode root)
    {
        var path = ShortcutsPath(userConfigDirectory);
        if (File.Exists(path)) File.Copy(path, path + ".nos_backup", true);
        File.WriteAllBytes(path, root.Write());
    }

    static private bool IsNoSShortcut(BinaryVdfNode shortcut) => shortcut.GetString("AppName") == ShortcutName;

    static private uint GetAppId(BinaryVdfNode shortcut)
    {
        var raw = shortcut.Child("appid")?.RawValue;
        if (raw != null && raw.Length == 4) return BitConverter.ToUInt32(raw);
        return CalcAppId(shortcut.GetString("Exe") ?? "", shortcut.GetString("AppName") ?? "");
    }

    static public bool HasNoSShortcut(string userConfigDirectory)
    {
        try
        {
            if (!File.Exists(ShortcutsPath(userConfigDirectory))) return false;
            return ReadShortcuts(userConfigDirectory).Child("shortcuts")!.Children.Any(IsNoSShortcut);
        }
        catch
        {
            return false;
        }
    }

    //NoSを登録し、Steamで起動するためのゲームIDを返します。失敗した場合はnullを返します。
    static public ulong? AddNoSShortcut(string userConfigDirectory, string nosDirectory)
    {
        try
        {
            var root = ReadShortcuts(userConfigDirectory);
            var shortcuts = root.Child("shortcuts")!;

            string exe = "\"" + Path.Combine(nosDirectory, "Among Us.exe") + "\"";
            string startDir = "\"" + nosDirectory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar + "\"";
            uint appId = CalcAppId(exe, ShortcutName);

            var shortcut = shortcuts.Children.FirstOrDefault(IsNoSShortcut);
            if (shortcut != null)
            {
                RemoveArtwork(userConfigDirectory, GetAppId(shortcut));
            }
            else
            {
                int index = 0;
                while (shortcuts.Child(index.ToString()) != null) index++;
                shortcuts.Children.Add(shortcut = new() { Type = BinaryVdfNode.TypeMap, Key = index.ToString() });
            }

            shortcut.SetInt32("appid", unchecked((int)appId));
            shortcut.SetString("AppName", ShortcutName);
            shortcut.SetString("Exe", exe);
            shortcut.SetString("StartDir", startDir);
            shortcut.SetString("icon", Path.Combine(nosDirectory, "Among Us.exe"));
            if (shortcut.Child("ShortcutPath") == null) shortcut.SetString("ShortcutPath", "");
            if (shortcut.Child("LaunchOptions") == null) shortcut.SetString("LaunchOptions", "");
            if (shortcut.Child("IsHidden") == null) shortcut.SetInt32("IsHidden", 0);
            if (shortcut.Child("AllowDesktopConfig") == null) shortcut.SetInt32("AllowDesktopConfig", 1);
            if (shortcut.Child("AllowOverlay") == null) shortcut.SetInt32("AllowOverlay", 1);
            if (shortcut.Child("OpenVR") == null) shortcut.SetInt32("OpenVR", 0);
            if (shortcut.Child("LastPlayTime") == null) shortcut.SetInt32("LastPlayTime", 0);
            shortcut.SetMap("tags");

            WriteShortcuts(userConfigDirectory, root);
            CopyArtwork(userConfigDirectory, appId);

            return ((ulong)appId << 32) | 0x02000000UL;
        }
        catch
        {
            return null;
        }
    }

    static public bool RemoveNoSShortcut(string userConfigDirectory)
    {
        try
        {
            if (!File.Exists(ShortcutsPath(userConfigDirectory))) return true;
            var root = ReadShortcuts(userConfigDirectory);
            var shortcuts = root.Child("shortcuts")!;
            var targets = shortcuts.Children.Where(IsNoSShortcut).ToArray();
            if (targets.Length == 0) return true;

            foreach (var target in targets)
            {
                RemoveArtwork(userConfigDirectory, GetAppId(target));
                shortcuts.Children.Remove(target);
            }
            //Steamは連番のキーを前提とするので振り直す。
            for (int i = 0; i < shortcuts.Children.Count; i++) shortcuts.Children[i].Key = i.ToString();

            WriteShortcuts(userConfigDirectory, root);
            return true;
        }
        catch
        {
            return false;
        }
    }

    static private readonly string[] ArtworkSuffixes = ["p", "", "_hero", "_logo"];
    static private readonly string[] ArtworkExtensions = [".jpg", ".png"];

    static private void RemoveArtwork(string userConfigDirectory, uint appId)
    {
        var grid = GridDirectory(userConfigDirectory);
        if (!Directory.Exists(grid)) return;
        foreach (var suffix in ArtworkSuffixes)
            foreach (var extension in ArtworkExtensions)
            {
                var path = Path.Combine(grid, appId + suffix + extension);
                if (File.Exists(path)) File.Delete(path);
            }
        var logoPosition = Path.Combine(grid, appId + ".json");
        if (File.Exists(logoPosition)) File.Delete(logoPosition);
    }

    //Steamが保持しているAmong Usの画像を探します。
    static private string? FindCachedArtwork(params string[] names)
    {
        var steam = SteamHelper.GetSteamDirectory();
        if (steam == null) return null;
        var cache = Path.Combine(steam, "appcache", "librarycache");
        var appCache = Path.Combine(cache, SteamHelper.AmongUsAppId);
        foreach (var name in names)
        {
            if (Directory.Exists(appCache))
            {
                var found = Directory.GetFiles(appCache, name, SearchOption.AllDirectories).FirstOrDefault();
                if (found != null) return found;
            }
            var flat = Path.Combine(cache, SteamHelper.AmongUsAppId + "_" + name);
            if (File.Exists(flat)) return flat;
        }
        return null;
    }

    //ロゴを背景の中央に置く。
    private const string LogoPositionJson = "{\"nVersion\":1,\"logoPosition\":{\"pinnedPosition\":\"CenterCenter\",\"nWidthPct\":52.9141,\"nHeightPct\":74.3750}}";

    static private void CopyArtwork(string userConfigDirectory, uint appId)
    {
        var grid = GridDirectory(userConfigDirectory);
        Directory.CreateDirectory(grid);

        void CopyCached(string suffix, params string[] names)
        {
            var source = FindCachedArtwork(names);
            if (source != null) File.Copy(source, Path.Combine(grid, appId + suffix + Path.GetExtension(source)), true);
        }

        CopyCached("p", "library_600x900_2x.jpg", "library_600x900.jpg");
        CopyCached("", "library_header_2x.jpg", "library_header.jpg", "header.jpg");
        CopyCached("_hero", "library_hero_2x.jpg", "library_hero.jpg");

        using var logo = Assembly.GetExecutingAssembly().GetManifestResourceStream("NebulaInstaller.Resources.SteamLogo.png");
        if (logo != null)
        {
            using var file = File.Create(Path.Combine(grid, appId + "_logo.png"));
            logo.CopyTo(file);
        }
        File.WriteAllText(Path.Combine(grid, appId + ".json"), LogoPositionJson);
    }
}
