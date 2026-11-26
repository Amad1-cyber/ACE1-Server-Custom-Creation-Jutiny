using ACE.Entity.Enum;
using ACE.Entity.Enum.Properties;
using ACE.Server.Managers;
using ACE.Server.Network.Enum;
using ACE.Server.Network.Structure;
using ACE.Server.WorldObjects;
using HarmonyLib;

namespace JutinyRules;

// A persistent server property; custom IDs stay outside ACE's property range.
public static class Alignment {
    public const PropertyInt ScoreProperty = (PropertyInt)10000;
    public static int Clamp(long score) => (int)Math.Clamp(score, -5000L, 5000L);
    public static int Score(Player player) => Clamp(player.GetProperty(ScoreProperty) ?? 0);
    public static string Profile(int score) {
        score = Clamp(score);
        int filled = (int)Math.Round((score + 5000) / 500.0);
        string standing = score < -1000 ? "Evil" : score > 1000 ? "Good" : "Neutral";
        return $"Alignment: {score:+0;-0;0} ({standing})\n-5000 [{new string('|', filled)}{new string('.', 20 - filled)}] +5000\nComplete quests to improve your alignment.";
    }
    public static void Improve(Player player, int amount) {
        int before = Score(player), after = Clamp((long)before + amount);
        player.SetProperty(ScoreProperty, after);
        if (after != before) player.SendMessage($"Alignment {(after > before ? "increased" : "decreased")} by {Math.Abs(after - before)}: {after:+0;-0;0}.");
    }
}

// Modify the response, never the player's biography. This includes repeat self-examines.
[HarmonyPatch(typeof(AppraiseInfo), nameof(AppraiseInfo.BuildProfile))]
static class AlignmentProfile {
    static void Postfix(AppraiseInfo __instance, WorldObject wo, Player examiner) {
        if (wo is not Player player || !__instance.Success) return;
        string original = __instance.PropertiesString.GetValueOrDefault(PropertyString.LongDesc);
        __instance.PropertiesString[PropertyString.LongDesc] = Alignment.Profile(Alignment.Score(player))
            + (string.IsNullOrWhiteSpace(original) ? "" : "\n\n" + original);
        // Player appraisal uses the short description/title in some client layouts.
        // Include the public score there too, preserving the original player title.
        __instance.PropertiesString[PropertyString.ShortDesc] = $"Alignment: {Alignment.Score(player):+0;-0;0} (range -5000 to +5000)";
        string title = __instance.PropertiesString.GetValueOrDefault(PropertyString.Title);
        __instance.PropertiesString[PropertyString.Title] = (string.IsNullOrWhiteSpace(title) ? "" : title + "\n")
            + $"Alignment: {Alignment.Score(player):+0;-0;0}";
        __instance.Flags |= IdentifyResponseFlags.StringStatsTable;
    }
}

// Award only when a completion stamp actually advances. Kill counters and started flags
// never grant alignment; reopening completed dialogue cannot farm it.
[HarmonyPatch(typeof(QuestManager), nameof(QuestManager.Update))]
static class QuestAlignment {
    static readonly Dictionary<string, int> Rewards = new(StringComparer.OrdinalIgnoreCase) {
        ["JutinyEscape"] = 100, ["JutinyMijuDone"] = 150, ["JutinyMintuDone"] = 250, ["JutinyMokuDone"] = 200, ["JutinyOkeDone"] = 150
    };
    static void Prefix(QuestManager __instance, string questFormat, out int __state) =>
        __state = __instance.GetCurrentSolves(questFormat);
    static void Postfix(QuestManager __instance, string questFormat, int __state) {
        if (__instance.Creature is Player player && Rewards.TryGetValue(QuestManager.GetQuestName(questFormat), out int reward)
            && __instance.GetCurrentSolves(questFormat) > __state) Alignment.Improve(player, reward);
    }
}

// The pool is a usable world object; ACE's normal use chain checks distance and movement.
[HarmonyPatch(typeof(GenericObject), nameof(GenericObject.ActOnUse))]
static class MiutusHealingPool {
    static bool Prefix(GenericObject __instance, WorldObject activator) {
        if (__instance.WeenieClassId != 999710 || activator is not Player player) return true;
        if (!player.IsDead) {
            player.UpdateVital(player.Health, (int)player.Health.MaxValue);
            player.UpdateVital(player.Stamina, (int)player.Stamina.MaxValue);
            player.UpdateVital(player.Mana, (int)player.Mana.MaxValue);
            player.SendMessage("The healing waters of Miutus restore your health, stamina and mana.");
        }
        return false;
    }
}
