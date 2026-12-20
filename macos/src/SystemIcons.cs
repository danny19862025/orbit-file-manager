using System.Collections.Generic;

namespace Orbit;

/// <summary>macOS stub for Freedesktop system icon lookup (Orbit uses its bundled Material / Papirus / Adwaita icon packs on macOS).</summary>
public static class SystemIcons
{
    public static string ThemeName => "macOS";

    public static string ConfiguredTheme() => "macOS";

    public static string Lookup(IEnumerable<string> names, int px) => null;
}
