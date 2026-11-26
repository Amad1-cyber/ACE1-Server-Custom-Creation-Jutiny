using DatReaderWriter.DBObjs;
using DatReaderWriter.Options;
using System.Globalization;
using System.Numerics;
using System.Text;
using WorldBuilder.Shared.Lib;

// Oke takes the place of one Miutus villager (Phase 1 slot 999956), and the Blue Wasp nest
// (generator 999457, three wasps a few metres apart) sits 230 m north of the village square.
// Read-only on the DATs; run after the Phase 1 and Miutus placement SQL.
static class OkeNest {
    public const string SqlFile = @"C:\ACE\Build\jutiny_oke_positions.sql";
    const uint OkeGuid = 999991, NestGuid = 999992, ReplacedVillager = 999956;
    static readonly Vector2[] Wasps = { new(-4, 0), new(4, 2), new(0, -4) };

    public static int Run(string datDir) {
        var site = Site.Load();
        using var dats = new DefaultDatReaderWriter(datDir, DatAccessType.Read);
        if (!dats.TryGet<Region>(0x13000000, out var region)) { Console.WriteLine("Region missing"); return 3; }
        float mx = (site.VogusLbX + 3) * 192 + 96, my = (site.VogusLbY + 4) * 192 + 96;   // Miutus square, as MiutusExpansion
        var nest = new Vector2(mx, my + 230);

        (uint Cell, Vector3 Pos)? At(float wx, float wy) {
            uint lx = (uint)(wx / 192), ly = (uint)(wy / 192), lb = (lx << 8) | ly;
            if (!dats.TryGet<LandBlock>((lb << 16) | 0xFFFF, out var terrain)) return null;
            float x = wx - lx * 192, y = wy - ly * 192, gx = x / 24, gy = y / 24;
            int ix = Math.Clamp((int)gx, 0, 7), iy = Math.Clamp((int)gy, 0, 7);
            float dx = gx - ix, dy = gy - iy;
            float H(int a, int b) => region.LandDefs.LandHeightTable[terrain.Height[a * 9 + b]];
            float z = H(ix, iy) * (1 - dx) * (1 - dy) + H(ix + 1, iy) * dx * (1 - dy) + H(ix, iy + 1) * (1 - dx) * dy + H(ix + 1, iy + 1) * dx * dy;
            return ((lb << 16) | (uint)((int)(x / 24) * 8 + (int)(y / 24) + 1), new Vector3(x, y, z + 0.1f));
        }
        string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        string Row(uint guid, uint wcid, (uint Cell, Vector3 Pos) p) => $"({guid}, {wcid}, {p.Cell}, {F(p.Pos.X)}, {F(p.Pos.Y)}, {F(p.Pos.Z)}, 1, 0, 0, 0, 0)";

        // Oke stands where villager 999956 stood (Miutus local 40, 108 on the village pad).
        var oke = At(mx - 56, my + 12);
        var gen = At(nest.X, nest.Y);
        var spots = Wasps.Select(o => At(nest.X + o.X, nest.Y + o.Y)).ToList();
        if (oke == null || gen == null || spots.Any(s => s == null)) { Console.WriteLine("Oke/nest terrain missing"); return 3; }

        var sb = new StringBuilder("USE ace_world;\n");
        sb.AppendLine($"DELETE FROM landblock_instance WHERE guid IN ({ReplacedVillager}, {OkeGuid}, {NestGuid});");
        sb.AppendLine("INSERT INTO landblock_instance (guid, weenie_Class_Id, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z, is_Link_Child) VALUES");
        sb.AppendLine(Row(OkeGuid, 999133, oke.Value) + ",\n" + Row(NestGuid, 999457, gen.Value) + ";");
        sb.AppendLine("DELETE FROM weenie_properties_generator WHERE object_Id = 999457;");
        sb.AppendLine("INSERT INTO weenie_properties_generator (object_Id, probability, weenie_Class_Id, delay, init_Create, max_Create, when_Create, where_Create, stack_Size, palette_Id, shade, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z) VALUES");
        // Cumulative probabilities, one wasp per fixed spot (the same pattern as the Zeophys), 1.5 m
        // up: the nest is on natural (triangulated) ground where the interpolated height can be low.
        sb.AppendLine(string.Join(",\n", spots.Select((s, i) => $"(999457, {F((i + 1) / (float)spots.Count)}, 999440, 120, 1, 1, 4, 4, 1, 0, 0, {s!.Value.Cell}, {F(s.Value.Pos.X)}, {F(s.Value.Pos.Y)}, {F(s.Value.Pos.Z + 1.5f)}, 1, 0, 0, 0)")) + ";");
        File.WriteAllText(SqlFile, sb.ToString());
        Console.WriteLine($"Oke at 0x{oke.Value.Cell:X8}; Blue Wasp nest at 0x{gen.Value.Cell:X8} {gen.Value.Pos} -> {SqlFile}");
        return 0;
    }
}
