using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Orbit;

/// <summary>All settings, in the same JSON format as the Windows and Linux apps: ~/Library/Application Support/Orbit/settings.json.</summary>
public sealed class AppSettings
{
    public static AppSettings Current { get; private set; } = new();

    public static string Dir => Path.Combine(Xdg.Config, "Orbit");
    static string FilePath => Path.Combine(Dir, "settings.json");

    public List<string> Bookmarks { get; set; } = new();
    public List<string> Recent { get; set; } = new();
    public Dictionary<string, List<string>> Tags { get; set; } = new(StringComparer.Ordinal);
    public List<string> Dropzone { get; set; } = new();
    public List<string> OpenTabs { get; set; } = new();
    public int ActiveTab { get; set; }
    public bool ShowHidden { get; set; }
    public string ViewMode { get; set; } = "grid";
    public string SortBy { get; set; } = "name";
    public bool SortDesc { get; set; }
    public double Width { get; set; } = 1240;
    public double Height { get; set; } = 800;
    public double? Left { get; set; }
    public double? Top { get; set; }
    public bool Maximized { get; set; }
    public double SidebarWidth { get; set; } = 250;
    public bool SidebarCollapsed { get; set; }
    public Dictionary<string, bool> Sections { get; set; } = new();
    public string Theme { get; set; } = "Catppuccin Mocha";
    public bool Translucent { get; set; }
    /// <summary>How see-through the window is when Translucent is on, 5–90 %.</summary>
    public int Transparency { get; set; } = 15;
    public bool RestoreTabs { get; set; } = true;
    public string SplitPath { get; set; }
    public double SplitWidth { get; set; } = 460;
    public List<string> CustomPlaces { get; set; } = new();
    public List<string> HiddenSections { get; set; } = new();
    public Dictionary<string, string> Keymap { get; set; } = new();
    public string IconPack { get; set; } = Orbit.IconPack.Material;
    public string CustomIconTheme { get; set; }
    public bool PackThumbnails { get; set; } = true;
    public List<ServerEntry> Servers { get; set; } = new();
    /// <summary>SSH host keys the user has accepted: "[host]:port" → "type SHA256:fingerprint".</summary>
    public Dictionary<string, string> KnownHosts { get; set; } = new();
    /// <summary>Details view column widths: name, date, type, size.</summary>
    public double[] Columns { get; set; }

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            Current = new AppSettings();
        }
        Current.Normalize();
    }

    void Normalize()
    {
        Bookmarks ??= new();
        Recent ??= new();
        Dropzone ??= new();
        OpenTabs ??= new();
        Sections ??= new();
        Servers ??= new();
        KnownHosts ??= new();
        CustomPlaces ??= new();
        HiddenSections ??= new();
        Keymap ??= new();
        Servers.RemoveAll(s => s == null || string.IsNullOrWhiteSpace(s.Host));
        foreach (var s in Servers) if (s.Protocol == "smb" && s.Port == 22) s.Protocol = "sftp";
        Theme = Orbit.Themes.Find(Theme).Name;
        Transparency = Math.Clamp(Transparency, 5, 90);
        if (Orbit.IconPack.Find(IconPack) == null) IconPack = Orbit.IconPack.Material;
        var tags = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        if (Tags != null)
            foreach (var kv in Tags)
                if (kv.Value != null && kv.Value.Count > 0) tags[kv.Key] = kv.Value;
        Tags = tags;
        if (ViewMode is not ("details" or "tree" or "columns")) ViewMode = "grid";
        if (SortBy is not ("name" or "date" or "size" or "type")) SortBy = "name";
        if (Width < 600 || double.IsNaN(Width)) Width = 1240;
        if (Height < 400 || double.IsNaN(Height)) Height = 800;
        if (SidebarWidth < 180 || SidebarWidth > 480 || double.IsNaN(SidebarWidth)) SidebarWidth = 250;
        if (Columns == null || Columns.Length != 4) Columns = new double[] { 400, 170, 170, 100 };
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, FilePath, true);
        }
        catch { }
    }

    public static void LogError(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.AppendAllText(Path.Combine(Dir, "error.log"), $"[{DateTime.Now:u}] {ex}\n\n");
        }
        catch { }
    }
}

/// <summary>macOS standard user directories (kept as Xdg so shared Avalonia code stays identical).</summary>
public static class Xdg
{
    public static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public static string Config => Path.Combine(Home, "Library", "Application Support");
    public static string Data => Path.Combine(Home, "Library", "Application Support");
    public static string Cache => Path.Combine(Home, "Library", "Caches");
    public static string Runtime => Path.Combine(Path.GetTempPath(), "orbit-" + Environment.UserName);
    public static string[] DataDirs => new[] { "/Library/Application Support", "/System/Library/Application Support" };

    /// <summary>Standard macOS user folders (Desktop, Documents, Downloads, Pictures, Music, Movies, Public).</summary>
    public static string UserDir(string key, string fallbackName) => key switch
    {
        "DESKTOP" => Path.Combine(Home, "Desktop"),
        "DOCUMENTS" => Path.Combine(Home, "Documents"),
        "DOWNLOAD" => Path.Combine(Home, "Downloads"),
        "MUSIC" => Path.Combine(Home, "Music"),
        "PICTURES" => Path.Combine(Home, "Pictures"),
        "VIDEOS" => Path.Combine(Home, "Movies"),
        "PUBLICSHARE" => Path.Combine(Home, "Public"),
        _ => Path.Combine(Home, fallbackName)
    };
}
