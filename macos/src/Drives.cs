using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Orbit;

/// <summary>Mounted macOS volumes (/ and /Volumes/*), plus eject via diskutil and DMG/ISO mounting via hdiutil.</summary>
public static class Drives
{
    public sealed record Drive(string Mount, string Name, string Label, string Device, string Fs, bool Removable, bool Optical, bool Network, long Free, long Total);

    static readonly HashSet<string> NetFs = new(StringComparer.OrdinalIgnoreCase)
        { "smbfs", "webdav", "nfs", "afpfs", "osxfuse", "macfuse", "fuse-t" };

    public static List<Drive> List()
    {
        var result = new List<Drive>();
        var mounts = RecycleBin.Mounts();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        // Find the real startup volume name (usually "Macintosh HD") from the symlink inside /Volumes pointing to "/"
        string rootName = "Macintosh HD";
        try
        {
            if (Directory.Exists("/Volumes"))
            {
                foreach (var entry in Directory.EnumerateFileSystemEntries("/Volumes"))
                {
                    try
                    {
                        var target = new DirectoryInfo(entry).ResolveLinkTarget(true)?.FullName;
                        if (target == "/") { rootName = Path.GetFileName(entry); break; }
                    }
                    catch { }
                }
            }
        }
        catch { }

        foreach (var (mount, source, fs) in mounts)
        {
            if (mount != "/" && !mount.StartsWith("/Volumes/", StringComparison.Ordinal)) continue;
            if (mount.StartsWith("/System/Volumes/", StringComparison.Ordinal)) continue;
            if (!seen.Add(mount)) continue;

            bool net = NetFs.Contains(fs) || source.StartsWith("//") || source.StartsWith("http://") || source.StartsWith("https://");
            long free = 0, total = 0;
            try { var di = new DriveInfo(mount); free = di.AvailableFreeSpace; total = di.TotalSize; } catch { }

            bool optical = fs.Equals("cd9660", StringComparison.OrdinalIgnoreCase) || fs.Equals("udf", StringComparison.OrdinalIgnoreCase);
            bool removable = mount != "/" && !net;
            string name = mount == "/" ? rootName : Path.GetFileName(mount);
            result.Add(new Drive(mount, name, name, source, fs, removable, optical, net, free, total));
        }

        // Fallback if mount parsing failed (e.g. sandbox): always show /
        if (result.Count == 0)
        {
            long free = 0, total = 0;
            try { var di = new DriveInfo("/"); free = di.AvailableFreeSpace; total = di.TotalSize; } catch { }
            result.Add(new Drive("/", rootName, rootName, "/dev/disk1", "apfs", false, false, false, free, total));
        }

        return result.OrderBy(d => d.Mount == "/" ? 0 : d.Removable || d.Optical ? 2 : d.Network ? 3 : 1)
                     .ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
                     .ToList();
    }

    static async Task<(int code, string output)> Run(string exe, params string[] args)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var o = p.StandardOutput.ReadToEndAsync();
        var e = p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        return (p.ExitCode, ((await o) + "\n" + (await e)).Trim());
    }

    /// <summary>Ejects a macOS volume or disk image via diskutil. Returns an error message or null.</summary>
    public static async Task<string> Eject(string device, string mount)
    {
        var (code, output) = await Run("/usr/sbin/diskutil", "eject", mount);
        if (code == 0) return null;
        var (c2, o2) = await Run("/usr/sbin/diskutil", "unmount", mount);
        if (c2 == 0) return null;
        return Last(string.IsNullOrWhiteSpace(o2) ? output : o2);
    }

    static string Last(string s) => s.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? "";

    /// <summary>Mounts a DMG, ISO, or IMG disk image read-only via hdiutil. Returns (mount folder, null) or (null, error).</summary>
    public static async Task<(string path, string error)> MountImage(string file)
    {
        var (code, output) = await Run("/usr/bin/hdiutil", "attach", "-readonly", "-nobrowse", file);
        if (code != 0)
        {
            // Retry without -nobrowse for images that prefer Finder visibility
            (code, output) = await Run("/usr/bin/hdiutil", "attach", "-readonly", file);
            if (code != 0) return (null, Last(output));
        }
        // hdiutil prints lines ending with "\t/Volumes/<Name>"
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var m = Regex.Match(line, @"(/Volumes/.+)$");
            if (m.Success)
            {
                var mp = m.Groups[1].Value.Trim();
                if (Directory.Exists(mp)) return (mp, null);
            }
        }
        return (null, "The disk image was attached, but no volume mount point was found.");
    }
}
