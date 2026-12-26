using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Pranata.Core;

public enum SortMode { Manual, Name, Type, Newest }
public enum TitleAlign { Left, Center, Right }

[AttributeUsage(AttributeTargets.Property)]
public class SliderAttribute(double min, double max) : Attribute { public double Min => min; public double Max => max; }

/// <summary>Every visual setting. The settings window is generated from these properties.</summary>
public record Look
{
    public string Background { get; set; } = "#171A2B";
    [Slider(0.05, 1)] public double Opacity { get; set; } = 0.86;
    public string HeaderColor { get; set; } = "#22FFFFFF";
    public string TextColor { get; set; } = "#F4F5FA";
    public string BorderColor { get; set; } = "#40FFFFFF";
    [Slider(0, 5)] public double BorderWidth { get; set; } = 1;
    [Slider(0, 28)] public double CornerRadius { get; set; } = 14;
    public bool Shadow { get; set; } = true;
    public string Font { get; set; } = "Segoe UI";
    [Slider(9, 20)] public double FontSize { get; set; } = 12;
    [Slider(26, 56)] public double HeaderHeight { get; set; } = 36;
    public TitleAlign TitleAlignment { get; set; } = TitleAlign.Left;
    [Slider(16, 64)] public double IconSize { get; set; } = 36;
    [Slider(0, 20)] public double Spacing { get; set; } = 4;
    public bool ShowLabels { get; set; } = true;
    public bool ListView { get; set; }
    public bool SingleClickOpen { get; set; }
    public bool HoverFade { get; set; }
    [Slider(0.15, 1)] public double HoverOpacity { get; set; } = 0.5;
    public bool HoverAutoUnroll { get; set; }
}

public class Fence
{
    public Look? Look { get; set; }
    public bool Locked { get; set; }
    public SortMode Sort { get; set; }
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "New Fence";
    public double X { get; set; } = 100;
    public double Y { get; set; } = 100;
    public double Width { get; set; } = 320;
    public double Height { get; set; } = 240;
    public bool RolledUp { get; set; }
    /// <summary>Background chosen for this fence. Null follows the global look.</summary>
    public string? Tint { get; set; }
    /// <summary>Read from older layouts only; moved into Tint on load.</summary>
    public string? Color { get; set; }
    /// <summary>When set, the fence mirrors this folder (folder portal).</summary>
    public string? PortalPath { get; set; }
    /// <summary>References only: files are never moved.</summary>
    public List<string> Items { get; set; } = new();
    /// <summary>Extensions such as ".pdf" that auto-sort sends here.</summary>
    public List<string> Rules { get; set; } = new();
}

public class Snapshot
{
    public string Name { get; set; } = "";
    public List<Fence> Fences { get; set; } = new();
}

public class Layout
{
    public Look Look { get; set; } = new();
    public int SnapGrid { get; set; } = 10;
    public bool DoubleClickHide { get; set; } = true;
    /// <summary>Set while the app has the desktop icons hidden, so a restart can bring them back.</summary>
    public bool IconsHidden { get; set; }
    public Look LookFor(Fence f) => f.Look ?? (f.Tint is null ? Look : Look with { Background = f.Tint });
    public List<Fence> Fences { get; set; } = new();
    public List<Snapshot> Snapshots { get; set; } = new();

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static List<Fence> Clone(List<Fence> f) =>
        JsonSerializer.Deserialize<List<Fence>>(JsonSerializer.Serialize(f))!;

    public void TakeSnapshot(string name)
    {
        Snapshots.RemoveAll(s => s.Name == name);
        Snapshots.Add(new Snapshot { Name = name, Fences = Clone(Fences) });
    }

    public bool Restore(string name)
    {
        var s = Snapshots.Find(s => s.Name == name);
        if (s is null) return false;
        Fences = Clone(s.Fences);
        return true;
    }

    /// <summary>Puts a path in one fence only, taking it out of any other.</summary>
    public void AddItem(Fence target, string path)
    {
        foreach (var f in Fences) f.Items.RemoveAll(i => string.Equals(i, path, StringComparison.OrdinalIgnoreCase));
        target.Items.Add(path);
    }

    /// <summary>Folder portal contents. Filters and sorts before applying the limit.</summary>
    public static List<string> ListFolder(string folder, SortMode sort, string filter = "", int limit = 300)
    {
        try
        {
            var paths = new DirectoryInfo(folder).EnumerateFileSystemInfos()
                .Where(i => (i.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                .Where(i => i.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .Select(i => i.FullName);
            return Sorted(paths, sort == SortMode.Manual ? SortMode.Name : sort).Take(limit).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(); }
    }

    /// <summary>Adds each path to the first fence whose rule matches. Skips paths already fenced.</summary>
    public int AutoSort(IEnumerable<string> paths)
    {
        var used = new HashSet<string>(Fences.SelectMany(f => f.Items), StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var p in paths)
        {
            if (used.Contains(p)) continue;
            var ext = Path.GetExtension(p);
            var target = Fences.Find(f => f.PortalPath is null &&
                f.Rules.Contains(ext, StringComparer.OrdinalIgnoreCase));
            if (target is null) continue;
            target.Items.Add(p);
            used.Add(p);
            added++;
        }
        return added;
    }

    public static IEnumerable<string> Sorted(IEnumerable<string> p, SortMode mode) => mode switch
    {
        SortMode.Name => p.OrderBy(Path.GetFileName, StringComparer.CurrentCultureIgnoreCase),
        SortMode.Type => p.OrderBy(Path.GetExtension, StringComparer.OrdinalIgnoreCase).ThenBy(Path.GetFileName),
        SortMode.Newest => p.OrderByDescending(File.GetLastWriteTimeUtc),
        _ => p
    };

    public static List<string> ParseRules(string text) =>
        text.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(r => "." + r.TrimStart('*', '.').ToLowerInvariant())
            .Where(r => r.Length > 1).Distinct().ToList();

    public static Layout Load(string file)
    {
        if (!File.Exists(file)) return new Layout();
        try { return (JsonSerializer.Deserialize<Layout>(File.ReadAllText(file)) ?? new Layout()).Repair(); }
        catch (JsonException)
        {
            File.Copy(file, file + ".bad", true); // keep the damaged file for recovery
            return new Layout { Damaged = true };
        }
    }

    /// <summary>True when the file could not be read and a copy was saved beside it.</summary>
    [JsonIgnore] public bool Damaged { get; private set; }

    // A hand-edited or imported file can hold nulls or sizes that would crash the UI.
    Layout Repair()
    {
        Look = Clamp(Look ?? new());
        Fences = RepairFences(Fences);
        Snapshots ??= new();
        Snapshots.RemoveAll(s => s is null);
        foreach (var s in Snapshots) { s.Name ??= ""; s.Fences = RepairFences(s.Fences); }
        return this;
    }

    static List<Fence> RepairFences(List<Fence>? fences)
    {
        fences ??= new();
        fences.RemoveAll(f => f is null);
        foreach (var f in fences)
        {
            f.Id ??= Guid.NewGuid().ToString("N");
            f.Title ??= "Fence";
            f.Items ??= new();
            f.Items.RemoveAll(string.IsNullOrEmpty);
            f.Rules ??= new();
            f.Width = Math.Max(160, f.Width);
            f.Height = Math.Max(100, f.Height);
            if (f.Look is not null) Clamp(f.Look);
            // #1E293B was the old default for every fence, so it was never a real choice.
            if (f.Color is not null && f.Color != "#1E293B") f.Tint ??= f.Color;
            f.Color = null;
        }
        return fences;
    }

    static Look Clamp(Look look)
    {
        var defaults = new Look();
        foreach (var p in typeof(Look).GetProperties())
        {
            if (p.GetValue(look) is null) p.SetValue(look, p.GetValue(defaults));
            if (p.GetCustomAttribute<SliderAttribute>() is { } range)
                p.SetValue(look, Math.Clamp((double)p.GetValue(look)!, range.Min, range.Max));
        }
        return look;
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(this, Json));
        File.Move(file + ".tmp", file, true);
    }
}
