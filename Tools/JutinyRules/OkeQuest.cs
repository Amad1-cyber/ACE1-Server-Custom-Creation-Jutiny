using ACE.Entity;
using ACE.Server.Entity;
using ACE.Server.Entity.Actions;
using ACE.Server.Factories;
using ACE.Server.WorldObjects;
using HarmonyLib;

namespace JutinyRules;

// Oke of Miutus sends the player to the Blue Wasp nest north of the village. When the player's
// third wasp falls, a Big Treasure Chest appears there for that player alone, holding
// 4,000 pyreals and the Shield of Honko (AL 150, attuned, retained on death). Once per character.
public static class OkeQuest {
    public const uint Oke = 999133, Wasp = 999440, TreasureChest = 999620, Shield = 999630, Pyreal = 273;
    public const string Started = "JutinyOkeStarted", Kills = "JutinyOkeWasps", Done = "JutinyOkeDone";
    public const int WaspsNeeded = 3, Pyreals = 4000;
    const double ChestSeconds = 600;

    // Player guid -> the treasure chest currently waiting for them, and chest guid -> its owner.
    static readonly Dictionary<uint, uint> ChestOfPlayer = new(), OwnerOfChest = new();

    public static void Talk(Player player) {
        var quests = player.QuestManager;
        if (quests.HasQuest(Done)) { player.SendMessage("Oke says, 'The nest is quiet now. Carry the Shield of Honko well, friend of Miutus.'"); return; }
        if (!quests.HasQuest(Started)) {
            quests.Update(Started);
            quests.SetQuestCompletions(Kills, 0);
            player.SendMessage("Oke says, 'Three Blue Wasps nest in the meadow north of Miutus. Slay all three and their hoard is yours: four thousand pyreals and the Shield of Honko!'");
            return;
        }
        int kills = Math.Min(quests.GetCurrentSolves(Kills), WaspsNeeded);
        player.SendMessage(kills >= WaspsNeeded
            ? "Oke says, 'All three wasps are dead! Open the Big Treasure Chest at the nest north of the village.'"
            : $"Oke says, 'The Blue Wasp nest lies north of Miutus. {WaspsNeeded - kills} of the three still buzz there.'");
    }

    public static void OnWaspDeath(Creature wasp, Player player) {
        var quests = player.QuestManager;
        if (!quests.HasQuest(Started) || quests.HasQuest(Done) || quests.GetCurrentSolves(Kills) < WaspsNeeded) return;
        if (ChestOfPlayer.TryGetValue(player.Guid.Full, out uint existing) && wasp.CurrentLandblock?.GetObject(existing) != null) return;

        var chest = WorldObjectFactory.CreateNewWorldObject(TreasureChest);
        if (chest == null) return;
        chest.Location = new Position(wasp.Location);
        if (!chest.EnterWorld()) { chest.Destroy(); return; }
        ChestOfPlayer[player.Guid.Full] = chest.Guid.Full;
        OwnerOfChest[chest.Guid.Full] = player.Guid.Full;
        player.SendMessage("The last Blue Wasp falls, and a Big Treasure Chest rises from the nest! Open it to claim the hoard.");

        var expire = new ActionChain();
        expire.AddDelaySeconds(ChestSeconds);
        expire.AddAction(chest, () => Remove(chest));
        expire.EnqueueChain();
    }

    // The chest never opens a loot window: its owner receives the hoard directly.
    public static void Open(WorldObject chest, Player player) {
        if (!OwnerOfChest.TryGetValue(chest.Guid.Full, out uint owner) || owner != player.Guid.Full) {
            player.SendMessage("This treasure was revealed for another hunter.");
            return;
        }
        var quests = player.QuestManager;
        if (quests.HasQuest(Done)) { Remove(chest); return; }
        var capacity = new ItemsToReceive(player);
        capacity.Add(Shield, 1);
        capacity.Add(Pyreal, Pyreals);
        if (capacity.PlayerExceedsLimits) { player.SendMessage("Make room in your pack and reduce your burden, then open the chest again."); return; }

        var shield = WorldObjectFactory.CreateNewWorldObject(Shield);
        var coins = WorldObjectFactory.CreateNewWorldObject(Pyreal);
        coins?.SetStackSize(Pyreals);
        if (shield == null || coins == null || !player.TryCreateInInventoryWithNetworking(shield)) {
            shield?.Destroy(); coins?.Destroy();
            player.SendMessage("The chest's lid sticks. Make room and try again."); return;
        }
        if (!player.TryCreateInInventoryWithNetworking(coins)) coins.Destroy();
        quests.Update(Done);
        player.SendMessage($"You claim the Blue Wasps' hoard: {Pyreals:N0} pyreals and the Shield of Honko!");
        Remove(chest);
    }

    static void Remove(WorldObject chest) {
        if (OwnerOfChest.Remove(chest.Guid.Full, out uint owner)) ChestOfPlayer.Remove(owner);
        if (!chest.IsDestroyed) chest.Destroy();
    }
}

[HarmonyPatch(typeof(WorldObject), nameof(WorldObject.OnActivate))]
static class OkeTalk {
    static bool Prefix(WorldObject __instance, WorldObject activator) {
        if (__instance.WeenieClassId != OkeQuest.Oke || activator is not Player player) return true;
        if (__instance.Location.DistanceTo(player.Location) <= 6) OkeQuest.Talk(player);
        else player.SendMessage("Move closer to Oke to speak to him.");
        return false;
    }
}

[HarmonyPatch(typeof(Chest), nameof(Chest.CheckUseRequirements))]
static class BigTreasureChestUse {
    static bool Prefix(Chest __instance, WorldObject activator, ref ActivationResult __result) {
        if (__instance.WeenieClassId != OkeQuest.TreasureChest || activator is not Player player) return true;
        OkeQuest.Open(__instance, player);
        __result = new ActivationResult(false);
        return false;
    }
}

// Die runs after the kill task was counted in OnDeath, so the third kill is already recorded.
[HarmonyPatch(typeof(Creature), "Die", new[] { typeof(DamageHistoryInfo), typeof(DamageHistoryInfo) })]
static class BlueWaspDeath {
    static void Prefix(bool ___dieEntered, out bool __state) => __state = !___dieEntered;
    static void Postfix(Creature __instance, DamageHistoryInfo topDamager, bool __state) {
        if (!__state || __instance.WeenieClassId != OkeQuest.Wasp || topDamager == null) return;
        var player = topDamager.TryGetAttacker() as Player ?? (topDamager.PetOwner != null ? topDamager.TryGetPetOwner() : null);
        if (player != null) OkeQuest.OnWaspDeath(__instance, player);
    }
}
