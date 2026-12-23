using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using IOPath = System.IO.Path;

namespace Orbit;

/// <summary>Paste and go: a path copied as text opens that location.</summary>
public partial class MainWindow
{
    /// <summary>
    /// The location a piece of copied text names, or null when it isn't a full path or a server address.
    /// Never touches the disk: menus call it to decide whether to offer "Paste and go".
    /// </summary>
    static string LocationFromText(string text)
    {
        var t = Environment.ExpandEnvironmentVariables((text ?? "").Trim().Trim('"').Trim());
        if (t.Length == 0 || t.IndexOfAny(new[] { '\r', '\n' }) >= 0) return null;
        if (t == "$HOME" || t.StartsWith("$HOME/", StringComparison.Ordinal)) t = Home + t[5..];
        if (Sftp.IsSftp(t) || t.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase)) return t;
        if (Archives.IsArc(t)) return IOPath.IsPathRooted(Archives.Parse(t).archive) ? t : null;
        if (t.StartsWith(@"\\")) return "smb://" + t[2..].Replace('\\', '/');
        if (NetMount.IsNetUri(t)) return t;
        if (t.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) return Uri.TryCreate(t, UriKind.Absolute, out var uri) ? uri.LocalPath : null;
        if (t == "~") return Home;
        if (t.StartsWith("~/")) return IOPath.Combine(Home, t[2..]);
        // "//" is a valid root, but in copied text it's usually a code comment
        return t.StartsWith('/') && !t.StartsWith("//") ? t : null;
    }

    async Task<string> ClipboardLocation()
    {
        try { return LocationFromText(await Clipboard!.TryGetTextAsync()); }
        catch (Exception ex) { AppSettings.LogError(ex); return null; }
    }

    /// <summary>Ctrl+V: copied files are pasted into <paramref name="targetDir"/>; a copied path is opened with <paramref name="go"/>.</summary>
    async void PasteOrGo(string targetDir, Action<string> go)
    {
        if (!await CanPaste() && await ClipboardLocation() is { } location) go(location);
        else Paste(targetDir);
    }

    async Task<OrbitMenuItem> PasteAndGoItem(Action<string> go)
    {
        var location = await ClipboardLocation();
        return MI("Paste and go", "\uE72A", () => go(location), enabled: location != null);
    }

    void GoToLocation(string location) => Navigate(location);

    async void SplitGoToLocation(string location)
    {
        var path = Norm(location);
        if (NetMount.IsNetUri(path)) { Toast("Open this address in the main pane first"); return; }
        if (IsRemote(path) && await EnsureSftp(path) is { } error)
        {
            Toast(error.Length == 0 ? "Not signed in to this server" : error);
            return;
        }
        if (!SplitOpen) return;
        if (LocationExists(path)) SplitNavigate(path);
        else if (File.Exists(path)) SplitNavigate(IOPath.GetDirectoryName(path), path);
        else Toast($"Can't find “{path}”");
    }

    async void AddressArea_ContextRequested(object sender, ContextRequestedEventArgs e)
    {
        if (current == null || AddressBox.IsVisible) return;
        e.Handled = true;
        var here = current.Path;
        var menu = new ContextMenu();
        menu.Items.Add(MI("Copy path", "\uE8C8", () => SetClipboardText(here), enabled: !IsTag(here)));
        menu.Items.Add(await PasteAndGoItem(GoToLocation));
        if (IsRemote(here)) menu.Items.Add(MI("Open SSH terminal", "\uE756", () => OpenSsh(here)));
        else menu.Items.Add(MI("Open in Terminal", "\uE756", () => Shell.OpenTerminal(here), enabled: CanOpenTerminal(here)));
        OpenMenu(menu, AddressArea, false);
    }

    static bool CanOpenTerminal(string path) => !IsTag(path) && !Archives.IsArc(path);

    void Terminal_Click(object sender, RoutedEventArgs e)
    {
        if (current == null) return;
        var here = current.Path;
        if (IsRemote(here)) OpenSsh(here);
        else Try(() => Shell.OpenTerminal(here));
    }
}
