if(args.Length!=2)throw new ArgumentException("Expected repository root and output directory.");
try
{
    _=M01Factory.CreateGraphProbe(args[0],args[1]);
    throw new InvalidOperationException("Frozen graph-only suite expected the existing source-open EPB Model HOLD; use Master positive acceptance on admitted integration.");
}
catch(InvalidOperationException ex) when(ex.Message==M01Factory.FrozenGate)
{
    Console.WriteLine("PASS ordinary EPB Model rejects source-open M01 at exact frozen execution boundary");
}
