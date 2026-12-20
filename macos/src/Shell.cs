using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace Orbit;

/// <summary>Opening things the macOS way: open(1), Finder reveal/Get Info, Terminal/iTerm2/Ghostty, and .app bundles.</summary>
public static class Shell
{
    public static void Open(string path)
    {
        if (Try("/usr/bin/open", path)) return;
        throw new InvalidOperationException("No app is set up to open this kind of file. Use Open with…");
    }

    static bool Try(string exe, params string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(exe) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (var a in args) psi.ArgumentList.Add(a);
            var p = Process.Start(psi);
            if (p == null) return false;
            p.StandardOutput.ReadToEndAsync();
            p.StandardError.ReadToEndAsync();
            return true;
        }
        catch { return false; }
    }

    /// <summary>Reveal the item in Finder (open -R).</summary>
    public static void ShowInFileManager(string path) => Try("/usr/bin/open", "-R", path);

    /// <summary>Open a folder in Finder.</summary>
    public static void OpenInFileManager(string dir) => Try("/usr/bin/open", "-a", "Finder", dir);

    /// <summary>Open Finder's Get Info window for an item.</summary>
    public static void Properties(string path)
    {
        try
        {
            var escaped = path.Replace("\\", "\\\\").Replace("\"", "\\\"");
            var psi = new ProcessStartInfo("/usr/bin/osascript") { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
            psi.ArgumentList.Add("-e");
            psi.ArgumentList.Add($"tell application \"Finder\" to open information window of (POSIX file \"{escaped}\" as alias)");
            psi.ArgumentList.Add("-e");
            psi.ArgumentList.Add("tell application \"Finder\" to activate");
            Process.Start(psi);
        }
        catch { ShowInFileManager(path); }
    }

    // ------------------------------------------------------------------
    // Terminals
    // ------------------------------------------------------------------
    static string FindTerminalApp()
    {
        var env = Environment.GetEnvironmentVariable("TERMINAL");
        if (!string.IsNullOrWhiteSpace(env))
        {
            if (env.EndsWith(".app", StringComparison.OrdinalIgnoreCase) && Directory.Exists(env)) return env;
            foreach (var root in new[] { "/Applications", System.IO.Path.Combine(Xdg.Home, "Applications") })
            {
                var cand = System.IO.Path.Combine(root, env + ".app");
                if (Directory.Exists(cand)) return cand;
            }
        }
        var preferred = new[] { "Ghostty.app", "iTerm.app", "Warp.app", "WezTerm.app", "Alacritty.app", "kitty.app" };
        foreach (var app in preferred)
        {
            foreach (var root in new[] { "/Applications", System.IO.Path.Combine(Xdg.Home, "Applications") })
            {
                var full = System.IO.Path.Combine(root, app);
                if (Directory.Exists(full)) return full;
            }
        }
        return "/System/Applications/Utilities/Terminal.app";
    }

    public static void OpenTerminal(string dir)
    {
        var app = FindTerminalApp();
        if (Try("/usr/bin/open", "-a", app, dir)) return;
        Try("/usr/bin/open", "-a", "Terminal", dir);
    }

    /// <summary>Runs a command (e.g. ssh) in a new Terminal window.</summary>
    public static void RunInTerminal(params string[] command)
    {
        var cmd = string.Join(" ", command.Select(QuoteShell));
        var escaped = cmd.Replace("\\", "\\\\").Replace("\"", "\\\"");
        var psi = new ProcessStartInfo("/usr/bin/osascript") { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
        psi.ArgumentList.Add("-e");
        psi.ArgumentList.Add($"tell application \"Terminal\" to do script \"{escaped}\"");
        psi.ArgumentList.Add("-e");
        psi.ArgumentList.Add("tell application \"Terminal\" to activate");
        Process.Start(psi);
    }

    static string QuoteShell(string s) => "'" + s.Replace("'", "'\\''") + "'";
}

/// <summary>Installed macOS applications (.app bundles) and the file extensions they declare in Info.plist.</summary>
public sealed class DesktopApps
{
    public string Id { get; init; }
    public string Name { get; init; }
    public string Exec { get; init; }
    public string IconName { get; init; }
    public bool Terminal { get; init; }
    public string[] MimeTypes { get; init; } = Array.Empty<string>();
    public string[] Extensions { get; init; } = Array.Empty<string>();
    public string File { get; init; }

    static List<DesktopApps> all;
    static readonly object gate = new();

    static IEnumerable<string> AppDirs() =>
        new[]
        {
            "/Applications",
            "/System/Applications",
            "/System/Applications/Utilities",
            Path.Combine(Xdg.Home, "Applications")
        }.Where(Directory.Exists).Distinct();

    public static List<DesktopApps> All()
    {
        lock (gate)
        {
            if (all != null) return all;
            var byId = new Dictionary<string, DesktopApps>(StringComparer.OrdinalIgnoreCase);
            foreach (var dir in AppDirs())
            {
                IEnumerable<string> bundles;
                try { bundles = Directory.EnumerateDirectories(dir, "*.app", SearchOption.TopDirectoryOnly).ToList(); }
                catch { continue; }
                foreach (var bundle in bundles)
                {
                    var app = ParseBundle(bundle);
                    if (app != null && !byId.ContainsKey(app.Id)) byId[app.Id] = app;
                }
            }
            all = byId.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            return all;
        }
    }

    static DesktopApps ParseBundle(string bundlePath)
    {
        try
        {
            var plist = Path.Combine(bundlePath, "Contents", "Info.plist");
            if (!System.IO.File.Exists(plist)) return null;
            var fallbackName = Path.GetFileNameWithoutExtension(bundlePath);
            string id = fallbackName, name = fallbackName, iconFile = null;
            var exts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var xml = ReadPlistXml(plist);
            if (!string.IsNullOrEmpty(xml))
            {
                var doc = XDocument.Parse(xml);
                var dict = doc.Root?.Element("dict");
                if (dict != null)
                {
                    var map = ReadDict(dict);
                    if (map.TryGetValue("CFBundleIdentifier", out var bid) && bid is string sBid && sBid.Length > 0) id = sBid;
                    if (map.TryGetValue("CFBundleDisplayName", out var dn) && dn is string sDn && sDn.Length > 0) name = sDn;
                    else if (map.TryGetValue("CFBundleName", out var bn) && bn is string sBn && sBn.Length > 0) name = sBn;
                    if (map.TryGetValue("CFBundleIconFile", out var ic) && ic is string sIc && sIc.Length > 0) iconFile = sIc;
                    if (map.TryGetValue("CFBundleDocumentTypes", out var dt) && dt is XElement arr && arr.Name == "array")
                    {
                        foreach (var d in arr.Elements("dict"))
                        {
                            var dm = ReadDict(d);
                            if (dm.TryGetValue("CFBundleTypeExtensions", out var exEl) && exEl is XElement exArr && exArr.Name == "array")
                                foreach (var s in exArr.Elements("string"))
                                    if (!string.IsNullOrWhiteSpace(s.Value)) exts.Add("." + s.Value.Trim().TrimStart('.').ToLowerInvariant());
                        }
                    }
                }
            }

            string iconPath = null;
            if (!string.IsNullOrEmpty(iconFile))
            {
                var res = Path.Combine(bundlePath, "Contents", "Resources");
                var cand = Path.Combine(res, iconFile.EndsWith(".icns", StringComparison.OrdinalIgnoreCase) ? iconFile : iconFile + ".icns");
                if (System.IO.File.Exists(cand)) iconPath = cand;
            }

            return new DesktopApps
            {
                Id = id,
                Name = name,
                Exec = bundlePath,
                IconName = iconPath,
                File = bundlePath,
                Extensions = exts.ToArray(),
                MimeTypes = exts.Select(e => Mime.ForName("file" + e)).Distinct().ToArray()
            };
        }
        catch { return null; }
    }

    static string ReadPlistXml(string plistPath)
    {
        try
        {
            var head = new byte[6];
            using (var fs = System.IO.File.OpenRead(plistPath)) _ = fs.Read(head.AsSpan());
            if (head[0] == '<') return System.IO.File.ReadAllText(plistPath);
            var psi = new ProcessStartInfo("/usr/bin/plutil", $"-convert xml1 -o -") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            psi.ArgumentList.Clear();
            psi.ArgumentList.Add("-convert"); psi.ArgumentList.Add("xml1"); psi.ArgumentList.Add("-o"); psi.ArgumentList.Add("-"); psi.ArgumentList.Add(plistPath);
            using var p = Process.Start(psi)!;
            var o = p.StandardOutput.ReadToEnd();
            p.WaitForExit(2000);
            return p.ExitCode == 0 ? o : null;
        }
        catch { return null; }
    }

    static Dictionary<string, object> ReadDict(XElement dict)
    {
        var map = new Dictionary<string, object>(StringComparer.Ordinal);
        string key = null;
        foreach (var el in dict.Elements())
        {
            if (el.Name == "key") { key = el.Value; continue; }
            if (key == null) continue;
            map[key] = el.Name == "string" ? el.Value : (object)el;
            key = null;
        }
        return map;
    }

    public static List<DesktopApps> For(string mime)
    {
        var apps = All();
        var media = mime.Split('/')[0] + "/*";
        var list = apps.Where(a => a.MimeTypes.Contains(mime) || a.MimeTypes.Contains(media) || a.Extensions.Contains(".*"))
                       .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                       .ToList();
        if (mime.StartsWith("text/") || mime is "application/json" or "application/xml" or "application/x-shellscript")
            foreach (var a in apps.Where(a => a.Name is "TextEdit" or "Visual Studio Code" or "Zed" or "Sublime Text" or "BBEdit"))
                if (!list.Contains(a)) list.Add(a);
        return list;
    }

    public static DesktopApps DefaultFor(string mime) => For(mime).FirstOrDefault();

    public void SetAsDefault(string mime)
    {
        // On macOS, default app associations are managed via Finder Get Info ("Change All…") or duti if installed.
        if (IconService.Which("duti") is { } duti && Extensions.Length > 0)
        {
            try { Process.Start(new ProcessStartInfo(duti) { ArgumentList = { "-s", Id, Extensions[0].TrimStart('.'), "all" }, UseShellExecute = false })?.WaitForExit(4000); } catch { }
        }
    }

    public void Launch(IReadOnlyList<string> files)
    {
        var psi = new ProcessStartInfo("/usr/bin/open") { UseShellExecute = false };
        psi.ArgumentList.Add("-a");
        psi.ArgumentList.Add(Exec);
        foreach (var f in files) psi.ArgumentList.Add(f);
        Process.Start(psi);
    }
}
