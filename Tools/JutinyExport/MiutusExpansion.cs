using DatReaderWriter.DBObjs;
using DatReaderWriter.Options;
using DatReaderWriter.Types;
using System.Globalization;
using System.Numerics;
using System.Text;
using WorldBuilder.Shared.Lib;

static class MiutusExpansion {
    public const uint BluePalette = 0x0400FF01;
    public static int Run(string directory) {
        string portal = Path.Combine(directory,"client_portal.dat");
        DatExportFixer.PatchFreeBlocksBeforeExport(portal);
        bool ok;
        using (var dats = new DefaultDatReaderWriter(directory,DatAccessType.ReadWrite))
            ok = Write(dats,dats.Dats.Portal.Iteration.CurrentIteration,Site.Load());
        DatExportFixer.FixLeafBranchSentinels(portal);
        return ok ? 0 : 2;
    }
    public static bool Write(DefaultDatReaderWriter dats,int iteration,Site site) {
        if (!dats.TryGet<Palette>(0x04001436,out var blue)) throw new InvalidDataException("Source palette missing");
        blue.Id=BluePalette;
        blue.Colors=blue.Colors.Select((c,i)=>i==0?c:new ColorARGB {
            Alpha=c.Alpha,Red=(byte)(6+c.Red/20),Green=(byte)(28+c.Green/6),Blue=(byte)(110+c.Blue/2)
        }).ToList();
        bool ok=dats.TrySave(blue,iteration);
        if(!dats.Dats.Portal.TryGet<ContractTable>(0x0E00001D,out var table)) throw new InvalidDataException("Contracts missing");
        uint village=(uint)(((site.VogusLbX+3)<<8)|(site.VogusLbY+4));
        var moku = new Position {CellId=Cell(village,108,96),Frame=new Frame {Origin=new Vector3(108,96,50),Orientation=Quaternion.Identity}};
        table.Contracts[1004]=new Contract {
            Version=table.Contracts.Values.First().Version,ContractId=1004,ContractName="Moku's Drudge Cabbages",
            Description="Moku the friendly drudge in Miutus wants ten Drudge Cabbages from the blue drudges roaming around the village.",
            DescriptionProgress="Bring ten Drudge Cabbages to Moku. Reward: XP for two levels (up to level 40), +200 alignment, and nine blue leather Bluemy Armor pieces, each AL 150, attuned and non-droppable.",
            NameNPCStart="Moku",NameNPCEnd="Moku",QuestflagStamped="JutinyMokuStarted",QuestflagStarted="JutinyMokuStarted",QuestflagFinished="JutinyMokuDone",
            QuestflagProgress="JutinyMokuPaid",QuestflagTimer="",QuestflagRepeatTime="",
            LocationNPCStart=moku,LocationNPCEnd=moku,LocationQuestArea=moku
        };
        ok &= dats.Dats.Portal.TryWriteFile(table,iteration);
        if(!dats.TryGet<Region>(0x13000000,out var region)) throw new InvalidDataException("Region missing");
        string F(float n)=>n.ToString("0.####",CultureInfo.InvariantCulture);
        (uint Cell,float X,float Y,float Z) At(float wx,float wy) {
            uint lx=(uint)(wx/192),ly=(uint)(wy/192),lb=(lx<<8)|ly;
            float x=wx-lx*192,y=wy-ly*192;
            if(!dats.TryGet<LandBlock>((lb<<16)|0xFFFF,out var terrain)) throw new InvalidDataException("Spawn terrain missing");
            float gx=x/24,gy=y/24;int ix=Math.Clamp((int)gx,0,7),iy=Math.Clamp((int)gy,0,7);float dx=gx-ix,dy=gy-iy;
            float H(int a,int b)=>region.LandDefs.LandHeightTable[terrain.Height[a*9+b]];
            float z=H(ix,iy)*(1-dx)*(1-dy)+H(ix+1,iy)*dx*(1-dy)+H(ix,iy+1)*(1-dx)*dy+H(ix+1,iy+1)*dx*dy;
            return(Cell(lb,x,y),x,y,z+0.1f);
        }
        var sb=new StringBuilder("USE ace_world;\nDELETE FROM landblock_instance WHERE guid BETWEEN 999975 AND 999978 OR guid BETWEEN 999993 AND 999995;\n");
        var rows=new List<string>();
        void Place(int guid,int wcid,float wx,float wy) {var p=At(wx,wy);rows.Add($"({guid},{wcid},{p.Cell},{F(p.X)},{F(p.Y)},{F(p.Z)},1,0,0,0,0)");}
        float mx=(site.VogusLbX+3)*192+96,my=(site.VogusLbY+4)*192+96;
        float vx=site.VogusLbX*192+96,vy=site.VogusLbY*192+96;
        var mokuPos=At(mx+12,my);moku.Frame.Origin=new Vector3(mokuPos.X,mokuPos.Y,mokuPos.Z);
        // Save corrected terrain height in the contract rather than assuming village elevation.
        ok &= dats.Dats.Portal.TryWriteFile(table,iteration);
        // ACE spawns only inside a generator's own landblock and Miutus fills its landblock, so the
        // blue drudges camp in the four neighbouring landblocks, 150 m out (3 each, scattered 25 m).
        Place(999975,999132,mx+12,my); Place(999976,999453,mx+150,my);
        Place(999993,999453,mx-150,my); Place(999994,999453,mx,my+150); Place(999995,999453,mx,my-150);
        Place(999977,999454,vx,vy); Place(999978,999455,mx,my);
        sb.AppendLine("INSERT INTO landblock_instance(guid,weenie_Class_Id,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z,is_Link_Child) VALUES "+string.Join(",\n",rows)+";");
        var profiles=new List<string>();
        // Spawn 1.5 m up: At() interpolates linearly, but the terrain is triangulated, so on slopes
        // the exact height can fall just below ground and ACE rejects the spawn; creatures drop down.
        void Profile(int gen,int wcid,float wx,float wy) {var p=At(wx,wy);profiles.Add($"({gen},-1,{wcid},120,1,1,4,4,1,0,0,{p.Cell},{F(p.X)},{F(p.Y)},{F(p.Z+1.5f)},1,0,0,0)");}
        profiles.Add("(999453,1,999421,120,3,3,4,2,1,0,0,0,0,0,0,1,0,0,0)");   // Scatter: 3 alive per camp, back 2 min after death
        foreach(var offset in new[]{new Vector2(-16,-8),new(16,-8),new(-16,8),new(16,8)}) {
            Profile(999454,999430,vx+offset.X,vy+offset.Y);Profile(999455,999430,mx+offset.X,my+offset.Y);
        }
        sb.AppendLine("DELETE FROM weenie_properties_generator WHERE object_Id IN(999453,999454,999455);");
        sb.AppendLine("INSERT INTO weenie_properties_generator(object_Id,probability,weenie_Class_Id,delay,init_Create,max_Create,when_Create,where_Create,stack_Size,palette_Id,shade,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z) VALUES "+string.Join(",\n",profiles)+";");
        File.WriteAllText(@"C:\ACE\Build\jutiny_miutus_positions.sql",sb.ToString());
        return JutinyFinalize.Report("Miutus: blue palette, Moku journal, drudge/chicken spawns",ok);
    }
    static uint Cell(uint lb,float x,float y)=>(lb<<16)|(uint)((int)(x/24)*8+(int)(y/24)+1);
}
