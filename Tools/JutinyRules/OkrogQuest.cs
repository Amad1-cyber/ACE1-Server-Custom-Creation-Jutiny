using ACE.Server.Entity;
using System.Globalization;
using ACE.Server.Factories;
using ACE.Server.WorldObjects;
using HarmonyLib;

namespace JutinyRules;

public static class OkrogQuest {
    public const uint Okrog=997100, FirstZombie=997401, LastZombie=997430, Necromancer=997440, Sword=997500;
    public const string Started="JutinyOkrogStarted", Done="JutinyOkrogDone", NecroKilled="JutinyOkrogNecromancer", Count="JutinyOkrogZombies";
    // Map coordinates use the game's position conversion and one-decimal map display.
    public static string GraveyardCoordinates {
        get {
            var position = new ACE.Entity.Position(0x7F800024, 96, 90, 56.1f, 0, 0, 0, 1);
            var map = position.GetMapCoords()!.Value;
            return string.Create(CultureInfo.InvariantCulture, $"{MathF.Abs(map.Y):0.0}{(map.Y >= 0 ? "N" : "S")}, {MathF.Abs(map.X):0.0}{(map.X >= 0 ? "E" : "W")}");
        }
    }
    public static string ZombieStamp(uint wcid) => $"JutinyOkrogZombie{wcid-FirstZombie+1:00}";
    public static bool IsZombie(uint wcid) => wcid>=FirstZombie && wcid<=LastZombie;
    public static bool Ready(int zombies,bool necromancer) => zombies==30 && necromancer;
    static int Cleared(Player p) => Enumerable.Range(0,30).Count(i=>p.QuestManager.HasQuest(ZombieStamp(FirstZombie+(uint)i)));
    public static void Talk(Player player) {
        var q=player.QuestManager;
        if(q.HasQuest(Done)) {player.SendMessage("Okrog says, 'The dead rest again. The Sword of Obedience is yours, and bound to you. Thank you, friend.'");return;}
        if(!q.HasQuest(Started)) {
            q.Update(Started);q.SetQuestCompletions(Count,0);player.ContractManager.Add(1005);
            player.SendMessage($"Okrog says, 'A human Necromancer wanders among thirty graves at {GraveyardCoordinates}, east-northeast of Miutus. His zombies defile every resting place. Defeat all thirty zombies and the Necromancer, then return to me. I will give you the Sword of Obedience, a blade of light and flame: 15-40 damage, speed 10, attuned and bonded to you.'");return;
        }
        int cleared=Cleared(player);bool necro=q.HasQuest(NecroKilled);
        if(!Ready(cleared,necro)) {player.SendMessage($"Okrog says, 'The graveyard is at {GraveyardCoordinates}, east-northeast of Miutus, beyond the village walls. {cleared}/30 resting places cleared. Necromancer: {(necro?"defeated":"still alive")}. Return when all are defeated.'");return;}
        var capacity=new ItemsToReceive(player);capacity.Add(Sword,1);
        if(capacity.PlayerExceedsLimits) {player.SendMessage("Okrog holds your Sword of Obedience safely. Make room in your pack and reduce your burden, then speak to him again.");return;}
        var sword=WorldObjectFactory.CreateNewWorldObject(Sword);
        if(sword==null || !player.TryCreateInInventoryWithNetworking(sword)) {sword?.Destroy();player.SendMessage("Okrog is keeping your reward safe. Make room and speak to him again.");return;}
        q.Update(Done);player.SendMessage("Okrog says, 'The graveyard is cleansed! Take the Sword of Obedience. Its light and flame will serve you alone.'");
    }
    public static void Credit(Player player,uint wcid) {
        var q=player.QuestManager;
        if(!q.HasQuest(Started) || q.HasQuest(Done)) return;
        string stamp=IsZombie(wcid)?ZombieStamp(wcid):wcid==Necromancer?NecroKilled:null;
        if(stamp==null || q.HasQuest(stamp)) return;
        q.Update(stamp);
        int cleared=Cleared(player);bool necro=q.HasQuest(NecroKilled);q.SetQuestCompletions(Count,cleared);
        player.SendMessage(Ready(cleared,necro)?"The graveyard has been cleansed. Return to Okrog inside the southwest cottage of Miutus to claim the Sword of Obedience.":$"Okrog's graveyard: {cleared}/30 zombies defeated; Necromancer {(necro?"defeated":"remaining")}.");
    }
}
[HarmonyPatch(typeof(WorldObject),nameof(WorldObject.OnActivate))]
static class OkrogTalk {
    static bool Prefix(WorldObject __instance,WorldObject activator) {
        if(__instance.WeenieClassId!=OkrogQuest.Okrog || activator is not Player p) return true;
        if(__instance.Location.DistanceTo(p.Location)<=6) OkrogQuest.Talk(p);else p.SendMessage("Move closer to Okrog to speak to him.");return false;
    }
}
[HarmonyPatch(typeof(Creature),"Die",new[]{typeof(DamageHistoryInfo),typeof(DamageHistoryInfo)})]
static class OkrogKillCredit {
    static void Prefix(bool ___dieEntered,out bool __state) => __state=!___dieEntered;
    static void Postfix(Creature __instance,DamageHistoryInfo topDamager,bool __state) {
        if(!__state || topDamager==null || (!OkrogQuest.IsZombie(__instance.WeenieClassId) && __instance.WeenieClassId!=OkrogQuest.Necromancer)) return;
        var p=topDamager.TryGetAttacker() as Player;
        if(p==null && topDamager.PetOwner!=null) p=topDamager.TryGetPetOwner();
        if(p!=null) OkrogQuest.Credit(p,__instance.WeenieClassId);
    }
}

// Graveyard zombies have spell casting disabled: they cannot roll or cast spells and only fight in melee.
[HarmonyPatch(typeof(Creature), "get_IsCaster")]
static class ZombieNotCaster {
    static void Postfix(Creature __instance, ref bool __result) {
        if (OkrogQuest.IsZombie(__instance.WeenieClassId)) __result = false;
    }
}

[HarmonyPatch(typeof(Creature), "TryRollSpell")]
static class ZombieNoRollSpell {
    static bool Prefix(Creature __instance, ref bool __result) {
        if (OkrogQuest.IsZombie(__instance.WeenieClassId)) {
            __result = false;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(Creature), "CastSpell")]
static class ZombieNoCastSpell {
    static bool Prefix(Creature __instance) {
        if (OkrogQuest.IsZombie(__instance.WeenieClassId)) return false;
        return true;
    }
}

