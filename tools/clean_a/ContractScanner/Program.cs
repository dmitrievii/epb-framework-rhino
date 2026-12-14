using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

if(args.Length < 2){Console.Error.WriteLine("ContractScanner <repo_root> <out.json>"); return 2;}
var root=Path.GetFullPath(args[0]);var output=Path.GetFullPath(args[1]);
var files=Directory.GetFiles(Path.Combine(root,"src"),"*.cs",SearchOption.AllDirectories)
 .Where(p=>!p.Replace('\\','/').Split('/').Any(s=>s=="bin"||s=="obj"))
 .OrderBy(p=>p,StringComparer.Ordinal).ToArray();
var api=new List<object>();var gh=new List<object>();var serial=new List<object>();var errors=new List<object>();var types=new List<object>();
var typeNames=new HashSet<string>(StringComparer.Ordinal);
var identifiers=new List<object>();var anchors=new List<object>();var directives=new List<object>();
var historical=new Regex(@"(?:Ref\d|R\d+H\d|Stage(?:\d+|[A-Z](?=[A-Z]|\d|$))|Phase\d|WP\d|HF\d|Hotfix\d|Repair\d)",RegexOptions.CultureInvariant);
var lowerPrefix=new Regex(@"^(?:ref\d|r\d+h\d|stage\d|stage[a-z](?=[A-Z0-9])|phase\d|wp\d|hf\d|hotfix\d|repair\d)",RegexOptions.CultureInvariant);
static string TokenRole(SyntaxToken t)=>t.Parent switch{
 BaseTypeDeclarationSyntax b when b.Identifier==t=>"type_declaration",
 DelegateDeclarationSyntax d when d.Identifier==t=>"delegate_declaration",
 MethodDeclarationSyntax m when m.Identifier==t=>"method_declaration",
 PropertyDeclarationSyntax p when p.Identifier==t=>"property_declaration",
 VariableDeclaratorSyntax v when v.Identifier==t=>"variable_declaration",
 ParameterSyntax p when p.Identifier==t=>"parameter_declaration",
 EnumMemberDeclarationSyntax e when e.Identifier==t=>"enum_member_declaration",
 EventDeclarationSyntax e when e.Identifier==t=>"event_declaration",
 LocalFunctionStatementSyntax l when l.Identifier==t=>"local_function_declaration",
 ConstructorDeclarationSyntax c when c.Identifier==t=>"constructor_declaration",
 _=>"reference_or_other"};
static string Rel(string root,string p)=>Path.GetRelativePath(root,p).Replace('\\','/');
static int Line(SyntaxNode n)=>n.GetLocation().GetLineSpan().StartLinePosition.Line+1;
static string IdType(BaseTypeDeclarationSyntax t){
 var ns=t.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n=>n.Name.ToString());
 var parents=t.Ancestors().OfType<TypeDeclarationSyntax>().Reverse().Select(n=>n.Identifier.ValueText);
 return string.Join(".",ns.Concat(parents).Append(t.Identifier.ValueText));
}
static bool IsVisible(SyntaxTokenList modifiers)=>modifiers.Any(m=>m.IsKind(SyntaxKind.PublicKeyword)||m.IsKind(SyntaxKind.ProtectedKeyword));
static string FirstLiteral(ExpressionSyntax? n)=>n?.DescendantNodesAndSelf().OfType<LiteralExpressionSyntax>().FirstOrDefault(x=>x.IsKind(SyntaxKind.StringLiteralExpression))?.Token.ValueText??"";
static string ParentType(SyntaxNode n)=>n.Ancestors().OfType<BaseTypeDeclarationSyntax>().Select(IdType).FirstOrDefault()??"";
static string ArgAt(SeparatedSyntaxList<ArgumentSyntax> args,int i)=>i<args.Count?args[i].Expression.ToString():"";
static string LitArg(SeparatedSyntaxList<ArgumentSyntax> args,int i)=>i<args.Count?FirstLiteral(args[i].Expression):"";
static string Normalize(string str)=>Regex.Replace(str,@"\s+"," ").Trim();
foreach(var file in files){
 var rel=Rel(root,file);var raw=File.ReadAllText(file);var parsed=CSharpSyntaxTree.ParseText(raw,new CSharpParseOptions(LanguageVersion.CSharp12, preprocessorSymbols: args.Skip(2)));
 var cu=parsed.GetCompilationUnitRoot();
 foreach(var token in cu.DescendantTokens()){
  var text=token.ValueText;
  if(token.IsKind(SyntaxKind.IdentifierToken)&&(historical.IsMatch(text)||lowerPrefix.IsMatch(text))) {
   var span=token.GetLocation().GetLineSpan().StartLinePosition;
   identifiers.Add(new{name=text,file=rel,line=span.Line+1,column=span.Character+1,offset=token.SpanStart,owner=ParentType(token.Parent!),role=TokenRole(token)});
  }
  if((token.IsKind(SyntaxKind.StringLiteralToken)||token.IsKind(SyntaxKind.InterpolatedStringTextToken)||token.IsKind(SyntaxKind.SingleLineRawStringLiteralToken)||token.IsKind(SyntaxKind.MultiLineRawStringLiteralToken))&&Regex.IsMatch(text,@"(?:REF\d|STAGE[0-9A-Z_]|PHASE[0-9]|WP\d|HF\d|R\d+H\d|HOTFIX\d)",RegexOptions.IgnoreCase)){
   var span=token.GetLocation().GetLineSpan().StartLinePosition;
   anchors.Add(new{kind="historical_literal",file=rel,line=span.Line+1,column=span.Character+1,owner=ParentType(token.Parent!),text});
  }
 }
 foreach(var n in cu.DescendantNodes().Where(n=>n is TypeOfExpressionSyntax || (n is InvocationExpressionSyntax inv && (inv.Expression is IdentifierNameSyntax id && id.Identifier.ValueText=="nameof" || inv.Expression is MemberAccessExpressionSyntax ma && new[]{"GetType","GetMethod","GetProperty","GetField","GetConstructor","GetCustomAttribute","GetManifestResourceStream","GetManifestResourceNames","CreateInstance","Load","LoadFrom","LoadFile"}.Contains(ma.Name.Identifier.ValueText))))){
  var span=n.GetLocation().GetLineSpan().StartLinePosition; anchors.Add(new{kind="nameof_typeof_reflection_or_resource",file=rel,line=span.Line+1,column=span.Character+1,owner=ParentType(n),text=Normalize(n.ToString())});
 }
 foreach(var d in cu.DescendantTrivia(descendIntoTrivia:true).Where(t=>t.IsDirective))directives.Add(new{file=rel,line=d.GetLocation().GetLineSpan().StartLinePosition.Line+1,text=d.ToString()});
 foreach(var d in cu.DescendantNodes().OfType<DelegateDeclarationSyntax>()){
  var ns=d.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n=>n.Name.ToString());
  var parents=d.Ancestors().OfType<TypeDeclarationSyntax>().Reverse().Select(n=>n.Identifier.ValueText);
  var id=string.Join(".",ns.Concat(parents).Append(d.Identifier.ValueText));
  types.Add(new{id,name=d.Identifier.ValueText,file=rel,line=Line(d),kind="DelegateDeclaration",modifiers=d.Modifiers.ToString(),bases=Array.Empty<string>(),nested=d.Ancestors().OfType<BaseTypeDeclarationSyntax>().Any(),arity=d.TypeParameterList?.Parameters.Count??0});
 }
 foreach(var d in parsed.GetDiagnostics().Where(x=>x.Severity==DiagnosticSeverity.Error).Take(10))errors.Add(new{file=rel,line=d.Location.GetLineSpan().StartLinePosition.Line+1,kind="syntax",message=d.GetMessage()});
 foreach(var t in cu.DescendantNodes().OfType<BaseTypeDeclarationSyntax>()){
  var id=IdType(t);typeNames.Add(id);
  var modifiers=t.Modifiers.ToString();
  var baseTypes=(t as TypeDeclarationSyntax)?.BaseList?.Types.Select(x=>x.Type.ToString()).ToArray()??Array.Empty<string>();
  var nested=t.Ancestors().OfType<BaseTypeDeclarationSyntax>().Any();
  types.Add(new{id,name=t.Identifier.ValueText,file=rel,line=Line(t),kind=t.Kind().ToString(),modifiers,bases=baseTypes,nested,arity=(t as TypeDeclarationSyntax)?.TypeParameterList?.Parameters.Count??0});
  if(IsVisible(t.Modifiers))api.Add(new{id,owner=id,kind="type",signature=Normalize(t switch{TypeDeclarationSyntax td=>td.Keyword+" "+td.Identifier+td.TypeParameterList+" "+(td.BaseList?.ToString()??""),EnumDeclarationSyntax ed=>"enum "+ed.Identifier, _=>t.Kind()+" "+t.Identifier}),file=rel,line=Line(t)});
  if(t is EnumDeclarationSyntax ee && IsVisible(ee.Modifiers)){
   foreach(var em in ee.Members){
    var sig=Normalize(em.Identifier.ValueText+(em.EqualsValue==null?"":" "+em.EqualsValue.ToString()));
    api.Add(new{id=id+"::enum_member:"+sig,owner=id,kind="enum_member",signature=sig,file=rel,line=Line(em)});
   }
  }
  if(t is not TypeDeclarationSyntax td2)continue;
  foreach(var member in td2.Members){
   if(member is not MemberDeclarationSyntax md)continue;
   SyntaxTokenList mods=member switch{
      BaseMethodDeclarationSyntax bm=>bm.Modifiers,PropertyDeclarationSyntax p=>p.Modifiers,
      FieldDeclarationSyntax f=>f.Modifiers,EventFieldDeclarationSyntax ef=>ef.Modifiers,
      EventDeclarationSyntax ev=>ev.Modifiers,BaseTypeDeclarationSyntax bt=>bt.Modifiers,
      IndexerDeclarationSyntax ind=>ind.Modifiers,DelegateDeclarationSyntax dl=>dl.Modifiers,_=>default};
   if(!IsVisible(mods))continue;
   string? signature=null;string kind="";
   switch(member){
    case MethodDeclarationSyntax m:kind="method";signature=$"{m.Modifiers} {m.ReturnType} {m.Identifier}{m.TypeParameterList}{m.ParameterList}{m.ConstraintClauses}";break;
    case ConstructorDeclarationSyntax c:kind="constructor";signature=$"{c.Modifiers} {c.Identifier}{c.ParameterList}";break;
    case PropertyDeclarationSyntax p:kind="property";signature=$"{p.Modifiers} {p.Type} {p.Identifier} {{ {string.Join(";",p.AccessorList?.Accessors.Select(a=>a.Modifiers+" "+a.Keyword)??Array.Empty<string>())} }}";break;
    case FieldDeclarationSyntax f:kind="field";signature=$"{f.Modifiers} {f.Declaration}";break;
    case EventDeclarationSyntax e:kind="event";signature=$"{e.Modifiers} event {e.Type} {e.Identifier}";break;
    case EventFieldDeclarationSyntax ef:kind="event_field";signature=$"{ef.Modifiers} {ef.Declaration}";break;
    case IndexerDeclarationSyntax ix:kind="indexer";signature=$"{ix.Modifiers} {ix.Type} this{ix.ParameterList}";break;
    case DelegateDeclarationSyntax dl:kind="delegate";signature=$"{dl.Modifiers} {dl.ReturnType} {dl.Identifier}{dl.ParameterList}";break;
   }
   if(signature!=null)api.Add(new{id=$"{id}::{kind}:{Normalize(signature)}",owner=id,kind,signature=Normalize(signature),file=rel,line=Line(member)});
  }
  if(t is RecordDeclarationSyntax rec&&rec.ParameterList !=null)api.Add(new{id=id+"::.ctor(record)",owner=id,kind="record_primary_constructor",signature=Normalize(rec.ParameterList.ToString()),file=rel,line=Line(rec)});
 }
 foreach(var prop in cu.DescendantNodes().OfType<PropertyDeclarationSyntax>().Where(p=>p.Identifier.ValueText=="ComponentGuid")){
  var owner=ParentType(prop);var expr=prop.ExpressionBody?.Expression??prop.Initializer?.Value??prop.AccessorList?.DescendantNodes().OfType<ReturnStatementSyntax>().FirstOrDefault()?.Expression;
  var literal=FirstLiteral(expr);var guid=Guid.TryParse(literal,out var g)?g.ToString("D").ToUpperInvariant():"";
  var cls=prop.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();
  string[] bases=cls?.BaseList?.Types.Select(x=>x.Type.ToString()).ToArray()??Array.Empty<string>();
  var ports=new List<object>();var passthrough=new List<object>();var methodBodies=new List<object>();
  foreach(var method in cls?.Members.OfType<MethodDeclarationSyntax>().Where(x=>x.Identifier.ValueText is "RegisterInputParams" or "RegisterOutputParams")??Enumerable.Empty<MethodDeclarationSyntax>()){
   var direction=method.Identifier.ValueText=="RegisterInputParams"?"input":"output";int index=0;
   methodBodies.Add(new{direction,source=Normalize((method.Body?.ToString()??method.ExpressionBody?.ToString()??""))});
   foreach(var call in method.DescendantNodes().OfType<InvocationExpressionSyntax>()){
    if(call.Expression is not MemberAccessExpressionSyntax ma)continue;
    var name=ma.Name.Identifier.ValueText;
    if(!name.StartsWith("Add",StringComparison.Ordinal)||!name.EndsWith("Parameter",StringComparison.Ordinal))continue;
    var a=call.ArgumentList.Arguments;
    var access=a.Select((x,i)=>(value:x.Expression.ToString(),i)).FirstOrDefault(x=>x.value.Contains("GH_ParamAccess.")).value??"";
    ports.Add(new{direction,index=index++,register=name,name=LitArg(a,0),nickname=LitArg(a,1),description=LitArg(a,2),access,arguments=Normalize(call.ArgumentList.ToString()),file=rel,line=Line(call)});
   }
   foreach(var call in method.DescendantNodes().OfType<InvocationExpressionSyntax>()){
    if(call.Expression is MemberAccessExpressionSyntax ma && ma.Name.Identifier.ValueText.EndsWith("Parameter",StringComparison.Ordinal)&&!ma.Name.Identifier.ValueText.StartsWith("Add",StringComparison.Ordinal))continue;
   }
   if(method.ExpressionBody!=null && ports.Count==0)passthrough.Add(new{direction,source=Normalize(method.ExpressionBody.ToString())});
   if(method.Body!=null && ports.Count==0)passthrough.Add(new{direction,source=Normalize(method.Body.ToString()).Substring(0,Math.Min(350,Normalize(method.Body.ToString()).Length))});
  }
  gh.Add(new{owner,file=rel,line=Line(prop),guid,guid_source=Normalize(expr?.ToString()??""),resolution=guid.Length==0?"UNRESOLVED":"LITERAL",base_types=bases,ports=ports.ToArray(),registration_bodies=methodBodies.ToArray(),unresolved_port_registrations=passthrough.ToArray(),port_count=ports.Count});
 }
 foreach(var call in cu.DescendantNodes().OfType<InvocationExpressionSyntax>()){
  if(call.Expression is not MemberAccessExpressionSyntax ma)continue;
  var method=ma.Name.Identifier.ValueText;
  var recv=ma.Expression.ToString();
  var looksLikeGhPersistence=(recv.Contains("writer",StringComparison.OrdinalIgnoreCase)||recv.Contains("reader",StringComparison.OrdinalIgnoreCase)) && (method.StartsWith("Set")||method.StartsWith("Get")||method=="ItemExists"||method=="CreateChunk"||method=="FindChunk");
  var looksLikeSerializer=method is "Serialize" or "Deserialize" or "SerializeToUtf8Bytes" or "DeserializeAsync";
  if(!looksLikeGhPersistence&&!looksLikeSerializer)continue;
  var arguments=call.ArgumentList.Arguments;var key=LitArg(arguments,0);var expr=ArgAt(arguments,0);
  serial.Add(new{owner=ParentType(call),file=rel,line=Line(call),method,receiver=recv,key_literal=key,expression=Normalize(expr),key_kind=key.Length!=0?"literal":(looksLikeGhPersistence?"dynamic_or_indirect":"not_applicable"),category=looksLikeGhPersistence?"GH_persistence":"JSON_call"});
 }
 foreach(var attr in cu.DescendantNodes().OfType<AttributeSyntax>()){
  var name=attr.Name.ToString();if(!Regex.IsMatch(name,"Json(PropertyName|Constructor|Ignore)|Data(Member|Contract)|Xml(Element|Attribute|Type|Root)|Serializable|EnumMember|JsonConverter",RegexOptions.IgnoreCase))continue;
  serial.Add(new{owner=ParentType(attr),file=rel,line=Line(attr),method="attribute",receiver=name,key_literal=FirstLiteral(attr.ArgumentList?.Arguments.FirstOrDefault()?.Expression),expression=Normalize(attr.ArgumentList?.ToString()??""),key_kind="attribute",category="serialization_attribute"});
 }
}
api=api.OrderBy(x=>JsonSerializer.Serialize(x),StringComparer.Ordinal).ToList();
gh=gh.OrderBy(x=>JsonSerializer.Serialize(x),StringComparer.Ordinal).ToList();
serial=serial.OrderBy(x=>JsonSerializer.Serialize(x),StringComparer.Ordinal).ToList();
var result=new{schema="clean-a-contract-scanner-v1",defines=args.Skip(2).ToArray(),scope="src/**/*.cs",source_count=files.Length,type_count=types.Count,public_api_count=api.Count,gh_guid_declarations=gh.Count,serialization_calls=serial.Count,parse_errors=errors.Count,types,api,gh,serialization=serial,identifiers,anchors,directives,errors,limitations=new[]{"Syntax-only Roslyn scan; dynamically computed GUID/port registrations are unresolved.","Public API entries are declarations, not binary compatibility guarantees; explicit interface/implicit inherited members and cross-assembly metadata require additional verification.","JSON call detection includes serialization sites, not full JSON shape; DTO field names are separately inventoried as public API.","Source locations reference frozen files and cannot substitute live Rhino saved-gh compatibility tests."}};
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
File.WriteAllText(output,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=false}));
Console.WriteLine($"files={files.Length} types={types.Count} public_api={api.Count} gh_guid_declarations={gh.Count} serialization_calls={serial.Count} parse_errors={errors.Count}");
return errors.Count>0?1:0;
