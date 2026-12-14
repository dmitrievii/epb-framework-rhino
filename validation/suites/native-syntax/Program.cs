using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
foreach(var f in args){var errors=CSharpSyntaxTree.ParseText(File.ReadAllText(f),new CSharpParseOptions(LanguageVersion.CSharp12),f).GetDiagnostics().Where(x=>x.Severity==DiagnosticSeverity.Error).ToArray();if(errors.Length!=0)throw new Exception(string.Join("\n",errors.Select(x=>x.ToString())));Console.WriteLine("PASS native-branch syntax "+f);}
