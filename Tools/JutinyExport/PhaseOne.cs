using DatReaderWriter.DBObjs;
using DatReaderWriter.Options;
using DatReaderWriter.Types;
using System.Globalization;
using System.Numerics;
using System.Text;
using WorldBuilder.Shared.Lib;

// Additive patch: safe on already-finalized Jutiny DATs. It never clears Vogus,
// Arakost or the START tower. Run after world-sql; generated SQL runs after vogus.sql.
static class PhaseOne {
    public const uint BlackPalette = 0x0400FF00;
    public static int Verify(string directory) {
        var site = Site.Load();
        using var dats = new DefaultDatReaderWriter(directory, DatAccessType.Read);
        void Require(bool valid, string message) { if (!valid) throw new InvalidDataException(message); Console.WriteLine("PASS: " + message); }
        Require(dats.TryGet<ExperienceTable>(0x0E000018, out var xp) && xp.Levels.Length == 41 && xp.SkillCredits.Length == 41
            && xp.Attributes.Length == 201 && xp.TrainedSkills.Length == 251 && xp.SpecializedSkills.Length == 251, "Phase 1 XP table lengths");
        uint miutus = (uint)(((site.VogusLbX + 3) << 8) | (site.VogusLbY + 4));
        Require(dats.TryGet<LandBlockInfo>((miutus << 16) | 0xFFFE, out var info) && info.Buildings.Count == 10, "Miutus has exactly ten houses");
        uint ruin = (uint)(((site.VogusLbX + 2) << 8) | (site.VogusLbY + 2));
        Require(dats.TryGet<LandBlockInfo>((ruin << 16) | 0xFFFE, out _), "Bogu ruins provide the landblock info required to finish loading");
        for(int i=0;i<info!.Buildings.Count;i++) {
            var building = info.Buildings[i];
            var bp = BuildingBlueprintCache.GetBlueprintFromDonor(building.ModelId,miutus,i,dats);
            Require(bp != null && bp.Cells.Count > 0, $"House {i+1} has readable interior cells");
        }
        Require(dats.TryGet<Palette>(BlackPalette, out var palette) && palette.Colors.Count >= 256
            && palette.Colors.Skip(1).All(c => c.Red <= 36 && c.Green <= 36 && c.Blue <= 38), "Black palette is readable and dark");
        Require(dats.Dats.Portal.TryGet<ContractTable>(0x0E00001D, out var table) && table.Contracts.TryGetValue(1003,out var contract)
            && contract.QuestflagStarted == "JutinyMintuStarted" && contract.QuestflagFinished == "JutinyMintuDone", "Mintu contract has separate start and completion flags");
        return 0;
    }
    public static int Run(string directory) {
        string cellPath = Path.Combine(directory, "client_cell_1.dat");
        string portalPath = Path.Combine(directory, "client_portal.dat");
        DatExportFixer.PatchFreeBlocksBeforeExport(cellPath);
        DatExportFixer.PatchFreeBlocksBeforeExport(portalPath);
        var site = Site.Load();
        bool ok;
        using (var dats = new DefaultDatReaderWriter(directory, DatAccessType.ReadWrite)) {
            int iteration = dats.Dats.Portal.Iteration.CurrentIteration;
            uint vogus = (uint)((site.VogusLbX << 8) | site.VogusLbY);
            uint ruin = (uint)(((site.VogusLbX + 2) << 8) | (site.VogusLbY + 2));
            uint miutus = (uint)(((site.VogusLbX + 3) << 8) | (site.VogusLbY + 4));
            if (!dats.TryGet<LandBlockInfo>((vogus << 16) | 0xFFFE, out var village) || village.Buildings.Count < 4)
                throw new InvalidOperationException("Finalize Vogus before applying Story Phase 1.");
            var cottage = village.Buildings[3];
            var blueprint = BuildingBlueprintCache.GetBlueprintFromDonor(cottage.ModelId, vogus, 3, dats)
                ?? throw new InvalidOperationException("Vogus cottage blueprint is unavailable.");
            if (!dats.TryGet<Region>(0x13000000, out var region)) throw new InvalidOperationException("Region not found.");
            float Flatten(uint lbKey) {
                if (!dats.TryGet<LandBlock>((lbKey << 16) | 0xFFFF, out var lb)) throw new InvalidOperationException("Terrain missing.");
                // Keep shared boundary vertices intact; clear scenery across the plateau.
                byte height = lb.Height[40];
                if (region.LandDefs.LandHeightTable[height] <= 0) throw new InvalidOperationException("Site is underwater.");
                for (int x = 1; x < 8; x++) for (int y = 1; y < 8; y++) {
                    int n = x * 9 + y;
                    lb.Height[n] = height;
                    lb.Terrain[n].Scenery = 0;
                    lb.Terrain[n].Type = DatReaderWriter.Enums.TerrainTextureType.Grassland;
                }
                lb.HasObjects = true;
                if (!dats.TrySave(lb, iteration)) throw new IOException("Could not save terrain.");
                return region.LandDefs.LandHeightTable[height];
            }
            float mz = Flatten(miutus), rz = Flatten(ruin);
            // HasObjects makes the client request the corresponding FFFE record.
            // The outdoor ruins have no building interiors, but still need that record.
            uint ruinInfoId = (ruin << 16) | 0xFFFE;
            if (!dats.TryGet<LandBlockInfo>(ruinInfoId, out _)
                && !dats.TrySave(new LandBlockInfo { Id = ruinInfoId }, iteration))
                throw new IOException("Could not save the ruins landblock info.");
            uint infoId = (miutus << 16) | 0xFFFE;
            if (!dats.TryGet<LandBlockInfo>(infoId, out var info)) info = new LandBlockInfo { Id = infoId };
            var houses = new[] { new Vector2(40,40), new(76,40), new(112,40), new(148,40), new(40,96), new(148,96), new(40,152), new(76,152), new(112,152), new(148,152) };
            // All buildings in this reserved landblock belong to Miutus. Reuse existing
            // matching houses on a second application, so interior cell IDs stay stable.
            foreach (var at in houses) {
                if (info.Buildings.Any(b => b.ModelId == cottage.ModelId && Vector2.Distance(new(b.Frame.Origin.X, b.Frame.Origin.Y), at) < 0.1f)) continue;
                var placed = BuildingBlueprintCache.InstantiateBlueprint(blueprint, new(at.X, at.Y, mz), blueprint.DonorOrientation, miutus, info.NumCells, dats, iteration, null)
                    ?? throw new IOException("Could not instantiate a Miutus house.");
                info.Buildings.Add(placed.building);
                info.NumCells += (uint)placed.cellCount;
            }
            if (info.Buildings.Count != 10) throw new InvalidOperationException("Miutus must have exactly ten houses.");
            ok = JutinyFinalize.Report("Miutus: ten houses with interiors", dats.TrySave(info, iteration));
            // Black, with enough variation for body detail; palette index zero remains transparent.
            if (!dats.TryGet<Palette>(0x04001436, out var palette)) throw new InvalidOperationException("Banderling palette missing.");
            palette.Id = BlackPalette;
            palette.Colors = palette.Colors.Select((c, i) => i == 0 ? c : new ColorARGB {
                Alpha = c.Alpha, Red = (byte)(8 + c.Red / 9), Green = (byte)(8 + c.Green / 9), Blue = (byte)(10 + c.Blue / 9)
            }).ToList();
            ok &= dats.TrySave(palette, iteration);
            ok &= World.RaiseCaps(dats, iteration);
            ok &= World.PatchContracts(dats, iteration, site);
            if (!dats.Dats.Portal.TryGet<ContractTable>(0x0E00001D, out var contracts)) throw new InvalidOperationException("Contracts missing.");
            Position Pos(uint key, float x, float y, float z) => new() { CellId = Cell(key, x, y), Frame = new Frame { Origin = new(x,y,z), Orientation = Quaternion.Identity } };
            contracts.Contracts[1003] = new Contract {
                Version = contracts.Contracts.Values.First().Version, ContractId = 1003, ContractName = "The Bogu Drudge Ruins",
                Description = "Mintu in Vogus asks you to slay ten level 10 Bogu Drudges in the ruins northeast of town.",
                DescriptionProgress = "Slay 10 Bogu Drudges, return to Mintu for 10,000 XP and +250 alignment, then travel northeast to Miutus and its healing pool.",
                NameNPCStart = "Mintu", NameNPCEnd = "Mintu", QuestflagStamped = "JutinyMintuStarted", QuestflagStarted = "JutinyMintuStarted",
                QuestflagFinished = "JutinyMintuDone", QuestflagProgress = "JutinyBoguKills", QuestflagTimer = "", QuestflagRepeatTime = "",
                LocationNPCStart = Pos(vogus,88,104,site.VogusZ), LocationNPCEnd = Pos(vogus,88,104,site.VogusZ), LocationQuestArea = Pos(ruin,96,96,rz)
            };
            ok &= dats.Dats.Portal.TryWriteFile(contracts, iteration);
            ok &= MiutusExpansion.Write(dats, iteration, site);
            File.WriteAllText(@"C:\ACE\Build\jutiny_phase1_positions.sql", Positions(site, vogus, ruin, miutus, rz, mz, houses));
            File.WriteAllText(@"C:\ACE\Build\jutiny_phase1_sites.json", System.Text.Json.JsonSerializer.Serialize(new {
                RuinLandblock = $"0x{ruin:X4}", MiutusLandblock = $"0x{miutus:X4}", RuinZ = rz, MiutusZ = mz, Houses = info.Buildings.Count
            }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        DatExportFixer.FixLeafBranchSentinels(cellPath);
        DatExportFixer.FixLeafBranchSentinels(portalPath);
        return ok ? 0 : 2;
    }
    static uint Cell(uint lb, float x, float y) => (lb << 16) | (uint)((int)(x / 24) * 8 + (int)(y / 24) + 1);
    static string Positions(Site site, uint vogus, uint ruin, uint miutus, float rz, float mz, Vector2[] houses) {
        string F(float x) => x.ToString("0.###", CultureInfo.InvariantCulture);
        var rows = new List<string>();
        void Add(int id, int wcid, uint lb, float x, float y, float z, float yaw = 0) => rows.Add($"({id},{wcid},{Cell(lb,x,y)},{F(x)},{F(y)},{F(z)},{F(MathF.Cos(yaw/2))},0,0,{F(MathF.Sin(yaw/2))},0)");
        Add(999950,999130,vogus,88,104,site.VogusZ);
        Add(999951,999710,miutus,96,96,mz);
        for(int i=0;i<houses.Length;i++) Add(999952+i,999131,miutus,houses[i].X,houses[i].Y+12,mz);
        Add(999962,999452,ruin,96,96,rz);
        // Eight weathered stone arches and four fallen menhirs form the outdoor ruin.
        for(int i=0;i<8;i++) { float a=i*MathF.PI/4; Add(999963+i,252,ruin,96+54*MathF.Cos(a),96+54*MathF.Sin(a),rz,a); }
        for(int i=0;i<4;i++) Add(999971+i,12097,ruin,65+i*20,72,rz);
        var sb = new StringBuilder("USE ace_world;\nDELETE FROM landblock_instance WHERE guid BETWEEN 999950 AND 999974;\n");
        sb.AppendLine("INSERT INTO landblock_instance (guid,weenie_Class_Id,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z,is_Link_Child) VALUES " + string.Join(",\n",rows) + ";");
        sb.AppendLine("DELETE FROM weenie_properties_generator WHERE object_Id=999452;");
        sb.AppendLine("INSERT INTO weenie_properties_generator (object_Id,probability,weenie_Class_Id,delay,init_Create,max_Create,when_Create,where_Create,stack_Size,palette_Id,shade,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z) VALUES");
        sb.AppendLine(string.Join(",\n",Enumerable.Range(0,10).Select(i => { float a=i*MathF.PI/5, x=96+30*MathF.Cos(a),y=96+30*MathF.Sin(a); return $"(999452,{F((i+1)/10f)},999420,120,1,1,4,4,1,0,0,{Cell(ruin,x,y)},{F(x)},{F(y)},{F(rz)},1,0,0,0)"; }))+";");
        return sb.ToString();
    }
}
