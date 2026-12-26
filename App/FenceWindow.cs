using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Pranata.Core;

namespace Pranata;

class FenceWindow : Window
{
    Look L => manager.LookFor(Fence);
    double Edge => L.Shadow ? 10 : 0;
    double RolledHeight => L.HeaderHeight + 2 * (Edge + L.BorderWidth);
    readonly Border header = new();
    readonly TextBox search = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(8, 4, 8, 0), Padding = new Thickness(6, 3, 6, 3) };
    readonly Button find = new()
    {
        Width = 30,
        Height = 26,
        Background = Brushes.Transparent,
        BorderThickness = new Thickness(0),
        Cursor = Cursors.Hand,
        ToolTip = "Search this fence (Esc to clear)"
    };
    readonly System.Windows.Shapes.Path findIcon = new()
    {
        Data = Geometry.Parse("M 10.5,3 A 7.5,7.5 0 1 1 10.49,3 M 16,16 L 21,21"),
        StrokeThickness = 1.8,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        Width = 14,
        Height = 14,
        Stretch = Stretch.Uniform
    };
    readonly System.Windows.Shapes.Path lockIcon = new()
    {
        Data = Geometry.Parse("M 4,10 L 4,7 A 4,4 0 0 1 12,7 L 12,10 M 2,10 L 14,10 L 14,18 L 2,18 Z"),
        StrokeThickness = 1.6,
        StrokeLineJoin = PenLineJoin.Round,
        Width = 12,
        Height = 12,
        Stretch = Stretch.Uniform,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(10, 0, -4, 0),
        Visibility = Visibility.Collapsed
    };
    static readonly Dictionary<string, ImageSource> icons = new(StringComparer.OrdinalIgnoreCase);
    public Fence Fence { get; }
    readonly Manager manager;
    readonly TextBlock title = new() { Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 8, 0), TextTrimming = TextTrimming.CharacterEllipsis };
    readonly WrapPanel items = new() { Margin = new Thickness(6) };
    readonly Border frame = new() { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1) };
    readonly Thumb grip = new() { Width = 14, Height = 14, Cursor = Cursors.SizeNWSE, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0.3 };
    readonly DispatcherTimer refresh = new() { Interval = TimeSpan.FromMilliseconds(400) };
    FileSystemWatcher? watcher;
    bool peeking;
    bool hovering;

    public FenceWindow(Fence fence, Manager m)
    {
        Fence = fence; manager = m;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize;
        Left = fence.X; Top = fence.Y; Width = fence.Width;
        Height = fence.Height;

        find.Content = findIcon;
        var bar = new DockPanel();
        DockPanel.SetDock(find, Dock.Right);
        DockPanel.SetDock(lockIcon, Dock.Left);
        bar.Children.Add(find); bar.Children.Add(lockIcon); bar.Children.Add(title);
        header.Child = bar;
        find.Click += (_, _) =>
        {
            search.Visibility = search.IsVisible ? Visibility.Collapsed : Visibility.Visible;
            search.Text = "";
            if (search.Visibility == Visibility.Visible) { Activate(); search.Focus(); }
        };
        search.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            search.Text = "";
            search.Visibility = Visibility.Collapsed;
            e.Handled = true;
        };
        search.TextChanged += (_, _) => Render();
        header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2) { ToggleRoll(); return; }
            if (Fence.Locked) return;
            var (x, y) = (Left, Top);
            DragMove();
            if (Left == x && Top == y) return; // a plain click must not move the fence
            Left = manager.Snap(Left); Top = manager.Snap(Top);
            Fence.X = Left; Fence.Y = Top; manager.Save();
        };
        header.ContextMenu = BuildMenu();

        var scroll = new ScrollViewer { Content = items, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var dock = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(search, Dock.Top);
        dock.Children.Add(header); dock.Children.Add(search); dock.Children.Add(scroll);
        var root = new Grid(); root.Children.Add(dock); root.Children.Add(grip);
        frame.Child = root; Content = frame;

        grip.Template = BuildGripTemplate();
        grip.DragDelta += (_, e) =>
        {
            if (Fence.Locked) return;
            Width = Fence.Width = Math.Max(160, Width + e.HorizontalChange);
            Height = Fence.Height = Math.Max(100, Height + e.VerticalChange);
        };
        grip.DragCompleted += (_, _) =>
        {
            Width = Fence.Width = Math.Max(160, manager.Snap(Width));
            Height = Fence.Height = Math.Max(100, manager.Snap(Height));
            manager.Save(); Render();
        };

        AllowDrop = true;
        DragOver += (_, e) =>
        {
            e.Effects = Fence.PortalPath is null && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += OnDrop;
        MouseEnter += (_, _) => { hovering = true; ApplyHover(); };
        MouseLeave += (_, _) => { hovering = false; ApplyHover(); };
        refresh.Tick += (_, _) => { refresh.Stop(); Render(); };
        SourceInitialized += (_, _) => Pin();
        Closed += (_, _) => { watcher?.Dispose(); refresh.Stop(); };
        Watch();
        Render();
    }

    IntPtr Handle => new WindowInteropHelper(this).Handle;

    // Owned by the desktop (survives Win+D), hidden from Alt+Tab, kept at the bottom.
    void Pin()
    {
        var h = Handle;
        var ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64();
        Native.SetWindowLongPtr(h, Native.GWL_EXSTYLE, new IntPtr(ex | Native.WS_EX_TOOLWINDOW));
        Native.SetWindowLongPtr(h, Native.GWLP_HWNDPARENT, Native.FindWindow("Progman", null));
        HwndSource.FromHwnd(h).AddHook(Hook);
        Sink();
    }

    IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == Native.WM_WINDOWPOSCHANGING && !peeking)
        {
            var pos = Marshal.PtrToStructure<Native.WINDOWPOS>(l);
            if ((pos.flags & Native.SWP_NOZORDER) == 0)
            {
                pos.after = Native.HWND_BOTTOM;
                Marshal.StructureToPtr(pos, l, false);
            }
        }
        return IntPtr.Zero;
    }

    void Sink() => Native.SetWindowPos(Handle, Native.HWND_BOTTOM, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);

    public void Peek(bool on)
    {
        peeking = on;
        var flags = Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE;
        Native.SetWindowPos(Handle, on ? Native.HWND_TOPMOST : Native.HWND_NOTOPMOST, 0, 0, 0, 0, flags);
        if (!on) Sink();
    }

    void ToggleRoll()
    {
        Fence.RolledUp = !Fence.RolledUp;
        Render();
        manager.Save();
    }

    void Watch()
    {
        watcher?.Dispose(); watcher = null;
        if (Fence.PortalPath is null || !Directory.Exists(Fence.PortalPath)) return;
        watcher = new FileSystemWatcher(Fence.PortalPath);
        void Changed(object s, FileSystemEventArgs e) => Dispatcher.BeginInvoke(() => { refresh.Stop(); refresh.Start(); });
        watcher.Created += Changed; watcher.Deleted += Changed;
        watcher.Renamed += (s, e) => Changed(s, e);
        watcher.Changed += Changed;
        watcher.Error += (_, _) => Dispatcher.BeginInvoke(() => { Watch(); Render(); });
        watcher.EnableRaisingEvents = true;
    }

    IEnumerable<string> Paths()
    {
        if (Fence.PortalPath is not null) return Layout.ListFolder(Fence.PortalPath, Fence.Sort, search.Text);
        var shown = Fence.Items.Where(p => Path.GetFileName(p).Contains(search.Text, StringComparison.OrdinalIgnoreCase));
        return Layout.Sorted(shown, Fence.Sort);
    }

    static readonly Dictionary<(string Hex, double Opacity), Brush> brushes = new();

    public static Brush Paint(string hex, double opacity = 1)
    {
        var key = (hex, opacity);
        if (brushes.TryGetValue(key, out var cached)) return cached;
        Color c;
        try { c = (Color)ColorConverter.ConvertFromString(hex); }
        catch (Exception e) when (e is FormatException or NotSupportedException) { c = Colors.SlateGray; }
        c.A = (byte)(c.A * opacity);
        var b = new SolidColorBrush(c);
        b.Freeze();
        brushes[key] = b;
        return b;
    }

    void ApplyHover()
    {
        var l = L;
        frame.Opacity = l.HoverFade && !hovering ? l.HoverOpacity : 1.0;
        var shouldRoll = Fence.RolledUp && !(l.HoverAutoUnroll && hovering);
        Height = shouldRoll ? RolledHeight : Fence.Height;
        grip.Visibility = shouldRoll || Fence.Locked ? Visibility.Collapsed : Visibility.Visible;
    }

    public void Render()
    {
        var l = L;
        var text = Paint(l.TextColor);
        FontFamily = new FontFamily(l.Font);
        title.Text = Fence.Title;
        lockIcon.Visibility = Fence.Locked ? Visibility.Visible : Visibility.Collapsed;
        lockIcon.Stroke = findIcon.Stroke = title.Foreground = text;
        title.FontSize = l.FontSize + 2;
        title.TextAlignment = Enum.Parse<TextAlignment>(l.TitleAlignment.ToString());
        header.Height = l.HeaderHeight;
        header.Background = Paint(l.HeaderColor);
        header.CornerRadius = new CornerRadius(l.CornerRadius, l.CornerRadius, 0, 0);
        frame.Background = Paint(l.Background, l.Opacity);
        frame.BorderBrush = Paint(l.BorderColor);
        frame.BorderThickness = new Thickness(l.BorderWidth);
        frame.CornerRadius = new CornerRadius(l.CornerRadius);
        frame.Margin = new Thickness(Edge);
        frame.Effect = l.Shadow ? new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Opacity = 0.4 } : null;
        ApplyHover();
        items.Children.Clear();
        foreach (var path in Paths()) items.Children.Add(Tile(path));
    }

    static ControlTemplate BuildGripTemplate()
    {
        var path = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
        path.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M 11,3 L 3,11 M 11,7 L 7,11"));
        path.SetValue(System.Windows.Shapes.Shape.StrokeProperty, Brushes.White);
        path.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty, 1.5);
        path.SetValue(System.Windows.Shapes.Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        path.SetValue(System.Windows.Shapes.Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        var grid = new FrameworkElementFactory(typeof(Grid));
        grid.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
        grid.AppendChild(path);
        return new ControlTemplate(typeof(Thumb)) { VisualTree = grid };
    }

    static ImageSource? FromHandle(IntPtr icon)
    {
        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        finally { Native.DestroyIcon(icon); }
    }

    // The shell can answer with the browser's globe for .url files, so read their icon directly.
    static ImageSource? GetUrlIcon(string path, int size)
    {
        if (!path.EndsWith(".url", StringComparison.OrdinalIgnoreCase) || Native.UrlIcon(path) is not { } source || !File.Exists(source.File))
            return null;
        var count = Native.PrivateExtractIcons(source.File, source.Index, size, size, out var icon, out _, 1, 0);
        return count > 0 && icon != IntPtr.Zero ? FromHandle(icon) : null;
    }

    static ImageSource? GetFileIcon(string path, bool extraLarge)
    {
        if (GetUrlIcon(path, extraLarge ? 64 : 32) is { } own) return own;

        var exists = File.Exists(path) || Directory.Exists(path);
        var info = new Native.SHFILEINFO();
        var size = (uint)Marshal.SizeOf<Native.SHFILEINFO>();
        var baseFlags = exists ? 0u : Native.SHGFI_USEFILEATTRIBUTES;
        var attr = Directory.Exists(path) ? 0x10u : 0x80u;

        if (extraLarge)
        {
            if (Native.SHGetFileInfo(path, attr, ref info, size, baseFlags | Native.SHGFI_SYSICONINDEX) != IntPtr.Zero)
            {
                var iid = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
                if (Native.SHGetImageList(Native.SHIL_EXTRALARGE, ref iid, out var list) == 0)
                {
                    var hIcon = IntPtr.Zero;
                    if (list.GetIcon(info.iIcon, 1, ref hIcon) == 0 && hIcon != IntPtr.Zero)
                    {
                        var hi = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        hi.Freeze();
                        Native.DestroyIcon(hIcon);
                        return hi;
                    }
                }
            }
        }

        Native.SHGetFileInfo(path, attr, ref info, size, baseFlags | Native.SHGFI_ICON | Native.SHGFI_LARGEICON);
        if (info.hIcon == IntPtr.Zero) return null;
        var img = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        img.Freeze();
        Native.DestroyIcon(info.hIcon);
        return img;
    }

    UIElement Tile(string path)
    {
        var name = Path.GetFileName(path);
        if (name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) name = Path.GetFileNameWithoutExtension(name);
        var exists = File.Exists(path) || Directory.Exists(path);
        var l = L;
        var hiRes = l.IconSize > 32;
        var cacheKey = (hiRes ? "XL:" : "L:") + (exists ? "" : "missing:") + path;
        var panel = new StackPanel { Orientation = l.ListView ? Orientation.Horizontal : Orientation.Vertical, Width = l.ListView ? Math.Max(120, Width - 2 * Edge - 36) : Math.Max(l.IconSize + 16, l.ShowLabels ? 76 : 0), Margin = new Thickness(l.Spacing), Background = Brushes.Transparent, ToolTip = path, Opacity = exists ? 1 : 0.4 };
        if (!icons.TryGetValue(cacheKey, out var icon) && GetFileIcon(path, hiRes) is { } loaded) icon = icons[cacheKey] = loaded;
        panel.Children.Add(new Image { Source = icon, Width = l.IconSize, Height = l.IconSize });
        if (l.ShowLabels || l.ListView) panel.Children.Add(new TextBlock { Text = name, Width = l.ListView ? Math.Max(60, panel.Width - l.IconSize - 10) : double.NaN, Margin = new Thickness(l.ListView ? 8 : 0, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Paint(l.TextColor), FontSize = l.FontSize, TextAlignment = l.ListView ? TextAlignment.Left : TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxHeight = l.FontSize * 2.8, TextTrimming = TextTrimming.CharacterEllipsis });
        panel.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == (l.SingleClickOpen ? 1 : 2)) Open(path); };

        var menu = new ContextMenu();
        menu.Items.Add(Item("Open", () => Open(path)));
        menu.Items.Add(Item("Show in Explorer", () => Process.Start("explorer.exe", $"/select,\"{path}\"")));
        if (Fence.PortalPath is null)
            menu.Items.Add(Item("Remove from fence", () => { Fence.Items.Remove(path); manager.Save(); Render(); }));
        panel.ContextMenu = menu;
        return panel;
    }

    static void Open(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception e) { MessageBox.Show(e.Message, "Pranata"); }
    }

    void OnDrop(object sender, DragEventArgs e)
    {
        if (Fence.PortalPath is not null || e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        foreach (var f in files) manager.AddItem(Fence, f);
        e.Effects = DragDropEffects.Link;
        manager.Save(); manager.Refresh();
    }

    static MenuItem Item(string text, Action action)
    {
        var m = new MenuItem { Header = text };
        m.Click += (_, _) => action();
        return m;
    }

    ContextMenu BuildMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(Item("Rename...", () =>
        {
            var t = Prompt.Ask("Fence name", Fence.Title);
            if (!string.IsNullOrWhiteSpace(t)) { Fence.Title = t; manager.Save(); Render(); }
        }));
        menu.Items.Add(Item("Auto-sort rules...", () =>
        {
            var t = Prompt.Ask("Extensions, e.g. pdf, docx", string.Join(", ", Fence.Rules));
            if (t is not null) { Fence.Rules = Layout.ParseRules(t); manager.Save(); }
        }));
        var colors = new MenuItem { Header = "Color" };
        foreach (var (n, hex) in new[] { ("Slate", "#1E293B"), ("Indigo", "#312E81"), ("Forest", "#14532D"), ("Plum", "#581C43"), ("Black", "#111111") })
            colors.Items.Add(Item(n, () => { Fence.Tint = hex; if (Fence.Look is not null) Fence.Look.Background = hex; manager.Save(); Render(); }));
        colors.Items.Add(Item("Follow global look", () => { Fence.Tint = null; if (Fence.Look is not null) Fence.Look.Background = manager.GlobalBackground; manager.Save(); Render(); }));
        menu.Items.Add(colors);
        menu.Items.Add(Item("Customize this fence...", () =>
        {
            Fence.Look ??= L with { };
            new SettingsWindow(Fence.Look, () => Render(), manager.Save).Show();
        }));
        menu.Items.Add(Item("Use the global look", () => { Fence.Look = null; manager.Save(); Render(); }));
        var sort = new MenuItem { Header = "Sort by" };
        foreach (var mode in Enum.GetValues<SortMode>())
            sort.Items.Add(Item(mode.ToString(), () => { Fence.Sort = mode; manager.Save(); Render(); }));
        sort.SubmenuOpened += (_, _) => { foreach (MenuItem i in sort.Items) i.IsChecked = (string)i.Header == Fence.Sort.ToString(); };
        menu.Items.Add(sort);
        if (Fence.PortalPath is not null)
            menu.Items.Add(Item("Open folder", () => Open(Fence.PortalPath)));
        menu.Items.Add(Item("Refresh", () => { Watch(); Render(); }));
        menu.Items.Add(Item("New fence like this one", () => manager.Duplicate(Fence)));
        menu.Items.Add(Item("Lock / unlock", () => { Fence.Locked = !Fence.Locked; manager.Save(); Render(); }));
        menu.Items.Add(Item("Roll up / down", ToggleRoll));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Delete fence (files are kept)", () =>
        {
            var result = MessageBox.Show(
                $"Delete \"{Fence.Title}\"?\nYour files won't be deleted.",
                "Pranata",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes) manager.Remove(this);
        }));
        return menu;
    }
}
