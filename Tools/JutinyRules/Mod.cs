using ACE.Common;
using ACE.Entity;
using ACE.Entity.Enum;
using ACE.Server.Entity;
using ACE.Server.Factories;
using ACE.Server.Mods;
using ACE.Server.Network.GameMessages.Messages;
using ACE.Server.WorldObjects;
using HarmonyLib;
using log4net;

namespace JutinyRules;

// Loaded by ACE's ModManager from C:\ACE\Mods\JutinyRules.
public class Mod : IHarmonyMod {
    const string HarmonyId = "jutiny.rules";
    Harmony _harmony;

    public void Initialize() {
        SettlementHousing.Initialize();
        GMCommands.Initialize();
        _harmony = new Harmony(HarmonyId);
        _harmony.PatchAll(typeof(Mod).Assembly);
        string release = "Jutiny";
        try { using var v = System.Text.Json.JsonDocument.Parse(File.ReadAllText(@"C:\ACE\version.json")); release = $"Jutiny {v.RootElement.GetProperty("Version").GetString()} [Build {v.RootElement.GetProperty("Build").GetInt32()}]"; } catch { }
        LogManager.GetLogger(typeof(Mod)).Info(release + ": corpse/respawn timing, replacement models, village walls, Northeast Commons housing and Okrog graveyard quest active.");
    }

    public void Dispose() => _harmony?.UnpatchAll(HarmonyId);
}

// The Qyi Chest at the end of Arakost stays sealed until the player has defeated 5 Zeophys on
// this run (kill task JutinyZeophysKills, reset by Zarg when he sends the player in).
[HarmonyPatch(typeof(Chest), nameof(Chest.CheckUseRequirements))]
static class QyiChestSeal {
    const uint QyiChestWcid = 999600;
    const string KillTask = "JutinyZeophysKills";
    const int KillsNeeded = 5;

    static bool Prefix(Chest __instance, WorldObject activator, ref ActivationResult __result) {
        if (__instance.WeenieClassId != QyiChestWcid || activator is not Player player) return true;
        int kills = player.QuestManager.GetCurrentSolves(KillTask);
        if (kills >= KillsNeeded) return true;
        player.Session.Network.EnqueueSend(new GameMessageSystemChat(
            $"The Qyi Chest is sealed by the Zeophys. Defeat {KillsNeeded - kills} more to break the seal.", ChatMessageType.Broadcast));
        __result = new ActivationResult(false);
        return false;
    }
}

// Retail healing shrinks the heal to the healer's remaining stamina (5 health per stamina point),
// so an exhausted player heals for 0 right after a fight. On Jutiny a kit always heals by the
// Healing skill; the stamina cost is just capped at what the healer has left.
[HarmonyPatch(typeof(Healer), nameof(Healer.GetHealAmount))]
static class HealWithoutStaminaLimit {
    static bool Prefix(Healer __instance, Player healer, Player target, uint missingVital, out bool criticalHeal, out uint staminaCost, ref uint __result) {
        float maxHeal = healer.GetCreatureSkill(Skill.Healing).Current * (float)(__instance.HealkitMod ?? 1.0);
        double heal = ThreadSafeRandom.Next(maxHeal * 0.2f, maxHeal * 0.5f);
        criticalHeal = ThreadSafeRandom.Next(0f, 1f) < 0.1f;
        if (criticalHeal) heal *= 2.0;
        heal = Math.Min(heal, missingVital) * target.GetHealingRatingMod();
        staminaCost = Math.Min((uint)Math.Round(heal / 5.0), healer.Stamina.Current);
        __result = Math.Max(1u, (uint)Math.Round(heal));
        return false;
    }
}

// ACE monsters stand at their spawn point until something comes near. Gromnies in the Jutiny
// forest instead stroll between spots around their spawn point whenever they are idle; once a
// player wakes them they fight normally (they are hostile, aggro range 20 m).
[HarmonyPatch(typeof(Creature), nameof(Creature.Heartbeat))]
static class GromnieWander {
    const uint GromnieWcid = 999400;
    const float WanderRadius = 30f;      // metres from the spawn point
    const double WanderChance = 0.4;     // per heartbeat (~5 s)
    static readonly Random Rng = new();

    static void Postfix(Creature __instance) {
        var c = __instance;
        if (c.WeenieClassId != GromnieWcid || c.IsDead || c.IsAwake || c.AttackTarget != null || c.IsMoving) return;
        if (Rng.NextDouble() > WanderChance) return;
        var home = c.Home ?? c.Location;
        if (home == null || home.Indoors) return;

        // Stay inside the spawn point's landblock so the outdoor cell id is simple to compute.
        float x = Math.Clamp(home.PositionX + (float)(Rng.NextDouble() * 2 - 1) * WanderRadius, 4f, 188f);
        float y = Math.Clamp(home.PositionY + (float)(Rng.NextDouble() * 2 - 1) * WanderRadius, 4f, 188f);
        uint cell = (home.LandblockId.Raw & 0xFFFF0000) | (uint)((int)(x / 24) * 8 + (int)(y / 24) + 1);
        var dest = new Position(cell, x, y, home.PositionZ, 0, 0, 0, 1, false);
        c.MoveTo(dest, 1.0f, false, 100f, null);   // walk (run only beyond 100 m)
    }
}

// The client's heritage screen always lists all 13 races (the unwanted ones are blanked in
// the DATs); refuse anything but Aluvian and Gharu'ndim so a stray click can't create one.
[HarmonyPatch(typeof(PlayerFactory), nameof(PlayerFactory.Create))]
static class OnlyAluvianAndGharundim {
    static bool Prefix(CharacterCreateInfo characterCreateInfo, out Player player, ref PlayerFactory.CreateResult __result) {
        player = null;
        if (characterCreateInfo.Heritage is HeritageGroup.Aluvian or HeritageGroup.Gharundim) return true;
        __result = PlayerFactory.CreateResult.ClientServerSkillsMismatch;
        return false;
    }
}

