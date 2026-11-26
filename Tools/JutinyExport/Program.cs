// Jutiny world pipeline: generate the island into the WorldBuilder project,
// export it to DAT files, and apply the Jutiny-specific DAT patches.
//
// Usage:
//   JutinyExport generate              build the Jutiny island terrain in the project + pick the tower site
//   JutinyExport export   <outDir>     WorldBuilder project -> DATs (same as the GUI's File > Export)
//   JutinyExport finalize <datDir>     fresh world (no Dereth statics/buildings), tower, map, spawn point
//   JutinyExport probe    <datDir>     report terrain/tower/setup facts for the current site
//
// Mirrors WorldBuilder.Terminal's HeadlessProjectManager (the Terminal itself
// does not build here because it needs the external Chorizite assembly).
using DatReaderWriter.DBObjs;
using DatReaderWriter.Enums;
using DatReaderWriter.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using System.Numerics;
using System.Text.Json;
using WorldBuilder.Shared.Documents;
using WorldBuilder.Shared.Lib;
using WorldBuilder.Shared.Lib.Texture;
using WorldBuilder.Shared.Models;
using Vector3 = System.Numerics.Vector3;

if (args.Length < 1) {
    Console.WriteLine("usage: generate | export <outDir> | finalize <datDir> | probe <datDir> | maps <datDir> | repair-realm <datDir> | verify-realm <datDir>");
    return 1;
}

return args[0] switch {
    "phase-one" when args.Length > 1 => PhaseOne.Run(args[1]),
    "verify-phase-one" when args.Length > 1 => PhaseOne.Verify(args[1]),
    "maps" when args.Length > 1 => PatchMaps(args[1]),
    "miutus" when args.Length > 1 => MiutusExpansion.Run(args[1]),
    "repair-realm" when args.Length > 1 => RealmReadiness.Run(args[1], repair: true),
    "verify-realm" when args.Length > 1 => RealmReadiness.Run(args[1], repair: false),
    "generate" => await Generate(),
    "export" when args.Length > 1 => await Export(args[1]),
    "finalize" when args.Length > 1 => JutinyFinalize.Run(args[1]),
    "probe" when args.Length > 1 => Probe(args[1]),
    "find-towers" when args.Length > 1 => FindTowers(args[1]),
    "dump-texture" when args.Length > 3 => DumpTexture(args[1], Convert.ToUInt32(args[2], 16), args[3]),
    "big-textures" when args.Length > 1 => BigTextures(args[1]),
    "find-bytes" when args.Length > 2 => FindBytes(args[1], args[2]),
    "chargen-ui" when args.Length > 1 => CharGenUi(args[1]),
    "layout-dump" when args.Length > 2 => LayoutDump(args[1], Convert.ToUInt32(args[2], 16)),
    "analyze" when args.Length > 1 => Analyze(args[1]),
    "lb-buildings" when args.Length > 2 => LbBuildings(args[1], Convert.ToUInt32(args[2], 16)),
    "dump-strings" when args.Length > 2 => DumpStrings(args[1], Convert.ToUInt32(args[2], 16)),
    "world-sql" when args.Length > 2 => WorldSql(args[1], args[2]),
    "art" when args.Length > 2 => PatchLoginArt(args[1], args[2]),
    "bunk-chests" when args.Length > 1 => BunkChests.Run(args[1]),
    "oke-nest" when args.Length > 1 => OkeNest.Run(args[1]),
    "verify-models" when args.Length > 1 => Models.Verify(args[1]),
    "restrictions-probe" when args.Length > 1 => Settlement.Restrictions(args[1]),
    "settlement-preview" when args.Length > 1 => Models.SettlementPreview(args[1]),
    "graveyard" when args.Length > 1 => Graveyard.Run(args[1]),
    "verify-graveyard" when args.Length > 1 => Graveyard.Verify(args[1]),
    "settlement" when args.Length > 1 => Settlement.Run(args[1]),
    "verify-settlement" when args.Length > 1 => Settlement.Verify(args[1]),
    "settlement-probe" when args.Length > 1 => Settlement.Probe(args[1]),
    "models" when args.Length > 2 => Models.Run(args[1], args[2]),
    "models-probe" when args.Length > 2 => Models.Probe(args[1], args[2..].Select(a => Convert.ToUInt32(a, 16))),
    "dump-obj" when args.Length > 2 => DumpObj(args[1], args[2..].Select(a => Convert.ToUInt32(a, 16))),
    "find-pes" when args.Length > 2 => FindPes(args[1], args[2..].Select(a => Convert.ToInt32(a, 16)).ToHashSet()),
    "particle-scan" when args.Length > 1 => ParticleScan(args[1]),
    "clothing-colors" when args.Length > 2 => ClothingColors(args[1], args[2..].Select(a => Convert.ToUInt32(a, 16))),
    "lb-statics" when args.Length > 5 => LbStatics(args[1], Convert.ToUInt32(args[2], 16), float.Parse(args[3]), float.Parse(args[4]), float.Parse(args[5])),
    _ => 1
};

// Lists static objects and buildings within a radius of a landblock-local point (neighbouring
// landblocks included), positions relative to that point.
static int LbStatics(string datDir, uint lbId, float x, float y, float radius) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    float gx = (lbId >> 8) * 192f + x, gy = (lbId & 0xFF) * 192f + y;
    for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++) {
            uint lx = (uint)((lbId >> 8) + dx), ly = (uint)((lbId & 0xFF) + dy);
            if (!dats.TryGet<LandBlockInfo>((lx << 24) | (ly << 16) | 0xFFFE, out var info)) continue;
            void Show(string kind, uint model, DatReaderWriter.Types.Frame f) {
                var rel = new Vector2(lx * 192f + f.Origin.X - gx, ly * 192f + f.Origin.Y - gy);
                if (rel.Length() > radius) return;
                string size = "";
                if (dats.TryGet<GfxObj>(model, out var gfx) && gfx.VertexArray.Vertices.Count > 0) {
                    var v = gfx.VertexArray.Vertices.Values.Select(p => p.Origin).ToList();
                    size = $" size {v.Max(p => p.X) - v.Min(p => p.X):0.0}x{v.Max(p => p.Y) - v.Min(p => p.Y):0.0}x{v.Max(p => p.Z) - v.Min(p => p.Z):0.0}";
                } else if (dats.TryGet<Setup>(model, out var setup)) size = $" setup of {setup.Parts.Count} parts";
                Console.WriteLine($"{kind} 0x{model:X8} rel ({rel.X:0.0}, {rel.Y:0.0}) z {f.Origin.Z:0.00} rot ({f.Orientation.W:0.###}, {f.Orientation.X:0.###}, {f.Orientation.Y:0.###}, {f.Orientation.Z:0.###}) in LB {lx:X2}{ly:X2}{size}");
            }
            foreach (var o in info.Objects) Show("object", o.Id, o.Frame);
            foreach (var b in info.Buildings) Show("building", b.ModelId, b.Frame);
        }
    return 0;
}

// For each palette template a clothing table supports, the average colour it paints (shade 0),
// to pick e.g. the darkest drudge or the bluest leather.
static int ClothingColors(string datDir, IEnumerable<uint> tables) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    foreach (var id in tables) {
        if (!dats.Dats.Portal.TryGet<ClothingTable>(id, out var table)) { Console.WriteLine($"0x{id:X8} not found"); continue; }
        var parts = new List<string>();
        foreach (var (template, effect) in table.ClothingSubPalEffects.OrderBy(k => k.Key)) {
            double r = 0, g = 0, b = 0; int n = 0;
            foreach (var sub in effect.CloSubPalettes) {
                if (!dats.Dats.Portal.TryGet<PalSet>(sub.PaletteSet.DataId, out var set) || set.Palettes.Count == 0
                    || !dats.Dats.Portal.TryGet<Palette>(set.Palettes[0].DataId, out var pal)) continue;
                foreach (var range in sub.Ranges)
                    for (int i = (int)range.Offset; i < range.Offset + range.NumColors && i < pal.Colors.Count; i++) {
                        r += pal.Colors[i].Red; g += pal.Colors[i].Green; b += pal.Colors[i].Blue; n++;
                    }
            }
            if (n > 0) parts.Add($"{template}:({r / n:0},{g / n:0},{b / n:0})");
        }
        Console.WriteLine($"0x{id:X8}: " + string.Join(" ", parts));
    }
    return 0;
}

// Refresh map textures without regenerating terrain, NPCs or character data.
static int PatchMaps(string datDir) {
    string portalPath = Path.Combine(datDir, "client_portal.dat");
    DatExportFixer.PatchFreeBlocksBeforeExport(portalPath);
    bool ok;
    using (var dats = new DefaultDatReaderWriter(datDir, DatAccessType.ReadWrite))
        ok = Maps.Write(dats, dats.Dats.Portal.Iteration.CurrentIteration, Site.Load());
    DatExportFixer.FixLeafBranchSentinels(portalPath);
    return ok ? 0 : 2;
}

// Redraws the login screens with the version from C:\ACE\version.json, on top of the retail
// pictures from retailDir (finalize does this on a full rebuild).
static int PatchLoginArt(string datDir, string retailDir) {
    string portalPath = Path.Combine(datDir, "client_portal.dat");
    DatExportFixer.PatchFreeBlocksBeforeExport(portalPath);
    bool ok;
    using (var retail = new DefaultDatReaderWriter(retailDir, DatAccessType.Read))
    using (var dats = new DefaultDatReaderWriter(datDir, DatAccessType.ReadWrite))
        ok = Art.WriteLoginScreens(dats, retail, dats.Dats.Portal.Iteration.CurrentIteration);
    DatExportFixer.FixLeafBranchSentinels(portalPath);
    return ok ? 0 : 2;
}

// Ranks the particle models used by emitters from darkest to brightest (alpha-weighted colour of
// their texture), with the surface blend flags, to find dark smoke for weapon effects.
static int ParticleScan(string datDir) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    var users = new Dictionary<uint, List<uint>>();
    for (uint lo = 0; lo <= 0xFFFF; lo++) {
        uint id = 0x32000000 | lo;
        if (!dats.Dats.Portal.TryGet<ParticleEmitter>(id, out var em)) continue;
        uint gfx = em.HwGfxObjId.DataId != 0 ? em.HwGfxObjId.DataId : em.GfxObjId.DataId;
        if (!users.TryGetValue(gfx, out var list)) users[gfx] = list = new();
        list.Add(id);
    }
    var rows = new List<(uint Gfx, uint Surf, string Type, double Lum, double Alpha, string Rgb, int N, string Emitters)>();
    foreach (var (gfxId, ems) in users) {
        if (!dats.Dats.Portal.TryGet<GfxObj>(gfxId, out var gfx) || gfx.Surfaces.Count == 0) continue;
        uint surfId = gfx.Surfaces[0].DataId;
        if (!dats.Dats.Portal.TryGet<Surface>(surfId, out var surf)) continue;
        double r = 0, g = 0, b = 0, a = 0; int n = 0;
        if (dats.Dats.Portal.TryGet<SurfaceTexture>(surf.OrigTextureId.DataId, out var st) && st.Textures.Count > 0
            && (dats.Dats.Portal.TryGet<RenderSurface>(st.Textures[0].DataId, out var rs) || dats.Dats.HighRes.TryGet<RenderSurface>(st.Textures[0].DataId, out rs))) {
            var px = DecodeRgba(rs);
            if (px == null) continue;
            foreach (var p in px) { double w = p.A / 255.0; r += p.R * w; g += p.G * w; b += p.B * w; a += w; n++; }
            if (a > 0) { r /= a; g /= a; b /= a; }
            a /= Math.Max(1, n);
        } else continue;
        rows.Add((gfxId, surfId, surf.Type.ToString(), 0.3 * r + 0.59 * g + 0.11 * b, a, $"{r:0},{g:0},{b:0}", ems.Count, string.Join(" ", ems.Take(4).Select(e => $"0x{e:X8}"))));
    }
    var order = System.Environment.GetEnvironmentVariable("SORT") == "yellow"
        ? rows.Where(x => x.Lum > 90).OrderByDescending(x => { var c = x.Rgb.Split(',').Select(double.Parse).ToArray(); return Math.Min(c[0], c[1]) - c[2] - Math.Abs(c[0] - c[1]) * 0.5; })
        : rows.OrderBy(x => x.Lum);
    foreach (var row in order.Take(60))
        Console.WriteLine($"gfx 0x{row.Gfx:X8} surf 0x{row.Surf:X8} lum {row.Lum,5:0} alpha {row.Alpha:0.00} rgb {row.Rgb,-11} used by {row.N,3}: {row.Emitters}  [{row.Type}]");
    return 0;
}

static SixLabors.ImageSharp.PixelFormats.Rgba32[] DecodeRgba(RenderSurface rs) {
    if (rs.Format is PixelFormat.PFID_DXT1 or PixelFormat.PFID_DXT3 or PixelFormat.PFID_DXT5) {
        var fmt = rs.Format switch { PixelFormat.PFID_DXT1 => BCnEncoder.Shared.CompressionFormat.Bc1WithAlpha, PixelFormat.PFID_DXT3 => BCnEncoder.Shared.CompressionFormat.Bc2, _ => BCnEncoder.Shared.CompressionFormat.Bc3 };
        return new BCnEncoder.Decoder.BcDecoder().DecodeRaw(rs.SourceData, rs.Width, rs.Height, fmt).Select(p => new Rgba32(p.r, p.g, p.b, p.a)).ToArray();
    }
    int count = rs.Width * rs.Height;
    var d = rs.SourceData;
    return rs.Format switch {
        PixelFormat.PFID_A8R8G8B8 => Enumerable.Range(0, count).Select(i => new Rgba32(d[i * 4 + 2], d[i * 4 + 1], d[i * 4], d[i * 4 + 3])).ToArray(),
        PixelFormat.PFID_R8G8B8 => Enumerable.Range(0, count).Select(i => new Rgba32(d[i * 3 + 2], d[i * 3 + 1], d[i * 3], 255)).ToArray(),
        PixelFormat.PFID_A8 or PixelFormat.PFID_CUSTOM_LSCAPE_ALPHA => Enumerable.Range(0, count).Select(i => new Rgba32(255, 255, 255, d[i])).ToArray(),
        _ => null
    };
}

// Lists every physics script table that maps one of the given PlayScript values, with its scripts.
static int FindPes(string datDir, HashSet<int> playScripts) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    for (uint lo = 0; lo <= 0xFFFF; lo++) {
        uint id = 0x34000000 | lo;
        if (!dats.Dats.Portal.TryGet<PhysicsScriptTable>(id, out var table)) continue;
        foreach (var (key, data) in table.ScriptTable)
            if (playScripts.Contains(Convert.ToInt32(key)))
                Console.WriteLine($"0x{id:X8} {key}: " + string.Join(" ", data.Scripts.Select(s => $"{s.Mod}->0x{s.ScriptId.DataId:X8}")));
    }
    return 0;
}

// Prints portal DAT objects (physics script tables, physics scripts, ...) as JSON.
static int DumpObj(string datDir, IEnumerable<uint> ids) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    var json = new JsonSerializerOptions { WriteIndented = false, IncludeFields = true, MaxDepth = 16, ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles };
    json.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    foreach (var id in ids) {
        object obj = (id >> 24) switch {
            0x34 => dats.Dats.Portal.TryGet<PhysicsScriptTable>(id, out var t) ? t : null,
            0x33 => dats.Dats.Portal.TryGet<PhysicsScript>(id, out var s) ? s : null,
            0x32 => dats.Dats.Portal.TryGet<ParticleEmitter>(id, out var p) ? p : null,
            _ => null
        };
        Console.WriteLine($"0x{id:X8}: " + (obj == null ? "not found" : JsonSerializer.Serialize(obj, obj.GetType(), json)));
        if (obj is PhysicsScript script)
            foreach (var d in script.ScriptData)
                Console.WriteLine($"  t={d.StartTime}: " + JsonSerializer.Serialize((object)d.Hook, json));
        if (obj is PhysicsScriptTable table)
            Console.WriteLine("  keys: " + string.Join(", ", table.ScriptTable.Keys.Select(k => $"0x{Convert.ToInt32(k):X}={k}")));
    }
    return 0;
}

// ------------------------------------------------------------------ find-towers

// Ranks distinct retail building models by interior height: tall stacks of
// interior cells on a small footprint are towers with walkable floors.
static int FindTowers(string datDir) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    var seen = new HashSet<uint>();
    var rows = new List<(uint Model, uint Lb, int Index, int Cells, float ZSpan, float Footprint, int Floors)>();
    foreach (var (lbId, info) in DatScan.AllLandBlockInfos(dats)) {
        for (int i = 0; i < info.Buildings.Count; i++) {
            var b = info.Buildings[i];
            if (!seen.Add(b.ModelId)) continue;
            var bp = BuildingBlueprintCache.GetBlueprintFromDonor(b.ModelId, lbId, i, dats);
            if (bp == null || bp.Cells.Count == 0) continue;
            // Interior cells usually share the building's frame; the room shapes live in
            // the Environment's cell geometry, so measure that.
            var verts = new List<Vector3>();
            var floorZs = new HashSet<int>();
            foreach (var c in bp.Cells) {
                if (!dats.TryGet<DatReaderWriter.DBObjs.Environment>(0x0D000000u | c.EnvironmentId, out var env)
                    || !env.Cells.TryGetValue(c.CellStructure, out var cs)) continue;
                var cellVerts = cs.VertexArray.Vertices.Values.Select(v => Vector3.Transform(v.Origin, c.Orientation) + c.RelativeOrigin).ToList();
                verts.AddRange(cellVerts);
                floorZs.Add((int)MathF.Round(cellVerts.Min(v => v.Z) / 2f));
            }
            if (verts.Count == 0) continue;
            float footprint = verts.Max(v => MathF.Max(MathF.Abs(v.X), MathF.Abs(v.Y)));
            rows.Add((b.ModelId, lbId, i, bp.Cells.Count, verts.Max(v => v.Z) - verts.Min(v => v.Z), footprint, floorZs.Count));
        }
    }
    Console.WriteLine($"{rows.Count} distinct building models with interiors. Tallest small-footprint interiors:");
    foreach (var r in rows.Where(r => r.Footprint <= 14f).OrderByDescending(r => r.ZSpan).Take(25))
        Console.WriteLine($"  model 0x{r.Model:X8}  donor LB 0x{r.Lb:X4} #{r.Index}  cells {r.Cells,3}  interior height {r.ZSpan,5:0.0} m  floors {r.Floors}  footprint +/-{r.Footprint:0.0} m");
    return 0;
}

// Prints the heritage icons from CharGen and every UI layout element that shows one of them,
// to locate the race-picker screen.
static int CharGenUi(string datDir) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    if (!dats.TryGet<CharGen>(0x0E000002, out var cg)) return 3;
    var icons = new Dictionary<uint, string> {
        [0x06004D26] = "chargen background", [0x06004D5F] = "town map", [0x06004D5D] = "soldier art",
        [0x06004D59] = "bow hunter art", [0x06001343] = "AC logo", [0x06000261] = "world map"
    };
    foreach (var (hid, hg) in cg.HeritageGroups) {
        Console.WriteLine($"heritage {hid,2} {hg.Name,-14} icon 0x{hg.IconId.DataId:X8} setup 0x{hg.SetupId.DataId:X8} env 0x{hg.EnvironmentSetupId.DataId:X8} skills {hg.Skills.Count} credits {hg.SkillCredits}");
        icons[hg.IconId.DataId] = $"heritage {hid} {hg.Name}";
    }
    for (uint lo = 0; lo <= 0xFFFF; lo++) {
        uint id = 0x21000000 | lo;
        if (!dats.Dats.Portal.TryGet<LayoutDesc>(id, out var layout)) continue;
        void Walk(DatReaderWriter.Types.ElementDesc e, string path) {
            var states = new List<DatReaderWriter.Types.StateDesc>();
            if (e.StateDesc != null) states.Add(e.StateDesc);
            if (e.States != null) states.AddRange(e.States.Values);
            foreach (var st in states)
                foreach (var m in st.Media)
                    if (m is DatReaderWriter.Types.MediaDescImage img && icons.TryGetValue(img.File, out var who))
                        Console.WriteLine($"layout 0x{id:X8} {path}/0x{e.ElementId:X8} at ({e.X},{e.Y}) {e.Width}x{e.Height} shows {who}");
            if (e.Children != null) foreach (var c in e.Children.Values) Walk(c, path + $"/0x{e.ElementId:X8}");
        }
        foreach (var e in layout.Elements.Values) Walk(e, "");
    }
    return 0;
}

// Regenerates the Vogus/forest/Arakost SQL from finalized DATs without modifying them.
static int WorldSql(string datDir, string outFile) {
    var site = Site.Load();
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    File.WriteAllText(outFile, World.Sql(site, World.VogusPlacements(dats, site), World.PlanArakost(dats)));
    Console.WriteLine($"Wrote {outFile}");
    return 0;
}

// Prints every entry of a language string table (key, then each string).
static int DumpStrings(string datDir, uint id) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    if (!dats.Dats.Local.TryGet<StringTable>(id, out var table)) { Console.WriteLine("not found"); return 3; }
    foreach (var (key, entry) in table.Strings.OrderBy(k => k.Key))
        Console.WriteLine($"0x{key:X8}: " + string.Join(" || ", entry.Strings.Select(s => s.ToString()!.Replace("\n", "\\n"))));
    return 0;
}

// Lists one landblock's buildings with interior size, to pick village donors.
static int LbBuildings(string datDir, uint lbId) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    if (!dats.TryGet<LandBlockInfo>((lbId << 16) | 0xFFFE, out var info)) return 3;
    for (int i = 0; i < info.Buildings.Count; i++) {
        var b = info.Buildings[i];
        var bp = BuildingBlueprintCache.GetBlueprintFromDonor(b.ModelId, lbId, i, dats);
        var verts = new List<Vector3>();
        foreach (var c in bp?.Cells ?? new())
            if (dats.TryGet<DatReaderWriter.DBObjs.Environment>(0x0D000000u | c.EnvironmentId, out var env) && env.Cells.TryGetValue(c.CellStructure, out var cs))
                verts.AddRange(cs.VertexArray.Vertices.Values.Select(v => Vector3.Transform(v.Origin, c.Orientation) + c.RelativeOrigin));
        string size = verts.Count == 0 ? "no interior" : $"{verts.Max(v => v.X) - verts.Min(v => v.X):0}x{verts.Max(v => v.Y) - verts.Min(v => v.Y):0}x{verts.Max(v => v.Z) - verts.Min(v => v.Z):0} m";
        Console.WriteLine($"  #{i,-2} model 0x{b.ModelId:X8} at {b.Frame.Origin} cells {bp?.Cells.Count ?? 0,2} interior {size}");
    }
    return 0;
}

// One-off analysis for world dressing: scenery density per grassland scenery index,
// small dungeons (Arakost candidates), and big UI layouts (character creation candidates).
static int Analyze(string datDir) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    dats.TryGet<Region>(0x13000000, out var region);

    // Scenery: retail usage histogram on Grassland vertices + objects per scene.
    var hist = new int[32];
    for (uint x = 0; x < 255; x++)
        for (uint y = 0; y < 255; y++)
            if (dats.TryGet<LandBlock>((x << 24) | (y << 16) | 0xFFFF, out var lb))
                foreach (var t in lb.Terrain)
                    if (t.Type == TerrainTextureType.Grassland) hist[t.Scenery]++;
    var grass = region.TerrainInfo.TerrainTypes[(int)TerrainTextureType.Grassland];
    Console.WriteLine($"Grassland scene types: {grass.SceneTypes.Count}");
    for (int i = 0; i < 32; i++) {
        string desc = "";
        if (i < grass.SceneTypes.Count) {
            var st = region.SceneInfo.SceneTypes[(int)grass.SceneTypes[i]];
            var objs = new List<string>(); float density = 0;
            foreach (var sid in st.Scenes) {
                if (!dats.TryGet<Scene>(sid, out var scene)) continue;
                foreach (var o in scene.Objects) { density += o.Frequency; objs.Add($"{o.ObjectId:X8}"); }
            }
            desc = $"scenes {st.Scenes.Count}, density {density / Math.Max(1, st.Scenes.Count):0.00}, objs {string.Join(" ", objs.Distinct().Take(6))}";
        }
        Console.WriteLine($"  scenery {i,2}: retail use {hist[i],7}  {desc}");
    }

    // Dungeons: landblocks with interior cells but no buildings and few cells.
    Console.WriteLine("Small dungeons (no buildings, 12-40 cells):");
    int shown = 0;
    foreach (var (lbId, info) in DatScan.AllLandBlockInfos(dats)) {
        if (info.Buildings.Count > 0 || info.NumCells < 12 || info.NumCells > 40) continue;
        var envs = new HashSet<ushort>(); float minZ = float.MaxValue, maxZ = float.MinValue;
        for (uint c = 0x100; c < 0x100 + info.NumCells; c++)
            if (dats.TryGet<EnvCell>((lbId << 16) | c, out var ec)) { envs.Add(ec.EnvironmentId); minZ = Math.Min(minZ, ec.Position.Origin.Z); maxZ = Math.Max(maxZ, ec.Position.Origin.Z); }
        if (envs.Count == 0) continue;
        Console.WriteLine($"  LB 0x{lbId:X4}: {info.NumCells} cells, envs {string.Join(",", envs.Take(5).Select(e => $"{e:X4}"))}, z {minZ:0}..{maxZ:0}");
        if (++shown >= 25) break;
    }

    // Layouts: big ones with many elements.
    Console.WriteLine("Large layouts:");
    for (uint lo = 0; lo <= 0xFFFF; lo++) {
        if (!dats.Dats.Portal.TryGet<LayoutDesc>(0x21000000 | lo, out var layout)) continue;
        int Count(DatReaderWriter.Types.ElementDesc e) => 1 + (e.Children?.Values.Sum(Count) ?? 0);
        int n = layout.Elements.Values.Sum(Count);
        if (n >= 80) Console.WriteLine($"  0x{0x21000000 | lo:X8} {layout.Width}x{layout.Height} {n} elements");
    }
    return 0;
}

// Dumps one layout's element tree: id, type, position/size, images per state.
static int LayoutDump(string datDir, uint layoutId) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    if (!dats.Dats.Portal.TryGet<LayoutDesc>(layoutId, out var layout)) { Console.WriteLine("not found"); return 3; }
    Console.WriteLine($"layout 0x{layoutId:X8} {layout.Width}x{layout.Height}");
    void Walk(DatReaderWriter.Types.ElementDesc e, int depth) {
        var imgs = new List<string>();
        if (e.StateDesc != null) imgs.AddRange(e.StateDesc.Media.OfType<DatReaderWriter.Types.MediaDescImage>().Select(m => $"0x{m.File:X8}"));
        if (e.States != null) foreach (var (sid, st) in e.States) imgs.AddRange(st.Media.OfType<DatReaderWriter.Types.MediaDescImage>().Select(m => $"{sid}:0x{m.File:X8}"));
        Console.WriteLine($"{new string(' ', depth * 2)}0x{e.ElementId:X8} type {e.Type} base 0x{e.BaseElement:X8}/0x{e.BaseLayoutId:X8} at ({e.X},{e.Y}) {e.Width}x{e.Height} {string.Join(" ", imgs)}");
        if (e.Children != null) foreach (var c in e.Children.Values.OrderBy(c => c.ReadOrder)) Walk(c, depth + 1);
    }
    foreach (var e in layout.Elements.Values.OrderBy(e => e.ReadOrder)) Walk(e, 0);
    return 0;
}

// Finds which portal/local DAT files contain a text (ASCII or UTF-16), by probing table/string id ranges.
static int FindBytes(string datDir, string text) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    var pats = new[] { System.Text.Encoding.ASCII.GetBytes(text), System.Text.Encoding.Unicode.GetBytes(text) };
    var prefixes = new uint[] { 0x0E, 0x13, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x29, 0x2A, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, 0x3B, 0x3C, 0x3D, 0x3E, 0x3F, 0x40, 0x41 };
    foreach (var (name, db) in new (string, DatReaderWriter.DatDatabase)[] { ("portal", dats.Dats.Portal), ("local", dats.Dats.Local) })
        foreach (var hi in prefixes)
            for (uint lo = 0; lo <= 0xFFFF; lo++) {
                uint id = (hi << 24) | lo;
                if (!db.TryGetFileBytes(id, out byte[] bytes, true)) continue;
                foreach (var p in pats)
                    if (bytes.AsSpan().IndexOf(p) >= 0) { Console.WriteLine($"{name} 0x{id:X8} ({bytes.Length} bytes) contains '{text}'"); break; }
            }
    return 0;
}

// Lists RenderSurfaces at least 600 px wide (title/splash/UI art candidates) in the portal and highres DATs.
static int BigTextures(string datDir) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    foreach (var (name, db) in new (string, DatReaderWriter.DatDatabase)[] { ("portal", dats.Dats.Portal), ("highres", dats.Dats.HighRes) }) {
        foreach (var id in db.GetAllIdsOfType<RenderSurface>()) {
            int minWidth = System.Environment.GetEnvironmentVariable("MINW") is { } mw ? int.Parse(mw) : 600;
            if (!db.TryGet<RenderSurface>(id, out var rs) || (rs.Width < minWidth && rs.Format != PixelFormat.PFID_CUSTOM_RAW_JPEG)) continue;
            Console.WriteLine($"{name} 0x{id:X8} {rs.Width}x{rs.Height} {rs.Format} {rs.SourceData.Length} bytes");
        }
    }
    return 0;
}

// Saves an uncompressed RenderSurface (R8G8B8 or A8R8G8B8) as PNG.
static int DumpTexture(string datDir, uint id, string outPng) {
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    if (!dats.Dats.Portal.TryGet<RenderSurface>(id, out var rs) && !dats.Dats.HighRes.TryGet<RenderSurface>(id, out rs)) {
        Console.WriteLine($"0x{id:X8} not found"); return 3;
    }
    if (rs.Format == PixelFormat.PFID_CUSTOM_RAW_JPEG) {
        File.WriteAllBytes(Path.ChangeExtension(outPng, ".jpg"), rs.SourceData);
        Console.WriteLine($"0x{id:X8}: JPEG {rs.SourceData.Length} bytes -> {Path.ChangeExtension(outPng, ".jpg")}");
        return 0;
    }
    using var img = new Image<Rgb24>(rs.Width, rs.Height);
    if (rs.Format is PixelFormat.PFID_DXT1 or PixelFormat.PFID_DXT5) {
        var fmt = rs.Format == PixelFormat.PFID_DXT1 ? BCnEncoder.Shared.CompressionFormat.Bc1 : BCnEncoder.Shared.CompressionFormat.Bc3;
        var px = new BCnEncoder.Decoder.BcDecoder().DecodeRaw(rs.SourceData, rs.Width, rs.Height, fmt);
        for (int i = 0; i < px.Length; i++) img[i % rs.Width, i / rs.Width] = new Rgb24(px[i].r, px[i].g, px[i].b);
    } else {
        int bpp = rs.Format switch { PixelFormat.PFID_R8G8B8 => 3, PixelFormat.PFID_A8R8G8B8 => 4, _ => 0 };
        if (bpp == 0) { Console.WriteLine($"0x{id:X8} is {rs.Format}; not supported"); return 3; }
        for (int y = 0; y < rs.Height; y++)
            for (int x = 0; x < rs.Width; x++) {
                int i = (y * rs.Width + x) * bpp;
                img[x, y] = new Rgb24(rs.SourceData[i + 2], rs.SourceData[i + 1], rs.SourceData[i]);
            }
    }
    img.SaveAsPng(outPng);
    Console.WriteLine($"0x{id:X8}: {rs.Width}x{rs.Height} {rs.Format} -> {outPng}");
    return 0;
}


// ------------------------------------------------------------------ generate

// Builds the Jutiny island from the silhouette at half Dereth's size (longest
// side = 127 of the world's 254 landblocks), surrounded by open sea, and picks
// the tower site at the same relative spot as START on the Jutiny map.
static async Task<int> Generate() {
    using var session = await ProjectSession.Open();
    var dats = session.Project.DocumentManager.Dats;
    if (!dats.TryGet<Region>(0x13000000, out var region)) { Console.WriteLine("Region 0x13000000 not found"); return 3; }
    var heightTable = region.LandDefs.LandHeightTable;

    // Island footprint in landblocks, keeping the silhouette's aspect ratio.
    using var shape = Image.Load<Rgba32>(Jutiny.ShapeImage);
    var (mx0, my0, mw, mh) = OpaqueBounds(shape);
    int lbH = Jutiny.IslandLongSide;
    int lbW = (int)MathF.Round(lbH * (float)mw / mh);
    if (lbW > lbH) { (lbW, lbH) = (lbH, (int)MathF.Round(lbH * (float)mh / mw)); }
    int lbX0 = (254 - lbW) / 2, lbY0 = (254 - lbH) / 2;
    int vw = lbW * 8 + 1, vh = lbH * 8 + 1;
    Console.WriteLine($"Island: {lbW} x {lbH} landblocks at ({lbX0},{lbY0})..({lbX0 + lbW - 1},{lbY0 + lbH - 1}) = {lbW * 192 / 1000.0:0.#} x {lbH * 192 / 1000.0:0.#} km");

    // Land mask on the island's vertex grid (image y=0 is north; AC y grows north).
    shape.Mutate(c => c.Crop(new Rectangle(mx0, my0, mw, mh)).Resize(vw, vh, KnownResamplers.Bicubic));
    var land = new bool[vw, vh];
    for (int y = 0; y < vh; y++)
        for (int x = 0; x < vw; x++) {
            var p = shape[x, vh - 1 - y];
            land[x, y] = p.A > 128 && !(p.R > 220 && p.G > 220 && p.B > 220);
        }
    var distIn = Chamfer(land, vw, vh, true);    // land: distance to sea (vertices)
    var distOut = Chamfer(land, vw, vh, false);  // sea: distance to land

    // Tower site: START's relative position on the map, moved inland if needed.
    int tgx = (int)MathF.Round(Jutiny.StartFracX * (vw - 1)), tgy = (int)MathF.Round(Jutiny.StartFracY * (vh - 1));
    (tgx, tgy) = NearestInland(distIn, vw, vh, tgx, tgy, 12f);
    // Snap to a landblock's centre vertex (local 96, 96) so the tower and the NPC
    // courtyard stay inside one landblock.
    tgx += 4 - ((lbX0 * 8 + tgx) % 8);
    tgy += 4 - ((lbY0 * 8 + tgy) % 8);
    float noiseAt(int x, int y) => Fbm((x + 1000) / 72f, (y + 1000) / 72f);
    float LandMeters(int x, int y) {
        float d = distIn[x, y];
        float coast = 2f + 30f * SmoothStep(0f, 25f, d);
        float hills = 90f * MathF.Pow(noiseAt(x, y), 1.8f) * SmoothStep(4f, 40f, d);
        return coast + hills;
    }
    float towerMeters = LandMeters(tgx, tgy);
    byte towerIdx = NearestIndex(heightTable, towerMeters);
    float groundZ = heightTable[towerIdx];

    // Vogus: about 6 landblocks east of the tower door, inland, on a landblock centre.
    var (vgx, vgy) = NearestInland(distIn, vw, vh, tgx + 48, tgy, 14f);
    vgx += 4 - ((lbX0 * 8 + vgx) % 8);
    vgy += 4 - ((lbY0 * 8 + vgy) % 8);
    byte vogusIdx = NearestIndex(heightTable, LandMeters(vgx, vgy));
    // Gromnie forest east of Vogus; Miju waits at its western edge.
    const float ForestRadius = 20f;   // vertices, ~480 m
    var (fgx, fgy) = NearestInland(distIn, vw, vh, vgx + 30, vgy, 16f);
    int mgx = fgx - (int)ForestRadius - 2, mgy = fgy;

    // Road: tower door -> Vogus -> Miju.
    var road = new HashSet<(int, int)>();
    void RoadLine(int x0, int y0, int x1, int y1) {
        int n = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
        for (int i = 0; i <= n; i++)
            road.Add((x0 + (int)MathF.Round((x1 - x0) * (float)i / n), y0 + (int)MathF.Round((y1 - y0) * (float)i / n)));
    }
    RoadLine(tgx + 1, tgy, vgx, vgy);
    RoadLine(vgx, vgy, mgx, mgy);
    bool NearRoad(int x, int y) => road.Contains((x, y)) || road.Contains((x + 1, y)) || road.Contains((x - 1, y)) || road.Contains((x, y + 1)) || road.Contains((x, y - 1));

    // Retail grassland scenery codes: open meadow scatter, groves, and the densest for the forest.
    (byte Code, int Weight)[] open = { (2, 125), (9, 26), (10, 22), (11, 14) };
    (byte Code, int Weight)[] grove = { (4, 9), (5, 2), (6, 3), (7, 7), (12, 14), (31, 7) };
    (byte Code, int Weight)[] forest = { (7, 4), (12, 4), (6, 2), (4, 2) };
    byte Pick((byte Code, int Weight)[] set, int x, int y) {
        int total = set.Sum(s => s.Weight), roll = (int)(Hash(x * 7 + 3, y * 13 + 5) * total);
        foreach (var (code, weight) in set) { if (roll < weight) return code; roll -= weight; }
        return set[^1].Code;
    }
    byte SceneryAt(int x, int y) {
        bool clear = (Math.Abs(x - tgx) <= 3 && Math.Abs(y - tgy) <= 3) || (Math.Abs(x - vgx) <= 5 && Math.Abs(y - vgy) <= 5) || NearRoad(x, y);
        if (clear) return 0;
        if (MathF.Sqrt((x - fgx) * (x - fgx) + (y - fgy) * (y - fgy)) < ForestRadius) return Pick(forest, x, y);
        float n = Fbm((x + 500) / 40f, (y + 500) / 40f);
        return n < 0.30f ? (byte)0 : n < 0.62f ? Pick(open, x, y) : Pick(grove, x, y);
    }
    // Village pad: level square, blended into the natural slope over 4 vertices.
    byte HeightAt(int x, int y) {
        if (Math.Abs(x - tgx) <= 2 && Math.Abs(y - tgy) <= 2) return towerIdx;
        int dv = Math.Max(Math.Abs(x - vgx), Math.Abs(y - vgy));
        float natural = LandMeters(x, y);
        if (dv <= 4) return vogusIdx;
        if (dv <= 8) return NearestIndex(heightTable, heightTable[vogusIdx] + (natural - heightTable[vogusIdx]) * (dv - 4) / 4f);
        return NearestIndex(heightTable, natural);
    }

    var terrain = session.Terrain.TerrainData.Landblocks;
    var keys = terrain.Keys.ToList();
    int landVerts = 0;
    foreach (var key in keys) {
        int lbx = key >> 8, lby = key & 0xFF;
        var entries = new uint[81];
        for (int vx = 0; vx < 9; vx++)
            for (int vy = 0; vy < 9; vy++) {
                int x = (lbx - lbX0) * 8 + vx, y = (lby - lbY0) * 8 + vy;
                bool inside = x >= 0 && y >= 0 && x < vw && y < vh;
                TerrainEntry e;
                if (inside && land[x, y]) {
                    landVerts++;
                    bool sand = distIn[x, y] <= 1.5f;
                    var type = sand ? TerrainTextureType.SandYellow : TerrainTextureType.Grassland;
                    byte roadBit = road.Contains((x, y)) ? (byte)1 : (byte)0;
                    byte scenery = sand ? (byte)0 : SceneryAt(x, y);
                    e = new TerrainEntry(road: roadBit, scenery: scenery, type: (byte)type, height: HeightAt(x, y));
                } else {
                    bool shallow = inside && distOut[x, y] <= 3f;
                    var type = shallow ? TerrainTextureType.WaterShallowSea : TerrainTextureType.WaterDeepSea;
                    e = new TerrainEntry(road: 0, scenery: 0, type: (byte)type, height: 0);
                }
                entries[vx * 9 + vy] = e.ToUInt();
            }
        terrain[key] = entries;
    }
    session.Terrain.MarkDirty();
    await session.Project.DocumentManager.CloseDocumentAsync("terrain");

    var site = new Site((lbX0 * 8 + tgx) / 8, (lbY0 * 8 + tgy) / 8, ((lbX0 * 8 + tgx) % 8) * 24f, ((lbY0 * 8 + tgy) % 8) * 24f, groundZ,
        lbX0, lbY0, lbX0 + lbW - 1, lbY0 + lbH - 1,
        VogusLbX: (lbX0 * 8 + vgx) / 8, VogusLbY: (lbY0 * 8 + vgy) / 8, VogusZ: heightTable[vogusIdx],
        ForestX: (lbX0 * 8 + fgx) * 24f, ForestY: (lbY0 * 8 + fgy) * 24f, ForestRadius: ForestRadius * 24f,
        MijuX: (lbX0 * 8 + mgx) * 24f, MijuY: (lbY0 * 8 + mgy) * 24f, MijuZ: heightTable[NearestIndex(heightTable, LandMeters(mgx, mgy))]);
    Console.WriteLine($"Vogus: LB 0x{site.VogusLbX:X2}{site.VogusLbY:X2} at {site.VogusZ} m; forest centre ({site.ForestX / 192:0.0}, {site.ForestY / 192:0.0}) LB; road {road.Count} vertices");
    File.WriteAllText(Jutiny.SiteFile, JsonSerializer.Serialize(site, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"Wrote {keys.Count} landblocks ({landVerts} land vertices) to the project.");
    Console.WriteLine($"Tower site: LB 0x{site.LbX:X2}{site.LbY:X2} local ({site.LocalX}, {site.LocalY}) ground {site.GroundZ} m, {distIn[tgx, tgy] * 24 / 1000:0.0} km from the coast -> {Jutiny.SiteFile}");
    return 0;
}

static (int X, int Y, int W, int H) OpaqueBounds(Image<Rgba32> img) {
    int minX = img.Width, minY = img.Height, maxX = -1, maxY = -1;
    for (int y = 0; y < img.Height; y++)
        for (int x = 0; x < img.Width; x++) {
            var p = img[x, y];
            if (p.A > 128 && !(p.R > 220 && p.G > 220 && p.B > 220)) {
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
            }
        }
    return (minX, minY, maxX - minX + 1, maxY - minY + 1);
}

// Two-pass chamfer distance (in vertices) from each cell in the target set to the nearest cell outside it.
static float[,] Chamfer(bool[,] land, int w, int h, bool insideLand) {
    const float A = 1f, D = 1.4142f, Far = 1e6f;
    var d = new float[w, h];
    for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            d[x, y] = land[x, y] == insideLand ? Far : 0f;
    for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++) {
            if (d[x, y] == 0) continue;
            float v = d[x, y];
            if (x > 0) v = Math.Min(v, d[x - 1, y] + A);
            if (y > 0) v = Math.Min(v, d[x, y - 1] + A);
            if (x > 0 && y > 0) v = Math.Min(v, d[x - 1, y - 1] + D);
            if (x < w - 1 && y > 0) v = Math.Min(v, d[x + 1, y - 1] + D);
            // Off-grid counts as the opposite set (the island is ringed by sea).
            if (insideLand && (x == 0 || y == 0 || x == w - 1 || y == h - 1)) v = Math.Min(v, A);
            d[x, y] = v;
        }
    for (int y = h - 1; y >= 0; y--)
        for (int x = w - 1; x >= 0; x--) {
            if (d[x, y] == 0) continue;
            float v = d[x, y];
            if (x < w - 1) v = Math.Min(v, d[x + 1, y] + A);
            if (y < h - 1) v = Math.Min(v, d[x, y + 1] + A);
            if (x < w - 1 && y < h - 1) v = Math.Min(v, d[x + 1, y + 1] + D);
            if (x > 0 && y < h - 1) v = Math.Min(v, d[x - 1, y + 1] + D);
            d[x, y] = v;
        }
    return d;
}

static (int, int) NearestInland(float[,] distIn, int w, int h, int x0, int y0, float minDist) {
    for (int r = 0; r < Math.Max(w, h); r++)
        for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++) {
                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                int x = x0 + dx, y = y0 + dy;
                if (x >= 0 && y >= 0 && x < w && y < h && distIn[x, y] >= minDist) return (x, y);
            }
    return (x0, y0);
}

static byte NearestIndex(float[] table, float meters) {
    int best = 0;
    for (int i = 1; i < table.Length; i++)
        if (Math.Abs(table[i] - meters) < Math.Abs(table[best] - meters)) best = i;
    return (byte)best;
}

static float SmoothStep(float a, float b, float v) {
    float t = Math.Clamp((v - a) / (b - a), 0f, 1f);
    return t * t * (3 - 2 * t);
}

// Fractal value noise in [0, 1].
static float Fbm(float x, float y) {
    float sum = 0, amp = 0.5f, norm = 0;
    for (int o = 0; o < 4; o++) {
        sum += amp * ValueNoise(x, y);
        norm += amp; amp *= 0.5f; x *= 2.03f; y *= 2.03f;
    }
    return sum / norm;
}

static float ValueNoise(float x, float y) {
    int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
    float fx = x - ix, fy = y - iy;
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
    float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
    return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
}

static float Hash(int x, int y) {
    uint h = (uint)(x * 374761393 + y * 668265263) ^ 0x5bd1e995u;
    h = (h ^ (h >> 13)) * 1274126177u;
    return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
}

// ------------------------------------------------------------------ export

static async Task<int> Export(string outDir) {
    using var session = await ProjectSession.Open();
    var project = session.Project;
    var iteration = project.DocumentManager.Dats.Dats.Portal.Iteration.CurrentIteration + 1;
    Console.WriteLine($"Exporting '{project.Name}' to {outDir} (portal iteration {iteration})...");
    var result = project.ExportDats(outDir, iteration, Console.WriteLine);
    Console.WriteLine(result);
    return result.Success ? 0 : 2;
}

// ------------------------------------------------------------------ probe

static int Probe(string datDir) {
    var site = Site.Load();
    using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
    if (!dats.TryGet<Region>(0x13000000, out var region)) { Console.WriteLine("Region 0x13000000 not found"); return 3; }

    Console.WriteLine($"Site: LB 0x{site.LbX:X2}{site.LbY:X2} local ({site.LocalX}, {site.LocalY}) ground {site.GroundZ}");
    if (dats.TryGet<LandBlock>(site.LandBlockId, out var lb)) {
        Console.WriteLine($"LB 0x{site.LbX:X2}{site.LbY:X2} vertex heights (m), rows = x 0..8, cols = y 0..8:");
        for (int x = 0; x < 9; x++)
            Console.WriteLine("  " + string.Join(" ", Enumerable.Range(0, 9).Select(y => region.LandDefs.LandHeightTable[lb.Height[x * 9 + y]].ToString("0.0").PadLeft(6))));
        int vx = (int)(site.LocalX / 24), vy = (int)(site.LocalY / 24);
        Console.WriteLine($"Terrain at tower vertex: {region.LandDefs.LandHeightTable[lb.Height[vx * 9 + vy]]} m, {lb.Terrain[vx * 9 + vy].Type}, HasObjects={lb.HasObjects}");
    }
    if (dats.TryGet<LandBlockInfo>(site.InfoId, out var lbi))
        foreach (var b in lbi.Buildings) Console.WriteLine($"  building 0x{b.ModelId:X8} at {b.Frame.Origin}, {b.Portals.Count} portals; LB has {lbi.NumCells} cells");

    var withObjects = DatScan.AllLandBlockInfos(dats).Where(e => e.Info.Objects.Count > 0 || e.Info.Buildings.Count > 0).Select(e => $"0x{e.LbId:X4}").ToList();
    Console.WriteLine($"Landblocks with statics/buildings: {withObjects.Count} {string.Join(" ", withObjects.Take(10))}");

    if (dats.TryGet<CharGen>(0x0E000002, out var cg)) {
        Console.WriteLine($"Starting areas: {string.Join(", ", cg.StartingAreas.Select(a => a.Name.ToString()))}");
        foreach (var (hid, hg) in cg.HeritageGroups)
            Console.WriteLine($"  heritage {hid,2} {hg.Name,-16} start [{string.Join(",", hg.PrimaryStartAreas)}] professions: {string.Join(", ", hg.Templates.Select(t => t.Name.ToString()))}");
    }

    // Setups used by the Jutiny weenies (chieftain, male/female prisoner, scroll).
    foreach (uint id in new uint[] { 0x02000E08, 0x02000001, 0x0200004E, 0x02000155 })
        Console.WriteLine($"Setup 0x{id:X8}: {(dats.TryGet<Setup>(id, out var s) ? $"ok, {s.Parts.Count} parts" : "MISSING")}");
    return 0;
}

// ------------------------------------------------------------------ shared

static class Jutiny {
    public const string ProjectFile = @"C:\Users\YourName\OneDrive\Documents\ACME WorldBuilder\Projects\Jutiny\Jutiny.wbproj";
    public const string ShapeImage = @"C:\Users\YourName\OneDrive\Desktop\size_land1.png";
    public const string SiteFile = @"C:\ACE\Build\jutiny_site.json";
    public const string LayoutFile = @"C:\ACE\Build\jutiny_layout.json";
    public const string WorldSqlFile = @"C:\ACE\Build\jutiny_world.sql";
    // Half of Dereth's 254-landblock world on the island's long side.
    public const int IslandLongSide = 127;
    // START's position on the map, as a fraction of the island (x from west, y from south).
    public const float StartFracX = 0.409f, StartFracY = 0.469f;
}

// Tower site, island bounds, and the Vogus / forest / Miju placements (global coordinates in metres).
record Site(int LbX, int LbY, float LocalX, float LocalY, float GroundZ, int IslandX0 = 0, int IslandY0 = 0, int IslandX1 = 254, int IslandY1 = 254,
    int VogusLbX = 0, int VogusLbY = 0, float VogusZ = 0, float ForestX = 0, float ForestY = 0, float ForestRadius = 0,
    float MijuX = 0, float MijuY = 0, float MijuZ = 0) {
    public uint LandBlockId => (uint)((LbX << 24) | (LbY << 16) | 0xFFFF);
    public uint InfoId => (uint)((LbX << 24) | (LbY << 16) | 0xFFFE);
    public static Site Load() => JsonSerializer.Deserialize<Site>(File.ReadAllText(Jutiny.SiteFile))!;
}

sealed class ProjectSession : IDisposable {
    readonly ServiceProvider _services;
    public Project Project { get; }
    public TerrainDocument Terrain { get; private set; } = null!;

    ProjectSession(ServiceProvider services, Project project) { _services = services; Project = project; }

    public static async Task<ProjectSession> Open() {
        var project = Project.FromDisk(Jutiny.ProjectFile) ?? throw new InvalidOperationException("Failed to load project");
        var services = new ServiceCollection();
        services.AddSingleton(LoggerFactory.Create(_ => { }));
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddDbContext<DocumentDbContext>(o => o.UseSqlite($"DataSource={project.DatabasePath}"), ServiceLifetime.Scoped);
        services.AddSingleton<IDocumentStorageService, DocumentStorageService>();
        services.AddSingleton<DocumentManager>();
        services.AddSingleton(project);
        var sp = services.BuildServiceProvider();

        var docManager = sp.GetRequiredService<DocumentManager>();
        var cacheDir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
            "ACME WorldBuilder", "cache", project.Name);
        Directory.CreateDirectory(cacheDir);
        docManager.SetCacheDirectory(cacheDir);
        docManager.Dats = new DefaultDatReaderWriter(project.BaseDatDirectory, DatAccessType.Read);
        project.DocumentManager = docManager;
        project.OnExportCustomTextures = (writer, iteration) =>
            RenderSurfaceImporter.WriteCustomTexturesToDats(writer, project.CustomTextures, iteration);

        await sp.GetRequiredService<DocumentDbContext>().InitializeSqliteAsync();
        var session = new ProjectSession(sp, project);
        session.Terrain = await docManager.GetOrCreateDocumentAsync<TerrainDocument>("terrain");
        return session;
    }

    public void Dispose() {
        Project.Dispose();
        _services.Dispose();
    }
}
