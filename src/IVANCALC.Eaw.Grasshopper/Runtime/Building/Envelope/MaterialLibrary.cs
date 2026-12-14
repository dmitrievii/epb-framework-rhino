using System.Reflection;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public sealed record EawBuiltInMaterialCatalogEntry(
    string Id,
    string Name,
    string Category,
    double ConductivityWattsPerMetreKelvin,
    double? DensityKilogramsPerCubicMetre,
    double? SpecificHeatCapacityJoulesPerKilogramKelvin,
    double? Mu,
    double? MuDry,
    double? MuWet,
    IReadOnlyList<double>? DensityRangeKilogramsPerCubicMetre,
    IReadOnlyList<double>? SpecificHeatRangeJoulesPerKilogramKelvin,
    string Origin,
    int Revision,
    bool ReadOnly,
    string SourceTitle,
    string SourceDocumentIdentifier,
    string SourceEvidenceStatus,
    string? Notes,
    string? ForegroundColor,
    string? BackgroundColor,
    double? Opacity);

public static class MaterialLibrary
{
    public const string ResourceName = "IVANCALC.Eaw.Grasshopper.Materials.built-in-stage-b.json";
    private static readonly Lazy<LibraryState> State = new(Load, true);

    public static string LibraryId => State.Value.LibraryId;
    public static string LibraryVersion => State.Value.LibraryVersion;
    public static IReadOnlyList<string> Categories => State.Value.Categories;
    public static IReadOnlyList<EawBuiltInMaterialCatalogEntry> Materials => State.Value.Materials;

    public static IReadOnlyList<EawBuiltInMaterialCatalogEntry> ByCategory(string? category)
    {
        var key=(category??string.Empty).Trim();
        if(string.IsNullOrWhiteSpace(key)) return Materials;
        return Materials.Where(x=>x.Category.Equals(key,StringComparison.OrdinalIgnoreCase)).OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static EawBuiltInMaterialCatalogEntry Resolve(string id)
    {
        var row=Materials.FirstOrDefault(x=>x.Id.Equals((id??string.Empty).Trim(),StringComparison.OrdinalIgnoreCase));
        return row ?? throw new KeyNotFoundException($"Built-in material '{id}' was not found in {LibraryId} {LibraryVersion}.");
    }

    public static EawMaterialLayer CreateLayer(string materialId,double thicknessMetres)
    {
        if(!(thicknessMetres>0d)||!double.IsFinite(thicknessMetres)) throw new ArgumentOutOfRangeException(nameof(thicknessMetres));
        var m=Resolve(materialId);
        var data=new EawMaterialLayerData(m.Id,m.Name,thicknessMetres,m.ConductivityWattsPerMetreKelvin,m.DensityKilogramsPerCubicMetre,m.SpecificHeatCapacityJoulesPerKilogramKelvin,$"{LibraryId}:{m.Id}",true)
        {
            WaterVapourDiffusionResistanceFactor=m.Mu,
            WaterVapourDiffusionResistanceFactorDry=m.MuDry,
            WaterVapourDiffusionResistanceFactorWet=m.MuWet,
            DensityRangeKilogramsPerCubicMetre=m.DensityRangeKilogramsPerCubicMetre,
            SpecificHeatCapacityRangeJoulesPerKilogramKelvin=m.SpecificHeatRangeJoulesPerKilogramKelvin,
            MaterialCategory=m.Category,
            LibraryId=LibraryId,
            LibraryVersion=LibraryVersion,
            MaterialRevision=m.Revision,
            MaterialOrigin=m.Origin,
            IsReadOnlyLibraryRecord=m.ReadOnly,
            SourceTitle=m.SourceTitle,
            SourceDocumentIdentifier=m.SourceDocumentIdentifier,
            SourceEvidenceStatus=m.SourceEvidenceStatus,
            ProjectSnapshotOf=m.Id,
            VisualForegroundColor=m.ForegroundColor,
            VisualBackgroundColor=m.BackgroundColor,
            VisualOpacity=m.Opacity,
            NonthermalNotes=m.Notes,
        };
        return new EawMaterialLayer($"{m.Name}: d={thicknessMetres:0.###} m, λ={m.ConductivityWattsPerMetreKelvin:0.###} W/(m·K); library={LibraryId} {LibraryVersion}",EawFingerprint.Of(data),false){Data=data};
    }

    public static string Report(EawMaterialLayerData d) => string.Join(Environment.NewLine,new[]
    {
        "Material Library — immutable project snapshot",
        $"Material: {d.Name}",
        $"ID: {d.MaterialId}",
        $"Category: {d.MaterialCategory}",
        $"Thickness: {d.ThicknessMetres:0.###} m",
        $"λ: {d.ThermalConductivityWattsPerMetreKelvin:0.###} W/(m·K)",
        $"ρ: {(d.DensityKilogramsPerCubicMetre.HasValue?d.DensityKilogramsPerCubicMetre.Value.ToString("0.###")+" kg/m³":"not provided")}",
        $"c: {(d.SpecificHeatCapacityJoulesPerKilogramKelvin.HasValue?d.SpecificHeatCapacityJoulesPerKilogramKelvin.Value.ToString("0.###")+" J/(kg·K)":"not provided")}",
        $"μ: {Fmt(d.WaterVapourDiffusionResistanceFactor)}",
        $"μ dry: {Fmt(d.WaterVapourDiffusionResistanceFactorDry)}",
        $"μ wet: {Fmt(d.WaterVapourDiffusionResistanceFactorWet)}",
        $"Source: {d.SourceTitle}",
        $"Document: {d.SourceDocumentIdentifier}",
        $"Library: {d.LibraryId} {d.LibraryVersion}; revision={d.MaterialRevision}",
        "Moisture values are preserved for future moisture-protection modules; Stage B does not select dry/wet μ automatically."
    });

    private static string Fmt(double? x)=>x.HasValue?x.Value.ToString("0.###"):"not provided";

    private sealed record LibraryState(string LibraryId,string LibraryVersion,IReadOnlyList<string> Categories,IReadOnlyList<EawBuiltInMaterialCatalogEntry> Materials);

    private static LibraryState Load()
    {
        var asm=typeof(MaterialLibrary).Assembly;
        using var stream=asm.GetManifestResourceStream(ResourceName) ?? throw new InvalidOperationException($"Embedded material library '{ResourceName}' is missing.");
        using var doc=JsonDocument.Parse(stream);
        var root=doc.RootElement;
        var libraryId=root.GetProperty("library_id").GetString() ?? throw new InvalidDataException("library_id missing");
        var libraryVersion=root.GetProperty("library_version").GetString() ?? throw new InvalidDataException("library_version missing");
        var categories=root.GetProperty("categories").EnumerateArray().Select(x=>x.GetString()!).Where(x=>!string.IsNullOrWhiteSpace(x)).ToArray();
        var rows=new List<EawBuiltInMaterialCatalogEntry>();
        foreach(var x in root.GetProperty("materials").EnumerateArray())
        {
            var thermal=x.GetProperty("thermal");
            var conductivity=thermal.GetProperty("conductivity").GetProperty("constant_W_per_mK").GetDouble();
            var density=NullableNumber(thermal.GetProperty("density"),"constant_value");
            var heat=NullableNumber(thermal.GetProperty("specific_heat_capacity"),"constant_value");
            var nt=x.TryGetProperty("nonthermal_metadata",out var ntv)?ntv:default;
            var source=x.GetProperty("source");
            var visual=x.TryGetProperty("visual",out var vv)?vv:default;
            rows.Add(new EawBuiltInMaterialCatalogEntry(
                x.GetProperty("id").GetString()!, x.GetProperty("name").GetString()!, x.GetProperty("category").GetString()!,
                conductivity,density,heat,
                nt.ValueKind==JsonValueKind.Object?NullableNumber(nt,"water_vapour_diffusion_resistance_factor"):null,
                nt.ValueKind==JsonValueKind.Object?NullableNumber(nt,"water_vapour_diffusion_resistance_factor_dry"):null,
                nt.ValueKind==JsonValueKind.Object?NullableNumber(nt,"water_vapour_diffusion_resistance_factor_wet"):null,
                nt.ValueKind==JsonValueKind.Object?NullableArray(nt,"density_range_kg_per_m3"):null,
                nt.ValueKind==JsonValueKind.Object?NullableArray(nt,"specific_heat_capacity_range_J_per_kgK"):null,
                x.GetProperty("origin").GetString() ?? "built_in", x.GetProperty("revision").GetInt32(), x.GetProperty("read_only").GetBoolean(),
                source.GetProperty("title").GetString() ?? string.Empty,
                source.GetProperty("document_identifier").GetString() ?? string.Empty,
                source.GetProperty("evidence_status").GetString() ?? string.Empty,
                nt.ValueKind==JsonValueKind.Object && nt.TryGetProperty("notes",out var notes) && notes.ValueKind!=JsonValueKind.Null?notes.GetString():null,
                visual.ValueKind==JsonValueKind.Object && visual.TryGetProperty("foreground_color",out var fg)?fg.GetString():null,
                visual.ValueKind==JsonValueKind.Object && visual.TryGetProperty("background_color",out var bg)?bg.GetString():null,
                visual.ValueKind==JsonValueKind.Object?NullableNumber(visual,"opacity"):null));
        }
        if(rows.Count==0) throw new InvalidDataException("Built-in material library contains no materials.");
        return new LibraryState(libraryId,libraryVersion,categories,rows);
    }

    private static double? NullableNumber(JsonElement obj,string name)
    {
        if(!obj.TryGetProperty(name,out var x)||x.ValueKind==JsonValueKind.Null) return null;
        return x.ValueKind==JsonValueKind.Number?x.GetDouble():null;
    }
    private static IReadOnlyList<double>? NullableArray(JsonElement obj,string name)
    {
        if(!obj.TryGetProperty(name,out var x)||x.ValueKind==JsonValueKind.Null||x.ValueKind!=JsonValueKind.Array) return null;
        return x.EnumerateArray().Where(y=>y.ValueKind==JsonValueKind.Number).Select(y=>y.GetDouble()).ToArray();
    }
}
