using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

if (args.Length < 2) { Console.Error.WriteLine("Usage: RoslynExtractor <repository_root> <output.json>"); return 2; }
string root = Path.GetFullPath(args[0]);
string output = Path.GetFullPath(args[1]);
var files = Directory.GetFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
 .OrderBy(x => x, StringComparer.Ordinal).ToArray();
var defs = new List<TypeDef>();
var trees = new Dictionary<string, CompilationUnitSyntax>();
var warnings = new List<string>();
static string Rel(string root, string filename) => Path.GetRelativePath(root, filename).Replace('\\','/');
foreach (var file in files) {
  try {
    var syntaxTree = CSharpSyntaxTree.ParseText(File.ReadAllText(file));
    var unit = syntaxTree.GetCompilationUnitRoot();
    string relative = Rel(root,file);
    trees[relative] = unit;
    foreach (var t in unit.DescendantNodes().OfType<BaseTypeDeclarationSyntax>()) {
      var ns = t.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString() ?? "";
      var parents = t.Ancestors().OfType<TypeDeclarationSyntax>().Reverse().Select(x=>x.Identifier.ValueText);
      var name = string.Join(".", parents.Append(t.Identifier.ValueText));
      string fullname = string.IsNullOrEmpty(ns) ? name : ns + "." + name;
      int line = t.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
      defs.Add(new TypeDef(fullname, t.Identifier.ValueText, t.Kind().ToString(), relative, line, t is TypeDeclarationSyntax td ? td.Modifiers.Any(SyntaxKind.StaticKeyword) : false));
    }
  } catch (Exception e) { warnings.Add(Rel(root,file)+": "+e.Message); }
}
var byName=defs.GroupBy(t=>t.Name, StringComparer.Ordinal).ToDictionary(x=>x.Key,x=>x.OrderBy(y=>y.Id,StringComparer.Ordinal).ToList(),StringComparer.Ordinal);
var entries=new List<Call>();
var methods=new List<Method>();
var contracts=new List<Contract>();
var unresolvedCounts=new Dictionary<string,int>(StringComparer.Ordinal);
string SourceType(SyntaxNode n, string path) {
 var td = n.AncestorsAndSelf().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault();
 if (td is null) return "";
 return defs.FirstOrDefault(d=>d.File==path && d.Line==td.GetLocation().GetLineSpan().StartLinePosition.Line+1)?.Id ?? "";
}
static string MethodName(SyntaxNode n) {
 var method = n.Ancestors().OfType<BaseMethodDeclarationSyntax>().FirstOrDefault();
 if (method is MethodDeclarationSyntax md) return md.Identifier.ValueText;
 if (method is ConstructorDeclarationSyntax ct) return ct.Identifier.ValueText+".ctor";
 var acc = n.Ancestors().OfType<AccessorDeclarationSyntax>().FirstOrDefault();
 if (acc != null) return acc.Kind().ToString();
 return "";
}
foreach (var kv in trees) {
  string file = kv.Key;
  var unit = kv.Value;
  foreach (var meth in unit.DescendantNodes().OfType<MethodDeclarationSyntax>()) {
   var declaring=SourceType(meth,file);
   if (declaring.Length==0) continue;
   int line=meth.GetLocation().GetLineSpan().StartLinePosition.Line+1;
   methods.Add(new Method(declaring,meth.Identifier.ValueText,file,line,meth.ParameterList.Parameters.Count));
  }
  foreach (var type in unit.DescendantNodes().OfType<TypeDeclarationSyntax>()) {
   string declaring=SourceType(type,file);
   if (declaring.Length==0) continue;
   foreach (var pr in type.Members.OfType<PropertyDeclarationSyntax>()) {
    contracts.Add(new Contract(declaring,pr.Identifier.ValueText,pr.Type.ToString(),file,pr.GetLocation().GetLineSpan().StartLinePosition.Line+1,"property"));
   }
   foreach (var method in type.Members.OfType<MethodDeclarationSyntax>()) {
    foreach (var par in method.ParameterList.Parameters) {
     contracts.Add(new Contract(declaring+"."+method.Identifier.ValueText,par.Identifier.ValueText,par.Type?.ToString()??"?",file,par.GetLocation().GetLineSpan().StartLinePosition.Line+1,"parameter"));
    }
    contracts.Add(new Contract(declaring+"."+method.Identifier.ValueText,"return",method.ReturnType.ToString(),file,method.GetLocation().GetLineSpan().StartLinePosition.Line+1,"return"));
   }
  }
  foreach (var call in unit.DescendantNodes().OfType<InvocationExpressionSyntax>()) {
    var parent=SourceType(call,file); if(parent.Length==0) continue;
    string? qualifier=null,callee;
    if(call.Expression is MemberAccessExpressionSyntax ma){
      qualifier=ma.Expression.ToString();callee=ma.Name.Identifier.ValueText;
    } else if(call.Expression is IdentifierNameSyntax id){callee=id.Identifier.ValueText;}
    else if(call.Expression is MemberBindingExpressionSyntax mb){callee=mb.Name.Identifier.ValueText;}
    else continue;
    string? target=null; string confidence="unresolved_receiver";
    if(qualifier==null || qualifier=="this" || qualifier=="base") { target=parent;confidence="local_syntax"; }
    else {
      var tail=qualifier.Split('.').Last();
      if(byName.TryGetValue(tail,out var matches)) {
        if(matches.Count==1) {target=matches[0].Id;confidence="unique_type_qualifier";}
        else { confidence="ambiguous_type_qualifier";}
      } else if(qualifier=="_inner" || qualifier=="inner") { confidence="instance_receiver_unresolved"; }
    }
    int line=call.GetLocation().GetLineSpan().StartLinePosition.Line+1;
    if(target != null) entries.Add(new Call(parent,MethodName(call),target,callee,qualifier??"",file,line,confidence));
    else if(qualifier is not null && (qualifier.Contains("Stage") || qualifier.Contains("Iso") || qualifier.Contains("WP21") || qualifier.Contains("H505"))) {
      // make candidate calls inspectable without falsely connecting nodes
      entries.Add(new Call(parent,MethodName(call),"",callee,qualifier,file,line,confidence));
    }
    else {
      unresolvedCounts[confidence]=unresolvedCounts.GetValueOrDefault(confidence)+1;
    }
  }
}
entries=entries.OrderBy(x=>x.File,StringComparer.Ordinal).ThenBy(x=>x.Line).ThenBy(x=>x.Target,StringComparer.Ordinal).ToList();
methods=methods.OrderBy(x=>x.File,StringComparer.Ordinal).ThenBy(x=>x.Line).ToList();
contracts=contracts.OrderBy(x=>x.File,StringComparer.Ordinal).ThenBy(x=>x.Line).ThenBy(x=>x.Name,StringComparer.Ordinal).ToList();
var report=new { version="WP22-R1-Roslyn-syntax-v1", scope="src/**/*.cs", source_root=Path.GetFileName(root),
 file_count=files.Length, type_count=defs.Count, method_count=methods.Count, contract_surface_count=contracts.Count,
 type_qualified_call_count=entries.Count(x=>x.Confidence=="unique_type_qualifier"),
 caveat="Syntax-only: resolves unique explicit type receivers only. Not a semantic Roslyn compilation graph; instance receivers/virtual calls and overload binding unresolved. SCC of type calls is NOT physical solver SCC.",
 types=defs.OrderBy(x=>x.Id,StringComparer.Ordinal), methods, contracts, calls=entries,unresolved_counts=unresolvedCounts,warnings };
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
File.WriteAllText(output,JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=false}));
Console.WriteLine($"files={files.Length} types={defs.Count} methods={methods.Count} contracts={contracts.Count} calls={entries.Count} unresolved={unresolvedCounts.Values.Sum()} warnings={warnings.Count}");
return 0;
record TypeDef(string Id,string Name,string Kind,string File,int Line,bool IsStatic);
record Method(string DeclaringType,string Name,string File,int Line,int Arity);
record Contract(string DeclaringType,string Name,string Type,string File,int Line,string Kind);
record Call(string Caller,string CallerMethod,string Target,string CalleeMethod,string Qualifier,string File,int Line,string Confidence);
