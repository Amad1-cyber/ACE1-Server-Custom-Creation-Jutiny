using ACE.Entity.Enum;
using ACE.Server.WorldObjects;
using HarmonyLib;

namespace JutinyRules;

// Bunk chests stand in the homes of Vogus and Miutus. Picking one's lock opens it for the
// thief and costs alignment; the chest relocks and refills on its 10-minute reset.
public static class Thievery {
    public const uint BunkChest = 999610;
    public const int Penalty = -50;
}

[HarmonyPatch(typeof(UnlockerHelper), nameof(UnlockerHelper.ConsumeUnlocker))]
static class BunkChestTheft {
    static void Postfix(Player player, WorldObject unlocker, WorldObject target, bool success) {
        if (!success || target?.WeenieClassId != Thievery.BunkChest || unlocker?.WeenieType != WeenieType.Lockpick) return;
        player.SendMessage("Thievery! You picked the lock of a villager's bunk chest.");
        Alignment.Improve(player, Thievery.Penalty);
        if (target is Chest chest && !chest.IsOpen) chest.ActOnUse(player);
    }
}
