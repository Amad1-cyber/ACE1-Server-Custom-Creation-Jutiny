using BCnEncoder.Shared;
using DatReaderWriter.DBObjs;
using DatReaderWriter.Enums;
using DatReaderWriter.Options;
using DatReaderWriter.Types;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using WorldBuilder.Shared.Lib.Texture;
using WorldBuilder.Shared.Lib;

// The meshes in "3D IO" (normalised by art\normalize_meshes.py) replace every retail model whose
// objects are named for them, and castle walls ring Vogus and Miutus.
//  - The reviewed retail Setup list is replaced in place. Named objects sharing generic models
//    use cloned Setups from model-remaps.json. The new mesh is sized
//    to fit the retail model's bounds and becomes the Setup's only part.
//  - Colours come from the retail model it replaces: each new triangle takes the surface of the
//    nearest retail polygon, mapped with box UVs; see-through surfaces (leaf cards, cut-outs)
//    become a solid colour of their texture's average, since the new meshes are solid.
// Originals are read from the retail DATs, so a rerun gives the same result.
static class Models {
    public record Remap(string Mesh, uint Source, uint Target, uint[] Weenies);
    static Remap[] Remaps() => JsonSerializer.Deserialize<Remap[]>(File.ReadAllText(@"C:\ACE\Build\model-remaps.json"))!;
    const uint RockSurface = 0x0800FC00;
    public const string MeshDir = @"C:\ACE\Build\art\3D IO\ac";
    public const string PreviewDir = @"C:\ACE\Build\art\3D IO\ac\preview";
    const uint FirstGfxObj = 0x0100FE00, WallGfxObj = 0x0100FD00, FirstSolidSurface = 0x0800FE00;
    const uint WallSurface = 0x080001A5;   // retail stone blocks of the Holtburg buildings in Vogus (models-probe)

    // From the ACE world DB (weenie names -> SETUP_DID), see the header.
    static readonly (string Mesh, uint[] Setups)[] Replacements = {
        ("advanced_chair", new uint[] { 0x02000121, 0x02000123, 0x02000187, 0x02000ABB, 0x02000E7E, 0x02000E86, 0x02001946 }),
        ("bag", new uint[] { 0x0200121B, 0x0200121C, 0x0200121D, 0x0200151D }),
        ("bed_simple", new uint[] { 0x0200016D, 0x02001767 }),
        ("bookshelf", new uint[] { 0x02000183, 0x0200096C, 0x02000C56, 0x02000EFE, 0x02001905 }),
        ("calendula plant", new uint[] { 0x020004BB, 0x02000910, 0x02000C6F, 0x02000C70, 0x02001434, 0x02001B72 }),
        ("grave+tombstone+3d+model", new uint[] { 0x02001631, 0x020016B1 }),
        ("rock_boulder", new uint[] { 0x02000597, 0x02000FA2, 0x02001024, 0x02001601, 0x020016A0, 0x02001761, 0x020017EE,
            0x02001A41, 0x02001A43, 0x02001A44, 0x02001A45, 0x02001A47, 0x02001A9A, 0x02001AC8 }),
        ("table", new uint[] { 0x0200011F, 0x02000E7D, 0x02000FFE, 0x02000FFF, 0x02001000, 0x02001001, 0x020010A3, 0x0200121E, 0x020017DC }),
        ("tree", new uint[] { 0x02000BC9, 0x02000BD1, 0x02000C65, 0x02000C67, 0x02001765, 0x0200176A, 0x02000C31, 0x02001100, 0x02001674 }),
        ("stylized tree", new uint[] { 0x020003A1, 0x02000F06, 0x0200147F, 0x02001897 }),
    };

    // Castle walls: a square of 25 segments a side, 78 m out from the village square (every
    // building is at least 14 m inside, and the wall stays inside the village's landblock).
    const float WallHalf = 78f, SinkDepth = 0.3f;
    const int SegmentsPerSide = 25;

    public static int Run(string datDir, string retailDir) {
        // The new ids must be free in retail, or a replacement would overwrite a retail record.
        using (var check = new DefaultDatReaderWriter(retailDir, DatAccessType.Read)) {
            var taken = Enumerable.Range(0, 0x200).Select(i => WallGfxObj + (uint)i).Where(id => check.TryGet<GfxObj>(id, out _))
                .Concat(Enumerable.Range(0, 0x100).Select(i => FirstSolidSurface + (uint)i).Where(id => check.TryGet<Surface>(id, out _))).ToList();
            taken.AddRange(Remaps().Select(r => r.Target).Where(id => check.TryGet<Setup>(id, out _)));
            if (check.TryGet<RenderSurface>(0x0600FC00, out _)) taken.Add(0x0600FC00);
            if (check.TryGet<SurfaceTexture>(0x0500FC00, out _)) taken.Add(0x0500FC00);
            if (check.TryGet<Surface>(RockSurface, out _)) taken.Add(RockSurface);
            if (taken.Count > 0) { Console.WriteLine("Ids already used in retail: " + string.Join(" ", taken.Select(id => $"0x{id:X8}"))); return 2; }
        }
        string portal = Path.Combine(datDir, "client_portal.dat"), cell = Path.Combine(datDir, "client_cell_1.dat");
        DatExportFixer.PatchFreeBlocksBeforeExport(portal);
        DatExportFixer.PatchFreeBlocksBeforeExport(cell);
        bool ok;
        using (var retail = new DefaultDatReaderWriter(retailDir, DatAccessType.Read))
        using (var dats = new DefaultDatReaderWriter(datDir, DatAccessType.ReadWrite))
            ok = Write(dats, retail, dats.Dats.Portal.Iteration.CurrentIteration, Site.Load());
        DatExportFixer.FixLeafBranchSentinels(portal);
        DatExportFixer.FixLeafBranchSentinels(cell);
        return ok ? 0 : 2;
    }

    static bool Write(DefaultDatReaderWriter dats, DefaultDatReaderWriter retail, int iteration, Site site) {
        Directory.CreateDirectory(PreviewDir);
        var colours = new SurfaceColours(retail);
        var solids = new Dictionary<int, uint>();
        bool ok = true;
        // Retail surface for a new triangle: itself, or a solid colour if it is see-through.
        uint Paint(uint surfaceId) {
            if (!colours.IsSeeThrough(surfaceId)) return surfaceId;
            var c = colours.Average(surfaceId);
            int key = (c.R / 8 << 10) | (c.G / 8 << 5) | (c.B / 8);
            if (solids.TryGetValue(key, out var id)) return id;
            id = FirstSolidSurface + (uint)solids.Count;
            var solid = new Surface { Id = id, Type = SurfaceType.Base1Solid, ColorValue = new ColorARGB { Alpha = 255, Red = c.R, Green = c.G, Blue = c.B }, Diffuse = 1f };
            ok &= dats.TrySave(solid, iteration);
            colours.Remember(id, c);
            return solids[key] = id;
        }

        // Import the supplied stone texture for boulders.
        const uint rockRender = 0x0600FC00, rockTexture = 0x0500FC00;
        ok &= dats.TrySave(RenderSurfaceImporter.CreateRenderSurface(rockRender,
            RenderSurfaceImporter.LoadImageAsBgra(Path.Combine(MeshDir, "..", "rock.png"), 256, 256), 256, 256), iteration);
        ok &= dats.TrySave(RenderSurfaceImporter.CreateSurfaceTexture(rockTexture, rockRender), iteration);
        ok &= dats.TrySave(RenderSurfaceImporter.CreateSurface(RockSurface, rockTexture), iteration);
        // Named objects on shared generic Setups get their own cloned Setup.
        var jobs = Replacements.SelectMany(r => r.Setups.Select(id => (r.Mesh, Source: id, Target: id)))
            .Concat(Remaps().Select(r => (r.Mesh, r.Source, r.Target))).ToList();
        uint Solid(byte r, byte g, byte b) {
            int key = (r / 8 << 10) | (g / 8 << 5) | (b / 8);
            if (solids.TryGetValue(key, out var found)) return found;
            uint id = FirstSolidSurface + (uint)solids.Count;
            ok &= dats.TrySave(new Surface { Id = id, Type = SurfaceType.Base1Solid,
                ColorValue = new ColorARGB { Alpha = 255, Red = r, Green = g, Blue = b }, Diffuse = 1 }, iteration);
            colours.Remember(id, new Rgb24(r, g, b));
            return solids[key] = id;
        }
        uint next = FirstGfxObj;
        int replaced = 0;
        foreach (var (meshName, sourceId, setupId) in jobs) {
            var mesh = Mesh.Load(Path.Combine(MeshDir, meshName + ".obj"));
            {
                if (!retail.TryGet<Setup>(sourceId, out var setup)) { Console.WriteLine($"  Setup 0x{setupId:X8} missing"); continue; }
                var original = Triangles(retail, setup);
                if (original.Count == 0) { Console.WriteLine($"  Setup 0x{setupId:X8} has no geometry, skipped"); continue; }
                uint gfxId = next++;
                // Fit inside the retail bounds: base on its floor, centred, never taller or wider.
                var lo = original.Aggregate(new Vector3(float.MaxValue), (m, t) => Vector3.Min(m, Vector3.Min(t.A, Vector3.Min(t.B, t.C))));
                var hi = original.Aggregate(new Vector3(float.MinValue), (m, t) => Vector3.Max(m, Vector3.Max(t.A, Vector3.Max(t.B, t.C))));
                var size = hi - lo;
                float s = MathF.Min(size.Z / mesh.Size.Z, MathF.Max(size.X, size.Y) / MathF.Max(mesh.Size.X, mesh.Size.Y));
                var at = new Vector3((lo.X + hi.X) / 2, (lo.Y + hi.Y) / 2, lo.Z);
                var gfx = Build(mesh, gfxId, p => p * s + at, centroid => meshName == "rock_boulder" ? RockSurface : meshName == "bok choy" ? Solid(70, 130, 35) : meshName == "bag" ? Solid(133, 96, 52) : Paint(Nearest(original, centroid)), MathF.Max(size.X, MathF.Max(size.Y, size.Z)));
                if (gfx == null) { ok = false; continue; }
                ok &= dats.TrySave(gfx, iteration);
                setup.Id = setupId;
                Rebuild(setup, gfxId);
                ok &= dats.TrySave(setup, iteration);
                WritePreview(gfx, colours, Path.Combine(PreviewDir, $"{setupId:X8}_{meshName}"));
                replaced++;
            }
        }
        ok &= JutinyFinalize.Report($"Models: {replaced} retail models replaced, {solids.Count} solid colours for see-through surfaces", ok);
        ok &= Walls(dats, iteration, site, colours);
        ok &= VillageProps(dats, iteration, site, colours, Solid);
        var sql = new StringBuilder("-- Named objects on shared models; generated by JutinyExport models.\nUSE ace_world;\nSTART TRANSACTION;\n");
        foreach (var r in Remaps())
            sql.AppendLine($"UPDATE weenie_properties_d_i_d SET value = {r.Target} WHERE type = 1 AND object_Id IN ({string.Join(",", r.Weenies)}) AND value IN ({r.Source},{r.Target});");
        foreach (var r in Remaps())
            sql.AppendLine($"UPDATE ace_shard.biota_properties_d_i_d d JOIN ace_shard.biota b ON b.id = d.object_Id SET d.value = {r.Target} WHERE d.type = 1 AND b.weenie_Class_Id IN ({string.Join(",", r.Weenies)}) AND d.value = {r.Source};");
        sql.AppendLine("COMMIT;");
        File.WriteAllText(@"C:\ACE\Build\jutiny_model_remaps.sql", sql.ToString());
        return ok;
    }

    // One identity-placed part: the new mesh is already built in the Setup's own space. Collision
    // spheres, selection/sorting spheres, lights and the motion table stay as retail had them.
    static void Rebuild(Setup setup, uint gfxId) {
        setup.Parts = new List<QualifiedDataId<GfxObj>> { gfxId };
        setup.NumParts = 1;
        setup.ParentIndex = new();
        setup.Flags &= ~SetupFlags.HasParent;
        setup.DefaultScale = setup.Flags.HasFlag(SetupFlags.HasDefaultScale) ? new() { Vector3.One } : new();
        foreach (var key in setup.PlacementFrames.Keys.ToList())
            setup.PlacementFrames[key] = new AnimationFrame(1) {
                Frames = new() { new Frame { Origin = Vector3.Zero, Orientation = Quaternion.Identity } },
                Hooks = setup.PlacementFrames[key].Hooks
            };
    }

    static bool Walls(DefaultDatReaderWriter dats, int iteration, Site site, SurfaceColours colours) {
        if (!dats.TryGet<Region>(0x13000000, out var region)) return JutinyFinalize.Report("Walls: Region missing", false);
        var wall = Mesh.Load(Path.Combine(MeshDir, "castle_wall.obj"));
        float length = 2 * WallHalf / SegmentsPerSide;
        // 2 % longer than the spacing so neighbouring segments overlap instead of showing seams.
        var gfx = Build(wall, WallGfxObj, p => p * length * 1.02f, _ => WallSurface, 2.5f);
        if (gfx == null || !dats.TrySave(gfx, iteration)) return JutinyFinalize.Report("Walls: mesh", false);
        WritePreview(gfx, colours, Path.Combine(PreviewDir, "wall"));

        var villages = new (string Name, uint Lb, uint Other)[] {
            ("Vogus", (uint)((site.VogusLbX << 8) | site.VogusLbY), (uint)(((site.VogusLbX + 3) << 8) | (site.VogusLbY + 4))),
            ("Miutus", (uint)(((site.VogusLbX + 3) << 8) | (site.VogusLbY + 4)), (uint)((site.VogusLbX << 8) | site.VogusLbY)),
        };
        bool ok = true;
        foreach (var (name, lbKey, other) in villages) {
            if (!dats.TryGet<LandBlock>((lbKey << 16) | 0xFFFF, out var terrain) || !dats.TryGet<LandBlockInfo>((lbKey << 16) | 0xFFFE, out var info)) {
                ok &= JutinyFinalize.Report($"Walls: {name} landblock missing", false);
                continue;
            }
            float H(int x, int y) => region.LandDefs.LandHeightTable[terrain.Height[Math.Clamp(x, 0, 8) * 9 + Math.Clamp(y, 0, 8)]];
            float Ground(float x, float y) {
                float gx = x / 24, gy = y / 24; int ix = Math.Clamp((int)gx, 0, 7), iy = Math.Clamp((int)gy, 0, 7); float dx = gx - ix, dy = gy - iy;
                return H(ix, iy) * (1 - dx) * (1 - dy) + H(ix + 1, iy) * dx * (1 - dy) + H(ix, iy + 1) * (1 - dx) * dy + H(ix + 1, iy + 1) * dx * dy;
            }
            var roads = Enumerable.Range(0, 81).Where(i => terrain.Terrain[i].Road != 0).Select(i => new Vector2(i / 9 * 24f, i % 9 * 24f)).ToList();

            // Segments along the four sides; a gap wherever a road crosses, and always one gate
            // facing the other village so the two stay connected.
            var toOther = Vector2.Normalize(new Vector2((int)(other >> 8) - (int)(lbKey >> 8), (int)(other & 0xFF) - (int)(lbKey & 0xFF)));
            var sides = new[] { (Vector2.UnitY, Vector2.UnitX), (-Vector2.UnitY, Vector2.UnitX), (Vector2.UnitX, Vector2.UnitY), (-Vector2.UnitX, Vector2.UnitY) };
            var facing = sides.OrderByDescending(sd => Vector2.Dot(sd.Item1, toOther)).First().Item1;
            info.Objects.RemoveAll(o => o.Id == WallGfxObj);
            int placed = 0, gaps = 0;
            foreach (var (outward, along) in sides) {
                for (int k = 0; k < SegmentsPerSide; k++) {
                    float t = -WallHalf + length * (k + 0.5f);
                    var mid = new Vector2(96, 96) + outward * WallHalf + along * t;
                    bool gate = roads.Any(r => Vector2.Distance(r, mid) < 10f) || (outward == facing && MathF.Abs(t) < length);
                    if (gate) { gaps++; continue; }
                    var a = mid - along * length / 2; var b = mid + along * length / 2;
                    float z = new[] { Ground(a.X, a.Y), Ground(mid.X, mid.Y), Ground(b.X, b.Y) }.Min() - SinkDepth;
                    var yaw = along == Vector2.UnitX ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
                    info.Objects.Add(new Stab { Id = WallGfxObj, Frame = new Frame { Origin = new Vector3(mid.X, mid.Y, z), Orientation = yaw } });
                    placed++;
                }
            }
            ok &= JutinyFinalize.Report($"Walls: {name} ({placed} segments, {gaps} left open for gates)", dats.TrySave(info, iteration));
            if (!terrain.HasObjects) { terrain.HasObjects = true; ok &= dats.TrySave(terrain, iteration); }
        }
        return ok;
    }

    static readonly (string Mesh, float Size, byte R, byte G, byte B)[] Props = {
        ("berry bush", 1.8f, 48, 105, 30), ("rose bush", 1.6f, 50, 115, 35),
        ("bok choy", 0.5f, 80, 145, 45), ("calendula plant", 0.7f, 225, 160, 25),
        ("cauldron", 1.2f, 48, 52, 56), ("obelisk_cr", 3f, 115, 110, 100)
    };
    static bool VillageProps(DefaultDatReaderWriter dats, int iteration, Site site, SurfaceColours colours, Func<byte, byte, byte, uint> solid) {
        bool ok = dats.TryGet<Region>(0x13000000, out var region);
        if (!ok) return false;
        for (int i = 0; i < Props.Length; i++) {
            var p = Props[i]; var mesh = Mesh.Load(Path.Combine(MeshDir, p.Mesh + ".obj"));
            uint PaintProp(Vector3 v) {
                if (p.Mesh == "berry bush" && v.Z > 0.5f && MathF.Abs(v.X) > 0.35f) return solid(120, 30, 70);
                if (p.Mesh == "rose bush" && v.Z > 0.9f) return solid(185, 40, 60);
                if (p.Mesh == "calendula plant" && v.Z < 0.4f) return solid(50, 115, 30);
                return solid(p.R, p.G, p.B);
            }
            var gfx = Build(mesh, WallGfxObj + 1 + (uint)i, v => v * p.Size, PaintProp, p.Size);
            if (gfx == null) return false;
            ok &= dats.TrySave(gfx, iteration);
            WritePreview(gfx, colours, Path.Combine(PreviewDir, p.Mesh));
        }
        foreach (uint lb in new[] { (uint)((site.VogusLbX << 8) | site.VogusLbY), (uint)(((site.VogusLbX + 3) << 8) | (site.VogusLbY + 4)) }) {
            if (!dats.TryGet<LandBlockInfo>((lb << 16) | 0xFFFE, out var info) || !dats.TryGet<LandBlock>((lb << 16) | 0xFFFF, out var terrain)) return false;
            info.Objects.RemoveAll(o => o.Id > WallGfxObj && o.Id <= WallGfxObj + Props.Length);
            for (int i = 0; i < Props.Length; i++) {
                float x = 34 + i * 6, y = 34;
                int ix = (int)(x / 24), iy = (int)(y / 24); float dx = x / 24 - ix, dy = y / 24 - iy;
                float H(int a, int b) => region!.LandDefs.LandHeightTable[terrain.Height[a * 9 + b]];
                float z = H(ix,iy)*(1-dx)*(1-dy)+H(ix+1,iy)*dx*(1-dy)+H(ix,iy+1)*(1-dx)*dy+H(ix+1,iy+1)*dx*dy;
                info.Objects.Add(new Stab { Id = WallGfxObj + 1 + (uint)i, Frame = new Frame { Origin = new Vector3(x,y,z), Orientation = Quaternion.Identity } });
            }
            ok &= dats.TrySave(info, iteration);
        }
        return JutinyFinalize.Report("Village gardens: all six additional meshes in both villages", ok);
    }

    public static int Verify(string directory) {
        using var dats = new DefaultDatReaderWriter(directory, DatAccessType.Read);
        bool ok = true;
        var jobs = Replacements.SelectMany(r => r.Setups).Concat(Remaps().Select(r => r.Target)).ToArray();
        int count = 0;
        foreach (uint id in jobs) {
            bool valid = dats.TryGet<Setup>(id, out var setup) && setup.Parts.Count == 1;
            if (valid) valid = ValidateGfx(dats, setup!.Parts[0].DataId);
            if (!valid) { Console.WriteLine($"FAIL Setup 0x{id:X8}: parts={setup?.Parts.Count}, num={setup?.NumParts}, gfx={setup?.Parts.FirstOrDefault().DataId:X8}"); ok = false; }
            else count++;
        }
        for (uint id = WallGfxObj; id <= WallGfxObj + Props.Length; id++) ok &= ValidateGfx(dats, id);
        var site = Site.Load();
        foreach (uint lb in new[] { (uint)((site.VogusLbX << 8) | site.VogusLbY), (uint)(((site.VogusLbX + 3) << 8) | (site.VogusLbY + 4)) }) {
            if (!dats.TryGet<LandBlockInfo>((lb << 16) | 0xFFFE, out var info)) { ok = false; continue; }
            var walls = info.Objects.Where(o => o.Id == WallGfxObj).ToList();
            ok &= walls.Count >= 60 && walls.Count < 100 && walls.Select(o => o.Frame.Origin).Distinct().Count() == walls.Count;
            ok &= Props.Select((p,i) => info.Objects.Count(o => o.Id == WallGfxObj + 1 + i) == 1).All(x => x);
            ok &= walls.All(o => o.Frame.Origin.X >= 15 && o.Frame.Origin.X <= 177 && o.Frame.Origin.Y >= 15 && o.Frame.Origin.Y <= 177);
            Console.WriteLine($"Village 0x{lb:X4}: {walls.Count} wall sections, {Props.Length} garden/landmark props");
        }
        return JutinyFinalize.Report($"Models read-back: {count}/{jobs.Length} Setups, geometry, surfaces, textures and village placements", ok) ? 0 : 2;
    }
    static bool ValidateGfx(DefaultDatReaderWriter dats, uint id) {
        if (!dats.TryGet<GfxObj>(id, out var gfx) || gfx.Polygons.Count == 0 || gfx.VertexArray.Vertices.Count == 0) { Console.WriteLine($"FAIL gfx {id:X8}"); return false; }
        foreach (var sid in gfx.Surfaces) {
            if (!dats.TryGet<Surface>(sid.DataId, out var surface)) return false;
            if (surface.Type.HasFlag(SurfaceType.Base1Image) && surface.OrigTextureId.DataId != 0) {
                if (!dats.TryGet<SurfaceTexture>(surface.OrigTextureId.DataId, out var texture)) return false;
                foreach (var tid in texture.Textures)
                    if (!dats.Dats.Portal.TryGet<RenderSurface>(tid.DataId, out _) && !dats.Dats.HighRes.TryGet<RenderSurface>(tid.DataId, out _)) return false;
            }
        }
        return gfx.Polygons.Values.All(p => p.PosSurface >= 0 && p.PosSurface < gfx.Surfaces.Count && p.VertexIds.All(v => gfx.VertexArray.Vertices.ContainsKey((ushort)v)));
    }

    public static int SettlementPreview(string directory) {
        using var dats = new DefaultDatReaderWriter(directory, DatAccessType.Read);
        var colours = new SurfaceColours(dats);
        var plan = JsonSerializer.Deserialize<Settlement.Plan>(File.ReadAllText(Settlement.PlanFile), new JsonSerializerOptions {IncludeFields=true})!;
        string root = @"C:\ACE\Build\settlement\preview"; Directory.CreateDirectory(root);
        var rows = new List<object>(); var exported = new HashSet<uint>();
        foreach(uint lb in plan.Cottages.Select(c=>c.Landblock).Distinct()) {
            dats.TryGet<LandBlockInfo>((lb<<16)|0xFFFE,out var info);
            foreach(var item in info.Buildings.Select(b=>(b.ModelId,b.Frame)).Concat(info.Objects.Select(o=>(o.Id,o.Frame)))) {
                uint id=item.Item1;var frame=item.Item2;
                if(exported.Add(id) && dats.TryGet<GfxObj>(id,out var gfx)) WritePreview(gfx,colours,Path.Combine(root,id.ToString("X8")));
                rows.Add(new {Path=Path.Combine(root,id.ToString("X8")+".obj"),X=((lb>>8)-plan.LbX)*192+frame.Origin.X,Y=((lb&255)-plan.LbY)*192+frame.Origin.Y,Z=frame.Origin.Z,Q=new[]{frame.Orientation.W,frame.Orientation.X,frame.Orientation.Y,frame.Orientation.Z}});
            }
        }
        File.WriteAllText(Path.Combine(root,"scene.json"),JsonSerializer.Serialize(rows)); return 0;
    }

    public static bool GraveyardAssets(DefaultDatReaderWriter dats,int iteration) {
        var grave=Build(Mesh.Load(Path.Combine(MeshDir,"grave+tombstone+3d+model.obj")),0x0100FD10,p=>p*2.2f,_=>WallSurface,2.2f);
        if(grave==null || !dats.TrySave(grave,iteration)) return false;
        if(!dats.TryGet<Palette>(0x04001436,out var green)) return false;
        green.Id=0x0400FF02;green.Colors=green.Colors.Select((c,i)=>i==0?c:new ColorARGB {Alpha=c.Alpha,Red=(byte)(10+c.Red/8),Green=(byte)(65+c.Green/2),Blue=(byte)(10+c.Blue/8)}).ToList();
        bool ok=dats.TrySave(green,iteration);
        if(!dats.TryGet<Setup>(0x0200055A,out var sword) || !dats.Dats.Portal.TryGet<PhysicsScript>(0x33000354,out var flame) || !dats.Dats.Portal.TryGet<PhysicsScript>(0x33000702,out var light)) return false;
        flame.Id=0x3300FF10;flame.ScriptData.AddRange(light.ScriptData);
        uint emitter=1;foreach(var p in flame.ScriptData) if(p.Hook is CreateParticleHook hook) hook.EmitterId=emitter++;
        sword.Id=0x0200FF10;sword.DefaultScript=flame.Id;
        sword.Lights[0]=new LightInfo {ViewSpaceLocation=new Frame {Origin=new Vector3(0,0,0.5f),Orientation=Quaternion.Identity},Color=new ColorARGB {Alpha=255,Red=255,Green=245,Blue=205},Intensity=1f,Falloff=5f,ConeAngle=3.14159f};
        return dats.Dats.Portal.TryWriteFile(flame,iteration) && dats.TrySave(sword,iteration) && ok;
    }

    // ------------------------------------------------------------------ mesh building

    // The normalised OBJ placed by `place`, coloured by `paint` (centroid -> surface id), with box
    // UVs repeating every `tile` metres (capped so small objects show their texture once).
    static GfxObj? Build(Mesh mesh, uint gfxId, Func<Vector3, Vector3> place, Func<Vector3, uint> paint, float extent) {
        float tile = Math.Clamp(extent, 0.3f, 2.5f);
        var inv = CultureInfo.InvariantCulture;
        var obj = new StringBuilder();
        var pos = mesh.Positions.Select(place).ToList();
        foreach (var p in pos) obj.AppendLine(string.Create(inv, $"v {p.X} {p.Y} {p.Z}"));
        foreach (var n in mesh.Normals) obj.AppendLine(string.Create(inv, $"vn {n.X} {n.Y} {n.Z}"));
        int vt = 0;
        foreach (var group in mesh.Triangles.Select(t => (t, Surface: paint((pos[t.A] + pos[t.B] + pos[t.C]) / 3))).GroupBy(x => x.Surface)) {
            obj.AppendLine($"usemtl surface_0x{group.Key:X8}");
            foreach (var (t, _) in group) {
                var n = Vector3.Cross(pos[t.B] - pos[t.A], pos[t.C] - pos[t.A]);
                var an = Vector3.Abs(n);
                Vector2 Uv(Vector3 p) => (an.X >= an.Y && an.X >= an.Z ? new Vector2(p.Y, p.Z) : an.Y >= an.Z ? new Vector2(p.X, p.Z) : new Vector2(p.X, p.Y)) / tile;
                foreach (var i in new[] { t.A, t.B, t.C }) { var uv = Uv(pos[i]); obj.AppendLine(string.Create(inv, $"vt {uv.X} {uv.Y}")); }
                obj.AppendLine($"f {t.A + 1}/{vt + 1}/{t.NA + 1} {t.B + 1}/{vt + 2}/{t.NB + 1} {t.C + 1}/{vt + 3}/{t.NC + 1}");
                vt += 3;
            }
        }
        if (!ObjSingleMeshImporter.TryBuild(obj.ToString(), 0, gfxId, 0x02000000, out var gfx, out _, out var error)) {
            Console.WriteLine($"  GfxObj 0x{gfxId:X8}: {error}");
            return null;
        }
        return gfx;
    }

    // Retail triangles of a Setup in its own space (resting placement, as the client draws it at rest).
    static List<(Vector3 A, Vector3 B, Vector3 C, uint Surface)> Triangles(DefaultDatReaderWriter dats, Setup setup) {
        var tris = new List<(Vector3, Vector3, Vector3, uint)>();
        var placement = setup.PlacementFrames.TryGetValue((Placement)0x65, out var rest) ? rest
            : setup.PlacementFrames.TryGetValue(Placement.Default, out var def) ? def : setup.PlacementFrames.Values.FirstOrDefault();
        for (int i = 0; i < setup.Parts.Count; i++) {
            if (!dats.TryGet<GfxObj>(setup.Parts[i].DataId, out var gfx) || gfx.Polygons == null) continue;
            var frame = placement != null && i < placement.Frames.Count ? placement.Frames[i] : new Frame { Orientation = Quaternion.Identity };
            var scale = i < setup.DefaultScale.Count ? setup.DefaultScale[i] : Vector3.One;
            Vector3 P(short id) => Vector3.Transform(gfx.VertexArray.Vertices[(ushort)id].Origin * scale, frame.Orientation) + frame.Origin;
            foreach (var poly in gfx.Polygons.Values) {
                if (poly.PosSurface < 0 || poly.PosSurface >= gfx.Surfaces.Count) continue;
                uint surface = gfx.Surfaces[poly.PosSurface].DataId;
                for (int k = 2; k < poly.VertexIds.Count; k++)
                    tris.Add((P(poly.VertexIds[0]), P(poly.VertexIds[k - 1]), P(poly.VertexIds[k]), surface));
            }
        }
        return tris;
    }

    static uint Nearest(List<(Vector3 A, Vector3 B, Vector3 C, uint Surface)> tris, Vector3 p) {
        uint best = tris[0].Surface; float bestD = float.MaxValue;
        foreach (var t in tris) {
            float d = Vector3.DistanceSquared(p, ClosestOnTriangle(p, t.A, t.B, t.C));
            if (d < bestD) { bestD = d; best = t.Surface; }
        }
        return best;
    }

    // Ericson, Real-Time Collision Detection 5.1.5.
    static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c) {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return a;
        Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return b;
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + d1 / (d1 - d3) * ab;
        Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return c;
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + d2 / (d2 - d6) * ac;
        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (d4 - d3) / (d4 - d3 + (d5 - d6)) * (c - b);
        float denom = 1 / (va + vb + vc);
        return a + ab * (vb * denom) + ac * (vc * denom);
    }

    // OBJ + MTL of a built GfxObj, each surface drawn in its average colour, to check the result in Blender.
    static void WritePreview(GfxObj gfx, SurfaceColours colours, string stem) {
        var inv = CultureInfo.InvariantCulture;
        var obj = new StringBuilder($"mtllib {Path.GetFileName(stem)}.mtl\n");
        var mtl = new StringBuilder();
        var index = new Dictionary<ushort, int>();
        foreach (var (id, v) in gfx.VertexArray.Vertices) { index[id] = index.Count + 1; obj.AppendLine(string.Create(inv, $"v {v.Origin.X} {v.Origin.Y} {v.Origin.Z}")); }
        for (int s = 0; s < gfx.Surfaces.Count; s++) {
            var c = colours.Average(gfx.Surfaces[s].DataId);
            mtl.AppendLine(string.Create(inv, $"newmtl s{s}\nKd {c.R / 255f} {c.G / 255f} {c.B / 255f}"));
            obj.AppendLine($"usemtl s{s}");
            foreach (var poly in gfx.Polygons.Values.Where(p => p.PosSurface == s))
                obj.AppendLine("f " + string.Join(" ", poly.VertexIds.Select(v => index[(ushort)v])));
        }
        File.WriteAllText(stem + ".obj", obj.ToString());
        File.WriteAllText(stem + ".mtl", mtl.ToString());
    }

    // Lists a model's surfaces with their average colour and how much of it they cover, to pick
    // surfaces by eye (e.g. a stone for the walls).
    public static int Probe(string datDir, IEnumerable<uint> ids) {
        using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
        var colours = new SurfaceColours(dats);
        foreach (var id in ids) {
            var area = new Dictionary<uint, float>();
            var setup = (id >> 24) == 2 && dats.TryGet<Setup>(id, out var s) ? s : new Setup { Parts = new() { id }, PlacementFrames = new() };
            foreach (var t in Triangles(dats, setup))
                area[t.Surface] = area.GetValueOrDefault(t.Surface) + Vector3.Cross(t.B - t.A, t.C - t.A).Length() / 2;
            Console.WriteLine($"0x{id:X8}: script=0x{setup.DefaultScript.DataId:X8}, lights={setup.Lights.Count}");
            foreach (var (surface, a) in area.OrderByDescending(x => x.Value)) {
                dats.TryGet<Surface>(surface, out var sf);
                var c = colours.Average(surface);
                Console.WriteLine($"  surface 0x{surface:X8} {a,7:0.0} m2  rgb({c.R},{c.G},{c.B})  {sf?.Type}  tex 0x{sf?.OrigTextureId.DataId:X8} pal 0x{sf?.OrigPaletteId.DataId:X8}");
                if (System.Environment.GetEnvironmentVariable("PNGDIR") is { } dir && colours.Texture(surface) is { } img)
                    using (img) img.SaveAsPng(Path.Combine(dir, $"{surface:X8}.png"));
            }
        }
        return 0;
    }

    // ------------------------------------------------------------------ helpers

    sealed class Mesh {
        public List<Vector3> Positions = new(), Normals = new();
        public List<(int A, int B, int C, int NA, int NB, int NC)> Triangles = new();
        public Vector3 Size;

        public static Mesh Load(string path) {
            var m = new Mesh();
            var inv = CultureInfo.InvariantCulture;
            foreach (var raw in File.ReadLines(path)) {
                var p = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;
                if (p[0] == "v") m.Positions.Add(new Vector3(float.Parse(p[1], inv), float.Parse(p[2], inv), float.Parse(p[3], inv)));
                else if (p[0] == "vn") m.Normals.Add(new Vector3(float.Parse(p[1], inv), float.Parse(p[2], inv), float.Parse(p[3], inv)));
                else if (p[0] == "f") {
                    var c = p.Skip(1).Select(x => x.Split('/')).Select(x => (V: int.Parse(x[0]) - 1, N: x.Length > 2 && x[2].Length > 0 ? int.Parse(x[2]) - 1 : -1)).ToList();
                    for (int k = 2; k < c.Count; k++)
                        m.Triangles.Add((c[0].V, c[k - 1].V, c[k].V, c[0].N, c[k - 1].N, c[k].N));
                }
            }
            // Faces without normals get a flat one.
            for (int i = 0; i < m.Triangles.Count; i++) {
                var t = m.Triangles[i];
                if (t.NA >= 0 && t.NB >= 0 && t.NC >= 0) continue;
                m.Normals.Add(Vector3.Normalize(Vector3.Cross(m.Positions[t.B] - m.Positions[t.A], m.Positions[t.C] - m.Positions[t.A])));
                int n = m.Normals.Count - 1;
                m.Triangles[i] = (t.A, t.B, t.C, n, n, n);
            }
            var lo = m.Positions.Aggregate(new Vector3(float.MaxValue), Vector3.Min);
            var hi = m.Positions.Aggregate(new Vector3(float.MinValue), Vector3.Max);
            m.Size = hi - lo;
            return m;
        }
    }

    // Average colour of retail surfaces (alpha-weighted, cut-out pixels ignored) and whether a
    // surface is see-through.
    sealed class SurfaceColours {
        const SurfaceType SeeThrough = SurfaceType.Base1ClipMap | SurfaceType.Translucent | SurfaceType.Alpha | SurfaceType.InvAlpha | SurfaceType.Additive;
        readonly DefaultDatReaderWriter _dats;
        readonly Dictionary<uint, Rgb24> _cache = new();
        public SurfaceColours(DefaultDatReaderWriter dats) => _dats = dats;

        public bool IsSeeThrough(uint id) => _dats.TryGet<Surface>(id, out var s) && ((s.Type & SeeThrough) != 0 || s.Translucency > 0);
        public void Remember(uint id, Rgb24 c) => _cache[id] = c;

        public Rgb24 Average(uint id) {
            if (_cache.TryGetValue(id, out var cached)) return cached;
            var c = new Rgb24(128, 128, 128);
            if (_dats.TryGet<Surface>(id, out var s)) {
                if (s.Type.HasFlag(SurfaceType.Base1Solid) && s.ColorValue != null) c = new Rgb24(s.ColorValue.Red, s.ColorValue.Green, s.ColorValue.Blue);
                else if (Pixels(s) is { Length: > 0 } px) {
                    double r = 0, g = 0, b = 0, w = 0;
                    foreach (var p in px) {
                        if (p.A < 128 || (s.Type.HasFlag(SurfaceType.Base1ClipMap) && p.R + p.G + p.B == 0)) continue;
                        r += p.R; g += p.G; b += p.B; w++;
                    }
                    if (w > 0) c = new Rgb24((byte)(r / w), (byte)(g / w), (byte)(b / w));
                }
            }
            return _cache[id] = c;
        }

        public Image<Rgba32>? Texture(uint id) {
            if (!_dats.TryGet<Surface>(id, out var s) || Pixels(s, out var w, out var h) is not { Length: > 0 } px) return null;
            return SixLabors.ImageSharp.Image.LoadPixelData<Rgba32>(px, w, h);
        }

        Rgba32[]? Pixels(Surface s) => Pixels(s, out _, out _);

        Rgba32[]? Pixels(Surface s, out int width, out int height) {
            width = height = 0;
            if (!_dats.Dats.Portal.TryGet<SurfaceTexture>(s.OrigTextureId.DataId, out var st) || st.Textures.Count == 0) return null;
            uint rsId = st.Textures[0].DataId;
            if (!_dats.Dats.Portal.TryGet<RenderSurface>(rsId, out var rs) && !_dats.Dats.HighRes.TryGet<RenderSurface>(rsId, out rs)) return null;
            (width, height) = (rs.Width, rs.Height);
            int n = rs.Width * rs.Height;
            var d = rs.SourceData;
            Rgba32[] Indexed(Func<int, int> index) {
                uint palId = s.OrigPaletteId.DataId != 0 ? s.OrigPaletteId.DataId : rs.DefaultPaletteId;
                if (!_dats.Dats.Portal.TryGet<Palette>(palId, out var pal)) return Array.Empty<Rgba32>();
                return Enumerable.Range(0, n).Select(i => { int k = index(i); var c = k < pal.Colors.Count ? pal.Colors[k] : new ColorARGB(); return new Rgba32(c.Red, c.Green, c.Blue, c.Alpha); }).ToArray();
            }
            switch (rs.Format) {
                case PixelFormat.PFID_DXT1: case PixelFormat.PFID_DXT3: case PixelFormat.PFID_DXT5:
                    var fmt = rs.Format switch { PixelFormat.PFID_DXT1 => CompressionFormat.Bc1WithAlpha, PixelFormat.PFID_DXT3 => CompressionFormat.Bc2, _ => CompressionFormat.Bc3 };
                    return new BCnEncoder.Decoder.BcDecoder().DecodeRaw(d, rs.Width, rs.Height, fmt).Select(p => new Rgba32(p.r, p.g, p.b, p.a)).ToArray();
                case PixelFormat.PFID_A8R8G8B8: return Enumerable.Range(0, n).Select(i => new Rgba32(d[i * 4 + 2], d[i * 4 + 1], d[i * 4], d[i * 4 + 3])).ToArray();
                case PixelFormat.PFID_R8G8B8: return Enumerable.Range(0, n).Select(i => new Rgba32(d[i * 3 + 2], d[i * 3 + 1], d[i * 3], 255)).ToArray();
                case PixelFormat.PFID_P8: return Indexed(i => d[i]);
                case PixelFormat.PFID_INDEX16: return Indexed(i => d[i * 2] | (d[i * 2 + 1] << 8));
                case PixelFormat.PFID_CUSTOM_RAW_JPEG:
                    using (var img = Image.Load<Rgba32>(d)) { var px = new Rgba32[img.Width * img.Height]; img.CopyPixelDataTo(px); return px; }
                default: return null;
            }
        }
    }
}
