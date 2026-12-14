using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text;
var root=args[0];var map=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(args[1]))!;
var apply=args.Length>3 && args[3]=="--apply";
var historical=new Regex(@"(?:Ref\d|R\d+H\d|R7[A-H]|Stage(?:\d+|[A-Z](?=[A-Z]|\d|$))|Phase\d|WP\d|Wp\d|HF\d|Hotfix\d|Repair\d)|^(?:ref\d|r\d+h\d|stage\d|stage[a-z](?=[A-Z0-9])|phase\d|wp\d|hf\d|hotfix\d|repair\d)",RegexOptions.CultureInvariant);
var results=new List<object>();var changed=0;
foreach(var file in Directory.EnumerateFiles(Path.Combine(root,"src"),"*.cs",SearchOption.AllDirectories)){
 var rel=Path.GetRelativePath(root,file).Replace('\\','/');if(rel.Split('/').Any(s=>s is "bin" or "obj"))continue;
 var raw=File.ReadAllText(file);var edits=new Dictionary<int,(int length,string text)>();var seen=new HashSet<int>();
 foreach(var symbols in new[]{new[]{"GRASSHOPPER_STUBS"},new[]{"MONOLITHIC_GHA"},Array.Empty<string>()}){
  var tree=CSharpSyntaxTree.ParseText(raw,new CSharpParseOptions(LanguageVersion.CSharp12,preprocessorSymbols:symbols));
  foreach(var t in tree.GetRoot().DescendantTokens()){
   if(!t.IsKind(SyntaxKind.IdentifierToken)||!historical.IsMatch(t.ValueText)||!seen.Add(t.SpanStart))continue;
   bool label=t.Parent is IdentifierNameSyntax id && id.Parent is NameEqualsSyntax eq && eq.Parent is AnonymousObjectMemberDeclaratorSyntax;
   bool inFingerprint=label && t.Parent!.Ancestors().OfType<InvocationExpressionSyntax>().Any(i=>i.Expression.ToString() is "EawFingerprint.Of" or "EawFingerprint.OfStreaming" or "EawFingerprint.Short");
   var line=t.GetLocation().GetLineSpan().StartLinePosition.Line+1;
   results.Add(new{name=t.ValueText,file=rel,line,label,inFingerprint,syntax=t.Parent?.Kind().ToString(),mapped=map.ContainsKey(t.ValueText)});
   if(apply && map.TryGetValue(t.ValueText,out var name)){
    if(!inFingerprint)throw new InvalidOperationException($"Refusing non-fingerprint label {t.ValueText} at {rel}:{line}");
    edits[t.SpanStart]=(t.Span.Length,name);
   }
  }
 }
 if(edits.Count==0)continue;var sb=new StringBuilder(raw);foreach(var (offset,e) in edits.OrderByDescending(x=>x.Key))sb.Remove(offset,e.length).Insert(offset,e.text);
 var bytes=File.ReadAllBytes(file);File.WriteAllText(file,sb.ToString(),new UTF8Encoding(bytes.AsSpan().StartsWith(new byte[]{239,187,191})));changed+=edits.Count;
}
File.WriteAllText(args[2],JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"{results.Count} historical token occurrences, {changed} edited");
