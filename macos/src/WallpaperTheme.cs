using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia.Media;

namespace Orbit;

/// <summary>
/// "System / Wallpaper": follows macOS Appearance (Dark / Light) and System Settings Accent Colour,
/// or pywal (~/.cache/wal/colors.json) if installed. Updates live when System Settings change.
/// </summary>
public static class WallpaperTheme
{
    public static string PywalFile => Path.Combine(Xdg.Home, ".cache", "wal", "colors.json");

    /// <summary>Where the current colours came from, for the Settings card.</summary>
    public static string Source { get; private set; } = "";

    public static ThemeDef Build()
    {
        try { if (File.Exists(PywalFile)) return FromPywal(PywalFile); } catch { }
        try { return FromMacOS(); } catch { }
        Source = "macOS default accent";
        return Make("Your Mac's colours", Color.FromRgb(0x1E, 0x1E, 0x22), Color.FromRgb(0xF0, 0xF0, 0xF5),
            Color.FromRgb(0x0A, 0x84, 0xFF), Hue(Color.FromRgb(0x0A, 0x84, 0xFF), 40));
    }

    static ThemeDef FromPywal(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        var root = doc.RootElement;
        var special = root.GetProperty("special");
        var colors = root.GetProperty("colors");
        Color bg = Color.Parse(special.GetProperty("background").GetString()), fg = Color.Parse(special.GetProperty("foreground").GetString());
        var palette = Enumerable.Range(1, 6).Select(i => colors.TryGetProperty("color" + i, out var c) ? Color.Parse(c.GetString()) : fg).ToList();
        var ranked = palette.OrderByDescending(Saturation).ToList();
        Source = "pywal · " + file;
        return Make("Wallpaper colours (pywal)", bg, fg, ranked[0], ranked.Count > 1 ? ranked[1] : ranked[0]);
    }

    static ThemeDef FromMacOS()
    {
        bool dark = string.Equals(Defaults("AppleInterfaceStyle"), "Dark", StringComparison.OrdinalIgnoreCase);
        var accentCode = Defaults("AppleAccentColor");
        // macOS AppleAccentColor values: -1 Graphite, 0 Red, 1 Orange, 2 Yellow, 3 Green, 4 Blue, 5 Purple, 6 Pink
        var accent = accentCode switch
        {
            "-1" => Color.Parse("#8E8E93"),
            "0" => Color.Parse("#FF453A"),
            "1" => Color.Parse("#FF9F0A"),
            "2" => Color.Parse("#FFD60A"),
            "3" => Color.Parse("#30D158"),
            "5" => Color.Parse("#BF5AF2"),
            "6" => Color.Parse("#FF375F"),
            _ => dark ? Color.Parse("#0A84FF") : Color.Parse("#007AFF"),
        };
        var bg = dark ? Mix(Color.FromRgb(0x1E, 0x1E, 0x20), accent, 0.04) : Mix(Color.FromRgb(0xF6, 0xF6, 0xF8), accent, 0.03);
        var fg = dark ? Color.FromRgb(0xF2, 0xF2, 0xF7) : Color.FromRgb(0x1C, 0x1C, 0x1E);
        Source = "macOS accent colour" + (dark ? " · Dark mode" : " · Light mode");
        return Make("Your Mac's accent", bg, fg, accent, Hue(accent, 40));
    }

    static string Defaults(string key)
    {
        try
        {
            var psi = new ProcessStartInfo("/usr/bin/defaults") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            psi.ArgumentList.Add("read");
            psi.ArgumentList.Add("-g");
            psi.ArgumentList.Add(key);
            using var p = Process.Start(psi);
            var o = p!.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit(1500);
            return p.ExitCode == 0 && o.Length > 0 ? o : null;
        }
        catch { return null; }
    }

    static ThemeDef Make(string description, Color bg, Color fg, Color accent, Color second)
    {
        bool light = Luminance(bg) > 0.5;
        accent = Readable(accent, bg, light);
        second = Readable(second, bg, light);
        Color mantle = light ? Mix(bg, Colors.Black, 0.04) : Mix(bg, Colors.Black, 0.18);
        Color crust = light ? Mix(bg, Colors.Black, 0.08) : Mix(bg, Colors.Black, 0.32);
        return new ThemeDef(Themes.WallpaperName, description, light,
            Hex(bg), Hex(mantle), Hex(crust),
            Hex(Mix(bg, fg, 0.10)), Hex(Mix(bg, fg, 0.18)), Hex(Mix(bg, fg, 0.30)),
            Hex(fg), Hex(Mix(fg, bg, 0.32)), Hex(accent), Hex(second));
    }

    static FileSystemWatcher prefsWatcher, pywalWatcher;

    /// <summary>Watches macOS GlobalPreferences (Appearance / Accent) and pywal for live changes.</summary>
    public static void Watch(Action changed)
    {
        DateTime last = default;
        void Fire(object s, FileSystemEventArgs e)
        {
            if ((DateTime.UtcNow - last).TotalMilliseconds < 400) return;
            last = DateTime.UtcNow;
            changed();
        }
        FileSystemWatcher MakeWatcher(string dir, string filter)
        {
            if (!Directory.Exists(dir)) return null;
            var w = new FileSystemWatcher(dir, filter) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
            w.Changed += Fire;
            w.Created += Fire;
            w.Renamed += (s, e) => Fire(s, e);
            w.EnableRaisingEvents = true;
            return w;
        }
        try { prefsWatcher ??= MakeWatcher(Path.Combine(Xdg.Home, "Library", "Preferences"), ".GlobalPreferences.plist"); } catch { }
        try { pywalWatcher ??= MakeWatcher(Path.GetDirectoryName(PywalFile)!, "colors.json"); } catch { }
    }

    static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    static Color Mix(Color a, Color b, double t) => Themes.Mix(a, b, t);

    static double Luminance(Color c)
    {
        static double L(byte v) { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
    }

    static double Contrast(Color a, Color b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    static Color Readable(Color c, Color bg, bool light)
    {
        for (int i = 0; i < 12 && Contrast(c, bg) < 4.0; i++)
            c = Mix(c, light ? Colors.Black : Colors.White, 0.12);
        return c;
    }

    static double Saturation(Color c)
    {
        double max = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0, min = Math.Min(c.R, Math.Min(c.G, c.B)) / 255.0;
        double l = (max + min) / 2;
        return max == min ? 0 : (max - min) / (1 - Math.Abs(2 * l - 1)) * (l > 0.12 && l < 0.92 ? 1 : 0.3);
    }

    static Color Hue(Color c, double degrees)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        double h = d == 0 ? 0 : max == r ? 60 * (((g - b) / d) % 6) : max == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
        double l = (max + min) / 2, s = d == 0 ? 0 : d / (1 - Math.Abs(2 * l - 1));
        h = ((h + degrees) % 360 + 360) % 360;
        double C = (1 - Math.Abs(2 * l - 1)) * s, X = C * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - C / 2;
        var (r1, g1, b1) = h < 60 ? (C, X, 0.0) : h < 120 ? (X, C, 0.0) : h < 180 ? (0.0, C, X) : h < 240 ? (0.0, X, C) : h < 300 ? (X, 0.0, C) : (C, 0.0, X);
        return Color.FromRgb((byte)Math.Round((r1 + m) * 255), (byte)Math.Round((g1 + m) * 255), (byte)Math.Round((b1 + m) * 255));
    }
}
