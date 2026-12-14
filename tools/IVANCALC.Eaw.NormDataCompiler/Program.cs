using IVANCALC.Eaw.NormDataCompiler;

Console.WriteLine("IVANCALC EAW NormDataCompiler 0.2.0-alpha.1");
if(args.Length==0)
{
    Console.WriteLine("Commands:");
    Console.WriteLine("  compile-location-index <nat.xls> <nat-t13.xls> <output.json>");
    Console.WriteLine("  verify <compiled-dataset-directory>");
    return 2;
}
try
{
    switch(args[0])
    {
        case "compile-location-index" when args.Length==4:
            LocationClimateCompiler.Compile(args[1],args[2],args[3]);
            Console.WriteLine($"Compiled location index: {args[3]}");
            return 0;
        case "verify" when args.Length==2:
            DatasetVerifier.Verify(args[1]);
            return 0;
        default:
            Console.Error.WriteLine("Invalid command or argument count.");
            return 2;
    }
}
catch(Exception ex)
{
    Console.Error.WriteLine(ex);
    return 1;
}
