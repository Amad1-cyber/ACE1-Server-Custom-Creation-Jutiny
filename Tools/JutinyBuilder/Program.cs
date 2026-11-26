using System;
using ICSharpCode.Decompiler;
using ICSharpCode.Decompiler.CSharp;

class DecompileTalk
{
    static void Main()
    {
        var decompiler = new CSharpDecompiler(@""C:\ACE\Server\ACE.Server.dll"", new DecompilerSettings());
        var asm = typeof(ACE.Server.Command.CommandHandler).Assembly;
        var t = asm.GetType(""ACE.Server.Network.GameAction.Actions.GameActionTalk"");
        var m = t.GetMethod(""Handle"");
        Console.WriteLine(decompiler.DecompileAsString(m.MetadataToken));
    }
}
