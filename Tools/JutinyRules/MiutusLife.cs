using ACE.Common;
using ACE.Entity;
using ACE.Entity.Enum;
using ACE.Server.Entity;
using ACE.Server.WorldObjects;
using HarmonyLib;

namespace JutinyRules;

[HarmonyPatch(typeof(Creature), nameof(Creature.Heartbeat))]
static class VillageLife {
    static void Postfix(Creature __instance) {
        var c = __instance;
        // Villagers, blue drudges, holy chickens, and the Blue Wasps around their nest.
        float radius = c.WeenieClassId switch { 999131 => 18, 999421 => 22, 999430 => 12, 999440 => 14, 997440 => 14, >= 997401 and <= 997430 => 4, _ => 0 };
        if (radius == 0 || c.IsDead || c.AttackTarget != null || c.IsMoving || c.IsTurning) return;
        if ((c.WeenieClassId is 999421 or 999440 or 997440 || OkrogQuest.IsZombie(c.WeenieClassId)) && c.IsAwake) return;   // hostile: stop roaming once fighting
        if (Random.Shared.NextDouble() > 0.5) return;
        var home = c.Home ?? c.Location;
        if (home == null || home.Indoors) return;
        float x = Math.Clamp(home.PositionX + (float)ThreadSafeRandom.Next(-radius, radius), 3, 189);
        float y = Math.Clamp(home.PositionY + (float)ThreadSafeRandom.Next(-radius, radius), 3, 189);
        uint cell = (home.LandblockId.Raw & 0xFFFF0000) | (uint)((int)(x / 24) * 8 + (int)(y / 24) + 1);
        c.MoveTo(new Position(cell, x, y, home.PositionZ, 0, 0, 0, 1, false), 1f, false, 100f, null);
    }
}

public static class KillAlignment {
    public const uint HolyChicken = 999430;
    public static int Reward(uint wcid, bool hostile) => wcid == HolyChicken ? -100 : hostile ? 10 : 0;
}

// Die has an internal re-entry guard. Award once to the same top damage owner that
// ACE credits for the corpse, including that player's combat pet.
[HarmonyPatch(typeof(Creature), "Die", new[] { typeof(DamageHistoryInfo), typeof(DamageHistoryInfo) })]
static class AlignmentOnKill {
    static void Prefix(bool ___dieEntered, out bool __state) => __state = !___dieEntered;
    static void Postfix(Creature __instance, DamageHistoryInfo topDamager, bool __state) {
        if (!__state || __instance is Player || topDamager == null) return;
        var player = topDamager.TryGetAttacker() as Player;
        if (player == null && topDamager.PetOwner != null) player = topDamager.TryGetPetOwner();
        if (player == null) return;
        bool hostile = __instance.Attackable == true
            && (__instance.Tolerance & (Tolerance.NoAttack | Tolerance.Provoke | Tolerance.Retaliate | Tolerance.Appraise | Tolerance.Target)) == 0;
        int reward = KillAlignment.Reward(__instance.WeenieClassId, hostile);
        if (reward != 0) Alignment.Improve(player, reward);
    }
}
