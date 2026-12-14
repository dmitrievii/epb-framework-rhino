using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

if (args.Length != 1) { Console.Error.WriteLine("NativeSyntaxCheck <repository-root>"); return 2; }
var root=Path.GetFullPath(args[0]);
var files=Directory.GetFiles(Path.Combine(root,"src"),"*.cs",SearchOption.AllDirectories)
    .Where(p=>!p.Replace('\\','/').Split('/').Any(s=>s is "bin" or "obj"))
    .OrderBy(p=>p,StringComparer.Ordinal).ToArray();
foreach (var mode in new[]{"native","stub"})
{
    var options=CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12)
        .WithPreprocessorSymbols(mode=="stub"?new[]{"GRASSHOPPER_STUBS"}:Array.Empty<string>());
    var errorCount=0;
    foreach (var file in files)
    {
        var tree=CSharpSyntaxTree.ParseText(File.ReadAllText(file),options,file);
        foreach (var d in tree.GetDiagnostics().Where(d=>d.Severity==DiagnosticSeverity.Error))
        { Console.Error.WriteLine($"[{mode}] {d}"); errorCount++; }
    }
    Console.WriteLine($"R7E {mode} source Roslyn parse: files={files.Length}, errors={errorCount}");
    if(errorCount>0)return 1;
}
return 0;
