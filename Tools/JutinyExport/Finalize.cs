using DatReaderWriter.DBObjs;
using DatReaderWriter.Options;
using DatReaderWriter.Types;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using WorldBuilder.Shared.Lib;
using DatEnvironment = DatReaderWriter.DBObjs.Environment;

// Post-export patches applied to the exported DATs:
//  1. fresh world: remove every retail static object and building shell,
//  2. place a retail tower (with its full interior) at the generated site,
//  3. in-game map + world/character-creation map rendered from the real terrain,
//  4. character creation: START is the only starting area, three professions,
//  5. emit SQL that positions the courtyard NPCs and moves characters into the tower.
// Uses the same free-block / leaf-sentinel fixups as Project.ExportDats so the
// DATs stay readable by ACE.
static class JutinyFinalize {
    // Retail tower with a walkable interior: 21 cells, ~30 m of floors and stairs.
    const uint TowerModel = 0x01002E64;
    const uint DonorLandblock = 0x3F32;
    const int DonorIndex = 1;
    static readonly HashSet<string> Professions = new() { "Soldier", "War Mage", "Bow Hunter" };
    static readonly HashSet<uint> Heritages = new() { 1, 2 };   // Aluvian, Gharu'ndim

    public static int Run(string datDir) {
        var site = Site.Load();
        var cellDat = Path.Combine(datDir, "client_cell_1.dat");
        var portalDat = Path.Combine(datDir, "client_portal.dat");
        var localDat = Path.Combine(datDir, "client_local_English.dat");
        DatExportFixer.PatchFreeBlocksBeforeExport(cellDat);
        DatExportFixer.PatchFreeBlocksBeforeExport(portalDat);
        DatExportFixer.PatchFreeBlocksBeforeExport(localDat);

        bool ok = true;
        Layout layout;
        List<World.Placement> vogus;
        World.Dungeon arakost;
        using (var dats = new DefaultDatReaderWriter(datDir, DatAccessType.ReadWrite)) {
            int iteration = dats.Dats.Portal.Iteration.CurrentIteration;
            Console.WriteLine($"Portal iteration {iteration}");

            // Extract the tower before the fresh-world pass removes its donor.
            var blueprint = BuildingBlueprintCache.GetBlueprintFromDonor(TowerModel, DonorLandblock, DonorIndex, dats);
            if (blueprint == null || blueprint.Cells.Count == 0) { Console.WriteLine("Tower blueprint not found"); return 3; }
            var vogusBlueprints = World.ExtractVogusBlueprints(dats);

            int cleared = 0, failed = 0;
            foreach (var (_, info) in DatScan.AllLandBlockInfos(dats).ToList()) {
                if (info.Objects.Count == 0 && info.Buildings.Count == 0) continue;
                info.Objects.Clear();
                info.Buildings.Clear();
                if (dats.TrySave(info, iteration)) cleared++; else failed++;
            }
            ok &= Report($"Fresh world: removed statics/buildings from {cleared} landblocks ({failed} failed)", failed == 0);

            // The project's terrain covers 254x254 landblocks; the world grid is 255x255, so
            // retail land can survive on the outer edge. Anything outside the island is sea.
            int drowned = 0;
            byte deepSea = (byte)DatReaderWriter.Enums.TerrainTextureType.WaterDeepSea;
            for (int x = 0; x < 255; x++)
                for (int y = 0; y < 255; y++) {
                    if (x >= site.IslandX0 && x <= site.IslandX1 && y >= site.IslandY0 && y <= site.IslandY1) continue;
                    uint id = (uint)((x << 24) | (y << 16) | 0xFFFF);
                    if (!dats.TryGet<LandBlock>(id, out var sea)) continue;
                    bool changed = false;
                    for (int i = 0; i < 81; i++) {
                        if (sea.Height[i] == 0 && sea.Terrain[i].Type == DatReaderWriter.Enums.TerrainTextureType.WaterDeepSea) continue;
                        sea.Height[i] = 0;
                        sea.Terrain[i].Type = DatReaderWriter.Enums.TerrainTextureType.WaterDeepSea;
                        sea.Terrain[i].Scenery = 0;
                        sea.Terrain[i].Road = 0;
                        changed = true;
                    }
                    if (changed && dats.TrySave(sea, iteration)) drowned++;
                }
            Console.WriteLine($"Fresh world: {drowned} stray retail landblocks outside the island turned to sea (type {deepSea})");

            // Tower at the site. New EnvCell ids follow InstantiateBlueprint's rule
            // (first free ids above NumCells), predicted here so we can read them back.
            uint lbKey = (uint)((site.LbX << 8) | site.LbY);
            if (!dats.TryGet<LandBlockInfo>(site.InfoId, out var lbi)) lbi = new LandBlockInfo { Id = site.InfoId };
            var newIds = new List<uint>();
            uint next = lbi.NumCells + 0x100;
            for (int i = 0; i < blueprint.Cells.Count; i++) {
                while (dats.TryGet<EnvCell>((lbKey << 16) | next, out _)) next++;
                newIds.Add((lbKey << 16) | next++);
            }
            var origin = new Vector3(site.LocalX, site.LocalY, site.GroundZ);
            var placed = BuildingBlueprintCache.InstantiateBlueprint(blueprint, origin, blueprint.DonorOrientation, lbKey, lbi.NumCells, dats, iteration, null);
            if (placed == null) { Console.WriteLine("Tower instantiation failed"); return 3; }
            lbi.Buildings.Add(placed.Value.building);
            lbi.NumCells = Math.Max(lbi.NumCells, next - 0x100);
            ok &= Report($"Tower 0x{TowerModel:X8} with {placed.Value.cellCount} interior cells in LB 0x{lbKey:X4}", dats.TrySave(lbi, iteration));
            if (dats.TryGet<LandBlock>(site.LandBlockId, out var lb)) {
                lb.HasObjects = true;
                ok &= Report($"LandBlock 0x{site.LandBlockId:X8} HasObjects", dats.TrySave(lb, iteration));
            }

            layout = PlanLayout(dats, site, origin, newIds, placed.Value.building);
            Console.WriteLine($"Spawn: top floor cell 0x{layout.SpawnCell:X8} at {layout.Spawn}; door toward {layout.DoorDir}; Bogu at {layout.Chieftain}");

            vogus = World.PlaceVogus(dats, iteration, site, vogusBlueprints);
            arakost = World.PlanArakost(dats);
            ok &= World.PatchContracts(dats, iteration, site);
            ok &= World.RaiseCaps(dats, iteration);

            if (!dats.TryGet<CharGen>(0x0E000002, out var charGen)) { Console.WriteLine("CharGen 0x0E000002 not found"); return 3; }
            // Large drawings behind the attribute sliders, one per profession slot (the client picks
            // them by position). Disabled slots act as Soldier, so they share its picture.
            var professionArt = new Dictionary<string, uint> {
                ["Bow Hunter"] = 0x06004D59, ["War Mage"] = 0x06004D5B, ["Soldier"] = 0x06004D5D,
                ["Soldier 2"] = 0x06004D5A, ["Soldier 3"] = 0x06004D5C, ["Soldier 4"] = 0x06004D5E,
            };

            ok &= Maps.Write(dats, iteration, site);
            using (var worldMap = System.Drawing.Image.FromFile(@"C:\ACE\Build\map_world.png"))
                ok &= Art.Write(dats, iteration, worldMap, professionArt);

            // The client's creation screens index all 13 heritages and all 5 starting areas
            // directly (removing entries crashed it), so every entry stays; the unwanted ones
            // are blanked and the server refuses them (Mods\JutinyRules).
            var spawnPos = new Position { CellId = layout.SpawnCell, Frame = new Frame { Origin = layout.Spawn, Orientation = Quaternion.Identity } };
            for (int i = 0; i < charGen.StartingAreas.Count; i++) {
                var area = charGen.StartingAreas[i];
                area.Name = i == 0 ? "START" : "";
                area.Locations.Clear();
                area.Locations.Add(spawnPos);
            }
            var trained = World.TrainAllSkills(dats, iteration, charGen);
            // Profession labels are fixed client text indexed by template position, so all 7
            // templates stay; the unwanted ones (labels blanked) behave exactly like Soldier.
            int aliased = 0;
            foreach (var heritage in charGen.HeritageGroups.Values) {
                heritage.PrimaryStartAreas.Clear();
                heritage.PrimaryStartAreas.Add(0);
                heritage.SecondaryStartAreas.Clear();
                var soldier = heritage.Templates.FirstOrDefault(t => t.Name.ToString() == "Soldier");
                if (soldier == null) continue;
                foreach (var t in heritage.Templates.Where(t => !Professions.Contains(t.Name.ToString()))) {
                    t.IconId = soldier.IconId; t.Title = soldier.Title;
                    t.Strength = soldier.Strength; t.Endurance = soldier.Endurance; t.Coordination = soldier.Coordination;
                    t.Quickness = soldier.Quickness; t.Focus = soldier.Focus; t.Self = soldier.Self;
                    t.NormalSkills = soldier.NormalSkills.ToList(); t.PrimarySkills = soldier.PrimarySkills.ToList();
                    aliased++;
                }
            }
            ok &= Report($"CharGen: START only ({layout.SpawnCell:X8}); all 13 heritages / 7 templates kept for the client ({aliased} unwanted templates act as Soldier); {trained.Count} skills trained", dats.TrySave(charGen, iteration));
            ok &= World.PatchCreationText(dats, iteration);
        }

        DatExportFixer.FixLeafBranchSentinels(cellDat);
        DatExportFixer.FixLeafBranchSentinels(portalDat);
        DatExportFixer.FixLeafBranchSentinels(localDat);

        WriteSql(site, layout);
        File.AppendAllText(Jutiny.WorldSqlFile, World.Sql(site, vogus, arakost));
        if (ok) {
            ok &= PhaseOne.Run(datDir) == 0;
            if (ok) ok &= RealmReadiness.Run(datDir, repair: true) == 0;
            if (ok) File.AppendAllText(Jutiny.WorldSqlFile, File.ReadAllText(@"C:\ACE\Build\jutiny_phase1_positions.sql"));
            if (ok) File.AppendAllText(Jutiny.WorldSqlFile, File.ReadAllText(@"C:\ACE\Build\jutiny_miutus_positions.sql"));
            if (ok) ok &= BunkChests.Run(datDir) == 0;
            if (ok) File.AppendAllText(Jutiny.WorldSqlFile, File.ReadAllText(BunkChests.SqlFile));
            if (ok) ok &= OkeNest.Run(datDir) == 0;
            if (ok) File.AppendAllText(Jutiny.WorldSqlFile, File.ReadAllText(OkeNest.SqlFile));
        }
        return ok ? 0 : 2;
    }

    public record Layout(uint SpawnCell, Vector3 Spawn, Vector2 DoorDir, Vector2 Chieftain, List<Vector2> Captives);

    // Spawn on the tower's top floor; Bogu and the prisoners gather outside the door.
    static Layout PlanLayout(DefaultDatReaderWriter dats, Site site, Vector3 origin, List<uint> cellIds, BuildingInfo building) {
        var floors = new Dictionary<uint, (float Floor, List<Vector3> FloorVerts, List<Vector3> All)>();
        foreach (var id in cellIds) {
            if (!dats.TryGet<EnvCell>(id, out var cell)
                || !dats.TryGet<DatEnvironment>(0x0D000000u | cell.EnvironmentId, out var env)
                || !env.Cells.TryGetValue(cell.CellStructure, out var cs)) continue;
            var verts = cs.VertexArray.Vertices.Values
                .Select(v => cell.Position.Origin + Vector3.Transform(v.Origin, cell.Position.Orientation)).ToList();
            float floor = verts.Min(v => v.Z);
            floors[id] = (floor, verts.Where(v => v.Z <= floor + 0.3f).ToList(), verts);
        }

        var top = floors.OrderByDescending(kv => kv.Value.Floor).First();
        var fv = top.Value.FloorVerts;
        var spawn = new Vector3(fv.Average(v => v.X), fv.Average(v => v.Y), top.Value.Floor + 0.3f);

        // Door: the interior cell(s) the building's outside portals lead into.
        var doorCells = building.Portals
            .Select(p => (lbKey: (uint)((site.LbX << 8) | site.LbY), cell: (uint)p.OtherCellId))
            .Select(p => (p.lbKey << 16) | p.cell)
            .Where(floors.ContainsKey).ToList();
        var center = new Vector2(origin.X, origin.Y);
        var dir = new Vector2(0, -1);
        if (doorCells.Count > 0) {
            var doorVerts = doorCells.SelectMany(c => floors[c].FloorVerts).ToList();
            var d = new Vector2(doorVerts.Average(v => v.X), doorVerts.Average(v => v.Y)) - center;
            if (d.Length() > 0.5f) dir = Vector2.Normalize(d);
        }
        float radius = Math.Min(15f, floors.Values.SelectMany(f => f.All).Max(v => Vector2.Distance(new Vector2(v.X, v.Y), center)));

        var chieftain = center + dir * (radius + 12f);
        var captives = new List<Vector2>();
        float baseAngle = MathF.Atan2(-dir.Y, -dir.X);   // the side facing the tower
        for (int i = 0; i < 7; i++) {
            float a = baseAngle + (i - 3) * (24f * MathF.PI / 180f);
            captives.Add(chieftain + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 4.5f);
        }
        return new Layout(top.Key, spawn, dir, chieftain, captives);
    }

    static void WriteSql(Site site, Layout layout) {
        var ci = CultureInfo.InvariantCulture;
        uint lbBase = (uint)((site.LbX << 24) | (site.LbY << 16));
        uint Cell(Vector2 p) => lbBase | (uint)((int)(p.X / 24) * 8 + (int)(p.Y / 24) + 1);
        string Q(Vector2 face) {
            // AC yaw: identity faces +Y (north); rotate about Z toward the facing vector.
            float t = MathF.Atan2(-face.X, face.Y);
            return string.Format(ci, "{0:0.######}, 0, 0, {1:0.######}", MathF.Cos(t / 2), MathF.Sin(t / 2));
        }
        var sb = new StringBuilder();
        sb.AppendLine("-- Generated by JutinyExport finalize: courtyard NPCs and character spawn.");
        sb.AppendLine("DELETE FROM ace_world.landblock_instance WHERE guid BETWEEN 999900 AND 999999;");
        sb.AppendLine("INSERT INTO ace_world.landblock_instance (guid, weenie_Class_Id, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z, is_Link_Child) VALUES");
        var rows = new List<string> {
            string.Format(ci, "(999910, 999100, {0}, {1:0.##}, {2:0.##}, {3:0.##}, {4}, 0)", Cell(layout.Chieftain), layout.Chieftain.X, layout.Chieftain.Y, site.GroundZ, Q(-layout.DoorDir))
        };
        uint[] weenies = { 999101, 999101, 999102, 999101, 999102, 999101, 999101 };   // 5 men, 2 women
        for (int i = 0; i < layout.Captives.Count; i++) {
            var p = layout.Captives[i];
            rows.Add(string.Format(ci, "({0}, {1}, {2}, {3:0.##}, {4:0.##}, {5:0.##}, {6}, 0)",
                999911 + i, weenies[i], Cell(p), p.X, p.Y, site.GroundZ, Q(layout.Chieftain - p)));
        }
        sb.AppendLine(string.Join(",\n", rows) + ";");
        sb.AppendLine(string.Format(ci,
            "UPDATE ace_shard.biota_properties_position SET obj_Cell_Id = {0}, origin_X = {1:0.###}, origin_Y = {2:0.###}, origin_Z = {3:0.###}, angles_W = 1, angles_X = 0, angles_Y = 0, angles_Z = 0 " +
            "WHERE object_Id IN (SELECT id FROM ace_shard.`character`) AND position_Type IN (1, 3, 4);",
            layout.SpawnCell, layout.Spawn.X, layout.Spawn.Y, layout.Spawn.Z));
        File.WriteAllText(Jutiny.WorldSqlFile, sb.ToString());
        File.WriteAllText(Jutiny.LayoutFile, JsonSerializer.Serialize(new {
            SpawnCell = $"0x{layout.SpawnCell:X8}", layout.Spawn.X, layout.Spawn.Y, layout.Spawn.Z,
            Door = new { layout.DoorDir.X, layout.DoorDir.Y }, Bogu = new { layout.Chieftain.X, layout.Chieftain.Y }
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Wrote {Jutiny.WorldSqlFile}");
    }

    public static bool Report(string what, bool saved) {
        Console.WriteLine($"{what}: {(saved ? "saved" : "FAILED")}");
        return saved;
    }
}

static class DatScan {
    // LandBlockInfo can't be enumerated by type in these DATs, so probe every landblock.
    public static IEnumerable<(uint LbId, LandBlockInfo Info)> AllLandBlockInfos(DefaultDatReaderWriter dats) {
        for (uint x = 0; x < 255; x++)
            for (uint y = 0; y < 255; y++) {
                uint lbId = (x << 8) | y;
                if (dats.TryGet<LandBlockInfo>((lbId << 16) | 0xFFFE, out var info)) yield return (lbId, info);
            }
    }
}
