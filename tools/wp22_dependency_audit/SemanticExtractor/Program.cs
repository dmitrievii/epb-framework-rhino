using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.CodeAnalysis.Operations;

if (args.Length != 3 || (args[2] != "managed" && args[2] != "native"))
{
    Console.Error.WriteLine("SemanticExtractor <repository> <output.json> managed|native");
    return 2;
}
MSBuildLocator.RegisterDefaults();
return await Audit.Run(args[0], args[1], args[2]);

static class Audit
{
    static readonly SymbolDisplayFormat Format = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMemberOptions(SymbolDisplayMemberOptions.IncludeContainingType |
            SymbolDisplayMemberOptions.IncludeParameters |
            SymbolDisplayMemberOptions.IncludeExplicitInterface |
            SymbolDisplayMemberOptions.IncludeType |
            SymbolDisplayMemberOptions.IncludeRef)
        .WithParameterOptions(SymbolDisplayParameterOptions.IncludeType |
            SymbolDisplayParameterOptions.IncludeParamsRefOut)
        .WithGenericsOptions(SymbolDisplayGenericsOptions.IncludeTypeParameters);

    static ISymbol Original(ISymbol symbol) =>
        symbol is IMethodSymbol m ? (m.ReducedFrom ?? m).OriginalDefinition : symbol.OriginalDefinition;
    static string Id(ISymbol symbol)
    {
        symbol = Original(symbol);
        return (symbol.ContainingAssembly?.Identity.Name ?? "<unknown>") + "::" +
            (symbol.GetDocumentationCommentId() ?? symbol.ToDisplayString(Format));
    }
    static string TypeId(ITypeSymbol symbol) => Id(symbol);
    static string? Owner(ISymbol? s) => s is INamedTypeSymbol n ? Id(n) :
        s?.ContainingType is { } t ? Id(t) : null;

    public static async Task<int> Run(string repository, string output, string mode)
    {
        var root = Path.GetFullPath(repository);
        var source = Path.Combine(root, "src");
        string Rel(string path) => Path.GetRelativePath(root, path).Replace('\\', '/');
        bool IsSource(string path) => Rel(path).StartsWith("src/", StringComparison.Ordinal)
            && !Rel(path).Split('/').Any(s => s is "obj" or "bin");
        var expected = Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(IsSource).Select(Rel).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var projectPaths = Directory.GetFiles(source, "*.csproj", SearchOption.AllDirectories)
            .Where(IsSource).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var messages = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var projects = new List<ProjectReport>();
        var types = new Dictionary<string, TypeRow>(StringComparer.Ordinal);
        var members = new Dictionary<string, MemberRow>(StringComparer.Ordinal);
        var edges = new HashSet<Edge>();
        var bodies = new HashSet<BodyFingerprint>();
        var conditionalDirectives = new HashSet<Declaration>();
        var unresolved = new HashSet<Unresolved>();
        var activeFiles = new HashSet<string>(StringComparer.Ordinal);
        var physicalDeclarations = new HashSet<string>(StringComparer.Ordinal);
        var options = new Dictionary<string, string> {
            ["Configuration"] = "Release",
            ["UseGrasshopperStubs"] = mode == "managed" ? "true" : "false",
            ["MonolithicGhaBuild"] = mode == "native" ? "true" : "false",
            ["EnableWindowsTargeting"] = "true"
        };
        using var workspace = MSBuildWorkspace.Create(options);
        workspace.LoadMetadataForReferencedProjects = false;
        workspace.WorkspaceFailed += (_, e) => messages.Enqueue(e.Diagnostic.Kind + ": " + e.Diagnostic.Message);

        foreach (var path in projectPaths)
        {
            if (mode == "managed" && Rel(path).Contains("BuildingCreator.Rhino/", StringComparison.Ordinal))
                continue;
            try
            {
                if (!workspace.CurrentSolution.Projects.Any(p =>
                        string.Equals(p.FilePath, path, StringComparison.OrdinalIgnoreCase)))
                    await workspace.OpenProjectAsync(path);
            }
            catch (Exception ex) { messages.Enqueue("Failure: " + Rel(path) + ": " + ex.Message); }
        }

        foreach (var project in workspace.CurrentSolution.Projects.OrderBy(p => p.FilePath, StringComparer.Ordinal))
        {
            if (project.FilePath is null || !IsSource(project.FilePath)) continue;
            var compilation = await project.GetCompilationAsync();
            if (compilation is null)
            {
                messages.Enqueue("Failure: No compilation: " + project.Name);
                continue;
            }
            var diagnostics = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error)
                .Select(d => d.ToString()).ToArray();
            var trees = compilation.SyntaxTrees.Where(t => !string.IsNullOrEmpty(t.FilePath) && IsSource(t.FilePath)).ToArray();
            projects.Add(new ProjectReport(Rel(project.FilePath), compilation.AssemblyName ?? project.Name,
                trees.Length, diagnostics));
            Console.WriteLine(mode + " " + project.Name + ": " + trees.Length + " files, " + diagnostics.Length + " errors");
            foreach (var diagnostic in diagnostics) Console.Error.WriteLine(diagnostic);
            foreach (var tree in trees)
            {
                var file = Rel(tree.FilePath);
                activeFiles.Add(file);
                var model = compilation.GetSemanticModel(tree);
                var syntax = await tree.GetRootAsync();
                int Line(SyntaxNode n) => n.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                foreach (var trivia in syntax.DescendantTrivia(descendIntoTrivia: true))
                    if (trivia.GetStructure() is IfDirectiveTriviaSyntax or ElifDirectiveTriviaSyntax)
                        conditionalDirectives.Add(new Declaration(file, trivia.GetLocation().GetLineSpan().StartLinePosition.Line + 1));
                foreach (var n in syntax.DescendantNodes().OfType<BaseMethodDeclarationSyntax>())
                {
                    if (model.GetDeclaredSymbol(n) is not IMethodSymbol method) continue;
                    SyntaxNode? body = (SyntaxNode?)n.Body ?? n.ExpressionBody;
                    if (body is null) continue;
                    var tokens = body.DescendantTokens().Select(t => t.RawKind + ":" + t.Text).ToArray();
                    if (tokens.Length < 20) continue;
                    var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(tokens))));
                    bodies.Add(new BodyFingerprint(Id(method), file, Line(n), tokens.Length, hash));
                }
                void Link(string from, ISymbol? target, string kind, int line, bool dispatch = false)
                {
                    if (target is null || target is ITypeSymbol { TypeKind: TypeKind.Error })
                        return;
                    edges.Add(new Edge(from, Id(target), Owner(target), kind, file, line, dispatch));
                }
                void TypeLink(string from, ITypeSymbol? type, string kind, int line)
                {
                    if (type is null || type.TypeKind == TypeKind.Error || type.TypeKind == TypeKind.TypeParameter) return;
                    if (type is IArrayTypeSymbol array) { TypeLink(from, array.ElementType, kind, line); return; }
                    if (type is IPointerTypeSymbol pointer) { TypeLink(from, pointer.PointedAtType, kind, line); return; }
                    Link(from, type, kind, line);
                    if (type is INamedTypeSymbol named)
                        foreach (var argument in named.TypeArguments)
                            if (!SymbolEqualityComparer.Default.Equals(type, argument))
                                TypeLink(from, argument, kind + ":argument", line);
                }

                foreach (var node in syntax.DescendantNodes().Where(n =>
                    n is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax))
                {
                    if (model.GetDeclaredSymbol(node) is not INamedTypeSymbol type)
                    {
                        unresolved.Add(new Unresolved(file, Line(node), "type-declaration", node.Kind().ToString(), ""));
                        continue;
                    }
                    var id = Id(type);
                    var line = Line(node);
                    var declaration = new Declaration(file, line);
                    physicalDeclarations.Add(file + ":" + line + ":" + type.ToDisplayString(Format));
                    if (!types.TryGetValue(id, out var row))
                    {
                        var depth = 0;
                        for (var b = type.BaseType; b is not null && b.SpecialType != SpecialType.System_Object; b = b.BaseType)
                            depth++;
                        row = new TypeRow(id, type.Name, type.ToDisplayString(Format), type.TypeKind.ToString(),
                            type.IsRecord, type.IsStatic, type.IsAbstract, type.IsSealed,
                            type.DeclaredAccessibility.ToString(), type.BaseType is null ? null : TypeId(type.BaseType),
                            type.Interfaces.Select(TypeId).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                            type.AllInterfaces.Select(TypeId).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                            type.ContainingType is null ? null : Id(type.ContainingType), depth, new List<Declaration>());
                        types.Add(id, row);
                    }
                    if (!row.Declarations.Contains(declaration)) row.Declarations.Add(declaration);
                    if (type.BaseType is { } bt) TypeLink(id, bt, "inherits", line);
                    foreach (var iface in type.Interfaces) TypeLink(id, iface, "implements", line);
                    if (type.ContainingType is { } parent) Link(id, parent, "nested-in", line);
                    foreach (var tp in type.TypeParameters)
                        foreach (var ct in tp.ConstraintTypes) TypeLink(id, ct, "generic-constraint", line);
                    // Include compiler-generated record properties and primary constructors as members,
                    // while retaining a distinct flag for implicit symbols.
                    foreach (var member in type.GetMembers())
                    {
                        if (member is INamedTypeSymbol) continue;
                        var mid = Id(member);
                        if (!members.ContainsKey(mid))
                        {
                            var declarations = member.DeclaringSyntaxReferences
                                .Select(r => new Declaration(Rel(r.SyntaxTree.FilePath),
                                    r.GetSyntax().GetLocation().GetLineSpan().StartLinePosition.Line + 1)).ToArray();
                            members.Add(mid, new MemberRow(mid, id, member.Name, member.ToDisplayString(Format),
                                member.Kind.ToString(), member.DeclaredAccessibility.ToString(), member.IsImplicitlyDeclared,
                                declarations, member is IMethodSymbol mm ? mm.MethodKind.ToString() : null,
                                member is IMethodSymbol om && om.OverriddenMethod is { } o ? Id(o) : null));
                        }
                        var ml = member.Locations.FirstOrDefault(l => l.IsInSource && l.SourceTree == tree);
                        int at = ml is null ? line : ml.GetLineSpan().StartLinePosition.Line + 1;
                        switch (member)
                        {
                            case IFieldSymbol field:
                                TypeLink(mid, field.Type, "field-type", at); break;
                            case IPropertySymbol prop:
                                TypeLink(mid, prop.Type, "property-type", at);
                                foreach (var p in prop.Parameters) TypeLink(mid, p.Type, "parameter-type", at);
                                if (prop.OverriddenProperty is { } op) Link(mid, op, "overrides", at);
                                if (prop.GetMethod is { } get) Link(mid, get, "accessor", at);
                                if (prop.SetMethod is { } set) Link(mid, set, "accessor", at);
                                break;
                            case IEventSymbol ev:
                                TypeLink(mid, ev.Type, "event-type", at);
                                if (ev.AddMethod is { } add) Link(mid, add, "accessor", at);
                                if (ev.RemoveMethod is { } remove) Link(mid, remove, "accessor", at);
                                break;
                            case IMethodSymbol method:
                                TypeLink(mid, method.ReturnType, "return-type", at);
                                foreach (var p in method.Parameters) TypeLink(mid, p.Type, "parameter-type", at);
                                foreach (var tp in method.TypeParameters)
                                    foreach (var ct in tp.ConstraintTypes) TypeLink(mid, ct, "generic-constraint", at);
                                if (method.OverriddenMethod is { } ov) Link(mid, ov, "overrides", at);
                                break;
                        }
                    }
                    foreach (var iface in type.AllInterfaces)
                        foreach (var contract in iface.GetMembers())
                            if (type.FindImplementationForInterfaceMember(contract) is { } impl
                                && SymbolEqualityComparer.Default.Equals(impl.ContainingType, type))
                                Link(Id(impl), contract, "interface-member", line);
                }

                foreach (var node in syntax.DescendantNodes())
                {
                    if (node is not (InvocationExpressionSyntax or ObjectCreationExpressionSyntax
                        or ImplicitObjectCreationExpressionSyntax or ConstructorInitializerSyntax
                        or MemberAccessExpressionSyntax or MemberBindingExpressionSyntax
                        or IdentifierNameSyntax or BinaryExpressionSyntax or PrefixUnaryExpressionSyntax
                        or PostfixUnaryExpressionSyntax or CastExpressionSyntax or ElementAccessExpressionSyntax
                        or GenericNameSyntax)) continue;
                    var caller = model.GetEnclosingSymbol(node.SpanStart);
                    if (caller is null || Owner(caller) is null) continue;
                    // Local functions are distinct, not incorrectly attributed to the enclosing type.
                    var from = Id(caller);
                    if (caller is IMethodSymbol { MethodKind: MethodKind.LocalFunction or MethodKind.AnonymousFunction } lm)
                    {
                        // Documentation IDs are absent for locals/lambdas; include declaration position.
                        from = LocalId(lm, file);
                        if (!members.ContainsKey(from))
                            members.Add(from, new MemberRow(from, Owner(lm)!, lm.Name,
                                lm.ToDisplayString(Format), "Method", lm.DeclaredAccessibility.ToString(),
                                lm.IsImplicitlyDeclared, new[] { new Declaration(file, Line(node)) },
                                lm.MethodKind.ToString(), null));
                        if (lm.ContainingSymbol is { } containing)
                        {
                            var outer = containing is IMethodSymbol { MethodKind: MethodKind.LocalFunction or MethodKind.AnonymousFunction } outerLocal
                                ? LocalId(outerLocal, file) : Id(containing);
                            edges.Add(new Edge(outer, from, Owner(lm), "contains-local-body", file, Line(node), false));
                        }
                    }
                    var line = Line(node);
                    var op = model.GetOperation(node);
                    switch (op)
                    {
                        case INameOfOperation:
                            // nameof is compile-time metadata, not an unresolved runtime invocation.
                            break;
                        case IDelegateCreationOperation del:
                            // Delegate construction has no ordinary constructor target; preserve
                            // the method reference or anonymous body as a potential callback.
                            if (del.Target is IMethodReferenceOperation targetRef)
                                Link(from, targetRef.Method, "method-reference", line, targetRef.IsVirtual);
                            break;
                        case IInvocationOperation inv:
                            if (inv.TargetMethod.MethodKind == MethodKind.LocalFunction)
                                edges.Add(new Edge(from, LocalId(inv.TargetMethod, file), Owner(inv.TargetMethod),
                                    "calls", file, line, false));
                            else Link(from, inv.TargetMethod, "calls", line, inv.IsVirtual || inv.TargetMethod.ContainingType.TypeKind == TypeKind.Interface);
                            break;
                        case IObjectCreationOperation creation: Link(from, creation.Constructor, "constructs", line); break;
                        case IPropertyReferenceOperation prop: Link(from, prop.Property, "property-access", line, prop.Property.IsVirtual || prop.Property.ContainingType.TypeKind == TypeKind.Interface); break;
                        case IFieldReferenceOperation field: Link(from, field.Field, "field-access", line); break;
                        case IEventReferenceOperation ev: Link(from, ev.Event, "event-access", line); break;
                        case IMethodReferenceOperation mr: Link(from, mr.Method, "method-reference", line, mr.IsVirtual); break;
                        case IBinaryOperation bin when bin.OperatorMethod is not null: Link(from, bin.OperatorMethod, "operator", line); break;
                        case IUnaryOperation un when un.OperatorMethod is not null: Link(from, un.OperatorMethod, "operator", line); break;
                        case IConversionOperation conv when conv.OperatorMethod is not null: Link(from, conv.OperatorMethod, "conversion", line); break;
                        case IDynamicInvocationOperation:
                            unresolved.Add(new Unresolved(file, line, "dynamic-call", node.ToString(), from)); break;
                        default:
                            if (node is InvocationExpressionSyntax or ObjectCreationExpressionSyntax
                                or ImplicitObjectCreationExpressionSyntax or ConstructorInitializerSyntax)
                            {
                                var info = model.GetSymbolInfo(node);
                                if (info.Symbol is IMethodSymbol target) Link(from, target, "symbol-bound-call", line,
                                    target.IsVirtual || target.ContainingType.TypeKind == TypeKind.Interface);
                                else unresolved.Add(new Unresolved(file, line, "unresolved-call:" + info.CandidateReason,
                                    node.ToString().Replace('\n', ' ')[..Math.Min(300, node.ToString().Length)], from));
                            }
                            else if (model.GetSymbolInfo(node).Symbol is INamedTypeSymbol nt)
                                TypeLink(from, nt, "type-reference", line);
                            break;
                    }
                }
            }
        }
        var report = new
        {
            mode, options, expectedFiles = expected,
            activeFiles = activeFiles.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            uncoveredFiles = expected.Except(activeFiles, StringComparer.Ordinal).ToArray(),
            unloadedProjects = projectPaths.Select(Rel).Except(projects.Select(p => p.Path), StringComparer.Ordinal).ToArray(),
            physicalDeclarationCount = physicalDeclarations.Count,
            bodies = bodies.OrderBy(x => x.File, StringComparer.Ordinal).ThenBy(x => x.Line),
            conditionalDirectives = conditionalDirectives.OrderBy(x => x.File, StringComparer.Ordinal).ThenBy(x => x.Line),
            projects, workspaceDiagnostics = messages.ToArray(),
            types = types.Values.OrderBy(t => t.Id, StringComparer.Ordinal),
            members = members.Values.OrderBy(t => t.Id, StringComparer.Ordinal),
            edges = edges.OrderBy(e => e.From, StringComparer.Ordinal).ThenBy(e => e.To, StringComparer.Ordinal)
                .ThenBy(e => e.Kind, StringComparer.Ordinal).ThenBy(e => e.File, StringComparer.Ordinal).ThenBy(e => e.Line),
            unresolved = unresolved.OrderBy(e => e.File, StringComparer.Ordinal).ThenBy(e => e.Line),
            sourceSha256 = expected.ToDictionary(p => p, p => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root, p)))))
        };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        await File.WriteAllTextAsync(output, JsonSerializer.Serialize(report, new JsonSerializerOptions
        { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        var errors = projects.Sum(p => p.Errors.Length);
        Console.WriteLine($"{mode}: {types.Count} types, {members.Count} members, {edges.Count} edges; {errors} compilation errors; {unresolved.Count} unresolved calls/declarations");
        return errors != 0 || messages.Any(m => m.StartsWith("Failure:", StringComparison.Ordinal)) || projects.Count == 0 ? 1 : 0;
    }

    static string LocalId(IMethodSymbol method, string file)
    {
        var original = method.OriginalDefinition;
        var location = original.Locations.FirstOrDefault(l => l.IsInSource);
        return Id(original.ContainingType) + "::local:" + file + ":" + (location?.SourceSpan.Start ?? -1) + ":" + original.Name;
    }
}
record Declaration(string File, int Line);
record TypeRow(string Id, string Name, string Display, string Kind, bool Record, bool Static,
    bool Abstract, bool Sealed, string Accessibility, string? Base, string[] Interfaces, string[] AllInterfaces,
    string? ContainingType, int InheritanceDepth, List<Declaration> Declarations);
record MemberRow(string Id, string Owner, string Name, string Display, string Kind, string Accessibility,
    bool Implicit, Declaration[] Declarations, string? MethodKind, string? Override);
record Edge(string From, string To, string? TargetType, string Kind, string File, int Line, bool Dispatch);
record Unresolved(string File, int Line, string Kind, string Text, string Caller);
record ProjectReport(string Path, string Assembly, int SourceFiles, string[] Errors);

record BodyFingerprint(string Symbol, string File, int Line, int Tokens, string Hash);
