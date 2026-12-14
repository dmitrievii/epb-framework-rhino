using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

// Syntax-aware exact identifier rewriting. Never rewrites strings, comments, diagnostic IDs or serialized keys.
// Symbol declarations are pre-qualified by the audited migration plan; any ambiguity fails before applying.
if(args.Length != 3)
    throw new ArgumentException("usage: RoslynSymbolRewrite <source_root> <rename_plan.json> <report.json>");
var root=Path.GetFullPath(args[0]);
var plan=JsonSerializer.Deserialize<List<SymbolSpec>>(File.ReadAllText(args[1]),
    new JsonSerializerOptions{PropertyNameCaseInsensitive=true}) ?? throw new InvalidOperationException("Empty plan");
var replacements=plan.ToDictionary(p=>p.OldName,p=>p.NewName,StringComparer.Ordinal);
if(replacements.Count!=plan.Count||replacements.Values.Distinct(StringComparer.Ordinal).Count()!=plan.Count)
    throw new InvalidOperationException("Ambiguous symbol mapping");
foreach(var s in plan)
{
    if(!File.Exists(Path.Combine(root,s.DeclaringFile)))throw new FileNotFoundException(s.DeclaringFile);
    if(string.Equals(s.OldName,s.NewName,StringComparison.Ordinal))throw new InvalidOperationException("No-op rename "+s.OldName);
    if(!char.IsLetter(s.NewName[0])) throw new InvalidOperationException("Invalid name "+s.NewName);
}
var inputs=Directory.GetFiles(Path.Combine(root,"src"),"*.cs",SearchOption.AllDirectories)
    .Where(f=>!f.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar)&&
              !f.Contains(Path.DirectorySeparatorChar+"bin"+Path.DirectorySeparatorChar))
    .OrderBy(x=>x,StringComparer.Ordinal).ToList();
var changed=new List<object>();
var counts=replacements.Keys.ToDictionary(k=>k,_=>0,StringComparer.Ordinal);
foreach(var file in inputs)
{
    var original=File.ReadAllText(file);
    var syntax=CSharpSyntaxTree.ParseText(original).GetRoot();
    var tokens=syntax.DescendantTokens().Where(t=>t.IsKind(SyntaxKind.IdentifierToken)
        && replacements.ContainsKey(t.ValueText)).ToList();
    if(tokens.Count==0)continue;
    var updated=syntax.ReplaceTokens(tokens,(oldToken,_)=>
        SyntaxFactory.Identifier(oldToken.LeadingTrivia,replacements[oldToken.ValueText],oldToken.TrailingTrivia)).ToFullString();
    foreach(var token in tokens)counts[token.ValueText]++;
    File.WriteAllText(file,updated,new System.Text.UTF8Encoding(false));
    changed.Add(new {file=Path.GetRelativePath(root,file).Replace('\\','/'),count=tokens.Count});
}
foreach(var s in plan)
    if(counts[s.OldName] < 2)throw new InvalidOperationException("Unexpectedly few references "+s.OldName+" "+counts[s.OldName]);
File.WriteAllText(args[2],JsonSerializer.Serialize(new {changed,counts},new JsonSerializerOptions{WriteIndented=true})+"\n");
Console.WriteLine($"WP23 R4 token-safe rewrite: {changed.Count} source files, {counts.Values.Sum()} identifiers");
record SymbolSpec(string OldName,string NewName,string DeclaringFile,string? Namespace);
