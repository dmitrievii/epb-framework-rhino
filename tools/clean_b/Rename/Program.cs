using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Text.Json;
using System.Text;
var root=args[0];var map=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(args[1]))!;
var results=new Dictionary<string,int>();
foreach(var file in Directory.EnumerateFiles(root,"*.cs",SearchOption.AllDirectories)){
 var rel=Path.GetRelativePath(root,file).Replace('\\','/');if(rel.Split('/').Any(s=>s is "bin" or "obj" or "history" or "audit" or "runs")||rel.StartsWith("tools/clean_a/")||rel.StartsWith("tools/clean_b/"))continue;
 var raw=File.ReadAllText(file);var edits=new Dictionary<int,(int length,string text)>();
 foreach(var symbols in new[]{new[]{"GRASSHOPPER_STUBS"},new[]{"MONOLITHIC_GHA"},Array.Empty<string>()}){
  var tree=CSharpSyntaxTree.ParseText(raw,new CSharpParseOptions(LanguageVersion.CSharp12,preprocessorSymbols:symbols));
  foreach(var t in tree.GetRoot().DescendantTokens(descendIntoTrivia:true)){
   if(t.IsKind(SyntaxKind.IdentifierToken)&&map.TryGetValue(t.ValueText,out var name))edits[t.SpanStart]=(t.Span.Length,(t.Text.StartsWith("@")?"@":"")+name);
  }
 }
 if(edits.Count==0)continue;var sb=new StringBuilder(raw);foreach(var (offset,e) in edits.OrderByDescending(x=>x.Key))sb.Remove(offset,e.length).Insert(offset,e.text);
 var bytes=File.ReadAllBytes(file);File.WriteAllText(file,sb.ToString(),new UTF8Encoding(bytes.AsSpan().StartsWith(new byte[]{239,187,191})));results[rel]=edits.Count;
}
File.WriteAllText(args[2],JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"{results.Count} files / {results.Values.Sum()} token edits");
