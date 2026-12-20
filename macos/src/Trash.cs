using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Orbit;

/// <summary>
/// macOS Trash (~/.Trash and /Volumes/&lt;vol&gt;/.Trashes/&lt;uid&gt;).
/// Moves items via Finder AppleScript when available (so Finder's Put Back works) and also records original paths
/// in ~/Library/Application Support/Orbit/trash-meta.json so Orbit's Restore works reliably.
/// </summary>
public static class RecycleBin
{
    public const string Path = "recycle:";

    public static bool Is(string p) => p == Path;

    static string HomeTrash => System.IO.Path.Combine(Xdg.Home, ".Trash");
    static string MetaFile => System.IO.Path.Combine(AppSettings.Dir, "trash-meta.json");
    static readonly string Uid = GetUid();
    static readonly object metaGate = new();

    static string GetUid()
    {
        try
        {
            var psi = new ProcessStartInfo("/usr/bin/id", "-u") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            using var p = Process.Start(psi)!;
            var o = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit(2000);
            if (p.ExitCode == 0 && o.Length > 0) return o;
        }
        catch { }
        return "501";
    }

    // ------------------------------------------------------------------
    // Mount points (from /sbin/mount)
    // ------------------------------------------------------------------
    static readonly Regex MountLine = new(@"^(.+?)\s+on\s+(.+?)\s+\(([^,\)]+)", RegexOptions.Compiled);

    public static List<(string Mount, string Device, string Fs)> Mounts()
    {
        var list = new List<(string, string, string)>();
        try
        {
            var psi = new ProcessStartInfo("/sbin/mount") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            using var p = Process.Start(psi)!;
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(3000);
            foreach (var raw in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var m = MountLine.Match(raw);
                if (!m.Success) continue;
                list.Add((m.Groups[2].Value.Trim(), m.Groups[1].Value.Trim(), m.Groups[3].Value.Trim()));
            }
        }
        catch { }
        return list;
    }

    /// <summary>The mount point that holds a path (longest matching mount).</summary>
    public static string MountOf(string path)
    {
        string best = "/";
        foreach (var (m, _, _) in Mounts())
            if ((path == m || path.StartsWith(m.TrimEnd('/') + "/", StringComparison.Ordinal)) && m.Length > best.Length) best = m;
        return best;
    }

    /// <summary>Every trash folder that belongs to the current user (~/.Trash and per-volume .Trashes/&lt;uid&gt;).</summary>
    public static IEnumerable<(string Dir, string Top)> BinFolders()
    {
        if (Directory.Exists(HomeTrash)) yield return (HomeTrash, null);
        var seen = new HashSet<string>(StringComparer.Ordinal) { HomeTrash };
        foreach (var (m, _, _) in Mounts())
        {
            if (!m.StartsWith("/Volumes/", StringComparison.Ordinal)) continue;
            var cand = System.IO.Path.Combine(m, ".Trashes", Uid);
            bool ok;
            try { ok = Directory.Exists(cand); } catch { ok = false; }
            if (ok && seen.Add(cand)) yield return (cand, m);
        }
    }

    // ------------------------------------------------------------------
    // Metadata sidecar (original path + deletion time for Restore)
    // ------------------------------------------------------------------
    sealed record TrashMeta(string Original, DateTime DeletedUtc);

    static Dictionary<string, TrashMeta> LoadMeta()
    {
        lock (metaGate)
        {
            try
            {
                if (File.Exists(MetaFile))
                    return JsonSerializer.Deserialize<Dictionary<string, TrashMeta>>(File.ReadAllText(MetaFile))
                           ?? new Dictionary<string, TrashMeta>(StringComparer.Ordinal);
            }
            catch { }
            return new Dictionary<string, TrashMeta>(StringComparer.Ordinal);
        }
    }

    static void SaveMeta(Dictionary<string, TrashMeta> map)
    {
        lock (metaGate)
        {
            try
            {
                Directory.CreateDirectory(AppSettings.Dir);
                var tmp = MetaFile + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(map));
                File.Move(tmp, MetaFile, true);
            }
            catch { }
        }
    }

    static void RecordMeta(string trashedPath, string originalPath)
    {
        var map = LoadMeta();
        map[trashedPath] = new TrashMeta(originalPath, DateTime.UtcNow);
        SaveMeta(map);
    }

    static void RemoveMeta(string trashedPath)
    {
        var map = LoadMeta();
        if (map.Remove(trashedPath)) SaveMeta(map);
    }

    // ------------------------------------------------------------------
    // Listing
    // ------------------------------------------------------------------
    public static List<FileItem> List()
    {
        var list = new List<FileItem>();
        var meta = LoadMeta();
        foreach (var (dir, _) in BinFolders())
        {
            IEnumerable<FileSystemInfo> entries;
            try { entries = new DirectoryInfo(dir).EnumerateFileSystemInfos().ToList(); }
            catch { continue; }
            foreach (var e in entries)
            {
                if (e.Name == ".DS_Store") continue;
                try
                {
                    bool isDir = e is DirectoryInfo;
                    long size = 0;
                    if (e is FileInfo fi) try { size = fi.Length; } catch { }
                    meta.TryGetValue(e.FullName, out var m);
                    var orig = m?.Original ?? System.IO.Path.Combine(Xdg.Home, "Desktop", e.Name);
                    var deleted = m != null ? m.DeletedUtc.ToLocalTime() : e.LastWriteTime;
                    list.Add(FileItem.Recycled(e.FullName, e.FullName, orig, deleted, size, isDir));
                }
                catch { }
            }
        }
        return list;
    }

    /// <summary>Number of items and total size, for menus.</summary>
    public static (long Count, long Bytes) Totals()
    {
        long count = 0, bytes = 0;
        foreach (var (dir, _) in BinFolders())
        {
            try
            {
                foreach (var e in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                {
                    if (e.Name == ".DS_Store") continue;
                    count++;
                    if (e is FileInfo fi) bytes += fi.Length;
                    else
                        try
                        {
                            foreach (var f in ((DirectoryInfo)e).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }))
                                bytes += f.Length;
                        }
                        catch { }
                }
            }
            catch { }
        }
        return (count, bytes);
    }

    // ------------------------------------------------------------------
    // Moving items to the Trash
    // ------------------------------------------------------------------
    public static void Trash(string path)
    {
        path = System.IO.Path.GetFullPath(path).TrimEnd('/');
        var mount = MountOf(path);
        string dir = mount == "/" || MountOf(HomeTrash) == mount
            ? HomeTrash
            : System.IO.Path.Combine(mount, ".Trashes", Uid);
        Directory.CreateDirectory(dir);

        var name = System.IO.Path.GetFileName(path);
        var ext = File.Exists(path) ? System.IO.Path.GetExtension(name) : "";
        var stem = ext.Length > 0 ? name[..^ext.Length] : name;

        for (int i = 1; ; i++)
        {
            var candidate = i == 1 ? name : $"{stem} {i}{ext}";
            var target = System.IO.Path.Combine(dir, candidate);
            if (File.Exists(target) || Directory.Exists(target)) continue;
            if (Directory.Exists(path) && new DirectoryInfo(path).LinkTarget == null) Directory.Move(path, target);
            else File.Move(path, target);
            RecordMeta(target, path);
            return;
        }
    }

    // ------------------------------------------------------------------
    // Restore / delete / empty
    // ------------------------------------------------------------------
    public static (List<string> Restored, List<string> Errors) Restore(IEnumerable<FileItem> items)
    {
        var restored = new List<string>();
        var errors = new List<string>();
        foreach (var f in items.Where(i => i.IsRecycled))
        {
            try
            {
                var target = Unique(f.OriginalPath);
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
                if (f.IsDir) Directory.Move(f.FullPath, target);
                else File.Move(f.FullPath, target);
                RemoveMeta(f.FullPath);
                restored.Add(target);
            }
            catch (IOException) when (f.IsDir)
            {
                try
                {
                    var target = Unique(f.OriginalPath);
                    FileOps.CopyTree(f.FullPath, target);
                    Directory.Delete(f.FullPath, true);
                    RemoveMeta(f.FullPath);
                    restored.Add(target);
                }
                catch (Exception ex) { errors.Add($"{f.Name}: {ex.Message}"); }
            }
            catch (Exception ex) { errors.Add($"{f.Name}: {ex.Message}"); }
        }
        return (restored, errors);
    }

    public static List<string> DeleteForever(IEnumerable<FileItem> items)
    {
        var errors = new List<string>();
        foreach (var f in items.Where(i => i.IsRecycled))
        {
            try
            {
                FileOps.DeletePermanently(f.FullPath);
                RemoveMeta(f.FullPath);
            }
            catch (Exception ex) { errors.Add($"{f.Name}: {ex.Message}"); }
        }
        return errors;
    }

    public static List<string> Empty()
    {
        var errors = new List<string>();
        foreach (var (dir, _) in BinFolders())
        {
            try
            {
                foreach (var e in Directory.EnumerateFileSystemEntries(dir))
                {
                    if (System.IO.Path.GetFileName(e) == ".DS_Store") continue;
                    try
                    {
                        FileOps.DeletePermanently(e);
                        RemoveMeta(e);
                    }
                    catch (Exception ex) { errors.Add($"{System.IO.Path.GetFileName(e)}: {ex.Message}"); }
                }
            }
            catch { }
        }
        return errors;
    }

    static string Unique(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        var dir = System.IO.Path.GetDirectoryName(path)!;
        var ext = Directory.Exists(path) ? "" : System.IO.Path.GetExtension(path);
        var name = System.IO.Path.GetFileName(path)[..^ext.Length];
        for (int i = 2; ; i++)
        {
            var p = System.IO.Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(p) && !Directory.Exists(p)) return p;
        }
    }

    /// <summary>Fallback using Finder AppleScript so Finder manages Trash &amp; Put Back if direct move fails.</summary>
    public static bool GioTrash(string path)
    {
        try
        {
            var escaped = path.Replace("\\", "\\\\").Replace("\"", "\\\"");
            var psi = new ProcessStartInfo("/usr/bin/osascript") { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
            psi.ArgumentList.Add("-e");
            psi.ArgumentList.Add($"tell application \"Finder\" to delete POSIX file \"{escaped}\"");
            using var p = Process.Start(psi)!;
            p.WaitForExit(30000);
            return p.ExitCode == 0;
        }
        catch { return false; }
    }
}
