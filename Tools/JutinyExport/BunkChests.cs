using DatReaderWriter.DBObjs;
using DatReaderWriter.Options;
using DatReaderWriter.Types;
using System.Globalization;
using System.Numerics;
using System.Text;
using WorldBuilder.Shared.Lib;
using DatEnvironment = DatReaderWriter.DBObjs.Environment;

// One locked Bunk Chest (wcid 999610) inside every home of Vogus (the cottage and the hut) and
// Miutus (all ten houses), standing on the floor of the home's largest ground-floor room.
// Picking the lock is theft: JutinyRules lowers the thief's alignment. Read-only on the DATs.
static class BunkChests {
    public const string SqlFile = @"C:\ACE\Build\jutiny_bunk_positions.sql";
    const uint ChestWcid = 999610, FirstGuid = 999979, LastGuid = 999990;
    // The cottage and the hut (World.VogusBuildings); the healer's shop shares the cottage's model.
    static readonly Vector2[] VogusHomes = { new(64, 64), new(96, 152) };

    public static int Run(string datDir) {
        var site = Site.Load();
        using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
        uint vogus = (uint)((site.VogusLbX << 8) | site.VogusLbY);
        uint miutus = (uint)(((site.VogusLbX + 3) << 8) | (site.VogusLbY + 4));   // as MiutusExpansion
        var spots = Homes(dats, vogus, b => VogusHomes.Any(h => Vector2.Distance(h, new Vector2(b.Frame.Origin.X, b.Frame.Origin.Y)) < 1f))
            .Concat(Homes(dats, miutus, _ => true)).ToList();
        if (spots.Count > LastGuid - FirstGuid + 1) spots = spots.Take((int)(LastGuid - FirstGuid + 1)).ToList();

        string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        var sb = new StringBuilder("USE ace_world;\n");
        sb.AppendLine($"DELETE FROM landblock_instance WHERE guid BETWEEN {FirstGuid} AND {LastGuid};");
        if (spots.Count > 0)
            sb.AppendLine("INSERT INTO landblock_instance (guid, weenie_Class_Id, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z, is_Link_Child) VALUES\n"
                + string.Join(",\n", spots.Select((s, i) => $"({FirstGuid + i}, {ChestWcid}, {s.Cell}, {F(s.Pos.X)}, {F(s.Pos.Y)}, {F(s.Pos.Z)}, 1, 0, 0, 0, 0)")) + ";");
        File.WriteAllText(SqlFile, sb.ToString());
        Console.WriteLine($"Bunk chests: {spots.Count} homes ({spots.Count(s => s.Cell >> 16 == vogus)} in Vogus, {spots.Count(s => s.Cell >> 16 == miutus)} in Miutus) -> {SqlFile}");
        return spots.Count == VogusHomes.Length + 10 ? 0 : 2;
    }

    // For each matching building in the landblock: its interior cells (reached from the door
    // portals), and the floor centre of the widest room on the lowest floor. Interior cells share
    // the building's frame, so the room's centre comes from its floor vertices, not its origin.
    internal static IEnumerable<(uint Cell, Vector3 Pos)> Homes(DefaultDatReaderWriter dats, uint lbKey, Func<BuildingInfo, bool> wanted) {
        if (!dats.TryGet<LandBlockInfo>((lbKey << 16) | 0xFFFE, out var lbi)) yield break;
        foreach (var building in lbi.Buildings.Where(wanted)) {
            var cells = new Dictionary<uint, (Vector3 Centre, float Floor, float Area)>();
            var queue = new Queue<uint>(building.Portals.Select(p => (uint)p.OtherCellId).Where(c => c >= 0x100 && c != 0xFFFF));
            while (queue.Count > 0) {
                uint c = queue.Dequeue();
                if (cells.ContainsKey(c) || !dats.TryGet<EnvCell>((lbKey << 16) | c, out var cell)
                    || !dats.TryGet<DatEnvironment>(0x0D000000u | cell.EnvironmentId, out var env)
                    || !env.Cells.TryGetValue(cell.CellStructure, out var cs)) continue;
                var verts = cs.VertexArray.Vertices.Values.Select(v => cell.Position.Origin + Vector3.Transform(v.Origin, cell.Position.Orientation)).ToList();
                float floor = verts.Min(v => v.Z);
                var fv = verts.Where(v => v.Z <= floor + 0.3f).ToList();
                var centre = new Vector3((fv.Max(v => v.X) + fv.Min(v => v.X)) / 2, (fv.Max(v => v.Y) + fv.Min(v => v.Y)) / 2, floor);
                cells[c] = (centre, floor, (fv.Max(v => v.X) - fv.Min(v => v.X)) * (fv.Max(v => v.Y) - fv.Min(v => v.Y)));
                foreach (var p in cell.CellPortals)
                    if (p.OtherCellId >= 0x100 && p.OtherCellId != 0xFFFF) queue.Enqueue(p.OtherCellId);
            }
            if (cells.Count == 0) continue;
            float lowest = cells.Values.Min(v => v.Floor);
            var room = cells.Where(kv => kv.Value.Floor <= lowest + 0.5f).OrderByDescending(kv => kv.Value.Area).First();
            yield return ((lbKey << 16) | room.Key, room.Value.Centre + new Vector3(0, 0, 0.05f));
        }
    }
}
