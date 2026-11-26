using DatReaderWriter.DBObjs;
using DatReaderWriter.Enums;
using DatReaderWriter.Types;
using System.Numerics;
using WorldBuilder.Shared.Lib;
using DatEnvironment = DatReaderWriter.DBObjs.Environment;

// World content placed by finalize: the village of Vogus, the dungeon of Arakost,
// the quest journal (contracts), all-skills-trained and the 999 caps.
static class World {
    // Holtburg (LB 0xA9B4) buildings reused for Vogus: (donor index, purpose, local position).
    static readonly (int Donor, string Purpose, Vector2 At)[] VogusBuildings = {
        (3, "smithy", new(64, 126)), (1, "healer", new(128, 128)), (5, "mage", new(128, 62)),
        (8, "cottage", new(64, 64)), (11, "hut", new(96, 152)),
    };
    const uint HoltburgLb = 0xA9B4;
    public const uint ArakostLb = 0x02A3;   // small flat stone-corridor dungeon

    public record Placement(string Key, uint Cell, Vector3 Pos, float Yaw);

    // Blueprints must be read before the fresh-world pass removes their donor buildings.
    public static List<BuildingBlueprint?> ExtractVogusBlueprints(DefaultDatReaderWriter dats) {
        dats.TryGet<LandBlockInfo>((HoltburgLb << 16) | 0xFFFE, out var holt);
        return VogusBuildings.Select(b => holt == null ? null
            : BuildingBlueprintCache.GetBlueprintFromDonor(holt.Buildings[b.Donor].ModelId, HoltburgLb, b.Donor, dats)).ToList();
    }

    // Places Vogus's buildings and returns where each villager stands.
    public static List<Placement> PlaceVogus(DefaultDatReaderWriter dats, int iteration, Site site, List<BuildingBlueprint?> blueprints) {
        uint lbKey = (uint)((site.VogusLbX << 8) | site.VogusLbY);
        uint infoId = (lbKey << 16) | 0xFFFE;
        if (!dats.TryGet<LandBlockInfo>(infoId, out var lbi)) lbi = new LandBlockInfo { Id = infoId };
        int placed = 0;
        for (int i = 0; i < VogusBuildings.Length; i++) {
            var bp = blueprints[i];
            if (bp == null) continue;
            var at = VogusBuildings[i].At;
            uint next = lbi.NumCells + 0x100;
            for (int c = 0; c < bp.Cells.Count; c++) { while (dats.TryGet<EnvCell>((lbKey << 16) | next, out _)) next++; next++; }
            var result = BuildingBlueprintCache.InstantiateBlueprint(bp, new Vector3(at.X, at.Y, site.VogusZ), bp.DonorOrientation, lbKey, lbi.NumCells, dats, iteration, null);
            if (result == null) continue;
            lbi.Buildings.Add(result.Value.building);
            lbi.NumCells = Math.Max(lbi.NumCells, next - 0x100);
            placed++;
        }
        JutinyFinalize.Report($"Vogus: {placed} buildings in LB 0x{lbKey:X4}", dats.TrySave(lbi, iteration));
        if (dats.TryGet<LandBlock>((lbKey << 16) | 0xFFFF, out var lb)) { lb.HasObjects = true; dats.TrySave(lb, iteration); }
        return VogusPlacements(dats, site);
    }

    // Villagers stand in the square, vendors in front of their shops; all face the square.
    // Read-only, so the SQL can be regenerated without touching the DATs.
    public static List<Placement> VogusPlacements(DefaultDatReaderWriter dats, Site site) {
        uint lbKey = (uint)((site.VogusLbX << 8) | site.VogusLbY);
        uint lbBase = lbKey << 16;
        var square = new Vector2(96, 96);
        Placement At(string key, Vector2 p) {
            var face = square - p;
            float yaw = face.Length() < 0.1f ? MathF.PI / 2 : MathF.Atan2(-face.X, face.Y);
            return new Placement(key, lbBase | (uint)((int)(p.X / 24) * 8 + (int)(p.Y / 24) + 1), new Vector3(p.X, p.Y, site.VogusZ), yaw);
        }
        var list = new List<Placement> {
            At("blacksmith", new(64, 112)), At("healer", new(128, 113)), At("mage", new(128, 77)),
            At("rukk", new(104, 102)), At("zarg", new(104, 88)),
        };
        // Miju at the forest edge, facing the village (west).
        uint mLbX = (uint)(site.MijuX / 192), mLbY = (uint)(site.MijuY / 192);
        var mLocal = new Vector2(site.MijuX - mLbX * 192, site.MijuY - mLbY * 192);
        list.Add(new Placement("miju", (mLbX << 24) | (mLbY << 16) | (uint)((int)(mLocal.X / 24) * 8 + (int)(mLocal.Y / 24) + 1),
            new Vector3(mLocal.X, mLocal.Y, site.MijuZ), MathF.Atan2(1, 0)));
        // Gromnie generator at the forest centre (terrain height sampled from the DAT).
        uint fLbX = (uint)(site.ForestX / 192), fLbY = (uint)(site.ForestY / 192);
        var fLocal = new Vector2(site.ForestX - fLbX * 192, site.ForestY - fLbY * 192);
        float fz = TerrainZ(dats, site.ForestX, site.ForestY);
        list.Add(new Placement("gromnie_gen", (fLbX << 24) | (fLbY << 16) | (uint)((int)(fLocal.X / 24) * 8 + (int)(fLocal.Y / 24) + 1), new Vector3(fLocal.X, fLocal.Y, fz), 0));
        return list;
    }

    static float TerrainZ(DefaultDatReaderWriter dats, float wx, float wy) {
        uint x = (uint)(wx / 192), y = (uint)(wy / 192);
        if (!dats.TryGet<LandBlock>((x << 24) | (y << 16) | 0xFFFF, out var lb) || !dats.TryGet<Region>(0x13000000, out var region)) return 0;
        int vx = Math.Clamp((int)MathF.Round((wx - x * 192) / 24), 0, 8), vy = Math.Clamp((int)MathF.Round((wy - y * 192) / 24), 0, 8);
        return region.LandDefs.LandHeightTable[lb.Height[vx * 9 + vy]];
    }

    public record Dungeon(Placement Entrance, List<Placement> Spawns, Placement Chest, Placement Exit);

    // Arakost: entrance at the first cell, the chest and exit portal in the farthest room,
    // ten Zeophys spread along the way.
    public static Dungeon PlanArakost(DefaultDatReaderWriter dats) {
        dats.TryGet<LandBlockInfo>((ArakostLb << 16) | 0xFFFE, out var lbi);
        var floors = new Dictionary<ushort, Vector3>();
        var widths = new Dictionary<ushort, float>();
        var links = new Dictionary<ushort, List<ushort>>();
        for (uint c = 0x100; c < 0x100 + (lbi?.NumCells ?? 0); c++) {
            if (!dats.TryGet<EnvCell>((ArakostLb << 16) | c, out var cell)
                || !dats.TryGet<DatEnvironment>(0x0D000000u | cell.EnvironmentId, out var env)
                || !env.Cells.TryGetValue(cell.CellStructure, out var cs)) continue;
            // A cell's own origin sits on its floor in the open part of the room; floor-vertex
            // averages can land inside corridor walls, where spawns fail.
            floors[(ushort)c] = cell.Position.Origin + new Vector3(0, 0, 0.05f);
            var verts = cs.VertexArray.Vertices.Values.Select(v => cell.Position.Origin + Vector3.Transform(v.Origin, cell.Position.Orientation)).ToList();
            float floorZ = verts.Min(v => v.Z);
            var fv = verts.Where(v => v.Z <= floorZ + 0.3f).ToList();
            widths[(ushort)c] = Math.Min(fv.Max(v => v.X) - fv.Min(v => v.X), fv.Max(v => v.Y) - fv.Min(v => v.Y));
            links[(ushort)c] = cell.CellPortals.Select(p => p.OtherCellId).Where(o => o >= 0x100 && o != 0xFFFF).ToList();
        }
        var dist = new Dictionary<ushort, int> { [0x100] = 0 };
        var queue = new Queue<ushort>(new[] { (ushort)0x100 });
        while (queue.Count > 0) {
            var c = queue.Dequeue();
            foreach (var n in links.GetValueOrDefault(c) ?? new())
                if (floors.ContainsKey(n) && dist.TryAdd(n, dist[c] + 1)) queue.Enqueue(n);
        }
        Placement P(string key, ushort c, Vector3 offset = default) => new(key, (ArakostLb << 16) | c, floors[c] + offset, 0);
        var far = dist.OrderByDescending(d => d.Value).First().Key;
        var path = dist.Where(d => d.Key != 0x100 && d.Key != far && d.Value >= 1).OrderBy(d => d.Value).Select(d => d.Key).ToList();
        // Zeophys only in rooms wide enough to spawn a creature (narrow corridors reject them),
        // spread along the way; a room holds a second one offset from its centre if needed.
        // Upper-level cells (z ~ 6) have low ceilings where the Zeophys don't fit; use the lower level.
        // Exit portal and chest share the room leading into the deepest room (lower level).
        var beforeChest = links.GetValueOrDefault(far)?.Where(dist.ContainsKey).OrderBy(n => dist[n]).FirstOrDefault() ?? far;
        var rooms = path.Where(c => floors[c].Z < 3f && c != beforeChest).OrderByDescending(c => widths.GetValueOrDefault(c)).ToList();
        if (rooms.Count == 0) rooms = path;
        if (System.Environment.GetEnvironmentVariable("JUTINY_DEBUG") == "1")
            foreach (var c in path) Console.WriteLine($"  cell 0x{c:X4} origin {floors[c]} width {widths.GetValueOrDefault(c):0.0} dist {dist[c]} {(rooms.Contains(c) ? "ROOM" : "")}");
        var spawns = new List<Placement>();
        for (int i = 0; i < 10 && rooms.Count > 0; i++) {
            var room = rooms[i % rooms.Count];
            float k = i / rooms.Count;   // 0 for the first pass, 1 for the second
            spawns.Add(P($"zeophys{i}", room, new Vector3(k * 2.5f, k * -2.5f, 0)));
        }
        Console.WriteLine($"Arakost: {floors.Count} cells, entrance 0x{(ArakostLb << 16) | 0x100:X8}, chest + exit portal in 0x{(ArakostLb << 16) | beforeChest:X8} ({dist[beforeChest]} rooms deep), {spawns.Count} Zeophys spots");
        return new Dungeon(P("entrance", 0x100), spawns, P("chest", beforeChest, new Vector3(2.5f, 0, 0)), P("exit", beforeChest));
    }

    // SQL for everything whose position comes from the generated world (run after jutiny_db.sql,
    // which defines the weenies).
    public static string Sql(Site site, List<Placement> vogus, Dungeon arakost) {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        string F(float v) => v.ToString("0.###", ci);
        string Q(float yaw) => $"{F(MathF.Cos(yaw / 2))}, 0, 0, {F(MathF.Sin(yaw / 2))}";
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("-- Vogus, Miju, the gromnie forest and Arakost (generated by JutinyExport finalize).");
        sb.AppendLine("USE ace_world;");
        sb.AppendLine("DELETE FROM ace_world.landblock_instance WHERE guid BETWEEN 999920 AND 999949;");
        var wcids = new Dictionary<string, (uint Guid, uint Wcid)> {
            ["blacksmith"] = (999920, 999112), ["healer"] = (999921, 999113), ["mage"] = (999922, 999114),
            ["rukk"] = (999923, 999110), ["zarg"] = (999924, 999111), ["miju"] = (999925, 999120), ["gromnie_gen"] = (999926, 999450),
        };
        var rows = vogus.Where(p => wcids.ContainsKey(p.Key))
            .Select(p => $"({wcids[p.Key].Guid}, {wcids[p.Key].Wcid}, {p.Cell}, {F(p.Pos.X)}, {F(p.Pos.Y)}, {F(p.Pos.Z)}, {Q(p.Yaw)}, 0)").ToList();
        rows.Add($"(999930, 999451, {arakost.Entrance.Cell}, {F(arakost.Entrance.Pos.X)}, {F(arakost.Entrance.Pos.Y)}, {F(arakost.Entrance.Pos.Z)}, 1, 0, 0, 0, 0)");
        rows.Add($"(999931, 999600, {arakost.Chest.Cell}, {F(arakost.Chest.Pos.X)}, {F(arakost.Chest.Pos.Y)}, {F(arakost.Chest.Pos.Z)}, 1, 0, 0, 0, 0)");
        rows.Add($"(999932, 999700, {arakost.Exit.Cell}, {F(arakost.Exit.Pos.X)}, {F(arakost.Exit.Pos.Y)}, {F(arakost.Exit.Pos.Z)}, 1, 0, 0, 0, 0)");
        sb.AppendLine("INSERT INTO ace_world.landblock_instance (guid, weenie_Class_Id, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z, is_Link_Child) VALUES");
        sb.AppendLine(string.Join(",\n", rows) + ";");

        // Ten Zeophys, one fixed spot each, respawning 2 minutes after death.
        sb.AppendLine("DELETE FROM ace_world.weenie_properties_generator WHERE object_Id = 999451;");
        sb.AppendLine("INSERT INTO ace_world.weenie_properties_generator (object_Id, probability, weenie_Class_Id, delay, init_Create, max_Create, when_Create, where_Create, stack_Size, palette_Id, shade, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z) VALUES");
        sb.AppendLine(string.Join(",\n", arakost.Spawns.Select((s, i) =>
            $"(999451, {F((i + 1) / (float)arakost.Spawns.Count)}, 999410, 120, 1, 1, 4, 4, 1, 0, 0, {s.Cell}, {F(s.Pos.X)}, {F(s.Pos.Y)}, {F(s.Pos.Z)}, 1, 0, 0, 0)")) + ";");

        // Arakost exit portal leads back to the Vogus square.
        uint vogusCell = (uint)((site.VogusLbX << 24) | (site.VogusLbY << 16) | (4 * 8 + 4 + 1));
        sb.AppendLine("DELETE FROM ace_world.weenie_properties_position WHERE object_Id = 999700 AND position_Type = 2;");
        sb.AppendLine($"INSERT INTO ace_world.weenie_properties_position (object_Id, position_Type, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z) VALUES (999700, 2, {vogusCell}, 92, 96, {F(site.VogusZ + 0.1f)}, 1, 0, 0, 0);");

        // Zarg: reach level 5 and he opens the way to Arakost.
        var e = arakost.Entrance;
        sb.AppendLine("DELETE a FROM ace_world.weenie_properties_emote_action a JOIN ace_world.weenie_properties_emote m ON m.id = a.emote_Id WHERE m.object_Id = 999111;");
        sb.AppendLine("DELETE FROM ace_world.weenie_properties_emote WHERE object_Id = 999111;");
        sb.AppendLine("INSERT INTO ace_world.weenie_properties_emote (object_Id, category, probability) VALUES (999111, 7, 1); SET @e = LAST_INSERT_ID();");
        sb.AppendLine("INSERT INTO ace_world.weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message, stat, min, max) VALUES (@e, 0, 12, 0, 1, NULL, NULL, NULL, NULL), (@e, 1, 36, 0, 1, 'JutinyLevel5', 25, 5, 999);");
        sb.AppendLine("INSERT INTO ace_world.weenie_properties_emote (object_Id, category, probability, quest) VALUES (999111, 22, 1, 'JutinyLevel5'); SET @e = LAST_INSERT_ID();");
        sb.AppendLine("INSERT INTO ace_world.weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message, stat, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z) VALUES");
        sb.AppendLine($"  (@e, 0, 10, 0, 1, 'Level five! Zarg keeps his word. Beyond this portal lies Arakost - stone tunnels full of Zeophys. A chest of Qyi weapons waits at the end.', NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL),");
        sb.AppendLine($"  (@e, 1, 119, 0, 1, NULL, {Contracts.Arakost}, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL),");
        sb.AppendLine($"  (@e, 2, 22, 0, 1, 'JutinyArakost', NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL),");
        sb.AppendLine($"  (@e, 3, 99, 2, 1, NULL, NULL, {e.Cell}, {F(e.Pos.X)}, {F(e.Pos.Y)}, {F(e.Pos.Z + 0.1f)}, 1, 0, 0, 0);");
        // Each run into Arakost starts a fresh Zeophys count; 5 kills break the Qyi Chest's seal.
        sb.AppendLine("INSERT INTO ace_world.weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message, amount) VALUES (@e, 4, 70, 0, 1, 'JutinyZeophysKills', 0);");
        sb.AppendLine("INSERT INTO ace_world.weenie_properties_emote (object_Id, category, probability, quest) VALUES (999111, 23, 1, 'JutinyLevel5'); SET @e = LAST_INSERT_ID();");
        sb.AppendLine("INSERT INTO ace_world.weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message) VALUES (@e, 0, 10, 0, 1, 'Zarg guards the portal to Arakost. Come back when you reach level 5, and Zarg will open it for you.');");
        return sb.ToString();
    }

    // Character-creation text (client string table 0x23000002): the screens show fixed labels
    // for 13 races, 7 professions and 4 towns, so the unwanted ones are blanked, Holtburg's slot
    // becomes START, and Dereth becomes Jutiny everywhere else.
    public static bool PatchCreationText(DefaultDatReaderWriter dats, int iteration) {
        if (!dats.Dats.Local.TryGet<StringTable>(0x23000002, out var table)) { Console.WriteLine("String table 0x23000002 not found"); return false; }
        string[] unwanted = { "Sho", "Viamontian", "Umbraen", "Penumbraen", "Gear Knight", "Gear Knights", "Undead", "Empyrean", "Aun Tumerok", "Tumerok",
            "Lugian", "Lugians", "Olthoi", "Olthoi Soldier", "Olthoi Spitter", "Custom", "Life Caster", "Life Casters", "Wayfarer", "Wayfarers",
            "Swashbuckler", "Swashbucklers", "Shoushi", "Yaraq", "Sanamar" };
        var unwantedWord = new System.Text.RegularExpressions.Regex(@"\b(" + string.Join("|", unwanted.OrderByDescending(u => u.Length).Select(System.Text.RegularExpressions.Regex.Escape)) + @")\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        const string startDesc = "START is the tower where every story on Jutiny begins.\n\nYou wake at the top of the tower, freed from your shackles by Bogu and his banderlings. Walk down the stairs and out into the light - the village of Vogus lies along the road to the east.";
        int blanked = 0, renamed = 0;
        foreach (var entry in table.Strings.Values) {
            for (int i = 0; i < entry.Strings.Count; i++) {
                string s = entry.Strings[i].ToString() ?? "";
                string? replacement = null;
                bool protectedText = s.Contains("Aluvian", StringComparison.OrdinalIgnoreCase) || s.Contains("Gharu", StringComparison.OrdinalIgnoreCase)
                    || s.Contains("Soldier", StringComparison.Ordinal) && !s.Contains("Olthoi") || s.Contains("War Mage") || s.Contains("Bow Hunter");
                if (s == "Holtburg") replacement = "START";
                else if (s.StartsWith("Holtburg is a")) replacement = startDesc;
                else if (s.StartsWith("Choose a starting town")) replacement = "Your journey begins at the START tower on Jutiny. It is the only place to begin.";
                else if (!protectedText && unwantedWord.IsMatch(s)) { replacement = ""; blanked++; }
                else if (s.Contains("Dereth")) replacement = s.Replace("Dereth", "Jutiny");
                if (replacement == null) continue;
                if (replacement.Length > 0) renamed++;
                entry.Strings[i] = replacement;
            }
        }
        bool saved = dats.Dats.Local.TryWriteFile(table, iteration);
        return JutinyFinalize.Report($"Creation text: {blanked} unwanted race/profession/town strings blanked, {renamed} rewritten for Jutiny", saved);
    }

    // Journal entries shown in the client's Contracts tab.
    public static bool PatchContracts(DefaultDatReaderWriter dats, int iteration, Site site) {
        if (!dats.Dats.Portal.TryGet<ContractTable>(0x0E00001D, out var table)) { Console.WriteLine("ContractTable not found"); return false; }
        uint version = table.Contracts.Values.FirstOrDefault()?.Version ?? 1;
        var tower = new Position { CellId = (uint)((site.LbX << 24) | (site.LbY << 16) | 0x0025), Frame = new Frame { Origin = new Vector3(site.LocalX, site.LocalY, site.GroundZ), Orientation = Quaternion.Identity } };
        var vogus = new Position { CellId = (uint)((site.VogusLbX << 24) | (site.VogusLbY << 16) | 0x0025), Frame = new Frame { Origin = new Vector3(96, 96, site.VogusZ), Orientation = Quaternion.Identity } };
        Contract Make(uint id, string name, string desc, string progress, string npcStart, string npcEnd, string quest, Position start, Position end) => new() {
            Version = version, ContractId = id, ContractName = name, Description = desc, DescriptionProgress = progress,
            NameNPCStart = npcStart, NameNPCEnd = npcEnd, QuestflagStamped = quest, QuestflagStarted = quest, QuestflagFinished = quest,
            QuestflagProgress = "", QuestflagTimer = "", QuestflagRepeatTime = "",
            LocationNPCStart = start, LocationNPCEnd = end, LocationQuestArea = start
        };
        table.Contracts[Contracts.Freedom] = Make(Contracts.Freedom, "Free from a Banderling",
            "You were held prisoner at the top of a tower until Bogu, chieftain of the banderlings, smashed the tower keepers and broke your shackles. You climbed down and walked out into the light of Jutiny.",
            "You broke out of the tower prison. You are free to roam Jutiny and do whatever you like.",
            "Bogu", "Bogu", "JutinyEscape", tower, tower);
        table.Contracts[Contracts.Gromnies] = Make(Contracts.Gromnies, "Gromnies of Vogus",
            "Hunt-Master Rukk of Vogus says gromnies are raiding the village. Miju the hunter waits at the forest edge east of Vogus.",
            "Slay 5 gromnies in the forest east of Vogus, then return to Miju for your reward.",
            "Miju", "Miju", "JutinyMijuDone", vogus, vogus);
        table.Contracts[Contracts.Arakost] = Make(Contracts.Arakost, "The Dungeon of Arakost",
            "Zarg the portal-keeper of Vogus opens the way to Arakost for those who reach level 5.",
            "Fight through the Zeophys of Arakost and claim a Qyi weapon from the chest.",
            "Zarg", "Zarg", "JutinyArakost", vogus, vogus);
        return JutinyFinalize.Report("Quest journal (Contracts): Free from a Banderling, Gromnies of Vogus, The Dungeon of Arakost", dats.Dats.Portal.TryWriteFile(table, iteration));
    }

    public static class Contracts { public const uint Freedom = 1000, Gromnies = 1001, Arakost = 1002; }

    // Every skill usable at character creation starts trained (training costs 0 credits).
    public static List<SkillId> TrainAllSkills(DefaultDatReaderWriter dats, int iteration, CharGen charGen) {
        var trainable = new List<SkillId>();
        if (!dats.TryGet<SkillTable>(0x0E000004, out var skills)) { Console.WriteLine("SkillTable not found"); return trainable; }
        foreach (var (id, skill) in skills.Skills)
            if (skill.ChargenUse) { trainable.Add((SkillId)id); skill.TrainedCost = 0; }
        JutinyFinalize.Report($"Skill table: {trainable.Count} creation skills now free to train", dats.Dats.Portal.TryWriteFile(skills, iteration));
        foreach (var heritage in charGen.HeritageGroups.Values)
            foreach (var t in heritage.Templates)
                foreach (var s in trainable)
                    if (!t.PrimarySkills.Contains(s) && !t.NormalSkills.Contains(s)) t.NormalSkills.Add(s);
        return trainable;
    }

    // Story phase 1. Attribute/skill arrays bound investment ranks; JutinyRules also
    // caps final values (starting attributes and derived skills contribute to them).
    public static bool RaiseCaps(DefaultDatReaderWriter dats, int iteration) {
        if (!dats.TryGet<ExperienceTable>(0x0E000018, out var xp)) { Console.WriteLine("ExperienceTable not found"); return false; }
        int oldLevels = xp.Levels.Length - 1;
        xp.Levels = xp.Levels.Take(41).ToArray();
        xp.SkillCredits = xp.SkillCredits.Take(41).ToArray();
        // Keep the existing XP curve; only restrict its range. Vital ranks are separate.
        xp.Attributes = xp.Attributes.Take(201).ToArray();
        xp.TrainedSkills = xp.TrainedSkills.Take(251).ToArray();
        xp.SpecializedSkills = xp.SpecializedSkills.Take(251).ToArray();
        return JutinyFinalize.Report($"Story phase 1: level {oldLevels} -> 40; attributes 200, skills 250 (final values enforced by JutinyRules)", dats.Dats.Portal.TryWriteFile(xp, iteration));
    }

    static ulong[] ExtendLevels(ulong[] table, int maxLevel) {
        var list = table.ToList();
        double step = list[^1] - list[^2];
        while (list.Count <= maxLevel) { step *= 1.012; list.Add(list[^1] + (ulong)step); }
        return list.ToArray();
    }

    static uint[] ExtendRanks(uint[] table, int ranks) {
        if (table.Length > ranks) return table;
        var list = table.ToList();
        uint headroom = uint.MaxValue - list[^1];
        uint step = Math.Max(1u, headroom / (uint)(ranks + 1 - list.Count + 1));
        while (list.Count <= ranks) list.Add(list[^1] + step);
        return list.ToArray();
    }

    static uint[] Pad(uint[] table, int length, Func<int, uint> value) {
        var list = table.ToList();
        while (list.Count < length) list.Add(value(list.Count));
        return list.ToArray();
    }
}
