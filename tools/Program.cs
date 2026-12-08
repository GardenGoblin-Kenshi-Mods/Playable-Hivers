using Meitou.Data.Fcs;
using PlayableHivers.Packaging;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: PlayableHiversPackage <output .mod path>");
    return 2;
}

FcsWriter.WriteFile(PlayableHiversModBuilder.Build(), args[0]);
return 0;
