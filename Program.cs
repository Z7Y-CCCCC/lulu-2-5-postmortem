using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace LuluPet;

internal static class Program
{
    public const string PetName = "Lulu";
    public const string SettingsDirectory = "LuluPet";
    private const string InstanceMutex = @"Local\LuluDesktopPet";
    public const string Title = PetName + " 桌宠";

    [STAThread]
    static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var mutex = new Mutex(true, InstanceMutex, out var first);
        var smoke = args.Length == 2 && args[0] == "--smoke-test" ? args[1] : null;
        var exportTemplate = args.Length == 2 && args[0] == "--export-vpet-template" ? args[1] : null;
        var exportMistTemplate = args.Length == 2 && args[0] == "--export-vpet-template-mist" ? args[1] : null;
        var study = args.Length == 2 && args[0] == "--motion-study" ? args[1] : null;
        if (!first && smoke is null && study is null && exportTemplate is null && exportMistTemplate is null)
        {
            MessageBox.Show(PetName + "已经在运行。可从任务栏通知区域找回。", Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        try
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            using var sprites = new SpriteBank();
            if (study is not null)
            {
                MotionStudy.Export(study, sprites);
                return;
            }
            if (exportTemplate is not null)
            {
                using var engine = new SpriteGraphEngine(sprites.Frames, discoverExternal: false, mistFrames: sprites.MistFrames);
                engine.ExportTemplate(exportTemplate, useMist: false);
                return;
            }
            if (exportMistTemplate is not null)
            {
                using var engine = new SpriteGraphEngine(sprites.Frames, discoverExternal: false, mistFrames: sprites.MistFrames);
                engine.ExportTemplate(exportMistTemplate, useMist: true);
                return;
            }
            if (smoke is not null)
            {
                SmokeTest.Run(smoke, sprites);
                return;
            }
            using var ctx = new PetContext(sprites, PetPreferences.Load());
            Application.Run(ctx);
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            if (smoke is not null) File.WriteAllText(smoke + ".error.txt", error.ToString());
            else if (study is not null) Console.Error.WriteLine(error);
            else MessageBox.Show(PetName + "没能启动或需要重新启动。\n\n" + error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

internal sealed class SpriteBank : IDisposable
{
    public Icon Icon { get; }
    public Bitmap Canonical { get; }
    public IReadOnlyDictionary<string, Bitmap> Frames { get; }
    public IReadOnlyDictionary<string, Bitmap> MistFrames { get; }

    public SpriteBank()
    {
        var assembly = Assembly.GetExecutingAssembly();
        const string prefix = "LuluPet.Sprites.";
        const string mistPrefix = "LuluPet.SpritesMist.";
        var loaded = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        var loadedMist = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        foreach (var resName in assembly.GetManifestResourceNames())
        {
            if (!resName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                continue;
            Dictionary<string, Bitmap>? target = null;
            string? activePrefix = null;
            if (resName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                target = loaded;
                activePrefix = prefix;
            }
            else if (resName.StartsWith(mistPrefix, StringComparison.OrdinalIgnoreCase))
            {
                target = loadedMist;
                activePrefix = mistPrefix;
            }
            if (target is null || activePrefix is null) continue;
            var key = resName[activePrefix.Length..^4];
            using var stream = assembly.GetManifestResourceStream(resName);
            if (stream is null) continue;
            using var raw = new Bitmap(stream);
            var pargb = new Bitmap(raw.Width, raw.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(pargb))
            {
                g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.DrawImage(raw, 0, 0, raw.Width, raw.Height);
            }
            target[key] = pargb;
        }
        if (!loaded.TryGetValue("idle-0", out var idle0))
            throw new InvalidDataException("缺少角色原画。");
        using var iconStream = assembly.GetManifestResourceStream(prefix + "pet.ico")
            ?? throw new InvalidDataException("缺少托盘图标。");
        using var icon = new Icon(iconStream);
        Canonical = idle0.Clone(new Rectangle(0, 0, idle0.Width, idle0.Height), idle0.PixelFormat);
        Frames = loaded;
        MistFrames = loadedMist;
        Icon = (Icon)icon.Clone();
    }

    public void Dispose()
    {
        foreach (var bmp in Frames.Values) bmp.Dispose();
        foreach (var bmp in MistFrames.Values) bmp.Dispose();
        Canonical.Dispose();
        Icon.Dispose();
    }
}

internal sealed class PetPreferences
{
    private static readonly string PathName = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Program.SettingsDirectory, "settings.json");
    public bool Follow { get; set; } = true;
    public bool Roam { get; set; } = true;
    public bool Paused { get; set; }
    public bool Calm { get; set; } = !ClientAnimationEnabled();
    public bool Top { get; set; } = true;
    public bool TimerNotification { get; set; } = true;
    public bool FocusQuiet { get; set; } = true;
    public bool AutomaticExpressions { get; set; } = true;
    public int Pats { get; set; }
    public int Treats { get; set; }
    public int Plays { get; set; }
    public Outfit Outfit { get; set; }
    public Outfit? SavedOutfit { get; set; }
    public OutfitPreset?[] OutfitSlots { get; set; } = new OutfitPreset?[3];
    public CompanionJournal? Journal { get; set; }
    public string? ActivePack { get; set; }
    public int Size { get; set; } = 240;
    public string? ScreenName { get; set; }
    public double? ScreenX { get; set; }

    public static PetPreferences Load(string? path = null)
    {
        try
        {
            var p = JsonSerializer.Deserialize<PetPreferences>(File.ReadAllText(path ?? PathName));
            if (p != null)
            {
                if (p.Size is not (184 or 240 or 310)) p.Size = 240;
                if (p.ScreenX is { } x && (!double.IsFinite(x) || x < 0 || x > 1)) p.ScreenX = null;
                p.Pats=Math.Max(0,p.Pats);p.Treats=Math.Max(0,p.Treats);p.Plays=Math.Max(0,p.Plays);
                p.Outfit=p.Outfit.Normalize();
                p.SavedOutfit=p.SavedOutfit?.Normalize();
                p.OutfitSlots = OutfitCollection.Normalize(p.OutfitSlots);
                p.GetJournal().Normalize(p.Pats, p.Treats, p.Plays);
                return p;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return new();
    }

    public CompanionJournal GetJournal() => Journal ??= new()
    {
        Lifetime = new InteractionCounts(Math.Max(0, Pats), Math.Max(0, Treats), Math.Max(0, Plays), 0, 0, 0, 0)
    };

    public bool Save(string? path = null)
    {
        path ??= PathName;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            var pending = path + ".tmp";
            File.WriteAllText(pending, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(pending, path, true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static bool ClientAnimationEnabled() =>
        !SystemParametersInfo(0x1042, 0, out var enabled, 0) || enabled != 0;

    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint parameter, out int value, uint flags);
}
