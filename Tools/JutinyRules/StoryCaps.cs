using ACE.DatLoader;
using ACE.Server.WorldObjects;
using ACE.Server.WorldObjects.Entity;
using HarmonyLib;

namespace JutinyRules;

// Phase 1 caps apply to players, including combat values. NPC statistics are unaffected.
public static class StoryCaps {
    public const uint Level = 40, Attribute = 200, Skill = 250;
    public static uint Remaining(IList<uint> costs, uint rank, uint spent) =>
        (uint)Math.Max(0L, (long)costs[(int)Math.Min(rank, (uint)costs.Count - 1)] - spent);
}

[HarmonyPatch(typeof(Player), nameof(Player.PlayerEnterWorld))]
static class ExistingPlayerLevelCap {
    static void Prefix(Player __instance) {
        if (__instance.Level > StoryCaps.Level) __instance.Level = (int)StoryCaps.Level;
        // Normalize older 999-cap characters before their login packet is built.
        // Return removed investment XP to the available pool.
        foreach (var attribute in new[] { __instance.Strength, __instance.Endurance, __instance.Coordination, __instance.Quickness, __instance.Focus, __instance.Self }) {
            attribute.StartingValue = Math.Min(attribute.StartingValue, StoryCaps.Attribute);
            uint rank = Math.Min(attribute.Ranks, StoryCaps.Attribute - attribute.StartingValue);
            uint cost = DatManager.PortalDat.XpTable.AttributeXpList[(int)rank];
            if (attribute.Ranks > rank) {
                __instance.AvailableExperience = (__instance.AvailableExperience ?? 0) + Math.Max(0L, (long)attribute.ExperienceSpent - cost);
                attribute.Ranks = rank;
                attribute.ExperienceSpent = cost;
                __instance.ChangesDetected = true;
            }
        }
        foreach (var skill in __instance.Skills.Values) {
            var costs = Player.GetSkillXPTable(skill.AdvancementClass);
            if (costs == null) continue;
            uint derived = ACE.Server.Entity.AttributeFormula.GetFormula(__instance, skill.Skill, current: false)
                + skill.InitLevel + skill.GetAugBonus_Base(__instance);
            uint rank = Math.Min(skill.Ranks, StoryCaps.Skill - Math.Min(StoryCaps.Skill, derived));
            if (skill.Ranks > rank) {
                uint cost = costs[(int)Math.Min(rank, (uint)costs.Count - 1)];
                __instance.AvailableExperience = (__instance.AvailableExperience ?? 0) + Math.Max(0L, (long)skill.ExperienceSpent - cost);
                skill.Ranks = (ushort)rank;
                skill.ExperienceSpent = cost;
            }
        }
    }
}

[HarmonyPatch(typeof(Player), nameof(Player.GetMaxLevel))]
static class PhaseOneLevel {
    static void Postfix(ref uint __result) => __result = Math.Min(__result, StoryCaps.Level);
}

[HarmonyPatch(typeof(CreatureAttribute), "get_Base")]
static class AttributeBaseCap {
    static void Postfix(Creature ___creature, ref uint __result) {
        if (___creature is Player) __result = Math.Min(__result, StoryCaps.Attribute);
    }
}
[HarmonyPatch(typeof(CreatureAttribute), nameof(CreatureAttribute.GetCurrent))]
static class AttributeCurrentCap {
    static void Postfix(Creature ___creature, ref uint __result) {
        if (___creature is Player) __result = Math.Min(__result, StoryCaps.Attribute);
    }
}
[HarmonyPatch(typeof(CreatureAttribute), "get_IsMaxRank")]
static class AttributeMaxCap {
    static void Postfix(CreatureAttribute __instance, Creature ___creature, ref bool __result) {
        if (___creature is Player) __result |= __instance.Base >= StoryCaps.Attribute;
    }
}
[HarmonyPatch(typeof(CreatureAttribute), "get_ExperienceLeft")]
static class AttributeXpCap {
    static void Postfix(CreatureAttribute __instance, Creature ___creature, ref uint __result) {
        if (___creature is not Player) return;
        uint rank = StoryCaps.Attribute - Math.Min(StoryCaps.Attribute, __instance.StartingValue);
        __result = Math.Min(__result, StoryCaps.Remaining(DatManager.PortalDat.XpTable.AttributeXpList, rank, __instance.ExperienceSpent));
    }
}
[HarmonyPatch(typeof(CreatureSkill), "get_Base")]
static class SkillBaseCap {
    static void Postfix(Creature ___creature, ref uint __result) {
        if (___creature is Player) __result = Math.Min(__result, StoryCaps.Skill);
    }
}
[HarmonyPatch(typeof(CreatureSkill), "get_Current")]
static class SkillCurrentCap {
    static void Postfix(Creature ___creature, ref uint __result) {
        if (___creature is Player) __result = Math.Min(__result, StoryCaps.Skill);
    }
}
[HarmonyPatch(typeof(CreatureSkill), "get_IsMaxRank")]
static class SkillMaxCap {
    static void Postfix(CreatureSkill __instance, Creature ___creature, ref bool __result) {
        if (___creature is Player) __result |= __instance.Base >= StoryCaps.Skill;
    }
}
[HarmonyPatch(typeof(CreatureSkill), "get_ExperienceLeft")]
static class SkillXpCap {
    static void Postfix(CreatureSkill __instance, Creature ___creature, ref uint __result) {
        if (___creature is not Player) return;
        var costs = Player.GetSkillXPTable(__instance.AdvancementClass);
        if (costs == null || __instance.Base >= StoryCaps.Skill) { __result = 0; return; }
        uint rank = __instance.Ranks + StoryCaps.Skill - __instance.Base;
        __result = Math.Min(__result, StoryCaps.Remaining(costs, rank, __instance.ExperienceSpent));
    }
}
