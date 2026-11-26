using System;
using System.Linq;
using ACE.DatLoader;
using ACE.Entity.Enum;
using ACE.Entity.Enum.Properties;
using ACE.Server.Command;
using ACE.Server.Managers;
using ACE.Server.Network;
using ACE.Server.Network.GameAction.Actions;
using ACE.Server.Network.GameMessages.Messages;
using ACE.Server.WorldObjects;
using ACE.Server.WorldObjects.Entity;
using HarmonyLib;

namespace JutinyRules;

public static class GMCommands {
    public static void Initialize() {
        CommandManager.TryAddCommand(HandleGmCommand, "gm", AccessLevel.Player, CommandHandlerFlag.None, "Raises all stats to max level (40), max attributes (200), max skills (250), and refills health/stamina/mana for '+' players", "@gm [target]", true);
        CommandManager.TryAddCommand(HandleGmCommand, "max", AccessLevel.Player, CommandHandlerFlag.None, "Raises all stats to max level, attributes, skills, and vitals", "@max [target]", true);
        CommandManager.TryAddCommand(HandleGmCommand, "boost", AccessLevel.Player, CommandHandlerFlag.None, "Raises all stats to max level, attributes, skills, and vitals", "@boost [target]", true);
    }

    public static void HandleGmCommand(Session session, string[] parameters) {
        var player = session?.Player;
        if (player == null) return;

        bool isPlusPerson = player.Name.StartsWith("+");
        bool isGm = session.AccessLevel > AccessLevel.Player;

        if (!isPlusPerson && !isGm) {
            player.SendMessage("Only '+' players or GMs may use the @gm command.");
            return;
        }

        Player target = player;

        // 1. If named player parameter passed
        if (parameters != null && parameters.Length > 0 && !string.IsNullOrWhiteSpace(parameters[0])) {
            var named = PlayerManager.GetOnlinePlayer(parameters[0]);
            if (named != null) {
                target = named;
            }
        }
        // 2. Otherwise if combat target is an online player
        else if (player.CombatTarget.HasValue) {
            var targeted = PlayerManager.GetOnlinePlayer(player.CombatTarget.Value);
            if (targeted != null) {
                target = targeted;
            }
        }

        BoostPlayer(target);

        if (target != player) {
            player.SendMessage($"[GM] {target.Name} boosted to MAX level, stats, skills, and vitals!");
        }
    }

    public static void BoostPlayer(Player player) {
        if (player == null) return;

        // 1. Max Level & Experience (Capped at Jutiny StoryCaps.Level = 40)
        player.Level = (int)StoryCaps.Level;
        ulong maxLevelXp = 0;
        if (DatManager.PortalDat?.XpTable?.CharacterLevelXPList != null && StoryCaps.Level < DatManager.PortalDat.XpTable.CharacterLevelXPList.Count)
            maxLevelXp = DatManager.PortalDat.XpTable.CharacterLevelXPList[(int)StoryCaps.Level];
        
        player.TotalExperience = Math.Max(player.TotalExperience ?? 0L, (long)maxLevelXp);
        player.AvailableExperience = 100_000_000L;

        // 2. Max Attributes (Strength, Endurance, Coordination, Quickness, Focus, Self) -> 200
        var attrs = new[] {
            player.Strength,
            player.Endurance,
            player.Coordination,
            player.Quickness,
            player.Focus,
            player.Self
        };
        foreach (var attr in attrs) {
            if (attr == null) continue;
            attr.StartingValue = StoryCaps.Attribute; // 200
            attr.Ranks = 0;
            attr.ExperienceSpent = 0;
        }

        // 3. Max Skills (All trained and specialized skills) -> 250
        foreach (var skill in player.Skills.Values) {
            if (skill.AdvancementClass is SkillAdvancementClass.Specialized or SkillAdvancementClass.Trained) {
                skill.Ranks = (ushort)StoryCaps.Skill; // 250
            }
        }

        // 4. Max Vitals & Full Refill
        if (player.Health != null) {
            player.Health.StartingValue = 200;
            player.Health.Current = player.Health.MaxValue;
        }
        if (player.Stamina != null) {
            player.Stamina.StartingValue = 200;
            player.Stamina.Current = player.Stamina.MaxValue;
        }
        if (player.Mana != null) {
            player.Mana.StartingValue = 200;
            player.Mana.Current = player.Mana.MaxValue;
        }
        player.SetMaxVitals();

        // 5. Update client
        player.UpdateProperty(player, PropertyInt.Level, (int)StoryCaps.Level, true);
        player.UpdateProperty(player, PropertyInt64.AvailableExperience, player.AvailableExperience, true);
        player.UpdateProperty(player, PropertyInt64.TotalExperience, player.TotalExperience, true);
        player.OnHealthUpdate();

        player.SendMessage($"[GM] You have been boosted to MAX stats: Level {StoryCaps.Level}, {StoryCaps.Attribute} Attributes, {StoryCaps.Skill} Skills, and Full Health, Stamina, and Mana!");
    }
}

// Intercept chat for /gm, +gm, /max, +max, /boost, +boost commands
[HarmonyPatch(typeof(Player), nameof(Player.SendChatMessage))]
static class InterceptPlayerChatCommand {
    static bool Prefix(Player __instance, WorldObject source, string msg, ChatMessageType msgType) {
        if (source != __instance || string.IsNullOrWhiteSpace(msg)) return true;
        string text = msg.Trim();

        string[] cmdTriggers = new[] { "/gm", "+gm", "@gm", "/max", "+max", "@max", "/boost", "+boost", "@boost" };
        foreach (var trigger in cmdTriggers) {
            if (text.Equals(trigger, StringComparison.OrdinalIgnoreCase)) {
                GMCommands.HandleGmCommand(__instance.Session, Array.Empty<string>());
                return false;
            }
            if (text.StartsWith(trigger + " ", StringComparison.OrdinalIgnoreCase)) {
                string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                GMCommands.HandleGmCommand(__instance.Session, parts.Skip(1).ToArray());
                return false;
            }
        }

        return true;
    }
}

// Welcome '+' players on login with GM prompt
[HarmonyPatch(typeof(Player), nameof(Player.PlayerEnterWorld))]
static class PlusPlayerWelcome {
    static void Postfix(Player __instance) {
        if (__instance.Name.StartsWith("+") || __instance.Session?.AccessLevel > AccessLevel.Player) {
            __instance.SendMessage("Welcome '+' player! Use '@gm' or '/gm' anytime to raise all stats, level, and vitals to MAX.");
        }
    }
}
