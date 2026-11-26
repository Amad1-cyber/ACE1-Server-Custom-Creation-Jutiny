using DatReaderWriter.DBObjs;
using DatReaderWriter.Options;
using WorldBuilder.Shared.Lib;

// A terrain block's HasObjects bit is a client promise that its FFFE record exists.
// A missing record keeps the client requesting data instead of completing portal entry.
static class RealmReadiness {
    public static int Run(string directory, bool repair) {
        string path = Path.Combine(directory, "client_cell_1.dat");
        if (repair) DatExportFixer.PatchFreeBlocksBeforeExport(path);
        int flagged = 0, missing = 0, saved = 0, badInteriors = 0;
        using (var dats = new DefaultDatReaderWriter(directory, repair ? DatAccessType.ReadWrite : DatAccessType.Read)) {
            int iteration = dats.Dats.Cell.Iteration.CurrentIteration;
            for (uint x = 0; x < 255; x++) for (uint y = 0; y < 255; y++) {
                uint key = (x << 24) | (y << 16);
                if (!dats.TryGet<LandBlock>(key | 0xFFFF, out var block) || !block.HasObjects) continue;
                flagged++;
                if (dats.TryGet<LandBlockInfo>(key | 0xFFFE, out _)) continue;
                missing++;
                Console.WriteLine($"Missing landblock info: 0x{key | 0xFFFE:X8}");
                if (repair && dats.TrySave(new LandBlockInfo { Id = key | 0xFFFE }, iteration)) saved++;
            }
            var site = Site.Load();
            uint[] destinations = {
                (uint)((site.LbX << 8) | site.LbY),
                (uint)((site.VogusLbX << 8) | site.VogusLbY),
                (uint)(((site.VogusLbX + 2) << 8) | (site.VogusLbY + 2)),
                (uint)(((site.VogusLbX + 3) << 8) | (site.VogusLbY + 4)),
                World.ArakostLb
            };
            foreach (uint lb in destinations) {
                if (!dats.TryGet<LandBlockInfo>((lb << 16) | 0xFFFE, out var info)) {
                    Console.WriteLine($"FAILED: destination 0x{lb:X4} has no info"); badInteriors++; continue;
                }
                for (uint c = 0x100; c < 0x100 + info.NumCells; c++) {
                    uint id = (lb << 16) | c;
                    if (!dats.TryGet<EnvCell>(id, out var cell)) {
                        Console.WriteLine($"FAILED: destination interior 0x{id:X8} missing"); badInteriors++; continue;
                    }
                    if (!dats.TryGet<DatReaderWriter.DBObjs.Environment>(0x0D000000u | (uint)cell.EnvironmentId, out var env)
                        || !env.Cells.ContainsKey(cell.CellStructure)) {
                        Console.WriteLine($"FAILED: destination interior 0x{id:X8} geometry missing"); badInteriors++;
                    }
                }
                Console.WriteLine($"Checked destination 0x{lb:X4}: {info.NumCells} interior cells, {info.Buildings.Count} buildings");
            }
        }
        if (repair) DatExportFixer.FixLeafBranchSentinels(path);
        Console.WriteLine($"Realm readiness: {flagged} terrain blocks advertise objects; {missing} missing info records; {saved} repaired; {badInteriors} destination errors.");
        return (missing == (repair ? saved : 0) && badInteriors == 0) ? 0 : 2;
    }
}
