using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;

namespace LuluPet;

// Deterministic samples from the production motion controller and renderer, not a video mock-up.
internal static class MotionStudy
{
    private const int Fps = 30, Columns = 8, Width = 272, Height = 352;
    private static readonly Rectangle Crop = new(56, 6, Width, Height);

    public static void Export(string directory, SpriteBank art)
    {
        directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(directory);
        if (Directory.EnumerateFiles(directory).Any())
            throw new IOException("请为动作试镜指定一个没有文件的新目录。");
        using var rig = new PetRig(art, discoverExternal: false);
        using var frame = new Bitmap(384, 384, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(frame);
        var scene = new Scene(new Rectangle(0, 0, 1600, 900), 1);
        var far = new Point(9999, 9999);
        var themes = new[] { ("rose", Outfit.Rose), ("mist", Outfit.Mist), ("laurel", Outfit.Laurel) };
        var shots = new[] { ("wave", ActionState.Wave, 45, 0), ("stretch", ActionState.Stretch, 70, 0),
            ("bow", ActionState.Bow, 50, 0), ("blink", ActionState.Idle, 31, 165), ("relay", ActionState.Wave, 115, 0) };
        foreach (var (theme, outfit) in themes)
        foreach (var (shot, action, frames, preroll) in shots)
        {
            var motion = new PetMotion(new Random(7)) { Roam = false, Follow = false };
            motion.Place(scene);
            void Tick() => motion.Tick(1d / (Fps * 2), scene, far, false, false);
            for (int i = 0; i < preroll; i++) Tick();
            if (action != ActionState.Idle) motion.Act(action);
            using var atlas = new Bitmap(Width * Columns, Height * ((frames + Columns - 1) / Columns), PixelFormat.Format32bppPArgb);
            using (var sheet = Graphics.FromImage(atlas))
            {
                sheet.CompositingMode = CompositingMode.SourceCopy;
                for (int i = 0; i < frames; i++)
                {
                    // Actual user interruptions, not three independently reset clips.
                    if (shot == "relay" && i == 16) motion.Act(ActionState.Stretch);
                    if (shot == "relay" && i == 58) motion.Act(ActionState.Bow);
                    g.Clear(Color.Transparent);
                    rig.Render(g, motion.GetPose(), outfit, 1);
                    g.Flush();
                    sheet.DrawImage(frame, new Rectangle((i % Columns) * Width, (i / Columns) * Height, Width, Height), Crop, GraphicsUnit.Pixel);
                    Tick(); Tick();
                }
            }
            atlas.Save(Path.Combine(directory, $"{theme}-{shot}.png"), ImageFormat.Png);
        }
        using var template = Assembly.GetExecutingAssembly().GetManifestResourceStream("LuluPet.MotionStudy.html")
            ?? throw new InvalidDataException("缺少动作试镜页面。");
        using var page = File.Create(Path.Combine(directory, "index.html"));
        template.CopyTo(page);
    }
}
