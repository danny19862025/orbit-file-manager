using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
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
        if (Sftp.IsSftp(t) || t.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase)) return t;
        if (Archives.IsArc(t)) return IOPath.IsPathFullyQualified(Archives.Parse(t).archive) ? t : null;
        if (t.StartsWith("smb://", StringComparison.OrdinalIgnoreCase)) return @"\\" + t[6..].Replace('/', '\\');
        if (t == "~") return Home;
        if (t.StartsWith(@"~\") || t.StartsWith("~/")) return IOPath.Combine(Home, t[2..]);
        // "//" also counts as fully qualified on Windows, but in copied text it's usually a code comment
        return !t.StartsWith('/') && IOPath.IsPathFullyQualified(t) ? t : null;
    }

    static string ClipboardLocation()
    {
        string text = null;
        TryClipboard(() => text = Clipboard.ContainsText() ? Clipboard.GetText() : null);
        return LocationFromText(text);
    }

    /// <summary>Ctrl+V: copied files are pasted into <paramref name="targetDir"/>; a copied path is opened with <paramref name="go"/>.</summary>
    void PasteOrGo(string targetDir, Action<string> go)
    {
        if (!CanPaste() && ClipboardLocation() is { } location) go(location);
        else Paste(targetDir);
    }

    MenuItem PasteAndGoItem(Action<string> go)
    {
        var location = ClipboardLocation();
        return MI("Paste and go", "\uE72A", () => go(location), enabled: location != null);
    }

    void GoToLocation(string location) => Navigate(location);

    async void SplitGoToLocation(string location)
    {
        var path = Norm(location);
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

    void AddressArea_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (current == null || AddressBox.IsVisible) return;
        e.Handled = true;
        var here = current.Path;
        var menu = new ContextMenu { PlacementTarget = AddressArea, Placement = PlacementMode.MousePoint };
        menu.Items.Add(MI("Copy path", "\uE8C8", () => SetClipboardText(here), enabled: !IsTag(here)));
        menu.Items.Add(PasteAndGoItem(GoToLocation));
        if (IsRemote(here)) menu.Items.Add(MI("Open SSH terminal", "\uE756", () => OpenSsh(here)));
        else menu.Items.Add(MI("Open in Terminal", "\uE756", () => Shell.OpenTerminal(here), enabled: CanOpenTerminal(here)));
        menu.IsOpen = true;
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
