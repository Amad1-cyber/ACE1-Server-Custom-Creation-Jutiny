using ACE.Common;
using ACE.Entity.Enum;
using ACE.Server.Entity;
using ACE.Server.WorldObjects;
using HarmonyLib;

namespace JutinyRules;

// Missile damage normally comes from ammunition. Give the Qyi bow its advertised
// 2-10 base range, so changing arrows doesn't replace that range.
[HarmonyPatch(typeof(DamageEvent), nameof(DamageEvent.GetBaseDamage), new[] { typeof(Player) })]
static class QyiBowDamage {
    static void Postfix(DamageEvent __instance) {
        if (__instance.Weapon?.WeenieClassId != 999503) return;
        __instance.BaseDamageMod = new BaseDamageMod(new BaseDamage(10, 0.8f));
        __instance.BaseDamage = (float)ThreadSafeRandom.Next(2f, 10f);
    }
}

// ACE caps missile range at 77.7 m (85 yd). The Qyi bow reaches 70% farther than a normal
// bow (velocity 32.47 in the world DB -> velocity^2 / g = 108 m), so it skips that cap.
[HarmonyPatch(typeof(Creature), nameof(Creature.GetMaxMissileRange))]
static class QyiBowRange {
    static void Postfix(Creature __instance, ref float __result) {
        var bow = __instance.GetEquippedMissileWeapon();
        if (bow?.WeenieClassId == 999503) __result = (float)Math.Pow(bow.MaximumVelocity ?? 20.0, 2.0) * 0.10204082f;
    }
}

// Preserve resistance, critical, skill and absorption calculations for spells;
// scale the Qyi wand's projectile damage to the same 2-10 nominal base range.
[HarmonyPatch(typeof(SpellProjectile), nameof(SpellProjectile.CalculateDamage))]
static class QyiWandDamage {
    static void Postfix(SpellProjectile __instance, WorldObject source, ref float? __result) {
        if (source is not Player player || player.GetEquippedWand()?.WeenieClassId != 999502 || !__result.HasValue) return;
        float spellAverage = (__instance.Spell.MinDamage + __instance.Spell.MaxDamage) / 2f;
        if (spellAverage > 0) __result *= 6f / spellAverage;
    }
}
