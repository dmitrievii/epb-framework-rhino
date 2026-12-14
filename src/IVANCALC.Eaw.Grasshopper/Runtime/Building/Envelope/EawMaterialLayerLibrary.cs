using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Phase 4.2 material-layer authoring boundary. The supplied AT2025 calculation package does not
/// contain a normative construction-material property catalogue, therefore the runtime accepts only
/// explicitly declared physical properties and never invents lambda, rho or c values.
/// </summary>
public static class EawMaterialLayerLibrary
{
    public const string ContractId = "EAW-GH-MATERIAL-LAYER-DECLARED-v1";
    public const string CatalogStatus = "DECLARED_VALUES_ONLY_NO_NORMATIVE_MATERIAL_TABLE_TRANSCRIBED";

    public static EawMaterialLayer CreateDeclared(
        string materialId,
        string name,
        double thicknessMetres,
        double thermalConductivityWattsPerMetreKelvin,
        double? densityKilogramsPerCubicMetre = null,
        double? specificHeatCapacityJoulesPerKilogramKelvin = null,
        string sourceId = "UserDeclared")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(materialId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        RequirePositive(thicknessMetres, nameof(thicknessMetres));
        RequirePositive(thermalConductivityWattsPerMetreKelvin, nameof(thermalConductivityWattsPerMetreKelvin));
        RequireOptionalPositive(densityKilogramsPerCubicMetre, nameof(densityKilogramsPerCubicMetre));
        RequireOptionalPositive(specificHeatCapacityJoulesPerKilogramKelvin, nameof(specificHeatCapacityJoulesPerKilogramKelvin));

        var data = new EawMaterialLayerData(
            materialId.Trim(),
            name.Trim(),
            thicknessMetres,
            thermalConductivityWattsPerMetreKelvin,
            densityKilogramsPerCubicMetre,
            specificHeatCapacityJoulesPerKilogramKelvin,
            sourceId.Trim(),
            false);
        var fingerprint = EawFingerprint.Of(data);
        return new EawMaterialLayer(
            $"{data.Name}: d={data.ThicknessMetres:0.###} m, λ={data.ThermalConductivityWattsPerMetreKelvin:0.###} W/(m·K)",
            fingerprint,
            false)
        {
            Data = data,
        };
    }

    public static IReadOnlyList<EawDiagnosticEntry> Validate(EawMaterialLayerData data)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        if (string.IsNullOrWhiteSpace(data.MaterialId) || string.IsNullOrWhiteSpace(data.Name))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MAT-001", "Material ID and name are required."));
        if (!double.IsFinite(data.ThicknessMetres) || data.ThicknessMetres <= 0)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MAT-002", "Material thickness must be finite and > 0 m."));
        if (!double.IsFinite(data.ThermalConductivityWattsPerMetreKelvin) || data.ThermalConductivityWattsPerMetreKelvin <= 0)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MAT-003", "Thermal conductivity must be finite and > 0 W/(m·K)."));
        if (data.DensityKilogramsPerCubicMetre is { } rho && (!double.IsFinite(rho) || rho <= 0))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MAT-004", "Density must be finite and > 0 kg/m³ when supplied."));
        if (data.SpecificHeatCapacityJoulesPerKilogramKelvin is { } c && (!double.IsFinite(c) || c <= 0))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MAT-005", "Specific heat capacity must be finite and > 0 J/(kg·K) when supplied."));
        if (data.IsNormativeCatalogValue && string.IsNullOrWhiteSpace(data.LibraryId))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MAT-006", "Library-backed material value is missing its library identity/provenance."));
        return diagnostics;
    }

    private static void RequirePositive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(name, value, "Value must be finite and > 0.");
    }

    private static void RequireOptionalPositive(double? value, string name)
    {
        if (value.HasValue) RequirePositive(value.Value, name);
    }
}
