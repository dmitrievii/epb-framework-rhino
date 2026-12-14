using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}
static string Hash(string path)
{
    using var file = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
}
static string AssemblyStringAttribute(MetadataReader md, string name)
{
    var values = new List<string>();
    foreach (var handle in md.GetAssemblyDefinition().GetCustomAttributes())
    {
        var attribute = md.GetCustomAttribute(handle);
        if (attribute.Constructor.Kind != HandleKind.MemberReference) continue;
        var constructor = md.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
        if (constructor.Parent.Kind != HandleKind.TypeReference) continue;
        var type = md.GetTypeReference((TypeReferenceHandle)constructor.Parent);
        if (md.GetString(type.Namespace) != "System.Reflection" || md.GetString(type.Name) != name) continue;
        var value = md.GetBlobReader(attribute.Value);
        Require(value.ReadUInt16() == 1, "Invalid attribute blob: " + name);
        values.Add(value.ReadSerializedString() ?? throw new InvalidDataException("Null attribute: " + name));
    }
    Require(values.Count == 1, "Missing or duplicate assembly attribute: " + name);
    return values[0];
}
static bool IsComponent(MetadataReader md, EntityHandle handle, HashSet<EntityHandle> seen)
{
    if (handle.IsNil || !seen.Add(handle)) return false;
    if (handle.Kind == HandleKind.TypeDefinition)
        return IsComponent(md, md.GetTypeDefinition((TypeDefinitionHandle)handle).BaseType, seen);
    if (handle.Kind == HandleKind.TypeReference)
    {
        var t = md.GetTypeReference((TypeReferenceHandle)handle);
        return md.GetString(t.Namespace) == "Grasshopper.Kernel" &&
            md.GetString(t.Name) is "GH_Component" or "GH_TaskCapableComponent`1";
    }
    if (handle.Kind == HandleKind.TypeSpecification)
    {
        var signature = md.GetBlobReader(md.GetTypeSpecification((TypeSpecificationHandle)handle).Signature);
        if (signature.ReadSignatureTypeCode() == SignatureTypeCode.GenericTypeInstance &&
            signature.ReadSignatureTypeCode() == SignatureTypeCode.TypeHandle)
            return IsComponent(md, signature.ReadTypeHandle(), seen);
    }
    return false;
}
try
{
    Require(args.Length >= 2, "Gate mode and GHA path required");
    switch (args[0])
    {
        case "--release-version":
        {
            Require(args.Length == 5, "Expected binary, product version, file version and CLR identity version");
            using var pe = new PEReader(File.OpenRead(args[1]));
            var md = pe.GetMetadataReader();
            Require(md.IsAssembly, "Not an assembly");
            var identity = md.GetAssemblyDefinition().Version.ToString();
            var product = AssemblyStringAttribute(md, "AssemblyInformationalVersionAttribute");
            var file = AssemblyStringAttribute(md, "AssemblyFileVersionAttribute");
            Require(product == args[2], "Product version mismatch: " + product);
            Require(file == args[3], "File version mismatch: " + file);
            Require(identity == args[4], "CLR identity mismatch: " + identity);
            Console.WriteLine(JsonSerializer.Serialize(new { status = "PASS", name = md.GetString(md.GetAssemblyDefinition().Name), productVersion = product, fileVersion = file, assemblyVersion = identity }));
            break;
        }
        case "--native-build-perf-shape":
        {
            Require(args.Length == 3, "Expected native GHA and source lock");
            using var stream = File.OpenRead(args[1]);
            using var pe = new PEReader(stream);
            var metadata = pe.GetMetadataReader();
            Require(metadata.IsAssembly, "Not a managed assembly");
            Require(metadata.GetString(metadata.GetAssemblyDefinition().Name) == "IVANCALC.Eaw.Grasshopper", "Unexpected GHA identity");
            var references = metadata.AssemblyReferences.Select(h => metadata.GetString(metadata.GetAssemblyReference(h).Name)).ToArray();
            Require(!references.Any(n => n.StartsWith("IVANCALC.", StringComparison.OrdinalIgnoreCase)), "Unexpected external IVANCALC assembly reference");
            Require(references.Contains("Grasshopper", StringComparer.OrdinalIgnoreCase) && references.Contains("RhinoCommon", StringComparer.OrdinalIgnoreCase), "Production Rhino/Grasshopper references missing");
            var definitions = metadata.TypeDefinitions.Select(h => metadata.GetTypeDefinition(h))
                .Select(t => metadata.GetString(t.Namespace) + "." + metadata.GetString(t.Name)).ToHashSet(StringComparer.Ordinal);
            using var lockDoc = JsonDocument.Parse(File.ReadAllText(args[2]));
            var expected = lockDoc.RootElement.GetProperty("concreteComponentTypes").EnumerateArray().Select(x => x.GetString()!).ToArray();
            Require(expected.Length == lockDoc.RootElement.GetProperty("concreteComponentCount").GetInt32() && expected.Distinct().Count() == expected.Length, "Invalid expected component inventory");
            // The immutable HF3 census is from the strict headless build. Zone Generator
            // has one deliberate compile-time replacement with the same ComponentGuid.
            const string stubZone = "IVANCALC.Eaw.Grasshopper.Components.ZoneGeneratorWorkflowStubComponent";
            const string nativeZone = "IVANCALC.Eaw.Grasshopper.Components.ZoneGeneratorComponent";
            Require(expected.Count(n => n == stubZone) == 1 && !expected.Contains(nativeZone),
                "Unexpected headless Zone Generator census; review the native mapping");
            expected = expected.Select(n => n == stubZone ? nativeZone : n).ToArray();
            Require(!definitions.Contains(stubZone), "Native GHA contains stub-only Zone Generator");
            var actual = metadata.TypeDefinitions.Select(h => metadata.GetTypeDefinition(h))
                .Where(t => (t.Attributes & System.Reflection.TypeAttributes.Abstract) == 0 && IsComponent(metadata, t.BaseType, new()))
                .Select(t => metadata.GetString(t.Namespace) + "." + metadata.GetString(t.Name)).ToHashSet(StringComparer.Ordinal);
            Require(actual.SetEquals(expected), "Native concrete component roster mismatch; missing=" + string.Join(",", expected.Except(actual)) + "; unexpected=" + string.Join(",", actual.Except(expected)));

            var resources = metadata.ManifestResources.Select(h => metadata.GetManifestResource(h))
                .Where(r => r.Implementation.IsNil).Select(r => metadata.GetString(r.Name)).ToArray();
            foreach (var suffix in new[] { "normative-package-manifest.json", "equation-specification.json", "component.json", "goo.json", "enums.json", "serialization.json", "clean-policy.json" })
                Require(resources.Any(r => r.EndsWith(suffix, StringComparison.Ordinal)), "Missing embedded resource: " + suffix);
            Console.WriteLine($"Native metadata shape PASS; {expected.Length} concrete component types matched exactly; {resources.Length} embedded resources.");
            Console.WriteLine("Not a native runtime discovery test or qualification.");
            break;
        }
        case "--native-dependencies":
        {
            Require(args.Length == 5, "Expected native GHA, assets JSON, project, resolved reference paths");
            var version = XDocument.Load(args[3]).Descendants("RhinoSdkPackageVersion").Single().Value;
            using var assets = JsonDocument.Parse(File.ReadAllText(args[2]));
            var packages = assets.RootElement.GetProperty("libraries").EnumerateObject()
                .Where(x => x.Value.GetProperty("type").GetString() == "package").ToArray();
            Require(packages.Any(x => x.Name.Equals("Grasshopper/" + version, StringComparison.OrdinalIgnoreCase)),
                "Pinned Grasshopper package not restored");
            Require(packages.Any(x => x.Name.Equals("RhinoCommon/" + version, StringComparison.OrdinalIgnoreCase)),
                "Pinned RhinoCommon package not restored");
            Require(packages.All(x => x.Value.TryGetProperty("sha512", out var hash) && !string.IsNullOrWhiteSpace(hash.GetString())),
                "Package content hash missing");
            var references = new Dictionary<string, List<(string Path, Version Version, string Token)>>(StringComparer.OrdinalIgnoreCase);
            static string Token(byte[] bytes, bool fullKey) => bytes.Length == 0 ? "" : Convert.ToHexString(fullKey ? SHA1.HashData(bytes).TakeLast(8).Reverse().ToArray() : bytes);
            foreach (var path in File.ReadAllLines(args[4]).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                using var file = File.OpenRead(path);
                using var pe = new PEReader(file);
                if (!pe.HasMetadata) continue;
                var md = pe.GetMetadataReader();
                if (!md.IsAssembly) continue;
                var def = md.GetAssemblyDefinition();
                var name = md.GetString(def.Name);
                if (!references.TryGetValue(name, out var list)) references[name] = list = new();
                list.Add((path, def.Version, Token(md.GetBlobBytes(def.PublicKey), true)));
            }
            using var native = new PEReader(File.OpenRead(args[1]));
            var meta = native.GetMetadataReader();
            Require(meta.IsAssembly && meta.GetString(meta.GetAssemblyDefinition().Name) == "IVANCALC.Eaw.Grasshopper", "Invalid candidate assembly");
            var direct = new List<object>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var handle in meta.AssemblyReferences)
            {
                var r = meta.GetAssemblyReference(handle);
                var name = meta.GetString(r.Name);
                Require(names.Add(name) && !name.StartsWith("IVANCALC.", StringComparison.OrdinalIgnoreCase), "Duplicate or internal dependency: " + name);
                var token = Token(meta.GetBlobBytes(r.PublicKeyOrToken), (r.Flags & System.Reflection.AssemblyFlags.PublicKey) != 0);
                Require(references.TryGetValue(name, out var options), "Unresolved compile-time reference: " + name);
                var matching = options!.Where(x => x.Version == r.Version && x.Token == token).ToArray();
                Require(matching.Length == 1, "Missing or ambiguous assembly identity: " + name + " " + r.Version);
                var found = matching[0];
                direct.Add(new { name, version = r.Version.ToString(), publicKeyToken = token, path = found.Path, sha256 = Hash(found.Path) });
            }
            Require(names.Contains("Grasshopper") && names.Contains("RhinoCommon"), "Native host references missing");
            Console.WriteLine(JsonSerializer.Serialize(new { status = "COMPILE_DEPENDENCIES_PASS", nativeRuntimeQualified = false,
                sdkPackage = version, assetsSha256 = Hash(args[2]), referencesSha256 = Hash(args[4]),
                packages = packages.Select(x => new { id = x.Name, sha512 = x.Value.GetProperty("sha512").GetString() }), direct }, new JsonSerializerOptions { WriteIndented = true }));
            break;
        }
        case "--publish":
        {
            Require(args.Length == 3, "Expected built and destination GHA");
            var source = Path.GetFullPath(args[1]); var dest = Path.GetFullPath(args[2]);
            Require(new FileInfo(source).Length > 0 && Path.GetExtension(dest).Equals(".gha", StringComparison.OrdinalIgnoreCase), "Invalid GHA publication");
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            var tmp = dest + ".pending-" + Guid.NewGuid().ToString("N");
            try { File.Copy(source, tmp); Require(Hash(source) == Hash(tmp), "Copied GHA hash mismatch"); File.Move(tmp, dest, true); }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
            break;
        }
        case "--finalize":
        {
            Require(args.Length == 2 && new FileInfo(args[1]).Length > 0, "Invalid checksum target");
            File.WriteAllText(args[1] + ".sha256", Hash(args[1]) + Environment.NewLine);
            break;
        }
        default: throw new InvalidDataException("Unknown gate mode");
    }
    return 0;
}
catch (Exception e) { Console.Error.WriteLine("BUILD-PERF gate FAIL: " + e.Message); return 1; }
