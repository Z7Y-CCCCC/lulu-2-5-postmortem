using System.Drawing.Imaging;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LuluPet;

internal sealed record VPetPackManifest(
    string? Id = null,
    string? Name = null,
    string? Author = null,
    string? Version = null,
    string? Rating = null,
    int? BaseSize = null,
    float? AnchorX = null,
    float? AnchorY = null,
    int? DefaultFrameMs = null,
    int? DefaultCrossfadeMs = null,
    bool? FallbackToBuiltin = null);

internal sealed record VPetActionConfig(
    int? DefaultFrameMs = null,
    int? CrossfadeMs = null,
    bool? SyncToGait = null,
    bool? MirrorWithFacing = null,
    bool? Breathing = null,
    float? OffsetX = null,
    float? OffsetY = null);

// Loads VPet-compatible external PNG sequence packs from Packs/<PackName>/<action>/{A_Start,B_Loop,C_End}
// and builds / exports the built-in 39-frame Lulu Rose pack.
internal static partial class VPetPackLoader
{
    public const string BuiltinPackId = "builtin:lulu-rose";
    public const string BuiltinMistPackId = "builtin:lulu-mist";

    public static readonly string[] CoreActions =
    [
        "idle", "run", "brake", "jump", "drag", "drop", "land",
        "wave", "pet", "yawn", "sit", "sleep", "wake"
    ];

    public static readonly string[] AllActions =
    [
        "idle", "run", "brake", "jump", "drag", "drop", "land",
        "wave", "pet", "shift", "nod", "stretch", "bow",
        "treat", "play", "dance", "yawn", "sit", "sleep", "wake"
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    [GeneratedRegex(@"^(?<name>.+?)_(?<ms>\d+)(?:ms)?_(?<count>\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex StripPattern();

    [GeneratedRegex(@"^(?<name>.+?)_(?<ms>\d+)(?:ms)?$", RegexOptions.IgnoreCase)]
    private static partial Regex FrameDurationPattern();

    [GeneratedRegex(@"(\d+)", RegexOptions.Compiled)]
    private static partial Regex NumberTokens();

    public static string PreferredPacksDirectory()
    {
        var baseDir = AppContext.BaseDirectory;
        var besideExe = Path.Combine(baseDir, "Packs");
        if (Directory.Exists(besideExe)) return besideExe;
        var current = Path.Combine(Environment.CurrentDirectory, "Packs");
        if (Directory.Exists(current)) return current;
        return besideExe;
    }

    public static IReadOnlyList<string> SearchDirectories()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Packs"),
            Path.Combine(Environment.CurrentDirectory, "Packs")
        };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var dir in candidates)
        {
            try
            {
                var full = Path.GetFullPath(dir);
                if (seen.Add(full) && Directory.Exists(full))
                    result.Add(full);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        return result;
    }

    public static VPetPack BuildBuiltinPack(IReadOnlyDictionary<string, Bitmap> frames) =>
        BuildStandard39Pack(frames, BuiltinPackId, "玫瑰原装（内置 39 帧原画）");

    public static VPetPack BuildBuiltinMistPack(IReadOnlyDictionary<string, Bitmap> frames) =>
        BuildStandard39Pack(frames, BuiltinMistPackId, "雾蓝学院（内置 39 帧原画）");

    private static VPetPack BuildStandard39Pack(IReadOnlyDictionary<string, Bitmap> frames, string packId, string packName)
    {
        VPetFrame F(string key, int ms, float offsetX = 0f, float offsetY = 0f, bool flip = false)
        {
            var bmp = frames.TryGetValue(key, out var found) ? found : frames["idle-0"];
            return new VPetFrame(bmp, ms, offsetX, offsetY, flip, key);
        }

        // Built-in core action library: ONLY dedicated hand-drawn 2D sprite sequences (13 states = 7 cohesive core actions),
        // crisp opaque VPet playback with zero flicker and exact timing alignment to PetMotion physics.
        var clips = new Dictionary<string, VPetClip>(StringComparer.OrdinalIgnoreCase)
        {
            ["idle"] = new(
                "idle",
                Start: [],
                Loop: [F("idle-0", 1000)],
                End: [],
                CrossfadeMs: 0,
                Breathing: false,
                OffsetX: 2f),

            ["run"] = new(
                "run",
                Start: [],
                Loop:
                [
                    F("run-0", 75), F("run-1", 75), F("run-2", 75), F("run-3", 75),
                    F("run-4", 75), F("run-5", 75), F("run-6", 75), F("run-7", 75)
                ],
                End: [],
                SyncToGait: true,
                CrossfadeMs: 0,
                MirrorWithFacing: true,
                Breathing: false,
                OffsetX: 0f),

            ["brake"] = new(
                "brake",
                Start: [F("brake-0", 160)],
                Loop: [F("brake-1", 150)],
                End: [F("brake-2", 150)],
                CrossfadeMs: 0,
                MirrorWithFacing: true,
                Breathing: false,
                OffsetX: 0f),

            ["wave"] = new(
                "wave",
                Start: [F("wave-0", 180)],
                Loop: [F("wave-1", 200), F("wave-2", 200)],
                End: [F("wave-3", 260)],
                CrossfadeMs: 0,
                Breathing: false,
                OffsetX: 2f),

            ["jump"] = new(
                "jump",
                Start: [F("jump-0", 165), F("jump-1", 115)],
                Loop: [F("jump-2", 240)],
                End: [F("jump-3", 155)],
                CrossfadeMs: 0,
                Breathing: false,
                OffsetX: 2f),

            ["land"] = new(
                "land",
                Start: [F("jump-4", 200)],
                Loop: [],
                End: [F("jump-5", 200)],
                CrossfadeMs: 0,
                Breathing: false,
                OffsetX: 2f),

            ["drag"] = new(
                "drag",
                Start: [],
                Loop: [F("jump-6", 220), F("jump-7", 220)],
                End: [],
                CrossfadeMs: 0,
                Breathing: false,
                OffsetX: 2f),

            ["drop"] = new(
                "drop",
                Start: [],
                Loop: [F("jump-3", 180)],
                End: [],
                CrossfadeMs: 0,
                Breathing: false,
                OffsetX: 2f),

            ["yawn"] = new(
                "yawn",
                Start: [F("rest-0", 140)],
                Loop: [F("rest-1", 470)],
                End: [F("rest-0", 120)],
                CrossfadeMs: 0,
                Breathing: false,
                OffsetX: 2f),

            ["sit"] = new(
                "sit",
                Start: [F("rest-2", 320)],
                Loop: [],
                End: [F("rest-3", 330)],
                CrossfadeMs: 0,
                Breathing: false,
                OffsetX: 2f),

            ["sleep"] = new(
                "sleep",
                Start: [],
                Loop: [F("rest-4", 1100), F("rest-5", 1100)],
                End: [],
                CrossfadeMs: 0,
                Breathing: false,
                OffsetX: 2f),

            ["wake"] = new(
                "wake",
                Start: [F("rest-3", 180)],
                Loop: [F("rest-2", 200)],
                End: [F("rest-0", 200)],
                CrossfadeMs: 0,
                Breathing: false,
                OffsetX: 2f),

            ["pet"] = new(
                "pet",
                Start: [F("idle-3", 220)],
                Loop: [F("idle-2", 910)],
                End: [F("idle-0", 220)],
                CrossfadeMs: 0,
                Breathing: false,
                OffsetX: 2f)
        };

        var variants = new VPetIdleVariants(
            Blink: F("idle-2", 180),
            LookUp: F("idle-4", 240),
            LookSide: F("idle-5", 240),
            Tilt: F("idle-3", 240));

        // Builtin pack borrows bitmaps owned by SpriteBank so ownedBitmaps stays empty.
        return new VPetPack(
            id: packId,
            name: packName,
            author: "LuluPet",
            version: "2.3",
            rating: "SFW",
            baseSize: 384,
            anchorX: 195f,
            anchorY: 347f,
            defaultFrameMs: 125,
            defaultCrossfadeMs: 48,
            isBuiltin: true,
            fallbackToBuiltin: false,
            sourceDirectory: null,
            clips: clips,
            idleVariants: variants,
            ownedBitmaps: []);
    }

    public static List<VPetPack> DiscoverExternalPacks(IEnumerable<string>? extraRoots = null)
    {
        var packs = new List<VPetPack>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var roots = SearchDirectories().ToList();
        if (extraRoots is not null)
        {
            foreach (var r in extraRoots)
                if (Directory.Exists(r) && !roots.Contains(r, StringComparer.OrdinalIgnoreCase))
                    roots.Add(r);
        }

        foreach (var root in roots)
        {
            IEnumerable<string> dirs;
            try { dirs = Directory.EnumerateDirectories(root); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }

            foreach (var dir in dirs.OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                var loaded = TryLoadPack(dir);
                if (loaded is null) continue;
                if (!seenIds.Add(loaded.Id))
                {
                    loaded.Dispose();
                    continue;
                }
                packs.Add(loaded);
            }
        }
        return packs;
    }

    public static VPetPack? TryLoadPack(string packDirectory)
    {
        if (!Directory.Exists(packDirectory)) return null;

        VPetPackManifest? manifest = null;
        var manifestPath = Path.Combine(packDirectory, "pack.json");
        if (File.Exists(manifestPath))
        {
            try { manifest = JsonSerializer.Deserialize<VPetPackManifest>(File.ReadAllText(manifestPath), JsonOptions); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
        }

        // Strict SFW content-rating guard
        string rating = string.IsNullOrWhiteSpace(manifest?.Rating) ? "SFW" : manifest.Rating.Trim();
        if (!string.Equals(rating, "SFW", StringComparison.OrdinalIgnoreCase))
            return null;

        string folderName = Path.GetFileName(packDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        string id = string.IsNullOrWhiteSpace(manifest?.Id) ? folderName : manifest.Id.Trim();
        string name = string.IsNullOrWhiteSpace(manifest?.Name) ? folderName : manifest.Name.Trim();
        string author = string.IsNullOrWhiteSpace(manifest?.Author) ? "Custom" : manifest.Author.Trim();
        string version = string.IsNullOrWhiteSpace(manifest?.Version) ? "1.0" : manifest.Version.Trim();
        int defaultFrameMs = Math.Clamp(manifest?.DefaultFrameMs ?? 125, 16, 4000);
        int defaultCrossfadeMs = Math.Clamp(manifest?.DefaultCrossfadeMs ?? 48, 0, 240);
        bool fallbackToBuiltin = manifest?.FallbackToBuiltin ?? true;

        var owned = new List<Bitmap>();
        var clips = new Dictionary<string, VPetClip>(StringComparer.OrdinalIgnoreCase);
        int detectedBaseSize = manifest?.BaseSize ?? 0;

        try
        {
            foreach (var action in AllActions)
            {
                var actionDir = FindSubdirectoryIgnoreCase(packDirectory, action);
                if (actionDir is null) continue;

                VPetActionConfig? cfg = null;
                var cfgPath = Path.Combine(actionDir, "action.json");
                if (File.Exists(cfgPath))
                {
                    try { cfg = JsonSerializer.Deserialize<VPetActionConfig>(File.ReadAllText(cfgPath), JsonOptions); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
                }

                int frameMs = Math.Clamp(cfg?.DefaultFrameMs ?? defaultFrameMs, 16, 4000);
                var startDir = FindSubdirectoryIgnoreCase(actionDir, "A_Start");
                var loopDir = FindSubdirectoryIgnoreCase(actionDir, "B_Loop");
                var endDir = FindSubdirectoryIgnoreCase(actionDir, "C_End");

                var startFrames = startDir is not null ? LoadFramesFromDirectory(startDir, frameMs, owned, ref detectedBaseSize) : [];
                var loopFrames = loopDir is not null ? LoadFramesFromDirectory(loopDir, frameMs, owned, ref detectedBaseSize) : [];
                var endFrames = endDir is not null ? LoadFramesFromDirectory(endDir, frameMs, owned, ref detectedBaseSize) : [];

                // Also support flat action folder (e.g. wave/01_120.png) when no A_Start/B_Loop/C_End subfolders exist
                if (startFrames.Count == 0 && loopFrames.Count == 0 && endFrames.Count == 0)
                    loopFrames = LoadFramesFromDirectory(actionDir, frameMs, owned, ref detectedBaseSize);

                if (startFrames.Count == 0 && loopFrames.Count == 0 && endFrames.Count == 0)
                    continue;

                bool defaultSyncToGait = action == "run";
                bool defaultMirror = action is "run" or "brake" or "shift";
                bool defaultBreathing = action is "idle" or "wave" or "yawn" or "sleep" or "pet" or "treat";
                float defaultOffsetX = action is "run" or "brake" ? 0f : 2f;

                clips[action] = new VPetClip(
                    Action: action,
                    Start: startFrames,
                    Loop: loopFrames,
                    End: endFrames,
                    SyncToGait: cfg?.SyncToGait ?? defaultSyncToGait,
                    CrossfadeMs: Math.Clamp(cfg?.CrossfadeMs ?? defaultCrossfadeMs, 0, 240),
                    MirrorWithFacing: cfg?.MirrorWithFacing ?? defaultMirror,
                    Breathing: cfg?.Breathing ?? defaultBreathing,
                    OffsetX: cfg?.OffsetX ?? defaultOffsetX,
                    OffsetY: cfg?.OffsetY ?? 0f);
            }

            if (clips.Count == 0)
            {
                foreach (var b in owned) b.Dispose();
                return null;
            }

            // Optional idle gaze / blink variants under idle/{blink,look_up,look_side,tilt}
            VPetIdleVariants variants = new();
            var idleDir = FindSubdirectoryIgnoreCase(packDirectory, "idle");
            if (idleDir is not null)
            {
                VPetFrame? LoadVariant(string sub)
                {
                    var d = FindSubdirectoryIgnoreCase(idleDir, sub);
                    if (d is null) return null;
                    var list = LoadFramesFromDirectory(d, defaultFrameMs, owned, ref detectedBaseSize);
                    return list.Count > 0 ? list[0] : null;
                }
                variants = new VPetIdleVariants(
                    Blink: LoadVariant("blink"),
                    LookUp: LoadVariant("look_up"),
                    LookSide: LoadVariant("look_side"),
                    Tilt: LoadVariant("tilt"));
            }

            int baseSize = detectedBaseSize > 0 ? detectedBaseSize : 384;
            float scaleRatio = baseSize / 384f;
            float anchorX = manifest?.AnchorX ?? (195f * scaleRatio);
            float anchorY = manifest?.AnchorY ?? (347f * scaleRatio);

            return new VPetPack(
                id: id,
                name: name,
                author: author,
                version: version,
                rating: "SFW",
                baseSize: baseSize,
                anchorX: anchorX,
                anchorY: anchorY,
                defaultFrameMs: defaultFrameMs,
                defaultCrossfadeMs: defaultCrossfadeMs,
                isBuiltin: false,
                fallbackToBuiltin: fallbackToBuiltin,
                sourceDirectory: Path.GetFullPath(packDirectory),
                clips: clips,
                idleVariants: variants,
                ownedBitmaps: owned);
        }
        catch
        {
            foreach (var b in owned) b.Dispose();
            return null;
        }
    }

    public static string ExportTemplatePack(VPetPack builtin, string targetDirectory)
    {
        Directory.CreateDirectory(targetDirectory);
        bool isMist = string.Equals(builtin.Id, BuiltinMistPackId, StringComparison.OrdinalIgnoreCase);
        var manifest = new VPetPackManifest(
            Id: isMist ? "lulu-mist-template" : "lulu-rose-template",
            Name: isMist ? "雾蓝学院（VPet 序列帧模板）" : "玫瑰原装（VPet 序列帧模板）",
            Author: "LuluPet",
            Version: "1.0",
            Rating: "SFW",
            BaseSize: builtin.BaseSize,
            AnchorX: builtin.AnchorX,
            AnchorY: builtin.AnchorY,
            DefaultFrameMs: builtin.DefaultFrameMs,
            DefaultCrossfadeMs: builtin.DefaultCrossfadeMs,
            FallbackToBuiltin: true);

        File.WriteAllText(
            Path.Combine(targetDirectory, "pack.json"),
            JsonSerializer.Serialize(manifest, JsonOptions));

        foreach (var (action, clip) in builtin.Clips)
        {
            var actionDir = Path.Combine(targetDirectory, action);
            SavePhase(Path.Combine(actionDir, "A_Start"), clip.Start);
            SavePhase(Path.Combine(actionDir, "B_Loop"), clip.Loop);
            SavePhase(Path.Combine(actionDir, "C_End"), clip.End);
        }

        var idleRoot = Path.Combine(targetDirectory, "idle");
        if (builtin.IdleVariants.Blink is { } blink) SavePhase(Path.Combine(idleRoot, "blink"), [blink]);
        if (builtin.IdleVariants.LookUp is { } up) SavePhase(Path.Combine(idleRoot, "look_up"), [up]);
        if (builtin.IdleVariants.LookSide is { } side) SavePhase(Path.Combine(idleRoot, "look_side"), [side]);
        if (builtin.IdleVariants.Tilt is { } tilt) SavePhase(Path.Combine(idleRoot, "tilt"), [tilt]);

        File.WriteAllText(Path.Combine(targetDirectory, "使用说明.txt"),
            """
            LuluPet · VPet 序列帧动作包模板（全年龄 SFW）
            =============================================
            1. 复制本文件夹并重命名（例如 Packs/MyOutfit/），修改 pack.json 里的 id 和 name。
            2. 每个动作文件夹包含三段式目录：
               - A_Start/ : 起手/入场过渡帧（可留空）
               - B_Loop/  : 主体循环帧
               - C_End/   : 收招/复位过渡帧（可留空）
            3. 图片格式：透明背景 RGBA PNG（支持 384x384、512x512、1000x1000 等任意正方形画布，自动按比例缩放）。
            4. 帧时长命名规则（完全兼容 VPet PNGAnimation）：
               - 01_125.png      => 单帧，播放 125 毫秒（约 8 FPS）
               - run_75_8.png    => 横排 8 帧精灵条，每帧播放 75 毫秒（约 13.3 FPS）
               - 01.png          => 使用 pack.json 中的 defaultFrameMs
            5. 放好图片后，右键桌宠 -> 序列帧动作包 -> 重新扫描动作包，即可热切换实时预览！
            """);

        return Path.GetFullPath(targetDirectory);
    }

    private static void SavePhase(string dir, IReadOnlyList<VPetFrame> frames)
    {
        if (frames.Count == 0) return;
        Directory.CreateDirectory(dir);
        for (int i = 0; i < frames.Count; i++)
        {
            var f = frames[i];
            var file = Path.Combine(dir, $"{i + 1:D2}_{f.DurationMs}.png");
            f.Image.Save(file, ImageFormat.Png);
        }
    }

    private static List<VPetFrame> LoadFramesFromDirectory(
        string dir, int defaultFrameMs, List<Bitmap> owned, ref int detectedBaseSize)
    {
        var result = new List<VPetFrame>();
        var files = Directory.EnumerateFiles(dir, "*.png")
            .OrderBy(f => NaturalSortKey(Path.GetFileNameWithoutExtension(f)), StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var file in files)
        {
            var stem = Path.GetFileNameWithoutExtension(file);
            try
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var raw = new Bitmap(stream);
                if (raw.Width < 32 || raw.Height < 32 || raw.Width > 16384 || raw.Height > 4096)
                    continue;

                var stripMatch = StripPattern().Match(stem);
                if (stripMatch.Success &&
                    int.TryParse(stripMatch.Groups["ms"].Value, out int stripMs) &&
                    int.TryParse(stripMatch.Groups["count"].Value, out int frameCount) &&
                    frameCount >= 2 && frameCount <= 64 &&
                    raw.Width >= frameCount * 32)
                {
                    int cellW = raw.Width / frameCount;
                    int cellH = raw.Height;
                    if (detectedBaseSize == 0) detectedBaseSize = Math.Max(cellW, cellH);
                    int dur = Math.Clamp(stripMs, 16, 4000);
                    for (int k = 0; k < frameCount; k++)
                    {
                        var slice = new Bitmap(cellW, cellH, PixelFormat.Format32bppPArgb);
                        using (var g = Graphics.FromImage(slice))
                        {
                            g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                            g.DrawImage(raw, new Rectangle(0, 0, cellW, cellH),
                                new Rectangle(k * cellW, 0, cellW, cellH), GraphicsUnit.Pixel);
                        }
                        owned.Add(slice);
                        result.Add(new VPetFrame(slice, dur, Label: $"{stem}[{k}]"));
                    }
                    continue;
                }

                int duration = defaultFrameMs;
                var durMatch = FrameDurationPattern().Match(stem);
                if (durMatch.Success && int.TryParse(durMatch.Groups["ms"].Value, out int parsedMs))
                    duration = Math.Clamp(parsedMs, 16, 4000);

                if (detectedBaseSize == 0) detectedBaseSize = Math.Max(raw.Width, raw.Height);
                var bmp = VPetSequencer.ToPremultipliedBitmap(raw);
                owned.Add(bmp);
                result.Add(new VPetFrame(bmp, duration, Label: stem));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException)
            {
                // Ignore corrupt or locked individual PNGs safely
            }
        }
        return result;
    }

    private static string? FindSubdirectoryIgnoreCase(string parent, string childName)
    {
        var exact = Path.Combine(parent, childName);
        if (Directory.Exists(exact)) return exact;
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(parent))
            {
                var name = Path.GetFileName(dir);
                if (string.Equals(name, childName, StringComparison.OrdinalIgnoreCase))
                    return dir;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return null;
    }

    private static string NaturalSortKey(string input) =>
        NumberTokens().Replace(input, m => m.Value.PadLeft(8, '0'));
}
