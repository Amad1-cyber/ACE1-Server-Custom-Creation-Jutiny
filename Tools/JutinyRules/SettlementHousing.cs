using ACE.Server.Entity;
using System.Text.Json;

namespace JutinyRules;

// Native ACE housing lookups include retail plots only. Register the new plots and
// their interior cells before the world loads; ownership stays in normal shard Biotas.
static class SettlementHousing {
    const string InstalledPlan = @"C:\ACE\Mods\JutinyRules\settlement.json";
    internal static int Register(string path) {
        if (!File.Exists(path)) return 0;
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var cottages = doc.RootElement.GetProperty("Cottages").EnumerateArray().ToArray();
        if(cottages.Length != 20) throw new InvalidDataException("Settlement requires 20 housing records");
        var entries = cottages.Select(c => (Guid: c.GetProperty("Guid").GetUInt32(),
            Lb: c.GetProperty("Landblock").GetUInt32(),
            X: c.GetProperty("At").GetProperty("X").GetSingle(),
            Y: c.GetProperty("At").GetProperty("Y").GetSingle(),
            Cells: c.GetProperty("Cells").EnumerateArray().Select(v=>v.GetUInt32()).ToArray())).ToArray();
        if(entries.Select(e=>e.Guid).Distinct().Count()!=20 || entries.Any(e=>((e.Guid>>12)&0xFFFF)!=e.Lb || e.Cells.Length==0 || e.Cells.Any(id=>(id>>16)!=e.Lb)))
            throw new InvalidDataException("Invalid settlement house/cell identity");
        foreach(var e in entries) {
            HouseCell.RootGuids[e.Guid]=e.Guid;
            foreach(uint cell in e.Cells) HouseCell.HouseCells[cell]=e.Guid;
            uint outdoor=(e.Lb<<16)|(uint)((int)(e.X/24)*8+(int)(e.Y/24)+1);
            HouseCell.HouseCells[outdoor]=e.Guid;
        }
        return entries.Length;
    }
    internal static void Initialize() => Register(InstalledPlan);
}
