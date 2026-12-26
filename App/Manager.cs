using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using Pranata.Core;
using Forms = System.Windows.Forms;

namespace Pranata;

class Manager : IDisposable
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pranata", "layout.json");
    readonly Layout layout;
    readonly List<FenceWindow> windows = new();
    readonly Forms.NotifyIcon tray = new() { Text = "Pranata", Icon = AppIcons.TrayIcon, Visible = true };
    readonly HwndSource hotkeys;
    bool hidden, peek;
    DesktopClicks? desktopClicks;

    public Manager()
    {
        MigrateOldName();
        layout = Layout.Load(file);
        if (layout.Damaged) tray.ShowBalloonTip(6000, "Pranata", $"The layout file was damaged. A copy is at {file}.bad", Forms.ToolTipIcon.Warning);
        if (!File.Exists(file)) Seed();
        ShowAll();
        WatchDesktop();

        // Message-only window for the global hotkeys.
        hotkeys = new HwndSource(new HwndSourceParameters("PranataKeys") { ParentWindow = new IntPtr(-3) });
        hotkeys.AddHook(OnMessage);
        const uint ctrlAlt = 0x0001 | 0x0002;
        var ok = Native.RegisterHotKey(hotkeys.Handle, 1, ctrlAlt, 'P');
        ok &= Native.RegisterHotKey(hotkeys.Handle, 2, ctrlAlt, 'H');
        if (!ok) tray.ShowBalloonTip(4000, "Pranata", "A hotkey is already used by another app. Use the tray menu.", Forms.ToolTipIcon.Warning);

        tray.ContextMenuStrip = new Forms.ContextMenuStrip();
        tray.ContextMenuStrip.Opening += (_, e) => { BuildTray(); e.Cancel = false; };
        BuildTray();
        tray.DoubleClick += (_, _) => ToggleHidden();
    }

    // Carries over the layout and startup entry saved under the app's previous name.
    void MigrateOldName()
    {
        var old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PagarDesk", "layout.json");
        if (!File.Exists(file) && File.Exists(old))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.Copy(old, file);
        }
        using var k = Registry.CurrentUser.OpenSubKey(RunKey, true);
        if (k?.GetValue("PagarDesk") is null) return;
        k.DeleteValue("PagarDesk");
        k.SetValue("Pranata", $"\"{Environment.ProcessPath}\"");
    }

    void WatchDesktop()
    {
        desktopClicks?.Dispose();
        desktopClicks = null;
        if (!layout.DoubleClickHide) return;
        desktopClicks = new DesktopClicks(QuickHide);
        if (!desktopClicks.Installed) tray.ShowBalloonTip(4000, "Pranata", "Double-click to hide could not start.", Forms.ToolTipIcon.Warning);
    }

    // Hides the fences and the desktop icons together.
    void QuickHide()
    {
        ToggleHidden();
        if (!hidden || !Native.DesktopIconsVisible()) return;
        layout.IconsHidden = true;
        Save();
        Native.ToggleDesktopIcons();
    }

    // Only undoes our own hiding: icons the user turned off stay off.
    void RestoreIcons()
    {
        if (!layout.IconsHidden) return;
        if (!Native.DesktopIconsVisible()) Native.ToggleDesktopIcons();
        layout.IconsHidden = false;
        Save();
    }

    void Seed()
    {
        layout.Fences.Add(new Fence { Title = "Documents", X = 40, Y = 40, Rules = Layout.ParseRules("pdf doc docx xls xlsx ppt pptx txt") });
        layout.Fences.Add(new Fence { Title = "Apps", X = 380, Y = 40, Tint = "#312E81", Rules = Layout.ParseRules("lnk url exe") });
        layout.Fences.Add(new Fence { Title = "Images", X = 720, Y = 40, Tint = "#14532D", Rules = Layout.ParseRules("png jpg jpeg gif webp") });
        Save();
    }

    void UpdateTrayText() => tray.Text = $"Pranata: {layout.Fences.Count} fence{(layout.Fences.Count == 1 ? "" : "s")}";

    public void Save() { layout.Save(file); UpdateTrayText(); }
    public Look LookFor(Fence f) => layout.LookFor(f);
    public double Snap(double v) => layout.SnapGrid > 0 ? Math.Round(v / layout.SnapGrid) * layout.SnapGrid : v;

    public void Refresh() { foreach (var w in windows) w.Render(); }
    public void AddItem(Fence f, string path) => layout.AddItem(f, path);
    public string GlobalBackground => layout.Look.Background;

    void Export()
    {
        using var d = new Forms.SaveFileDialog { Filter = "Pranata layout|*.json", FileName = "pranata-layout.json" };
        if (d.ShowDialog() == Forms.DialogResult.OK) layout.Save(d.FileName);
    }

    void Import()
    {
        using var d = new Forms.OpenFileDialog { Filter = "Pranata layout|*.json" };
        if (d.ShowDialog() != Forms.DialogResult.OK) return;
        var other = Layout.Load(d.FileName);
        if (other.Fences.Count == 0) { MessageBox.Show("No fences found in that file.", "Pranata"); return; }
        layout.TakeSnapshot("Before import");
        layout.Fences = other.Fences; layout.Look = other.Look; layout.SnapGrid = other.SnapGrid;
        Save(); ShowAll();
    }

    void ShowAll()
    {
        // Open settings windows would keep editing the replaced objects.
        foreach (var s in Application.Current.Windows.OfType<SettingsWindow>().ToList()) s.Close();
        foreach (var w in windows) w.Close();
        windows.Clear();
        foreach (var f in layout.Fences) Add(f);
        hidden = peek = false;
        RestoreIcons();
    }

    void Add(Fence f)
    {
        // Bring back fences left on a monitor that is no longer connected.
        var right = SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth;
        var bottom = SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight;
        if (f.X > right - 50 || f.Y > bottom - 30 || f.X + f.Width < SystemParameters.VirtualScreenLeft + 50 || f.Y < SystemParameters.VirtualScreenTop)
            (f.X, f.Y) = (60, 60);
        var w = new FenceWindow(f, this);
        windows.Add(w);
        w.Show();
        if (peek) w.Peek(true);
    }

    public void Duplicate(Fence source)
    {
        if (hidden) ToggleHidden();
        var copy = Layout.Clone(new List<Fence> { source })[0];
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Title = source.Title + " (Copy)";
        copy.X += 24;
        copy.Y += 24;
        copy.Items.Clear();
        copy.Rules.Clear();
        layout.Fences.Add(copy);
        Add(copy);
        Save();
    }

    void ToggleLockAll()
    {
        var lockAll = layout.Fences.Any(f => !f.Locked);
        foreach (var f in layout.Fences) f.Locked = lockAll;
        foreach (var w in windows) w.Render();
        Save();
    }

    static void ShowAbout()
    {
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3);
        MessageBox.Show($"Pranata {version}\nDesktop fences for Windows 10/11.\n\nCtrl+Alt+P: peek above windows\nCtrl+Alt+H: hide or show fences\n\nBy Faizal", "About Pranata");
    }

    void RollAll(bool rolledUp)
    {
        foreach (var w in windows) { w.Fence.RolledUp = rolledUp; w.Render(); }
        Save();
    }

    void ArrangeGrid()
    {
        const double gap = 20;
        var area = SystemParameters.WorkArea;
        double x = area.Left + gap, y = area.Top + gap, rowHeight = 0;
        foreach (var w in windows.Where(w => !w.Fence.Locked))
        {
            var f = w.Fence;
            if (x + f.Width > area.Right && x > area.Left + gap) { x = area.Left + gap; y += rowHeight + gap; rowHeight = 0; }
            w.Left = f.X = x;
            w.Top = f.Y = y;
            x += f.Width + gap;
            rowHeight = Math.Max(rowHeight, w.Height);
        }
        Save();
    }

    public void Remove(FenceWindow w)
    {
        layout.Fences.Remove(w.Fence);
        windows.Remove(w);
        w.Close();
        Save();
    }

    void NewFence(string title, string? portal = null)
    {
        if (hidden) ToggleHidden();
        var f = new Fence { Title = title, PortalPath = portal, X = 80 + 24 * windows.Count, Y = 80 + 24 * windows.Count };
        layout.Fences.Add(f);
        Add(f);
        Save();
    }

    void NewPortal()
    {
        using var d = new Forms.FolderBrowserDialog();
        if (d.ShowDialog() == Forms.DialogResult.OK) NewFence(new DirectoryInfo(d.SelectedPath).Name, d.SelectedPath);
    }

    void SortDesktop()
    {
        var dirs = new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory };
        var files = dirs.Select(Environment.GetFolderPath).Where(Directory.Exists)
            .SelectMany(Directory.EnumerateFiles)
            .Where(p => (File.GetAttributes(p) & FileAttributes.Hidden) == 0);
        var n = layout.AutoSort(files);
        Save();
        foreach (var w in windows) w.Render();
        tray.ShowBalloonTip(3000, "Pranata", $"{n} item(s) sorted. No files were moved.", Forms.ToolTipIcon.Info);
    }

    void ToggleHidden()
    {
        hidden = !hidden;
        foreach (var w in windows) { if (hidden) w.Hide(); else w.Show(); }
        if (!hidden) RestoreIcons();
    }

    void TogglePeek()
    {
        if (hidden) ToggleHidden();
        peek = !peek;
        foreach (var w in windows) w.Peek(peek);
    }

    IntPtr OnMessage(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg != Native.WM_HOTKEY) return IntPtr.Zero;
        if (w.ToInt32() == 1) TogglePeek(); else ToggleHidden();
        handled = true;
        return IntPtr.Zero;
    }

    static bool StartsWithWindows()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue("Pranata") is not null;
    }

    static void ToggleStartup()
    {
        var on = StartsWithWindows();
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) k.DeleteValue("Pranata", false);
        else k.SetValue("Pranata", $"\"{Environment.ProcessPath}\"");
    }

    void BuildTray()
    {
        var m = tray.ContextMenuStrip!.Items;
        m.Clear();
        m.Add("New fence", null, (_, _) => NewFence("New Fence"));
        m.Add("New folder portal...", null, (_, _) => NewPortal());
        m.Add("Auto-sort desktop files", null, (_, _) => SortDesktop());
        m.Add("Appearance settings...", null, (_, _) => new SettingsWindow(layout.Look, Refresh, Save).Show());
        var snap = new Forms.ToolStripMenuItem("Snap to grid");
        foreach (var n in new[] { 0, 10, 20, 40 })
            snap.DropDownItems.Add(new Forms.ToolStripMenuItem(n == 0 ? "Off" : $"{n} px", null, (_, _) => { layout.SnapGrid = n; Save(); }) { Checked = layout.SnapGrid == n });
        m.Add(snap);
        m.Add(new Forms.ToolStripMenuItem("Double-click desktop to hide", null, (_, _) =>
        {
            layout.DoubleClickHide = !layout.DoubleClickHide;
            if (!layout.DoubleClickHide && hidden) ToggleHidden();
            Save(); WatchDesktop();
        }) { Checked = layout.DoubleClickHide });
        m.Add("Export layout...", null, (_, _) => Export());
        m.Add("Import layout...", null, (_, _) => Import());
        m.Add(new Forms.ToolStripSeparator());
        m.Add("Peek (Ctrl+Alt+P)", null, (_, _) => TogglePeek());
        m.Add("Hide / show fences (Ctrl+Alt+H)", null, (_, _) => ToggleHidden());
        m.Add("Hide / show Windows desktop icons", null, (_, _) => Native.ToggleDesktopIcons());
        m.Add("Roll up all", null, (_, _) => RollAll(true));
        m.Add("Roll down all", null, (_, _) => RollAll(false));
        m.Add(new Forms.ToolStripMenuItem("Lock all fence positions", null, (_, _) => ToggleLockAll())
        {
            Checked = layout.Fences.Count > 0 && layout.Fences.All(f => f.Locked)
        });
        m.Add("Arrange fences in grid", null, (_, _) => ArrangeGrid());
        m.Add(new Forms.ToolStripSeparator());
        m.Add("Save snapshot...", null, (_, _) =>
        {
            var n = Prompt.Ask("Snapshot name", DateTime.Now.ToString("yyyy-MM-dd HH.mm"));
            if (!string.IsNullOrWhiteSpace(n)) { layout.TakeSnapshot(n); Save(); }
        });
        var restore = new Forms.ToolStripMenuItem("Restore snapshot") { Enabled = layout.Snapshots.Count > 0 };
        foreach (var s in layout.Snapshots)
            restore.DropDownItems.Add(s.Name, null, (_, _) => { layout.Restore(s.Name); Save(); ShowAll(); });
        m.Add(restore);
        m.Add(new Forms.ToolStripMenuItem("Start with Windows", null, (_, _) => ToggleStartup()) { Checked = StartsWithWindows() });
        m.Add(new Forms.ToolStripSeparator());
        m.Add("About", null, (_, _) => ShowAbout());
        m.Add("Exit", null, (_, _) => Application.Current.Shutdown());
    }

    public void Dispose() { desktopClicks?.Dispose(); RestoreIcons(); tray.Visible = false; tray.Dispose(); hotkeys.Dispose(); }
}
