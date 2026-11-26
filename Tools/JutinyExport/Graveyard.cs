using DatReaderWriter.DBObjs;
using DatReaderWriter.Enums;
using DatReaderWriter.Options;
using DatReaderWriter.Types;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Globalization;
using WorldBuilder.Shared.Lib;

static class Graveyard {
    public const string PlanFile=@"C:\ACE\Build\jutiny_graveyard.json";
    public record Spot(uint Cell,Vector3 At);
    public record Plan(uint Landblock,float Height,Spot Okrog,Spot[] Graves,Spot Necromancer);
    const uint GraveModel=0x0100FD10;
    public static int Run(string directory) {
        string portal=Path.Combine(directory,"client_portal.dat"),cellpath=Path.Combine(directory,"client_cell_1.dat");
        DatExportFixer.PatchFreeBlocksBeforeExport(portal);DatExportFixer.PatchFreeBlocksBeforeExport(cellpath);
        using(var dats=new DefaultDatReaderWriter(directory,DatAccessType.ReadWrite)) {
            int iteration=dats.Dats.Portal.Iteration.CurrentIteration;var site=Site.Load();
            uint miutus=(uint)(((site.VogusLbX+3)<<8)|(site.VogusLbY+4));uint lb=(uint)(((site.VogusLbX+6)<<8)|(site.VogusLbY+5));
            if(!dats.TryGet<LandBlock>((lb<<16)|0xFFFF,out var terrain) || !dats.TryGet<Region>(0x13000000,out var region)) throw new IOException("Graveyard terrain missing");
            byte level=terrain.Height[40];float z=region.LandDefs.LandHeightTable[level];if(z<=10) throw new IOException("Graveyard site underwater");
            for(int x=1;x<8;x++) for(int y=1;y<8;y++) {int n=x*9+y;terrain.Height[n]=level;terrain.Terrain[n].Scenery=0;terrain.Terrain[n].Type=TerrainTextureType.Grassland;}
            terrain.HasObjects=true;if(!dats.TrySave(terrain,iteration)) throw new IOException("Terrain write failed");
            if(!dats.TryGet<LandBlockInfo>((lb<<16)|0xFFFE,out var info)) info=new LandBlockInfo {Id=(lb<<16)|0xFFFE};
            if(info.Buildings.Count>0) throw new IOException("Graveyard site contains buildings");
            if(!Models.GraveyardAssets(dats,iteration)) throw new IOException("Graveyard/NPC/sword asset write failed");
            info.Objects.RemoveAll(o=>o.Id==GraveModel);var graves=new List<Spot>();
            foreach(float x in new[]{38f,56,74,118,136,154}) foreach(float y in new[]{42f,66,90,114,138}) {
                var at=new Vector3(x,y,z);info.Objects.Add(new Stab {Id=GraveModel,Frame=new Frame {Origin=at,Orientation=Quaternion.Identity}});graves.Add(new Spot(Cell(lb,x,y),at));
            }
            if(!dats.TrySave(info,iteration)) throw new IOException("Graveyard objects write failed");
            var room=BunkChests.Homes(dats,miutus,b=>Vector2.Distance(new Vector2(b.Frame.Origin.X,b.Frame.Origin.Y),new(40,40))<1).First();
            var plan=new Plan(lb,z,new Spot(room.Cell,room.Pos+new Vector3(-1,1,0)),graves.ToArray(),new Spot(Cell(lb,96,90),new Vector3(96,90,z+0.1f)));
            File.WriteAllText(PlanFile,JsonSerializer.Serialize(plan,new JsonSerializerOptions {IncludeFields=true,WriteIndented=true}));WriteSql(plan);
            if(!dats.TryGet<ContractTable>(0x0E00001D,out var contracts)) throw new IOException("Quest journal missing");
            Position P(Spot p)=>new() {CellId=p.Cell,Frame=new Frame {Origin=p.At,Orientation=Quaternion.Identity}};
            contracts.Contracts[1005]=new Contract {Version=contracts.Contracts.Values.First().Version,ContractId=1005,ContractName="Okrog's Graveyard",Description="Okrog, the green banderling inside the southwest cottage of Miutus, asks you to cleanse thirty graves and defeat the human Necromancer east-northeast of the village.",DescriptionProgress="Defeat each of the 30 graveyard zombies and the Necromancer. Return to Okrog for the Sword of Obedience: 15-40 damage, speed 10, attuned and bonded, with light and flame particles.",NameNPCStart="Okrog",NameNPCEnd="Okrog",QuestflagStarted="JutinyOkrogStarted",QuestflagStamped="JutinyOkrogStarted",QuestflagFinished="JutinyOkrogDone",QuestflagProgress="JutinyOkrogZombies",QuestflagTimer="",QuestflagRepeatTime="",LocationNPCStart=P(plan.Okrog),LocationNPCEnd=P(plan.Okrog),LocationQuestArea=P(plan.Necromancer)};
            if(!dats.TrySave(contracts,iteration) || !Maps.Write(dats,iteration,site)) throw new IOException("Quest journal/map write failed");
            Console.WriteLine($"Okrog at 0x{room.Cell:X8}; graveyard 0x{lb:X4}: 30 graves, 30 zombies, human Necromancer");
        }
        DatExportFixer.FixLeafBranchSentinels(portal);DatExportFixer.FixLeafBranchSentinels(cellpath);return Verify(directory);
    }
    static uint Cell(uint lb,float x,float y)=>(lb<<16)|(uint)((int)(x/24)*8+(int)(y/24)+1);
    static void WriteSql(Plan p) {
        var s=new StringBuilder(File.ReadAllText(@"C:\ACE\Build\jutiny_vogus.sql").Split("-- ---------------------------------------------------------------- Vogus banderlings")[0]);s.AppendLine("START TRANSACTION;");
        void Clone(uint src,uint dst,string name,int type)=>s.AppendLine($"CALL jutiny_clone({src},{dst},'{name}',{type});");
        void Set(string table,uint id,int type,string value)=>s.AppendLine($"CALL jutiny_set('{table}',{id},{type},'{value}');");
        void Text(uint id,int type,string value)=>Set("string",id,type,"''"+value.Replace("'","''''")+"''");
        Clone(999131,997100,"okrog_jutiny",10);Text(997100,1,"Okrog");Text(997100,16,"A green banderling of Miutus. Speak to Okrog about cleansing the graveyard.");
        s.AppendLine("DELETE FROM weenie_properties_palette WHERE object_Id=997100; INSERT INTO weenie_properties_palette(object_Id,sub_Palette_Id,offset,length) VALUES(997100,0x0400FF02,0,0);");
        Set("bool",997100,19,"0");Set("int",997100,67,"1");Set("int",997100,16,"32");Set("float",997100,54,"5");
        for(uint i=0;i<30;i++) {
            uint id=997401+i;Clone(950,id,$"graveyard_zombie_{i+1:00}_jutiny",10);Text(id,1,"Graveyard Zombie");Text(id,16,$"A zombie raised from grave {i+1:00} by the Necromancer.");
            s.AppendLine($"DELETE FROM weenie_properties_string WHERE object_Id={id} AND type=45;");Set("float",id,55,"8");Set("float",id,31,"15");Set("int",id,67,"0");
        }
        Clone(189,997440,"necromancer_graveyard_jutiny",10);Text(997440,1,"Necromancer");Text(997440,16,"A human necromancer raising the dead in the graveyard.");Set("bool",997440,19,"1");Set("int",997440,67,"0");Set("int",997440,25,"25");Set("int",997440,146,"5000");Set("float",997440,55,"18");
        s.AppendLine("DELETE FROM weenie_properties_string WHERE object_Id=997440 AND type=45;");
        Clone(3883,997500,"sword_of_obedience_jutiny",6);Text(997500,1,"Sword of Obedience");Text(997500,16,"Okrog awards this blade of light and flame to the one who cleanses the graveyard. Damage 15-40; speed 10. Attuned and bonded to its recipient.");
        Set("d_i_d",997500,1,"0x0200FF10");Set("int",997500,44,"40");Set("float",997500,22,"0.625");Set("int",997500,49,"10");Set("int",997500,33,"1");Set("int",997500,114,"1");
        s.AppendLine("DELETE FROM weenie_properties_int WHERE object_Id=997500 AND type IN(158,159,160,270,271,272,273,274,275,276,277,278); DELETE FROM weenie_properties_spell_book WHERE object_Id=997500;");
        Clone(999451,997450,"graveyard_generator_jutiny",1);Text(997450,1,"Okrog Graveyard Generator");Set("int",997450,81,"31");Set("int",997450,82,"31");Set("float",997450,41,"2");
        s.AppendLine("DELETE FROM weenie_properties_generator WHERE object_Id=997450;");string F(float v)=>v.ToString("0.###",CultureInfo.InvariantCulture);
        var spawns=p.Graves.Select((g,i)=>(Id:997401u+(uint)i,Spot:new Spot(Cell(p.Landblock,g.At.X,g.At.Y-5),g.At+new Vector3(0,-5,0.1f)))).Append((Id:997440u,Spot:p.Necromancer)).ToArray();
        for(int i=0;i<spawns.Length;i++) {var spawn=spawns[i];var at=spawn.Spot.At;s.AppendLine($"INSERT INTO weenie_properties_generator(object_Id,probability,weenie_Class_Id,delay,init_Create,max_Create,when_Create,where_Create,stack_Size,palette_Id,shade,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z) VALUES(997450,{F((i+1)/(float)spawns.Length)},{spawn.Id},120,1,1,4,4,1,0,0,{spawn.Spot.Cell},{F(at.X)},{F(at.Y)},{F(at.Z)},1,0,0,0);");}
        foreach(var (guid,id,spot) in new[]{(997900u,997100u,p.Okrog),(997901u,997450u,p.Necromancer)}) {var at=spot.At;s.AppendLine($"INSERT INTO landblock_instance(guid,weenie_Class_Id,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z,is_Link_Child) VALUES({guid},{id},{spot.Cell},{F(at.X)},{F(at.Y)},{F(at.Z)},1,0,0,0,0) ON DUPLICATE KEY UPDATE weenie_Class_Id=VALUES(weenie_Class_Id),obj_Cell_Id=VALUES(obj_Cell_Id),origin_X=VALUES(origin_X),origin_Y=VALUES(origin_Y),origin_Z=VALUES(origin_Z);");}
        foreach(string q in new[]{"JutinyOkrogStarted","JutinyOkrogDone","JutinyOkrogNecromancer"}.Concat(Enumerable.Range(1,30).Select(i=>$"JutinyOkrogZombie{i:00}"))) s.AppendLine($"INSERT INTO quest(name,min_Delta,max_Solves,message) VALUES('{q}',2000000000,1,'Okrog graveyard quest') ON DUPLICATE KEY UPDATE min_Delta=VALUES(min_Delta),max_Solves=VALUES(max_Solves);");
        s.AppendLine("INSERT INTO quest(name,min_Delta,max_Solves,message) VALUES('JutinyOkrogZombies',0,30,'Unique graveyard zombies defeated for Okrog') ON DUPLICATE KEY UPDATE max_Solves=30;");
        s.AppendLine("COMMIT; DROP PROCEDURE jutiny_clone; DROP PROCEDURE jutiny_banderling_body; DROP PROCEDURE jutiny_set;");File.WriteAllText(@"C:\ACE\Build\jutiny_graveyard.sql",s.ToString());
    }
    public static int Verify(string directory) {
        var p=JsonSerializer.Deserialize<Plan>(File.ReadAllText(PlanFile),new JsonSerializerOptions {IncludeFields=true})!;using var dats=new DefaultDatReaderWriter(directory,DatAccessType.Read);
        if(!dats.TryGet<LandBlockInfo>((p.Landblock<<16)|0xFFFE,out var info) || info.Objects.Count(o=>o.Id==GraveModel)!=30 || info.Objects.Where(o=>o.Id==GraveModel).Select(o=>o.Frame.Origin).Distinct().Count()!=30) throw new IOException("Expected 30 unique graves");
        if(!dats.TryGet<EnvCell>(p.Okrog.Cell,out _) || !dats.TryGet<Palette>(0x0400FF02,out var green) || !green.Colors.Skip(1).All(c=>c.Green>c.Red && c.Green>c.Blue)) throw new IOException("Okrog home/green palette invalid");
        if(!dats.TryGet<Setup>(0x0200FF10,out var sword) || sword.DefaultScript.DataId!=0x3300FF10 || !dats.Dats.Portal.TryGet<PhysicsScript>(0x3300FF10,out var script) || script.ScriptData.Count!=6 || sword.Lights.Count==0) throw new IOException("Sword light/flame effects missing");
        foreach(var entry in script.ScriptData) if(entry.Hook is CreateParticleHook hook && !dats.TryGet<ParticleEmitter>(hook.EmitterInfoId.DataId,out _)) throw new IOException("Sword emitter missing");
        if(!dats.TryGet<ContractTable>(0x0E00001D,out var contracts) || !contracts.Contracts.ContainsKey(1005)) throw new IOException("Quest journal entry missing");
        Console.WriteLine("PASS: Okrog indoor placement, green palette, 30 graves, quest journal, and six light/flame particle emitters on the sword");return 0;
    }
}
