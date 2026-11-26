using System;
using System.Reflection;
using ACE.Server.WorldObjects;

class InspectCreatureMethods
{
    static void Main()
    {
        var m1 = typeof(Creature).GetMethod("TryRollSpell", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Console.WriteLine($"TryRollSpell: {m1 != null}, IsPublic={m1?.IsPublic}");

        var m2 = typeof(Creature).GetMethod("CastSpell", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Console.WriteLine($"CastSpell: {m2 != null}, IsPublic={m2?.IsPublic}");
    }
}
