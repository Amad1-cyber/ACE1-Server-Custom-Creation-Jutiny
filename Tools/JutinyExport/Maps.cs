using DatReaderWriter.DBObjs;
using DatReaderWriter.Enums;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using WorldBuilder.Shared.Lib;
using Font = System.Drawing.Font;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using Region = DatReaderWriter.DBObjs.Region;

// Renders the two map textures from the exported terrain. Both map the whole
// 255-landblock world onto the whole image (how the client places the player
// marker), so the island appears where it really is.
//   0x0600127D  in-game map panel: parchment, Jutiny, Vogus and Miutus
//   0x06000261  world / character-creation map: towns + START at the tower
static class Maps {
    const float WorldMeters = 255 * 192f;
    const string RetailPanelMap = @"C:\ACE\0600127D.png";   // retail export, used for its frame
    const string PreviewDir = @"C:\ACE\Build";

    public static bool Write(DefaultDatReaderWriter dats, int iteration, Site site) {
        if (!dats.TryGet<Region>(0x13000000, out var region)) return false;
        var terrain = new TerrainSampler(dats, region.LandDefs.LandHeightTable);
        bool ok = true;

        // Map position of a world point (metres) on a w x h image.
        PointF At(float wx, float wy, int w, int h) => new(wx / WorldMeters * w, (1 - wy / WorldMeters) * h);
        float vogusX = site.VogusLbX * 192 + 96f, vogusY = site.VogusLbY * 192 + 96f;
        // Keep the map marker at the centre of the village placed by PhaseOne.
        float miutusX = (site.VogusLbX + 3) * 192 + 96f, miutusY = (site.VogusLbY + 4) * 192 + 96f;

        if (dats.TryGet<RenderSurface>(0x0600127D, out var panel)) {
            using var bmp = RenderPanel(terrain, panel.Width, panel.Height, At(vogusX, vogusY, panel.Width, panel.Height), At(miutusX, miutusY, panel.Width, panel.Height));
            MarkSettlement(bmp);
            bmp.Save(Path.Combine(PreviewDir, "map_ingame.png"), ImageFormat.Png);
            panel.SourceData = ToBgr(bmp, panel.Format);
            ok &= JutinyFinalize.Report("In-game map 0x0600127D (Jutiny + Vogus + Miutus)", dats.TrySave(panel, iteration));
        }
        if (dats.TryGet<RenderSurface>(0x06000261, out var world)) {
            var tower = At(site.LbX * 192 + site.LocalX, site.LbY * 192 + site.LocalY, world.Width, world.Height);
            using var bmp = RenderWorld(terrain, world.Width, world.Height, tower, At(vogusX, vogusY, world.Width, world.Height), At(miutusX, miutusY, world.Width, world.Height));
            MarkSettlement(bmp);
            bmp.Save(Path.Combine(PreviewDir, "map_world.png"), ImageFormat.Png);
            world.SourceData = ToBgr(bmp, world.Format);
            ok &= JutinyFinalize.Report("World / character-creation map 0x06000261 (Jutiny + START + Vogus + Miutus)", dats.TrySave(world, iteration));
        }
        return ok;
    }

    static void MarkSettlement(Bitmap bmp) {
        if (!File.Exists(Settlement.PlanFile)) return;
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Settlement.PlanFile));
        float wx = doc.RootElement.GetProperty("LbX").GetInt32() * 192 + 192;
        float wy = doc.RootElement.GetProperty("LbY").GetInt32() * 192 + 192;
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        TownMarker(g, new PointF(wx / WorldMeters * bmp.Width, (1 - wy / WorldMeters) * bmp.Height),
            "Northeast Commons", bmp.Width / 400f, Color.FromArgb(40,26,10), Color.FromArgb(236,214,160), new(4,-5));
    }

    // The villages are only a few pixels apart on the whole-world map. Keep their
    // dots at their true coordinates and separate the labels with leader lines.
    static void TownMarker(Graphics g, PointF p, string name, float s, Color ink, Color fill, PointF labelOffset) {
        using var fillBrush = new SolidBrush(fill);
        using var pen = new Pen(ink, Math.Max(1f, 1.2f * s)) { LineJoin = LineJoin.Round };
        var labelPoint = new PointF(p.X + labelOffset.X * s, p.Y + labelOffset.Y * s);
        g.DrawLine(pen, p, labelPoint);
        float radius = 1.4f * s;
        g.FillEllipse(fillBrush, p.X - radius, p.Y - radius, radius * 2, radius * 2);
        g.DrawEllipse(pen, p.X - radius, p.Y - radius, radius * 2, radius * 2);
        using var font = new Font("Georgia", 8.5f * s, FontStyle.Bold, GraphicsUnit.Pixel);
        var size = g.MeasureString(name, font);
        var at = new PointF(labelPoint.X + 2 * s, labelPoint.Y - size.Height / 2);
        using (var halo = new SolidBrush(Color.FromArgb(150, fill)))
            foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                g.DrawString(name, font, halo, at.X + dx * s * 0.8f, at.Y + dy * s * 0.8f);
        using var text = new SolidBrush(ink);
        g.DrawString(name, font, text, at);
    }

    static Bitmap RenderWorld(TerrainSampler t, int w, int h, PointF tower, PointF vogus, PointF miutus) {
        var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        var land = new bool[w, h];
        var rng = new Random(77);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) {
                var (wx, wy) = ToWorld(x, y, w, h);
                var s = t.Sample(wx, wy);
                land[x, y] = !s.Water;
                Color c;
                if (s.Water) {
                    int n = rng.Next(4);
                    c = s.Type == TerrainTextureType.WaterShallowSea ? Color.FromArgb(44 + n, 82 + n, 112 + n) : Color.FromArgb(24 + n, 40 + n, 70 + n);
                } else if (s.Type is TerrainTextureType.SandYellow or TerrainTextureType.SandGrey) {
                    c = Color.FromArgb(200, 180, 124);
                } else {
                    // Height tint + north-west hillshade.
                    float k = Math.Clamp(s.Height / 110f, 0f, 1f);
                    float shade = 1f + Math.Clamp((t.Sample(wx - 120, wy + 120).Height - t.Sample(wx + 120, wy - 120).Height) * 0.03f, -0.35f, 0.35f);
                    c = Scale(Lerp(Color.FromArgb(58, 104, 44), Color.FromArgb(132, 146, 80), k), shade);
                }
                bmp.SetPixel(x, y, c);
            }
        Coastline(bmp, land, Color.FromArgb(30, 34, 22));

        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var (cx, cy, top, bottom) = IslandExtent(land, w, h);
        Title(g, "JUTINY", new PointF(cx, bottom - (bottom - top) * 0.16f), w * 0.075f);
        TownMarker(g, vogus, "Vogus", w / 300f, Color.FromArgb(40, 26, 10), Color.FromArgb(236, 214, 160), new(10, 9));
        TownMarker(g, miutus, "Miutus", w / 300f, Color.FromArgb(40, 26, 10), Color.FromArgb(236, 214, 160), new(10, -9));
        StartMarker(g, tower, w / 512f);
        return bmp;
    }

    static Bitmap RenderPanel(TerrainSampler t, int w, int h, PointF vogus, PointF miutus) {
        var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        using var retail = File.Exists(RetailPanelMap) ? new Bitmap(RetailPanelMap) : null;
        var land = new bool[w, h];
        var rng = new Random(1207);
        const int frame = 9;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) {
                bool inX = x < frame || x >= w - frame, inY = y < frame || y >= h - frame;
                if ((inX || inY) && retail != null && retail.Width == w && retail.Height == h) {
                    // Frame sampled from clean spots of the retail map (mid-edges, mirrored top-left corner).
                    int sx = inX && inY ? Math.Min(x, w - 1 - x) : inX ? x : w / 2;
                    int sy = inX && inY ? Math.Min(y, h - 1 - y) : inY ? y : h / 2;
                    bmp.SetPixel(x, y, retail.GetPixel(sx, sy));
                    continue;
                }
                var (wx, wy) = ToWorld(x, y, w, h);
                var s = t.Sample(wx, wy);
                land[x, y] = !s.Water;
                float grain = (float)rng.NextDouble();
                float edge = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y));
                float shade = 0.84f + 0.05f * grain + 0.08f * Math.Clamp(edge / 40f, 0f, 1f);
                var c = s.Water ? Color.FromArgb(214, 180, 128)
                    : s.Type is TerrainTextureType.SandYellow or TerrainTextureType.SandGrey ? Color.FromArgb(196, 168, 110)
                    : Lerp(Color.FromArgb(86, 112, 56), Color.FromArgb(128, 136, 78), Math.Clamp(s.Height / 110f, 0f, 1f));
                bmp.SetPixel(x, y, Scale(c, shade));
            }
        Coastline(bmp, land, Color.FromArgb(70, 50, 28));

        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var (cx, _, top, bottom) = IslandExtent(land, w, h);
        Title(g, "JUTINY", new PointF(cx, bottom - (bottom - top) * 0.18f), w * 0.07f);
        TownMarker(g, vogus, "Vogus", 1f, Color.FromArgb(60, 36, 14), Color.FromArgb(232, 206, 150), new(10, 9));
        TownMarker(g, miutus, "Miutus", 1f, Color.FromArgb(60, 36, 14), Color.FromArgb(232, 206, 150), new(10, -9));
        Compass(g, w - 30, 32, 13);
        return bmp;
    }

    static (float wx, float wy) ToWorld(int x, int y, int w, int h) =>
        ((x + 0.5f) / w * WorldMeters, (1 - (y + 0.5f) / h) * WorldMeters);

    static void Coastline(Bitmap bmp, bool[,] land, Color ink) {
        int w = land.GetLength(0), h = land.GetLength(1);
        for (int y = 1; y < h - 1; y++)
            for (int x = 1; x < w - 1; x++)
                if (land[x, y] && (!land[x - 1, y] || !land[x + 1, y] || !land[x, y - 1] || !land[x, y + 1]))
                    bmp.SetPixel(x, y, ink);
    }

    static (float Cx, float Cy, float Top, float Bottom) IslandExtent(bool[,] land, int w, int h) {
        long sx = 0, sy = 0, n = 0; int top = h, bottom = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (land[x, y]) { sx += x; sy += y; n++; top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
        return n == 0 ? (w / 2f, h / 2f, 0, h) : (sx / (float)n, sy / (float)n, top, bottom);
    }

    static void Title(Graphics g, string text, PointF at, float size) {
        using var font = new Font("Georgia", size, FontStyle.Bold, GraphicsUnit.Pixel);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        var r = new RectangleF(at.X - size * 6, at.Y - size, size * 12, size * 2);
        using var shadow = new SolidBrush(Color.FromArgb(190, 20, 18, 10));
        var rs = r; rs.Offset(size * 0.06f, size * 0.08f);
        g.DrawString(text, font, shadow, rs, sf);
        using var gold = new LinearGradientBrush(r, Color.FromArgb(255, 246, 196), Color.FromArgb(214, 160, 60), 90f);
        g.DrawString(text, font, gold, r, sf);
    }

    static void StartMarker(Graphics g, PointF p, float s) {
        using (var glow = new SolidBrush(Color.FromArgb(170, 255, 215, 0))) g.FillEllipse(glow, p.X - 9 * s, p.Y - 9 * s, 18 * s, 18 * s);
        using (var core = new SolidBrush(Color.FromArgb(230, 40, 20))) g.FillEllipse(core, p.X - 5 * s, p.Y - 5 * s, 10 * s, 10 * s);
        g.FillEllipse(Brushes.White, p.X - 2 * s, p.Y - 2 * s, 4 * s, 4 * s);
        float bw = 58 * s, bh = 18 * s, bx = p.X - bw / 2, by = p.Y - 14 * s - bh;
        using (var sh = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) g.FillRectangle(sh, bx + 2 * s, by + 2 * s, bw, bh);
        using (var banner = new SolidBrush(Color.FromArgb(178, 22, 22))) g.FillRectangle(banner, bx, by, bw, bh);
        using (var pen = new Pen(Color.FromArgb(255, 214, 0), 1.5f * s)) g.DrawRectangle(pen, bx, by, bw, bh);
        using (var tip = new SolidBrush(Color.FromArgb(255, 214, 0)))
            g.FillPolygon(tip, new[] { new PointF(p.X - 4 * s, by + bh), new PointF(p.X + 4 * s, by + bh), new PointF(p.X, p.Y - 6 * s) });
        using var font = new Font("Arial", 11 * s, FontStyle.Bold, GraphicsUnit.Pixel);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("START", font, Brushes.White, new RectangleF(bx, by, bw, bh), sf);
    }

    static void Compass(Graphics g, int cx, int cy, int r) {
        var ink = Color.FromArgb(92, 62, 32);
        using var pen = new Pen(ink, 1f);
        using var dark = new SolidBrush(ink);
        using var pale = new SolidBrush(Color.FromArgb(232, 210, 160));
        g.DrawEllipse(pen, cx - r * 0.7f, cy - r * 0.7f, r * 1.4f, r * 1.4f);
        var c = new PointF(cx, cy);
        var tips = new[] { new PointF(cx, cy - r), new PointF(cx + r, cy), new PointF(cx, cy + r), new PointF(cx - r, cy) };
        float wd = r * 0.22f;
        for (int i = 0; i < 4; i++) {
            var left = i % 2 == 0 ? new PointF(cx - wd, cy) : new PointF(cx, cy - wd);
            var right = i % 2 == 0 ? new PointF(cx + wd, cy) : new PointF(cx, cy + wd);
            g.FillPolygon(dark, new[] { c, left, tips[i] });
            g.FillPolygon(pale, new[] { c, right, tips[i] });
        }
        using var font = new Font("Georgia", 8, FontStyle.Bold, GraphicsUnit.Pixel);
        g.DrawString("N", font, dark, new RectangleF(cx - 6, cy - r - 10, 12, 10), new StringFormat { Alignment = StringAlignment.Center });
    }

    static Color Lerp(Color a, Color b, float k) =>
        Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));

    static Color Scale(Color c, float f) =>
        Color.FromArgb(Math.Clamp((int)(c.R * f), 0, 255), Math.Clamp((int)(c.G * f), 0, 255), Math.Clamp((int)(c.B * f), 0, 255));

    // PFID_R8G8B8 is B,G,R per pixel; PFID_A8R8G8B8 is B,G,R,A.
    static byte[] ToBgr(Bitmap bmp, DatReaderWriter.Enums.PixelFormat format) {
        int bpp = format == DatReaderWriter.Enums.PixelFormat.PFID_A8R8G8B8 ? 4 : 3;
        var data = new byte[bmp.Width * bmp.Height * bpp];
        for (int y = 0; y < bmp.Height; y++)
            for (int x = 0; x < bmp.Width; x++) {
                var c = bmp.GetPixel(x, y);
                int i = (y * bmp.Width + x) * bpp;
                data[i] = c.B; data[i + 1] = c.G; data[i + 2] = c.R;
                if (bpp == 4) data[i + 3] = 255;
            }
        return data;
    }
}

// Nearest-vertex terrain lookup over world metres, caching landblocks.
sealed class TerrainSampler {
    readonly DefaultDatReaderWriter _dats;
    readonly float[] _heights;
    readonly Dictionary<uint, LandBlock?> _cache = new();

    public TerrainSampler(DefaultDatReaderWriter dats, float[] heightTable) { _dats = dats; _heights = heightTable; }

    public (bool Water, float Height, TerrainTextureType Type) Sample(float wx, float wy) {
        int lbx = Math.Clamp((int)(wx / 192), 0, 254), lby = Math.Clamp((int)(wy / 192), 0, 254);
        uint id = (uint)((lbx << 24) | (lby << 16) | 0xFFFF);
        if (!_cache.TryGetValue(id, out var lb)) _cache[id] = lb = _dats.TryGet<LandBlock>(id, out var found) ? found : null;
        if (lb == null) return (true, 0, TerrainTextureType.WaterDeepSea);
        int vx = Math.Clamp((int)MathF.Round((wx - lbx * 192) / 24), 0, 8), vy = Math.Clamp((int)MathF.Round((wy - lby * 192) / 24), 0, 8);
        var type = lb.Terrain[vx * 9 + vy].Type;
        bool water = type is TerrainTextureType.WaterRunning or TerrainTextureType.WaterStandingFresh
            or TerrainTextureType.WaterShallowSea or TerrainTextureType.WaterShallowStillSea or TerrainTextureType.WaterDeepSea;
        return (water, _heights[lb.Height[vx * 9 + vy]], type);
    }
}
