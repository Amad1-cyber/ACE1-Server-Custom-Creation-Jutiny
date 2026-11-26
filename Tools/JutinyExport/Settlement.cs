using DatReaderWriter.DBObjs;
using DatReaderWriter.Enums;
using DatReaderWriter.Options;
using DatReaderWriter.Types;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Globalization;
using WorldBuilder.Shared.Lib;
using DatEnvironment = DatReaderWriter.DBObjs.Environment;

static class Settlement {
    public const string PlanFile = @"C:\ACE\Build\jutiny_settlement.json";
    public record Cottage(int Number, uint HouseId, uint Weenie, uint Guid, uint SlumGuid, uint BootGuid, uint StorageGuid, uint Landblock, Vector3 At, uint[] Cells);
    public record Plan(int LbX, int LbY, float Height, Cottage[] Cottages);
    const int BaseX=162, BaseY=164;
    const uint Wall=0x0100FD00;
    static readonly Vector2[] Lots = { new(48,48), new(144,48), new(48,144), new(144,144), new(96,96) };
    public static int Run(string directory) {
        string cellPath=Path.Combine(directory,"client_cell_1.dat"),portalPath=Path.Combine(directory,"client_portal.dat");
        DatExportFixer.PatchFreeBlocksBeforeExport(cellPath);DatExportFixer.PatchFreeBlocksBeforeExport(portalPath);
        using(var dats=new DefaultDatReaderWriter(directory,DatAccessType.ReadWrite)) {
            int iteration=dats.Dats.Portal.Iteration.CurrentIteration;
            var site=Site.Load();uint vogus=(uint)((site.VogusLbX<<8)|site.VogusLbY);
            if(!dats.TryGet<LandBlockInfo>((vogus<<16)|0xFFFE,out var village)) throw new IOException("Vogus missing");
            var donor=village.Buildings[3];var bp=BuildingBlueprintCache.GetBlueprintFromDonor(donor.ModelId,vogus,3,dats) ?? throw new IOException("Cottage blueprint missing");
            if(!dats.TryGet<GfxObj>(Wall,out _)) throw new IOException("Install the castle-wall model first");
            dats.TryGet<Region>(0x13000000,out var region);var heights=region!.LandDefs.LandHeightTable;
            byte level=(byte)Enumerable.Range(1,254).MinBy(i=>MathF.Abs(heights[i]-62));float z=heights[level];
            var cottages=new List<Cottage>();
            for(int a=0;a<2;a++) for(int b=0;b<2;b++) {
                uint lb=(uint)(((BaseX+a)<<8)|(BaseY+b));
                if(!dats.TryGet<LandBlock>((lb<<16)|0xFFFF,out var terrain)) throw new IOException("Settlement terrain missing");
                if(!dats.TryGet<LandBlockInfo>((lb<<16)|0xFFFE,out var info)) info=new LandBlockInfo {Id=(lb<<16)|0xFFFE};
                if(info.Buildings.Count!=0 && info.Buildings.Count!=5) throw new IOException("Settlement site already contains other buildings");
                info.RestrictionTable.Clear();
                for(int x=0;x<=8;x++) for(int y=0;y<=8;y++) {
                    int gx=a*8+x,gy=b*8+y,n=x*9+y;
                    if(gx>0 && gx<16 && gy>0 && gy<16) terrain.Height[n]=level;
                    terrain.Terrain[n].Scenery=0;terrain.Terrain[n].Type=TerrainTextureType.Grassland;
                    terrain.Terrain[n].Road=(byte)(gx==8 || gy==8 ? 1:0);
                }
                terrain.HasObjects=true;if(!dats.TrySave(terrain,iteration)) throw new IOException("Terrain write failed");
                for(int j=0;j<Lots.Length;j++) {
                    int number=(a*2+b)*5+j+1;uint guid=0x70000000|(lb<<12)|(uint)(0x800+j*8);Vector3 at=new(Lots[j].X,Lots[j].Y,z);
                    int bi=info.Buildings.FindIndex(v=>Vector2.Distance(new(v.Frame.Origin.X,v.Frame.Origin.Y),Lots[j])<0.1f);
                    uint first=0x100+info.NumCells;uint[] cells;
                    if(bi<0) {
                        foreach(var c in bp.Cells) c.RestrictionObj=guid;
                        var built=BuildingBlueprintCache.InstantiateBlueprint(bp,at,bp.DonorOrientation,lb,info.NumCells,dats,iteration,null) ?? throw new IOException("Cottage instantiation failed");
                        info.Buildings.Add(built.building);info.NumCells+=(uint)built.cellCount;
                        cells=Enumerable.Range(0,built.cellCount).Select(i=>(lb<<16)|(first+(uint)i)).ToArray();
                    } else cells=Enumerable.Range(0,(int)info.NumCells).Select(i=>(lb<<16)|(0x100u+(uint)i)).Where(id=>dats.TryGet<EnvCell>(id,out var c) && c.RestrictionObj==guid).ToArray();
                    if(cells.Length!=bp.Cells.Count) throw new IOException("Cottage cell mapping invalid");
                    info.RestrictionTable[Cell(lb,at.X,at.Y)]=guid;
                    cottages.Add(new Cottage(number,20000u+(uint)number,998000u+(uint)number,guid,guid+1,guid+2,guid+3,lb,at,cells));
                }
                info.Objects.RemoveAll(o=>o.Id==Wall);if(!dats.TrySave(info,iteration)) throw new IOException("Cottage info write failed");
            }
            const int segments=56;const float side=348,step=side/segments;int placed=0;
            foreach(var (start,along,south) in new[] {(new Vector2(18,18),Vector2.UnitX,true),(new Vector2(18,366),Vector2.UnitX,false),(new Vector2(18,18),Vector2.UnitY,false),(new Vector2(366,18),Vector2.UnitY,false)}) {
                for(int k=0;k<segments;k++) {
                    if(south && (k==27 || k==28)) continue;
                    Vector2 p=start+along*(k+0.5f)*step;int a=(int)(p.X/192),b=(int)(p.Y/192);uint lb=(uint)(((BaseX+a)<<8)|(BaseY+b));float x=p.X-a*192,y=p.Y-b*192;
                    dats.TryGet<LandBlockInfo>((lb<<16)|0xFFFE,out var info);dats.TryGet<LandBlock>((lb<<16)|0xFFFF,out var terrain);
                    int ix=(int)(x/24),iy=(int)(y/24);float dx=x/24-ix,dy=y/24-iy;float H(int u,int v)=>heights[terrain.Height[u*9+v]];
                    float ground=H(ix,iy)*(1-dx)*(1-dy)+H(ix+1,iy)*dx*(1-dy)+H(ix,iy+1)*(1-dx)*dy+H(ix+1,iy+1)*dx*dy;
                    info.Objects.Add(new Stab {Id=Wall,Frame=new Frame {Origin=new(x,y,ground-0.3f),Orientation=along==Vector2.UnitX?Quaternion.Identity:Quaternion.CreateFromAxisAngle(Vector3.UnitZ,MathF.PI/2)}});
                    if(!dats.TrySave(info,iteration)) throw new IOException("Wall write failed");placed++;
                }
            }
            var plan=new Plan(BaseX,BaseY,z,cottages.OrderBy(c=>c.Number).ToArray());
            File.WriteAllText(PlanFile,JsonSerializer.Serialize(plan,new JsonSerializerOptions {WriteIndented=true,IncludeFields=true}));WriteSql(dats,plan);
            if(!Maps.Write(dats,iteration,site)) throw new IOException("Settlement maps failed");
            Console.WriteLine($"Northeast Commons: {cottages.Count} cottages, {placed} walls, one south gate");
        }
        DatExportFixer.FixLeafBranchSentinels(cellPath);DatExportFixer.FixLeafBranchSentinels(portalPath);return Verify(directory);
    }
    static uint Cell(uint lb,float x,float y)=>(lb<<16)|(uint)((int)(x/24)*8+(int)(y/24)+1);
    static (uint Cell,Vector3 At) Room(DefaultDatReaderWriter dats,Cottage cottage) {
        var rooms=new List<(uint Cell,Vector3 At,float Area)>();
        foreach(uint id in cottage.Cells) {
            if(!dats.TryGet<EnvCell>(id,out var cell) || !dats.TryGet<DatEnvironment>(0x0D000000u|cell.EnvironmentId,out var env) || !env.Cells.TryGetValue(cell.CellStructure,out var shape)) throw new IOException("Interior geometry missing");
            var verts=shape.VertexArray.Vertices.Values.Select(v=>cell.Position.Origin+Vector3.Transform(v.Origin,cell.Position.Orientation)).ToArray();float floor=verts.Min(v=>v.Z);var fv=verts.Where(v=>v.Z<floor+0.3f).ToArray();
            rooms.Add((id,new((fv.Min(v=>v.X)+fv.Max(v=>v.X))/2,(fv.Min(v=>v.Y)+fv.Max(v=>v.Y))/2,floor+0.05f),(fv.Max(v=>v.X)-fv.Min(v=>v.X))*(fv.Max(v=>v.Y)-fv.Min(v=>v.Y))));
        }
        float lowest=rooms.Min(r=>r.At.Z);var room=rooms.Where(r=>r.At.Z<lowest+0.5f).MaxBy(r=>r.Area);return(room.Cell,room.At);
    }
    static void WriteSql(DefaultDatReaderWriter dats,Plan plan) {
        var s=new StringBuilder("-- Northeast Commons: native ownership, 500 pyreals, no maintenance.\nUSE ace_world;\n");
        s.AppendLine(File.ReadAllText(@"C:\ACE\Build\jutiny_vogus.sql").Split("-- ---------------------------------------------------------------- Vogus banderlings")[0]);
        s.AppendLine("START TRANSACTION;\nCALL jutiny_clone(11711,998100,'slumlord_northeast_jutiny',55);");
        s.AppendLine("CALL jutiny_set('string',998100,1,'''Cottage - 500 Pyreals''');\nCALL jutiny_set('string',998100,16,'''Purchase this cottage for 500 pyreals. No rental fee or additional items required.''');");
        s.AppendLine("DELETE FROM weenie_properties_create_list WHERE object_Id=998100;\nINSERT INTO weenie_properties_create_list(object_Id,destination_Type,weenie_Class_Id,stack_Size,palette,shade,try_To_Bond) VALUES(998100,16,273,500,0,0,0);");
        s.AppendLine("DELETE FROM weenie_properties_int WHERE object_Id=998100 AND type IN (86,163);");
        s.AppendLine("INSERT INTO ace_shard.config_properties_boolean(`key`,value,description) VALUES ('house_15day_account',0,'Jutiny cottages are available to new players'),('house_30day_cooldown',0,'Jutiny cottage purchase has no 30 day wait') ON DUPLICATE KEY UPDATE value=0;");
        string F(float v)=>v.ToString("0.###",CultureInfo.InvariantCulture);
        foreach(var c in plan.Cottages) {
            s.AppendLine($"CALL jutiny_clone(9693,{c.Weenie},'housecottage{c.HouseId}_jutiny',53);\nCALL jutiny_set('d_i_d',{c.Weenie},42,'{c.HouseId}');\nCALL jutiny_set('int',{c.Weenie},149,'0');\nCALL jutiny_set('string',{c.Weenie},1,'''Northeast Cottage {c.Number:00}''');");
            void Instance(uint guid,uint wcid,uint cell,Vector3 at,bool child) {s.AppendLine($"INSERT INTO landblock_instance(guid,weenie_Class_Id,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z,is_Link_Child) VALUES({guid},{wcid},{cell},{F(at.X)},{F(at.Y)},{F(at.Z)},1,0,0,0,{(child?1:0)}) ON DUPLICATE KEY UPDATE weenie_Class_Id=VALUES(weenie_Class_Id),obj_Cell_Id=VALUES(obj_Cell_Id),origin_X=VALUES(origin_X),origin_Y=VALUES(origin_Y),origin_Z=VALUES(origin_Z),is_Link_Child=VALUES(is_Link_Child);");}
            var outside=c.At+new Vector3(0,-15,0);uint outdoor=Cell(c.Landblock,outside.X,outside.Y);
            Instance(c.Guid,c.Weenie,outdoor,outside,false);Instance(c.SlumGuid,998100,outdoor,outside,true);Instance(c.BootGuid,10707,outdoor,outside+new Vector3(3,0,0),true);
            var room=Room(dats,c);Instance(c.StorageGuid,9687,room.Cell,room.At+new Vector3(2,1,0),true);Instance(c.Guid+4,11697,room.Cell,room.At+new Vector3(-2,1,0),true);
            s.AppendLine($"DELETE FROM landblock_instance_link WHERE parent_GUID={c.Guid} AND child_GUID IN ({c.SlumGuid},{c.BootGuid},{c.StorageGuid},{c.Guid+4});");
            foreach(uint child in new[]{c.SlumGuid,c.BootGuid,c.StorageGuid,c.Guid+4}) s.AppendLine($"INSERT INTO landblock_instance_link(parent_GUID,child_GUID) VALUES({c.Guid},{child});");
        }
        s.AppendLine("COMMIT;\nDROP PROCEDURE jutiny_clone; DROP PROCEDURE jutiny_banderling_body; DROP PROCEDURE jutiny_set;");File.WriteAllText(@"C:\ACE\Build\jutiny_settlement.sql",s.ToString());
    }
    public static int Verify(string directory) {
        var plan=JsonSerializer.Deserialize<Plan>(File.ReadAllText(PlanFile),new JsonSerializerOptions {IncludeFields=true})!;using var dats=new DefaultDatReaderWriter(directory,DatAccessType.Read);
        if(plan.Cottages.Length!=20 || plan.Cottages.Select(c=>c.HouseId).Distinct().Count()!=20) throw new IOException("Expected 20 unique homes");int walls=0;
        foreach(var c in plan.Cottages) {
            if(((c.Guid>>12)&0xFFFF)!=c.Landblock) throw new IOException("House GUID does not encode its landblock");
            if(!dats.TryGet<LandBlockInfo>((c.Landblock<<16)|0xFFFE,out var info) || info.Buildings.Count!=5 || !info.RestrictionTable.ContainsValue(c.Guid)) throw new IOException("Missing housing plot/building");
            foreach(var id in c.Cells) if(!dats.TryGet<EnvCell>(id,out var cell) || cell.RestrictionObj!=c.Guid || !cell.Flags.HasFlag(EnvCellFlags.HasRestrictionObj)) throw new IOException("Missing house cell restriction");Room(dats,c);
        }
        foreach(uint lb in plan.Cottages.Select(c=>c.Landblock).Distinct()) {dats.TryGet<LandBlockInfo>((lb<<16)|0xFFFE,out var info);walls+=info.Objects.Count(o=>o.Id==Wall);if(info.NumCells<25) throw new IOException("Expected at least 25 cottage interior cells per landblock");}
        if(walls!=222) throw new IOException($"Expected 222 wall sections, got {walls}");Console.WriteLine("PASS: Northeast Commons has 20 cottages, valid interiors, ownership restrictions, 222 wall sections and one south entrance");return 0;
    }

    public static int Restrictions(string directory) {
        using var dats=new DefaultDatReaderWriter(directory, DatAccessType.Read);
        foreach(var (lb,info) in DatScan.AllLandBlockInfos(dats).Where(r=>r.Item1>0x4000 && r.Item2.RestrictionTable.Count>0).Take(2)) {
            Console.WriteLine($"LB {lb:X4}");
            foreach(var r in info.RestrictionTable.Take(6)) Console.WriteLine($"  key {r.Key:X8} -> {r.Value:X8}");
            foreach(var b in info.Buildings.Take(2)) foreach(var door in b.Portals.Take(1)) {
                if(dats.TryGet<EnvCell>((lb<<16)|door.OtherCellId,out var cell)) Console.WriteLine($"Cell {cell.Id:X8} restriction {cell.RestrictionObj:X8}");
            }
        }
        return 0;
    }
    public static int Probe(string directory) {
        using var dats = new DefaultDatReaderWriter(directory, DatAccessType.Read);
        dats.TryGet<Region>(0x13000000, out var region);
        var candidates = new List<(int X,int Y,float Min,float Max)>();
        for (int x=150;x<188;x++) for(int y=145;y<181;y++) {
            var heights=new List<float>(); bool good=true;
            for(int a=0;a<2;a++) for(int b=0;b<2;b++) {
                uint lb=(uint)(((x+a)<<8)|(y+b));
                if(!dats.TryGet<LandBlock>((lb<<16)|0xFFFF,out var terrain)) { good=false; continue; }
                if(dats.TryGet<LandBlockInfo>((lb<<16)|0xFFFE,out var info) && (info.Buildings.Count>0 || info.Objects.Count>0)) good=false;
                heights.AddRange(terrain.Height.Select(h=>region!.LandDefs.LandHeightTable[h]));
            }
            if(good && heights.Count==324 && heights.Min()>10) candidates.Add((x,y,heights.Min(),heights.Max()));
        }
        foreach(var c in candidates.OrderByDescending(c=>c.X+c.Y-(c.Max-c.Min)*0.2f).Take(10))
            Console.WriteLine($"NE site 0x{c.X:X2}{c.Y:X2}, x={c.X}, y={c.Y}, height {c.Min}..{c.Max}");
        return candidates.Count>0?0:2;
    }
}
