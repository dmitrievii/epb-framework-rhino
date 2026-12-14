using System.Security.Cryptography;
using System.Text.Json;
var root=args.Length>0?Path.GetFullPath(args[0]):Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","..","..","..","..","validation","B8110_6_2_2025","execution"));
var manifest=Path.Combine(root,"execution-manifest.json"); if(!File.Exists(manifest)){Console.Error.WriteLine("Missing execution-manifest.json");return 2;}
using var doc=JsonDocument.Parse(File.ReadAllText(manifest)); var count=0;
foreach(var c in doc.RootElement.GetProperty("cases").EnumerateArray()) foreach(var s in c.GetProperty("scenarios").EnumerateArray()) {var p=Path.Combine(root,s.GetProperty("projectFile").GetString()!);if(!File.Exists(p)){Console.Error.WriteLine("Missing "+p);return 3;} using var pd=JsonDocument.Parse(File.ReadAllText(p)); if(pd.RootElement.TryGetProperty("expected",out _)){Console.Error.WriteLine("Oracle leakage in "+p);return 4;} count++;}
if(count!=38){Console.Error.WriteLine($"Expected 38 projects, got {count}");return 5;} Console.WriteLine("B 8110 validation case materialization verified: 38 projects, no expected/oracle subtree."); return 0;
