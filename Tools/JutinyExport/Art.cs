using DatReaderWriter.DBObjs;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using WorldBuilder.Shared.Lib;
using Font = System.Drawing.Font;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using Vector2 = System.Numerics.Vector2;

// Jutiny title, splash, login and loading art, drawn procedurally and written
// over the retail JPEG RenderSurfaces (PFID_CUSTOM_RAW_JPEG).
static class Art {
    const uint TurbineSplash = 0x0600610D, CastSplash = 0x0600610F, AerbaxSplash = 0x06006EBC;
    const uint TownMap = 0x06004D5F;
    // Login screen backgrounds (current one with Asheron, plus older variants).
    static readonly uint[] LoginScreens = { 0x06007576, 0x06007075, 0x06006876, 0x06006217, 0x06004D63 };
    const string PreviewDir = @"C:\ACE\Build\art";

    public static bool Write(DefaultDatReaderWriter dats, int iteration, Image townMap, Dictionary<string, uint> professionArt) {
        Directory.CreateDirectory(PreviewDir);
        bool ok = true;
        string version = VersionLine();
        ok &= Save(dats, iteration, TurbineSplash, "splash1_logo", LogoCard(640, 480));
        ok &= Save(dats, iteration, CastSplash, "splash2_tower", TowerCard(640, 480));
        ok &= Save(dats, iteration, AerbaxSplash, "splash3_freedom", FreedomCard(640, 480, "FREEDOM AFOOT"));
        foreach (var id in LoginScreens)
            if (TryLoad(dats, id, out var retail)) using (retail) ok &= Save(dats, iteration, id, $"login_{id:X8}", LoginScreen(retail, version));
        ok &= Save(dats, iteration, TownMap, "town_map", Sepia(townMap, 471, 471));

        // Profession drawings shown behind the attribute sliders (one per template).
        foreach (var (name, id) in professionArt)
            ok &= SaveRaw(dats, iteration, id, "profession_" + name.Replace(' ', '_').ToLowerInvariant(), ProfessionSketch(427, 527, name.StartsWith("Soldier") ? "Soldier" : name));

        // Every other 640x480 JPEG is a retail loading screen showing Dereth content.
        int loading = 0;
        using var card = LifestoneCard(640, 480);
        var skip = new HashSet<uint> { TurbineSplash, CastSplash, AerbaxSplash };
        foreach (var id in dats.Dats.Portal.GetAllIdsOfType<RenderSurface>()) {
            if (skip.Contains(id) || !dats.TryGet<RenderSurface>(id, out var rs) || rs.Format != DatReaderWriter.Enums.PixelFormat.PFID_CUSTOM_RAW_JPEG) continue;
            using var ms = new MemoryStream(rs.SourceData);
            using var img = Image.FromStream(ms);
            if (img.Width != 640 || img.Height != 480) continue;
            rs.SourceData = Jpeg(card);
            if (dats.TrySave(rs, iteration)) loading++; else ok = false;
        }
        Console.WriteLine($"Loading screens replaced with Jutiny art: {loading}");
        return ok;
    }

    static bool Save(DefaultDatReaderWriter dats, int iteration, uint id, string name, Bitmap bmp) {
        using (bmp) {
            bmp.Save(Path.Combine(PreviewDir, name + ".png"), ImageFormat.Png);
            if (!dats.TryGet<RenderSurface>(id, out var rs)) { Console.WriteLine($"0x{id:X8} not found"); return false; }
            rs.SourceData = Jpeg(bmp);
            return JutinyFinalize.Report($"Art 0x{id:X8} ({name})", dats.TrySave(rs, iteration));
        }
    }

    // Uncompressed A8R8G8B8 surfaces (stored B, G, R, A).
    static bool SaveRaw(DefaultDatReaderWriter dats, int iteration, uint id, string name, Bitmap bmp) {
        using (bmp) {
            bmp.Save(Path.Combine(PreviewDir, name + ".png"), ImageFormat.Png);
            if (!dats.TryGet<RenderSurface>(id, out var rs) || rs.Width != bmp.Width || rs.Height != bmp.Height) {
                Console.WriteLine($"0x{id:X8} missing or not {bmp.Width}x{bmp.Height}");
                return false;
            }
            var data = new byte[bmp.Width * bmp.Height * 4];
            for (int y = 0; y < bmp.Height; y++)
                for (int x = 0; x < bmp.Width; x++) {
                    var c = bmp.GetPixel(x, y);
                    int i = (y * bmp.Width + x) * 4;
                    data[i] = c.B; data[i + 1] = c.G; data[i + 2] = c.R; data[i + 3] = 255;
                }
            rs.SourceData = data;
            return JutinyFinalize.Report($"Art 0x{id:X8} ({name})", dats.TrySave(rs, iteration));
        }
    }

    // Redraws only the login screens (title + version line) into already-finalized DATs, drawing
    // over the retail pictures from retailDats so an older version line is not painted over.
    public static bool WriteLoginScreens(DefaultDatReaderWriter dats, DefaultDatReaderWriter retailDats, int iteration) {
        Directory.CreateDirectory(PreviewDir);
        bool ok = true;
        string version = VersionLine();
        foreach (var id in LoginScreens) {
            if (!TryLoad(retailDats, id, out var retail)) { Console.WriteLine($"Retail login screen 0x{id:X8} missing"); ok = false; continue; }
            using (retail) ok &= Save(dats, iteration, id, $"login_{id:X8}", LoginScreen(retail, version));
        }
        Console.WriteLine($"Login screens: {version}");
        return ok;
    }

    static string VersionLine() {
        try {
            var v = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(@"C:\ACE\version.json"))!;
            return $"{v["Version"]}  -  Build {v["Build"]}";
        } catch { return ""; }
    }

    static bool TryLoad(DefaultDatReaderWriter dats, uint id, out Bitmap bmp) {
        bmp = null!;
        if (!dats.TryGet<RenderSurface>(id, out var rs) || rs.Format != DatReaderWriter.Enums.PixelFormat.PFID_CUSTOM_RAW_JPEG) return false;
        using var ms = new MemoryStream(rs.SourceData);
        bmp = new Bitmap(Image.FromStream(ms));
        return true;
    }

    static byte[] Jpeg(Bitmap bmp) {
        var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using var ps = new EncoderParameters(1);
        ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
        using var ms = new MemoryStream();
        bmp.Save(ms, codec, ps);
        return ms.ToArray();
    }

    // ------------------------------------------------------------- compositions

    static Bitmap LogoCard(int w, int h) {
        var bmp = Canvas(w, h, out var g);
        using (g) {
            g.Clear(Color.Black);
            using (var glow = new PathGradientBrush(Ellipse(w / 2f, h / 2f, w * 0.45f, h * 0.35f)) {
                CenterColor = Color.FromArgb(70, 214, 170, 74), SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) } })
                g.FillRectangle(glow, 0, 0, w, h);
            Title(g, "JUTINY", new RectangleF(0, h * 0.30f, w, h * 0.30f), h * 0.20f);
            Sparkle(g, w * 0.80f, h * 0.30f, h * 0.07f);
            Sparkle(g, w * 0.22f, h * 0.62f, h * 0.03f);
            Subtitle(g, "AN ASHERON'S CALL WORLD", new RectangleF(0, h * 0.62f, w, h * 0.08f), h * 0.035f);
        }
        return bmp;
    }

    static Bitmap TowerCard(int w, int h) {
        var bmp = Canvas(w, h, out var g);
        using (g) {
            Dawn(g, w, h, h * 0.70f);
            Tower(g, w * 0.50f, h * 0.70f, h * 0.55f);
            Hills(g, w, h, h * 0.70f);
            Title(g, "JUTINY", new RectangleF(0, h * 0.04f, w, h * 0.22f), h * 0.15f);
            Subtitle(g, "A NEW WORLD AWAITS", new RectangleF(0, h * 0.86f, w, h * 0.08f), h * 0.04f);
        }
        return bmp;
    }

    // A banderling chieftain beside a human whose shackles he has just broken.
    static Bitmap FreedomCard(int w, int h, string caption, bool title = true) {
        var bmp = Canvas(w, h, out var g);
        using (g) {
            float ground = h * 0.80f;
            Dawn(g, w, h, ground);
            Tower(g, w * 0.13f, ground, h * 0.42f, Color.FromArgb(40, 30, 46));
            Hills(g, w, h, ground);
            float s = h / 480f;
            Banderling(g, w * 0.36f, ground, s);
            FreedHuman(g, w * 0.64f, ground, s);
            BrokenChain(g, w * 0.50f, ground + 6 * s, s);
            if (title) Title(g, "JUTINY", new RectangleF(0, h * 0.03f, w, h * 0.20f), h * 0.14f);
            Subtitle(g, caption, new RectangleF(0, h * 0.885f, w, h * 0.08f), h * 0.04f);
        }
        return bmp;
    }

    // Keeps the left column (World / Characters labels the UI sits on), repaints the rest.
    static Bitmap LoginScreen(Bitmap retail, string version) {
        int w = retail.Width, h = retail.Height;
        var bmp = Canvas(w, h, out var g);
        using (g) {
            g.DrawImage(retail, 0, 0, w, h);
            float split = w * 0.34f;
            using (var art = FreedomCard((int)(w - split), h, "FREEDOM AFOOT", title: false)) {
                // Feather the seam into the retail left column.
                g.DrawImage(art, split, 0);
                using var fade = new LinearGradientBrush(new RectangleF(split - 1, 0, 60, h), Color.FromArgb(255, retail.GetPixel((int)split - 2, h / 2)), Color.FromArgb(0, 0, 0, 0), 0f);
                g.FillRectangle(fade, split, 0, 60, h);
            }
            // Big, wide JUTINY where the Asheron's Call logo was, and the version underneath.
            Title(g, "JUTINY", new RectangleF(split - w * 0.04f, h * 0.02f, w - split + w * 0.04f, h * 0.20f), h * 0.15f);
            if (version.Length > 0)
                Subtitle(g, version, new RectangleF(split, h * 0.20f, w - split, h * 0.05f), h * 0.026f);
        }
        return bmp;
    }

    // Pencil-on-parchment profession drawing in the style of the retail ones.
    static Bitmap ProfessionSketch(int w, int h, string profession) {
        var bmp = Canvas(w, h, out var g);
        using (g) {
            using (var paper = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(52, 38, 22), Color.FromArgb(38, 27, 15), 90f))
                g.FillRectangle(paper, 0, 0, w, h);
            var rng = new Random(profession.Length * 31);
            for (int i = 0; i < 2500; i++) {                                         // paper grain
                int a = rng.Next(6, 18);
                g.FillRectangle(new SolidBrush(Color.FromArgb(a, 0, 0, 0)), rng.Next(w), rng.Next(h), 2, 1);
            }
            var ink = Color.FromArgb(170, 18, 12, 6);
            using var pen = new Pen(ink, 2.2f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var thin = new Pen(Color.FromArgb(120, 18, 12, 6), 1.2f);
            float horizon = h * 0.62f;
            switch (profession) {
                case "Soldier":      // mountains and a rising sun
                    g.DrawArc(pen, w * 0.5f - 46, horizon - 74, 92, 92, 180, 180);
                    for (int i = 0; i < 9; i++) {
                        double a = Math.PI + i * Math.PI / 8;
                        g.DrawLine(thin, w * 0.5f + (float)Math.Cos(a) * 58, horizon - 28 + (float)Math.Sin(a) * 58, w * 0.5f + (float)Math.Cos(a) * 82, horizon - 28 + (float)Math.Sin(a) * 82);
                    }
                    g.DrawLines(pen, new[] { new PointF(0, horizon + 40), new PointF(w * 0.22f, horizon - 70), new PointF(w * 0.36f, horizon + 10), new PointF(w * 0.62f, horizon - 120), new PointF(w * 0.82f, horizon - 20), new PointF(w, horizon + 30) });
                    g.DrawLines(thin, new[] { new PointF(w * 0.58f, horizon - 100), new PointF(w * 0.62f, horizon - 120), new PointF(w * 0.67f, horizon - 98) });
                    break;
                case "War Mage":     // a starry sky and a spiral of creation
                    var stars = new Random(7);
                    for (int i = 0; i < 70; i++) { float sx = stars.Next(w), sy = stars.Next((int)(h * 0.8f)); g.DrawLine(thin, sx - 2, sy, sx + 2, sy); g.DrawLine(thin, sx, sy - 2, sx, sy + 2); }
                    var spiral = new List<PointF>();
                    for (int i = 0; i < 260; i++) { float t = i / 24f; spiral.Add(new PointF(w * 0.5f + MathF.Cos(t) * t * 11, h * 0.42f + MathF.Sin(t) * t * 11)); }
                    g.DrawCurve(pen, spiral.ToArray());
                    g.DrawLine(pen, 0, h * 0.85f, w, h * 0.85f);
                    break;
                default:             // a forest
                    for (int i = 0; i < 7; i++) {
                        float tx = w * (0.08f + i * 0.14f), th = h * (0.30f + (i % 3) * 0.08f), baseY = h * 0.80f - (i % 2) * 12;
                        g.DrawLine(pen, tx, baseY, tx, baseY - th * 0.25f);
                        for (int k = 0; k < 3; k++) {
                            float ty = baseY - th * (0.25f + k * 0.25f), tw = th * (0.30f - k * 0.07f);
                            g.DrawPolygon(pen, new[] { new PointF(tx - tw, ty), new PointF(tx, ty - th * 0.32f), new PointF(tx + tw, ty) });
                        }
                    }
                    g.DrawLine(pen, 0, h * 0.82f, w, h * 0.82f);
                    break;
            }
            // A soft highlight pass gives the strokes a drawn edge.
            using var hl = new Pen(Color.FromArgb(40, 230, 200, 150), 1f);
            g.DrawRectangle(hl, 6, 6, w - 13, h - 13);
        }
        return bmp;
    }

    // Concept art: a man before a glowing crystal lifestone, light pouring from it.
    static Bitmap LifestoneCard(int w, int h) {
        var bmp = Canvas(w, h, out var g);
        using (g) {
            float ground = h * 0.80f, s = h / 480f;
            using (var sky = new LinearGradientBrush(new RectangleF(0, 0, w, ground + 1), Color.FromArgb(8, 10, 26), Color.FromArgb(30, 44, 78), 90f))
                g.FillRectangle(sky, 0, 0, w, ground + 1);
            var stone = new PointF(w * 0.40f, ground - 92 * s);
            // Light rays fanning from the crystal.
            for (int i = 0; i < 14; i++) {
                double a = -Math.PI / 2 + (i - 6.5) * 0.19;
                var tip = new PointF(stone.X + (float)Math.Cos(a) * w, stone.Y + (float)Math.Sin(a) * w);
                using var ray = new PathGradientBrush(new[] { stone, tip, new PointF(tip.X + 30 * s, tip.Y) }) {
                    CenterColor = Color.FromArgb(70, 170, 230, 255), SurroundColors = new[] { Color.FromArgb(0, 120, 200, 255) } };
                g.FillPolygon(ray, new[] { stone, tip, new PointF(tip.X + 30 * s, tip.Y) });
            }
            using (var glow = new PathGradientBrush(Ellipse(stone.X, stone.Y, 150 * s, 150 * s)) {
                CenterColor = Color.FromArgb(200, 190, 240, 255), SurroundColors = new[] { Color.FromArgb(0, 60, 140, 220) } })
                g.FillEllipse(glow, stone.X - 150 * s, stone.Y - 150 * s, 300 * s, 300 * s);
            g.FillRectangle(new SolidBrush(Color.FromArgb(12, 12, 18)), 0, ground, w, h - ground);
            // Plinth and the faceted crystal.
            using (var plinth = new SolidBrush(Color.FromArgb(26, 26, 34)))
                g.FillPolygon(plinth, new[] { new PointF(stone.X - 46 * s, ground), new PointF(stone.X - 30 * s, ground - 34 * s), new PointF(stone.X + 30 * s, ground - 34 * s), new PointF(stone.X + 46 * s, ground) });
            var crystal = new[] { new PointF(stone.X, stone.Y - 70 * s), new PointF(stone.X + 26 * s, stone.Y - 10 * s), new PointF(stone.X + 14 * s, stone.Y + 58 * s), new PointF(stone.X - 14 * s, stone.Y + 58 * s), new PointF(stone.X - 26 * s, stone.Y - 10 * s) };
            using (var cb = new LinearGradientBrush(new RectangleF(stone.X - 26 * s, stone.Y - 70 * s, 52 * s, 128 * s), Color.FromArgb(240, 220, 250, 255), Color.FromArgb(220, 60, 150, 230), 0f))
                g.FillPolygon(cb, crystal);
            using (var facet = new Pen(Color.FromArgb(160, 255, 255, 255), 1.2f * s)) {
                g.DrawPolygon(facet, crystal);
                g.DrawLine(facet, crystal[0], new PointF(stone.X, stone.Y + 58 * s));
            }
            // The man, rim-lit by the stone, reaching toward it.
            Figure(g, (gr, br, pen, k) => {
                float x = w * 0.64f;
                gr.FillEllipse(br, x - 12 * k, ground - 214 * k, 25 * k, 30 * k);
                Shape(gr, br, x, ground, k, 0.35f, (-24, 182), (24, 182), (20, 150), (15, 110), (-15, 110), (-20, 150));
                gr.FillRectangle(br, x - 5 * k, ground - 190 * k, 10 * k, 10 * k);
                Limb(gr, br, x, ground, k, (-20, 176), (-52, 168), (-82, 172), 13, 9);       // reaching arm
                Limb(gr, br, x, ground, k, (20, 176), (26, 140), (22, 104), 13, 9);
                Limb(gr, br, x, ground, k, (-9, 114), (-16, 58), (-22, 2), 17, 10);
                Limb(gr, br, x, ground, k, (9, 114), (14, 58), (18, 2), 17, 10);
            }, s, Color.FromArgb(150, 210, 255));
            Title(g, "JUTINY", new RectangleF(0, h * 0.03f, w, h * 0.18f), h * 0.12f);
            Subtitle(g, "THE LIFESTONE GUIDES THE FREED", new RectangleF(0, h * 0.885f, w, h * 0.08f), h * 0.036f);
        }
        return bmp;
    }

    static Bitmap Sepia(Image source, int w, int h) {
        var bmp = Canvas(w, h, out var g);
        using (g) {
            var m = new ColorMatrix(new[] {
                new[] { 0.393f, 0.349f, 0.272f, 0f, 0f },
                new[] { 0.769f, 0.686f, 0.534f, 0f, 0f },
                new[] { 0.189f, 0.168f, 0.131f, 0f, 0f },
                new[] { 0f, 0f, 0f, 1f, 0f },
                new[] { 0.06f, 0.04f, 0.0f, 0f, 1f } });
            using var attrs = new ImageAttributes();
            attrs.SetColorMatrix(m);
            g.DrawImage(source, new Rectangle(0, 0, w, h), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attrs);
        }
        return bmp;
    }

    // ------------------------------------------------------------- pieces

    static Bitmap Canvas(int w, int h, out Graphics g) {
        var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        return bmp;
    }

    static GraphicsPath Ellipse(float cx, float cy, float rx, float ry) {
        var p = new GraphicsPath();
        p.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
        return p;
    }

    static void Dawn(Graphics g, int w, int h, float horizon) {
        using (var sky = new LinearGradientBrush(new RectangleF(0, 0, w, horizon + 1), Color.FromArgb(18, 16, 40), Color.FromArgb(232, 128, 52), 90f) {
            InterpolationColors = new ColorBlend {
                Colors = new[] { Color.FromArgb(12, 12, 32), Color.FromArgb(58, 34, 72), Color.FromArgb(178, 82, 60), Color.FromArgb(246, 170, 72) },
                Positions = new[] { 0f, 0.45f, 0.82f, 1f } } })
            g.FillRectangle(sky, 0, 0, w, horizon + 1);
        using var sun = new PathGradientBrush(Ellipse(w * 0.5f, horizon, w * 0.42f, h * 0.30f)) {
            CenterColor = Color.FromArgb(150, 255, 214, 130), SurroundColors = new[] { Color.FromArgb(0, 255, 160, 80) } };
        g.FillRectangle(sun, 0, 0, w, horizon);
        g.FillEllipse(new SolidBrush(Color.FromArgb(255, 244, 196)), w * 0.5f - h * 0.06f, horizon - h * 0.05f, h * 0.12f, h * 0.12f);
        using var ground = new SolidBrush(Color.FromArgb(14, 12, 16));
        g.FillRectangle(ground, 0, horizon, w, h - horizon);
    }

    static void Hills(Graphics g, int w, int h, float horizon) {
        using var path = new GraphicsPath();
        var pts = new List<PointF> { new(0, h) };
        for (int i = 0; i <= 16; i++) {
            float x = w * i / 16f;
            pts.Add(new PointF(x, horizon - (float)(Math.Sin(i * 0.9) * 0.5 + 0.5) * h * 0.035f));
        }
        pts.Add(new PointF(w, h));
        path.AddLines(pts.ToArray());
        g.FillPath(new SolidBrush(Color.FromArgb(14, 12, 16)), path);
    }

    static void Tower(Graphics g, float cx, float baseY, float height, Color? color = null) {
        var c = color ?? Color.FromArgb(22, 18, 26);
        float bw = height * 0.20f, tw = height * 0.13f;
        using var body = new GraphicsPath();
        body.AddPolygon(new[] { new PointF(cx - bw / 2, baseY), new PointF(cx - tw / 2, baseY - height * 0.86f), new PointF(cx + tw / 2, baseY - height * 0.86f), new PointF(cx + bw / 2, baseY) });
        using var b = new SolidBrush(c);
        g.FillPath(b, body);
        // Battlements and a broken window glow.
        for (int i = 0; i < 4; i++)
            g.FillRectangle(b, cx - tw / 2 - height * 0.01f + i * (tw / 3.2f), baseY - height * 0.92f, tw / 6f, height * 0.07f);
        g.FillRectangle(b, cx - tw / 2 - height * 0.01f, baseY - height * 0.88f, tw + height * 0.02f, height * 0.03f);
        using var glow = new SolidBrush(Color.FromArgb(200, 255, 170, 70));
        g.FillRectangle(glow, cx - height * 0.012f, baseY - height * 0.76f, height * 0.024f, height * 0.05f);
        g.FillRectangle(glow, cx + height * 0.01f, baseY - height * 0.45f, height * 0.02f, height * 0.04f);
    }

    // Silhouette with a warm rim light on the side facing the sunrise.
    static void Figure(Graphics g, Action<Graphics, Brush, Pen, float> draw, float s, Color? rim = null) {
        var rimColor = rim ?? Color.FromArgb(255, 196, 110);
        using var rimBrush = new SolidBrush(rimColor);
        using var rimPen = new Pen(rimColor, 1) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var state = g.Save();
        g.TranslateTransform(1.6f * s, -1.2f * s);
        draw(g, rimBrush, rimPen, s);
        g.Restore(state);
        using var dark = new SolidBrush(Color.FromArgb(10, 8, 12));
        using var darkPen = new Pen(Color.FromArgb(10, 8, 12), 1) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        draw(g, dark, darkPen, s);
    }

    // Closed smooth outline from (dx, dy) offsets, dy measured upward from the ground.
    static void Shape(Graphics g, Brush b, float x, float ground, float k, float tension, params (float dx, float dy)[] pts) =>
        g.FillClosedCurve(b, pts.Select(p => new PointF(x + p.dx * k, ground - p.dy * k)).ToArray(), FillMode.Winding, tension);

    // Tapered limb: thick at the root, thin at the tip, through a joint.
    static void Limb(Graphics g, Brush b, float x, float ground, float k, (float dx, float dy) a, (float dx, float dy) joint, (float dx, float dy) c, float wa, float wc) {
        PointF P((float dx, float dy) p) => new(x + p.dx * k, ground - p.dy * k);
        void Segment(PointF p, PointF q, float w0, float w1) {
            var d = new Vector2(q.X - p.X, q.Y - p.Y);
            if (d.Length() < 0.01f) return;
            var n = Vector2.Normalize(new Vector2(-d.Y, d.X));
            g.FillPolygon(b, new[] {
                new PointF(p.X + n.X * w0 / 2, p.Y + n.Y * w0 / 2), new PointF(q.X + n.X * w1 / 2, q.Y + n.Y * w1 / 2),
                new PointF(q.X - n.X * w1 / 2, q.Y - n.Y * w1 / 2), new PointF(p.X - n.X * w0 / 2, p.Y - n.Y * w0 / 2) });
            g.FillEllipse(b, q.X - w1 / 2, q.Y - w1 / 2, w1, w1);
        }
        float wj = (wa + wc) / 2 * k;
        Segment(P(a), P(joint), wa * k, wj);
        Segment(P(joint), P(c), wj, wc * k);
    }

    static void Banderling(Graphics g, float x, float ground, float s) => Figure(g, (gr, br, pen, k) => {
        // Hunched, ape-like chieftain facing the freed human: heavy brow, snout,
        // spiked mane, one arm knuckling the ground, the other brandishing a club.
        Shape(gr, br, x, ground, k, 0.45f,
            (-30, 70), (-52, 110), (-58, 150), (-40, 182), (-6, 194), (22, 186), (34, 200), (56, 198),
            (74, 186), (82, 172), (70, 164), (58, 162), (44, 150), (36, 120), (26, 84), (8, 66), (-12, 64));
        for (int i = 0; i < 7; i++)                                                  // spiked mane along the back
            gr.FillPolygon(br, new[] {
                new PointF(x + (-56 + i * 11) * k, ground - (150 + i * 6) * k),
                new PointF(x + (-66 + i * 12) * k, ground - (182 + i * 7 + (i % 2) * 8) * k),
                new PointF(x + (-44 + i * 11) * k, ground - (160 + i * 6) * k) });
        gr.FillPolygon(br, new[] { new PointF(x + 60 * k, ground - 196 * k), new PointF(x + 64 * k, ground - 216 * k), new PointF(x + 70 * k, ground - 192 * k) }); // ear
        Limb(gr, br, x, ground, k, (-22, 74), (-30, 36), (-38, 0), 28, 16);         // rear leg
        Limb(gr, br, x, ground, k, (14, 72), (26, 38), (30, 0), 28, 16);            // front leg
        Limb(gr, br, x, ground, k, (-30, 168), (-56, 96), (-48, 4), 24, 18);        // knuckle-walking arm
        Limb(gr, br, x, ground, k, (20, 170), (58, 146), (78, 192), 22, 14);        // raised arm
        Limb(gr, br, x, ground, k, (76, 186), (88, 230), (96, 268), 8, 9);          // club haft
        Shape(gr, br, x, ground, k, 0.4f, (88, 262), (104, 266), (110, 284), (98, 298), (86, 290), (84, 274)); // club head
    }, s);

    static void FreedHuman(Graphics g, float x, float ground, float s) => Figure(g, (gr, br, pen, k) => {
        // Upright human, arms raised in triumph, broken shackles on both wrists.
        gr.FillEllipse(br, x - 12 * k, ground - 216 * k, 25 * k, 30 * k);            // head
        Shape(gr, br, x, ground, k, 0.35f, (-24, 182), (24, 182), (20, 150), (15, 110), (-15, 110), (-20, 150)); // torso
        gr.FillRectangle(br, x - 5 * k, ground - 190 * k, 10 * k, 10 * k);            // neck
        Limb(gr, br, x, ground, k, (-20, 176), (-40, 212), (-48, 248), 13, 9);      // arms
        Limb(gr, br, x, ground, k, (20, 176), (40, 212), (48, 248), 13, 9);
        Limb(gr, br, x, ground, k, (-9, 114), (-14, 58), (-18, 2), 17, 10);         // legs
        Limb(gr, br, x, ground, k, (9, 114), (14, 58), (18, 2), 17, 10);
        pen.Width = 1;
        foreach (var side in new[] { -1f, 1f }) {                                    // shackle cuff + dangling broken links
            gr.FillRectangle(br, x + side * 47 * k - 8 * k, ground - 244 * k, 16 * k, 9 * k);
            pen.Width = 2.6f * k;
            for (int i = 0; i < 3; i++)
                gr.DrawEllipse(pen, x + side * (47 + i * 3) * k - 4 * k, ground - (232 - i * 11) * k, 8 * k, 12 * k);
        }
    }, s);

    static void BrokenChain(Graphics g, float x, float y, float s) {
        using var pen = new Pen(Color.FromArgb(150, 200, 120, 70), 2.4f * s);
        for (int i = 0; i < 6; i++) {
            float dx = (i - 3) * 13 * s + (i > 2 ? 10 * s : 0);                      // gap = the broken link
            var r = new RectangleF(x + dx - 6 * s, y - 4 * s, 12 * s, 8 * s);
            if (i % 2 == 0) g.DrawEllipse(pen, r); else g.DrawEllipse(pen, r.X + 3 * s, r.Y - 2 * s, 6 * s, 12 * s);
        }
    }

    static void Sword(Graphics g, float cx, float cy, float r, Color ink) {
        using var b = new SolidBrush(ink);
        g.FillPolygon(b, new[] { new PointF(cx, cy - r), new PointF(cx + r * 0.07f, cy - r * 0.85f), new PointF(cx + r * 0.07f, cy + r * 0.45f), new PointF(cx - r * 0.07f, cy + r * 0.45f), new PointF(cx - r * 0.07f, cy - r * 0.85f) });
        g.FillRectangle(b, cx - r * 0.34f, cy + r * 0.45f, r * 0.68f, r * 0.08f);
        g.FillRectangle(b, cx - r * 0.05f, cy + r * 0.53f, r * 0.10f, r * 0.34f);
        g.FillEllipse(b, cx - r * 0.09f, cy + r * 0.86f, r * 0.18f, r * 0.14f);
    }

    static void Staff(Graphics g, float cx, float cy, float r, Color ink) {
        using var b = new SolidBrush(ink);
        g.FillRectangle(b, cx - r * 0.04f, cy - r * 0.62f, r * 0.08f, r * 1.62f);
        using var orb = new PathGradientBrush(Ellipse(cx, cy - r * 0.78f, r * 0.24f, r * 0.24f)) { CenterColor = Color.FromArgb(150, 160, 210, 255), SurroundColors = new[] { ink } };
        g.FillEllipse(orb, cx - r * 0.24f, cy - r * 1.02f, r * 0.48f, r * 0.48f);
        using var pen = new Pen(ink, r * 0.04f);
        g.DrawArc(pen, cx - r * 0.32f, cy - r * 1.10f, r * 0.64f, r * 0.64f, 200, 140);
    }

    static void Bow(Graphics g, float cx, float cy, float r, Color ink) {
        using var pen = new Pen(ink, r * 0.07f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(pen, cx - r * 0.62f, cy - r, r * 0.9f, r * 2f, -70, 140);
        using var thin = new Pen(ink, r * 0.015f);
        g.DrawLine(thin, cx - r * 0.01f, cy - r * 0.94f, cx - r * 0.01f, cy + r * 0.94f);
        g.DrawLine(pen, cx - r * 0.45f, cy, cx + r * 0.62f, cy);                     // arrow
        using var b = new SolidBrush(ink);
        g.FillPolygon(b, new[] { new PointF(cx + r * 0.72f, cy), new PointF(cx + r * 0.58f, cy - r * 0.08f), new PointF(cx + r * 0.58f, cy + r * 0.08f) });
    }

    static void Sparkle(Graphics g, float cx, float cy, float r) {
        using (var glow = new PathGradientBrush(Ellipse(cx, cy, r * 1.4f, r * 1.4f)) { CenterColor = Color.FromArgb(160, 255, 240, 190), SurroundColors = new[] { Color.FromArgb(0, 255, 240, 190) } })
            g.FillEllipse(glow, cx - r * 1.4f, cy - r * 1.4f, r * 2.8f, r * 2.8f);
        float w = r * 0.24f;
        g.FillPolygon(Brushes.White, new[] {
            new PointF(cx, cy - r), new PointF(cx + w, cy - w), new PointF(cx + r, cy), new PointF(cx + w, cy + w),
            new PointF(cx, cy + r), new PointF(cx - w, cy + w), new PointF(cx - r, cy), new PointF(cx - w, cy - w) });
    }

    // Large, wide, bold title: Arial Black stretched horizontally, gold fill, dark outline.
    static void Title(Graphics g, string text, RectangleF box, float size) {
        var family = FontFamily.Families.FirstOrDefault(f => f.Name == "Arial Black") ?? new FontFamily("Arial");
        var style = family.Name == "Arial Black" ? FontStyle.Regular : FontStyle.Bold;
        using var path = new GraphicsPath();
        path.AddString(text, family, (int)style, size, PointF.Empty, StringFormat.GenericTypographic);
        var b = path.GetBounds();
        const float stretch = 1.35f;                                                // "large and wide"
        float scale = Math.Min(1f, box.Width * 0.92f / (b.Width * stretch));
        using var m = new Matrix();
        m.Translate(box.Left + box.Width / 2, box.Top + box.Height / 2);
        m.Scale(stretch * scale, scale);
        m.Translate(-(b.Left + b.Width / 2), -(b.Top + b.Height / 2));
        path.Transform(m);
        var r = path.GetBounds();
        using (var shadow = (GraphicsPath)path.Clone()) {
            using var sm = new Matrix(); sm.Translate(size * 0.03f, size * 0.05f); shadow.Transform(sm);
            g.FillPath(new SolidBrush(Color.FromArgb(170, 0, 0, 0)), shadow);
        }
        using var gold = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(255, 248, 200), Color.FromArgb(196, 132, 40), 90f) {
            InterpolationColors = new ColorBlend {
                Colors = new[] { Color.FromArgb(255, 250, 214), Color.FromArgb(240, 196, 92), Color.FromArgb(176, 112, 30), Color.FromArgb(236, 190, 96) },
                Positions = new[] { 0f, 0.45f, 0.55f, 1f } } };
        g.FillPath(gold, path);
        using var outline = new Pen(Color.FromArgb(60, 36, 10), Math.Max(1.5f, size * 0.035f)) { LineJoin = LineJoin.Round };
        g.DrawPath(outline, path);
    }

    static void Subtitle(Graphics g, string text, RectangleF box, float size) {
        using var font = new Font("Georgia", size, FontStyle.Bold, GraphicsUnit.Pixel);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        var shadow = box; shadow.Offset(1, 1);
        g.DrawString(text, font, new SolidBrush(Color.FromArgb(200, 0, 0, 0)), shadow, sf);
        g.DrawString(text, font, new SolidBrush(Color.FromArgb(236, 214, 160)), box, sf);
    }
}
