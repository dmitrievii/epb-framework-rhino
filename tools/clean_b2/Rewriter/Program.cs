using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text.Json;
using System.Text;
var root=args[0];var dir=Path.Combine(root,"tools/clean_b2");
Dictionary<string,string> Read(string n)=>JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(dir,n+".json")))!;
var props=Read("property-map");var locals=Read("local-map");var overlaps=new Dictionary<string,string>();var map=new Dictionary<string,string>(props);foreach(var x in locals)map.Add(x.Key,x.Value);foreach(var x in Read("type-map"))map.Add(x.Key,x.Value);
string Attr(string old,bool record=false)=>$"[{(record?"property: ":"")}global::System.Text.Json.Serialization.JsonPropertyName(\"{old}\"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName(\"{old}\")] ";
var results=new Dictionary<string,int>();var annotationCount=0;
foreach(var file in Directory.EnumerateFiles(root,"*.cs",SearchOption.AllDirectories)){
 var rel=Path.GetRelativePath(root,file).Replace('\\','/');if(rel.Split('/').Any(s=>s is "bin" or "obj" or "history" or "audit" or "runs")||rel.StartsWith("tools/clean_a/")||rel.StartsWith("tools/clean_b/")||rel.StartsWith("tools/clean_b2/"))continue;
 var raw=File.ReadAllText(file);var edits=new Dictionary<int,(int length,string text)>();var inserts=new Dictionary<int,string>();
 foreach(var symbols in new[]{new[]{"GRASSHOPPER_STUBS"},new[]{"MONOLITHIC_GHA"},Array.Empty<string>()}){
  var tree=CSharpSyntaxTree.ParseText(raw,new CSharpParseOptions(LanguageVersion.CSharp12,preprocessorSymbols:symbols));var ast=tree.GetRoot();
  foreach(var t in ast.DescendantTokens(descendIntoTrivia:true)){
   if(!t.IsKind(SyntaxKind.IdentifierToken)||!map.TryGetValue(t.ValueText,out var name))continue;
   if(t.Parent is IdentifierNameSyntax id && id.Parent is NameEqualsSyntax eq && eq.Parent is AnonymousObjectMemberDeclaratorSyntax)continue;
   edits[t.SpanStart]=(t.Span.Length,(t.Text.StartsWith("@")?"@":"")+name);
  }
  foreach(var p in ast.DescendantNodes().OfType<PropertyDeclarationSyntax>()){
   var old=p.Identifier.ValueText;
   if(!props.ContainsKey(old)) {if(!rel.EndsWith("/EawContractValues.cs")||!overlaps.TryGetValue(old,out var orig))continue;old=orig;}
   if(p.AttributeLists.ToString().Contains("JsonPropertyName"))throw new Exception("Existing JSON attribute: "+rel+" "+old);
   inserts[p.SpanStart]=Attr(old);
  }
  foreach(var p in ast.DescendantNodes().OfType<ParameterSyntax>())if(p.Parent?.Parent is RecordDeclarationSyntax&&props.ContainsKey(p.Identifier.ValueText))inserts[p.SpanStart]=Attr(p.Identifier.ValueText,true);
  foreach(var a in ast.DescendantNodes().OfType<AnonymousObjectMemberDeclaratorSyntax>())if(a.NameEquals==null){var id=a.Expression switch {IdentifierNameSyntax n=>n.Identifier.ValueText,MemberAccessExpressionSyntax m=>m.Name.Identifier.ValueText,_=>null};if(id!=null&&map.ContainsKey(id))inserts[a.Expression.SpanStart]=id+" = ";}
 }
 if(edits.Count==0&&inserts.Count==0)continue;var sb=new StringBuilder(raw);foreach(var offset in edits.Keys.Concat(inserts.Keys).Distinct().OrderByDescending(x=>x)){if(edits.TryGetValue(offset,out var e))sb.Remove(offset,e.length).Insert(offset,e.text);if(inserts.TryGetValue(offset,out var s))sb.Insert(offset,s);}
 var bytes=File.ReadAllBytes(file);File.WriteAllText(file,sb.ToString(),new UTF8Encoding(bytes.AsSpan().StartsWith(new byte[]{239,187,191})));results[rel]=edits.Count+inserts.Count;annotationCount+=inserts.Values.Count(x=>x.StartsWith("["));
}
File.WriteAllText(args[1],JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"{results.Count} files / {results.Values.Sum()} edits / {annotationCount} property annotations");
