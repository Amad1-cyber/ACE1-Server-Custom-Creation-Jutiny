using ACE.Server.WorldObjects;
using HarmonyLib;

namespace JutinyRules;

// Monster corpse lasts one minute, then its death-triggered generator returns the
// creature at two minutes (jutiny_respawn.sql). Player corpse rules stay in ACE.
[HarmonyPatch(typeof(WorldObject), nameof(WorldObject.Decay))]
static class MonsterCorpseRot {
    const double RotSeconds = 60;
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Corpse, object> Timed = new();

    internal static double Remaining(double seconds, TimeSpan elapsed) =>
        Math.Max(0, seconds - Math.Max(0, elapsed.TotalSeconds));

    static bool Prefix(WorldObject __instance, TimeSpan elapsed) {
        if (__instance is not Corpse { IsMonster: true } corpse || !corpse.InventoryLoaded) return true;
        if (!Timed.TryGetValue(corpse, out _)) {
            Timed.Add(corpse, new object());
            corpse.TimeToRot = RotSeconds;
        }
        // Own the countdown so emptying the inventory cannot invoke ACE's 15-second clamp.
        double left = Remaining(corpse.TimeToRot ?? RotSeconds, elapsed);
        if (left > 0) { corpse.TimeToRot = left; return false; }
        // ACE still owns the decay animation, open-container handling and destruction.
        corpse.TimeToRot = -2;
        return true;
    }
}
