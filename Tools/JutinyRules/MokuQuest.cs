using ACE.DatLoader;
using ACE.Entity.Enum;
using ACE.Server.Entity;
using ACE.Server.Factories;
using ACE.Server.Network.GameEvent.Events;
using ACE.Server.WorldObjects;
using HarmonyLib;

namespace JutinyRules;

public static class MokuQuest {
    public const uint Moku = 999132, Cabbage = 999720;
    public const string Started = "JutinyMokuStarted", Paid = "JutinyMokuPaid", Pieces = "JutinyMokuArmor", Done = "JutinyMokuDone";
    public static readonly uint[] Armor = Enumerable.Range(999800, 9).Select(i => (uint)i).ToArray();
    public static long TwoLevelXp(IList<ulong> levels, int level, long totalXp) =>
        Math.Max(0, (long)levels[Math.Min(Math.Min(level + 2, 40), levels.Count - 1)] - totalXp);

    public static void Talk(Player player) {
        var quests = player.QuestManager;
        if (quests.HasQuest(Done)) { player.SendMessage("Moku thanks you again. Wear your Bluemy Armor proudly, friend of Miutus!"); return; }
        if (!quests.HasQuest(Started)) {
            quests.Update(Started);
            player.ContractManager.Add(1004);
            player.SendMessage("Moku says, 'Blue drudges roam just outside Miutus. Bring me ten Drudge Cabbages. I will give you experience for two levels and a full blue leather Bluemy Armor set: AL 150, attuned and non-droppable.'");
        }
        bool paid = quests.HasQuest(Paid);
        if (!paid && player.GetInventoryItemsOfWCID(Cabbage).Sum(i => i.StackSize ?? 1) < 10) {
            player.SendMessage("Moku needs ten Drudge Cabbages. Loot them from the blue drudges around Miutus, then speak to him or give him the cabbages."); return;
        }
        int delivered = Math.Clamp(quests.GetCurrentSolves(Pieces), 0, Armor.Length);
        var capacity = new ItemsToReceive(player);
        foreach (uint id in Armor.Skip(delivered)) capacity.Add(id, 1);
        if (capacity.PlayerExceedsLimits) { player.SendMessage("Make room and reduce your burden for the Bluemy Armor set. Moku will keep your reward safe; no cabbages are taken until you have room."); return; }
        if (!paid) {
            if (!player.TryConsumeFromInventoryWithNetworking(Cabbage, 10)) return;
            quests.Update(Paid);
        }
        // Progress lets an interrupted delivery resume without consuming more cabbages
        // or creating duplicate pieces.
        for (int i = delivered; i < Armor.Length; i++) {
            var item = WorldObjectFactory.CreateNewWorldObject(Armor[i]);
            if (item == null || !player.TryCreateInInventoryWithNetworking(item)) {
                item?.Destroy();
                player.SendMessage("Moku is holding the remaining reward. Make room and speak to him again."); return;
            }
            quests.SetQuestCompletions(Pieces, i + 1);
        }
        quests.Update(Done);
        long xp = TwoLevelXp(DatManager.PortalDat.XpTable.CharacterLevelXPList, player.Level ?? 1, player.TotalExperience ?? 0);
        if (xp > 0) player.GrantXP(xp, XpType.Quest, ShareType.None);
        player.SendMessage("Moku accepts ten Drudge Cabbages and gives you the complete Bluemy Armor set, plus experience to advance two levels (up to level 40).");
    }
}

[HarmonyPatch(typeof(WorldObject), nameof(WorldObject.OnActivate))]
static class MokuTalk {
    static bool Prefix(WorldObject __instance, WorldObject activator) {
        if (__instance.WeenieClassId != MokuQuest.Moku || activator is not Player player) return true;
        if (__instance.Location.DistanceTo(player.Location) <= 6) MokuQuest.Talk(player);
        else player.SendMessage("Move closer to Moku to speak to him.");
        return false;
    }
}

[HarmonyPatch(typeof(Player), "GiveObjectToNPC")]
static class GiveMokuCabbages {
    static bool Prefix(Player __instance, WorldObject target, WorldObject item) {
        if (target.WeenieClassId != MokuQuest.Moku || item.WeenieClassId != MokuQuest.Cabbage) return true;
        // This method runs after ACE's normal move-to, inventory and trade checks.
        int before = __instance.GetInventoryItemsOfWCID(MokuQuest.Cabbage).Sum(i => i.StackSize ?? 1);
        MokuQuest.Talk(__instance);
        if (__instance.GetInventoryItemsOfWCID(MokuQuest.Cabbage).Sum(i => i.StackSize ?? 1) == before)
            __instance.Session.Network.EnqueueSend(new GameEventInventoryServerSaveFailed(__instance.Session, item.Guid.Full));
        return false;
    }
}
