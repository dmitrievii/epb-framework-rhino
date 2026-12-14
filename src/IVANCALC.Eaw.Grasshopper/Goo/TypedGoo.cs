using Grasshopper.Kernel.Types;

namespace IVANCALC.Eaw.Grasshopper.Goo;

public sealed class EawProjectMetadataGoo : EawContractGoo<EawProjectMetadata>
{
    public EawProjectMetadataGoo() { }
    public EawProjectMetadataGoo(EawProjectMetadata value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.project-metadata";
    public override bool IsPersistent => true;
    public override string TypeName => "EawProjectMetadata";
    public override string TypeDescription => "Project metadata and immutable normative edition binding.";
    protected override EawProjectMetadata CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawProjectMetadata> CreateDuplicate(EawProjectMetadata value) => new EawProjectMetadataGoo(value);
}

public sealed class EawLocationGoo : EawContractGoo<EawLocation>
{
    public EawLocationGoo() { }
    public EawLocationGoo(EawLocation value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.location";
    public override bool IsPersistent => true;
    public override string TypeName => "EawLocation";
    public override string TypeDescription => "Resolved Austrian location and climate basis.";
    protected override EawLocation CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawLocation> CreateDuplicate(EawLocation value) => new EawLocationGoo(value);
}

public sealed class EawUseProfileGoo : EawContractGoo<EawUseProfile>
{
    public EawUseProfileGoo() { }
    public EawUseProfileGoo(EawUseProfile value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.use-profile";
    public override bool IsPersistent => true;
    public override string TypeName => "EawUseProfile";
    public override string TypeDescription => "Resolved B 8110-5 usage profile.";
    protected override EawUseProfile CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawUseProfile> CreateDuplicate(EawUseProfile value) => new EawUseProfileGoo(value);
}

public sealed class EawZoneUseGoo : EawContractGoo<EawZoneUse>
{
    public EawZoneUseGoo() { }
    public EawZoneUseGoo(EawZoneUse value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.zone-use";
    public override bool IsPersistent => true;
    public override string TypeName => "EawZoneUse";
    public override string TypeDescription => "Usage profile plus explicitly permitted overrides.";
    protected override EawZoneUse CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawZoneUse> CreateDuplicate(EawZoneUse value) => new EawZoneUseGoo(value);
}

public sealed class EawZoneGoo : EawContractGoo<EawZone>
{
    public EawZoneGoo() { }
    public EawZoneGoo(EawZone value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.zone";
    public override bool IsPersistent => true;
    public override string TypeName => "EawZone";
    public override string TypeDescription => "Conditioned or unconditioned model zone.";
    protected override EawZone CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawZone> CreateDuplicate(EawZone value) => new EawZoneGoo(value);
}

public sealed class EawOpaqueConstructionGoo : EawContractGoo<EawOpaqueConstruction>
{
    public EawOpaqueConstructionGoo() { }
    public EawOpaqueConstructionGoo(EawOpaqueConstruction value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.opaque-construction";
    public override bool IsPersistent => true;
    public override string TypeName => "EawOpaqueConstruction";
    public override string TypeDescription => "Opaque construction definition.";
    protected override EawOpaqueConstruction CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawOpaqueConstruction> CreateDuplicate(EawOpaqueConstruction value) => new EawOpaqueConstructionGoo(value);
}

public sealed class EawMaterialLayerGoo : EawContractGoo<EawMaterialLayer>
{
    public EawMaterialLayerGoo() { }
    public EawMaterialLayerGoo(EawMaterialLayer value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.material-layer";
    public override bool IsPersistent => true;
    public override string TypeName => "EawMaterialLayer";
    public override string TypeDescription => "Material layer contract reserved for the Phase 4.2 material library.";
    protected override EawMaterialLayer CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawMaterialLayer> CreateDuplicate(EawMaterialLayer value) => new EawMaterialLayerGoo(value);
}

public sealed class EawWindowConstructionGoo : EawContractGoo<EawWindowConstruction>
{
    public EawWindowConstructionGoo() { }
    public EawWindowConstructionGoo(EawWindowConstruction value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.window-construction";
    public override bool IsPersistent => true;
    public override string TypeName => "EawWindowConstruction";
    public override string TypeDescription => "Transparent construction definition.";
    protected override EawWindowConstruction CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawWindowConstruction> CreateDuplicate(EawWindowConstruction value) => new EawWindowConstructionGoo(value);
}

public sealed class EawFixedShadingGoo : EawContractGoo<EawFixedShading>
{
    public EawFixedShadingGoo() { }
    public EawFixedShadingGoo(EawFixedShading value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.fixed-shading";
    public override bool IsPersistent => true;
    public override string TypeName => "EawFixedShading";
    public override string TypeDescription => "Permanent geometric or declared shading definition.";
    protected override EawFixedShading CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawFixedShading> CreateDuplicate(EawFixedShading value) => new EawFixedShadingGoo(value);
}

public sealed class EawSolarProtectionGoo : EawContractGoo<EawSolarProtection>
{
    public EawSolarProtectionGoo() { }
    public EawSolarProtectionGoo(EawSolarProtection value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.solar-protection";
    public override bool IsPersistent => true;
    public override string TypeName => "EawSolarProtection";
    public override string TypeDescription => "Operable solar-protection definition.";
    protected override EawSolarProtection CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawSolarProtection> CreateDuplicate(EawSolarProtection value) => new EawSolarProtectionGoo(value);
}

public sealed class EawOpaqueSurfaceGoo : EawContractGoo<EawOpaqueSurface>
{
    public EawOpaqueSurfaceGoo() { }
    public EawOpaqueSurfaceGoo(EawOpaqueSurface value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.opaque-surface";
    public override bool IsPersistent => true;
    public override string TypeName => "EawOpaqueSurface";
    public override string TypeDescription => "Opaque boundary assigned to a zone.";
    protected override EawOpaqueSurface CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawOpaqueSurface> CreateDuplicate(EawOpaqueSurface value) => new EawOpaqueSurfaceGoo(value);
}

public sealed class EawWindowGoo : EawContractGoo<EawWindow>
{
    public EawWindowGoo() { }
    public EawWindowGoo(EawWindow value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.window";
    public override bool IsPersistent => true;
    public override string TypeName => "EawWindow";
    public override string TypeDescription => "Transparent boundary assigned to a zone.";
    protected override EawWindow CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawWindow> CreateDuplicate(EawWindow value) => new EawWindowGoo(value);
}

public sealed class EawThermalBridgeGoo : EawContractGoo<EawThermalBridge>
{
    public EawThermalBridgeGoo() { }
    public EawThermalBridgeGoo(EawThermalBridge value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.thermal-bridge";
    public override bool IsPersistent => true;
    public override string TypeName => "EawThermalBridge";
    public override string TypeDescription => "Linear or point thermal bridge.";
    protected override EawThermalBridge CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawThermalBridge> CreateDuplicate(EawThermalBridge value) => new EawThermalBridgeGoo(value);
}

public sealed class EawBuildingGoo : EawContractGoo<EawBuilding>
{
    public EawBuildingGoo() { }
    public EawBuildingGoo(EawBuilding value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.building";
    public override bool IsPersistent => true;
    public override string TypeName => "EawBuilding";
    public override string TypeDescription => "Complete building geometry and envelope graph.";
    protected override EawBuilding CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawBuilding> CreateDuplicate(EawBuilding value) => new EawBuildingGoo(value);
}

public sealed class EawVentilationGoo : EawContractGoo<EawVentilation>
{
    public EawVentilationGoo() { }
    public EawVentilationGoo(EawVentilation value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.ventilation";
    public override bool IsPersistent => true;
    public override string TypeName => "EawVentilation";
    public override string TypeDescription => "B 8110 ventilation and airtightness definition.";
    protected override EawVentilation CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawVentilation> CreateDuplicate(EawVentilation value) => new EawVentilationGoo(value);
}

public sealed class EawLightingSystemGoo : EawContractGoo<EawLightingSystem>
{
    public EawLightingSystemGoo() { }
    public EawLightingSystemGoo(EawLightingSystem value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.lighting-system";
    public override bool IsPersistent => true;
    public override string TypeName => "EawLightingSystem";
    public override string TypeDescription => "H 5059 lighting definition.";
    protected override EawLightingSystem CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawLightingSystem> CreateDuplicate(EawLightingSystem value) => new EawLightingSystemGoo(value);
}

public sealed class EawHeatEmissionGoo : EawContractGoo<EawHeatEmission>
{
    public EawHeatEmissionGoo() { }
    public EawHeatEmissionGoo(EawHeatEmission value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.heat-emission";
    public override bool IsPersistent => true;
    public override string TypeName => "EawHeatEmission";
    public override string TypeDescription => "H 5056 heat-emission definition.";
    protected override EawHeatEmission CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawHeatEmission> CreateDuplicate(EawHeatEmission value) => new EawHeatEmissionGoo(value);
}

public sealed class EawHeatingDistributionGoo : EawContractGoo<EawHeatingDistribution>
{
    public EawHeatingDistributionGoo() { }
    public EawHeatingDistributionGoo(EawHeatingDistribution value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.heating-distribution";
    public override bool IsPersistent => true;
    public override string TypeName => "EawHeatingDistribution";
    public override string TypeDescription => "H 5056 heating-distribution definition.";
    protected override EawHeatingDistribution CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawHeatingDistribution> CreateDuplicate(EawHeatingDistribution value) => new EawHeatingDistributionGoo(value);
}

public sealed class EawHeatingStorageGoo : EawContractGoo<EawHeatingStorage>
{
    public EawHeatingStorageGoo() { }
    public EawHeatingStorageGoo(EawHeatingStorage value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.heating-storage";
    public override bool IsPersistent => true;
    public override string TypeName => "EawHeatingStorage";
    public override string TypeDescription => "H 5056 heating-storage definition.";
    protected override EawHeatingStorage CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawHeatingStorage> CreateDuplicate(EawHeatingStorage value) => new EawHeatingStorageGoo(value);
}

public sealed class EawDhwSystemGoo : EawContractGoo<EawDhwSystem>
{
    public EawDhwSystemGoo() { }
    public EawDhwSystemGoo(EawDhwSystem value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.dhw-system";
    public override bool IsPersistent => true;
    public override string TypeName => "EawDhwSystem";
    public override string TypeDescription => "H 5056 domestic-hot-water system definition.";
    protected override EawDhwSystem CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawDhwSystem> CreateDuplicate(EawDhwSystem value) => new EawDhwSystemGoo(value);
}

public sealed class EawHeatGeneratorGoo : EawContractGoo<EawHeatGenerator>
{
    public EawHeatGeneratorGoo() { }
    public EawHeatGeneratorGoo(EawHeatGenerator value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.heat-generator";
    public override bool IsPersistent => true;
    public override string TypeName => "EawHeatGenerator";
    public override string TypeDescription => "Typed heating generator including carrier identity.";
    protected override EawHeatGenerator CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawHeatGenerator> CreateDuplicate(EawHeatGenerator value) => new EawHeatGeneratorGoo(value);
}

public sealed class EawHeatingSystemGoo : EawContractGoo<EawHeatingSystem>
{
    public EawHeatingSystemGoo() { }
    public EawHeatingSystemGoo(EawHeatingSystem value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.heating-system";
    public override bool IsPersistent => true;
    public override string TypeName => "EawHeatingSystem";
    public override string TypeDescription => "Complete H 5056 heating/DHW system.";
    protected override EawHeatingSystem CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawHeatingSystem> CreateDuplicate(EawHeatingSystem value) => new EawHeatingSystemGoo(value);
}

public sealed class EawRltSystemGoo : EawContractGoo<EawRltSystem>
{
    public EawRltSystemGoo() { }
    public EawRltSystemGoo(EawRltSystem value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.rlt-system";
    public override bool IsPersistent => true;
    public override string TypeName => "EawRltSystem";
    public override string TypeDescription => "Complete H 5057 RLT system.";
    protected override EawRltSystem CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawRltSystem> CreateDuplicate(EawRltSystem value) => new EawRltSystemGoo(value);
}

public sealed class EawCoolingDistributionGoo : EawContractGoo<EawCoolingDistribution>
{
    public EawCoolingDistributionGoo() { }
    public EawCoolingDistributionGoo(EawCoolingDistribution value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.cooling-distribution";
    public override bool IsPersistent => true;
    public override string TypeName => "EawCoolingDistribution";
    public override string TypeDescription => "H 5058 cooling-distribution definition.";
    protected override EawCoolingDistribution CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawCoolingDistribution> CreateDuplicate(EawCoolingDistribution value) => new EawCoolingDistributionGoo(value);
}

public sealed class EawCoolingGeneratorGoo : EawContractGoo<EawCoolingGenerator>
{
    public EawCoolingGeneratorGoo() { }
    public EawCoolingGeneratorGoo(EawCoolingGenerator value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.cooling-generator";
    public override bool IsPersistent => true;
    public override string TypeName => "EawCoolingGenerator";
    public override string TypeDescription => "H 5058 cooling-generator definition.";
    protected override EawCoolingGenerator CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawCoolingGenerator> CreateDuplicate(EawCoolingGenerator value) => new EawCoolingGeneratorGoo(value);
}

public sealed class EawCoolingSystemGoo : EawContractGoo<EawCoolingSystem>
{
    public EawCoolingSystemGoo() { }
    public EawCoolingSystemGoo(EawCoolingSystem value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.cooling-system";
    public override bool IsPersistent => true;
    public override string TypeName => "EawCoolingSystem";
    public override string TypeDescription => "Complete H 5058 cooling system.";
    protected override EawCoolingSystem CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawCoolingSystem> CreateDuplicate(EawCoolingSystem value) => new EawCoolingSystemGoo(value);
}

public sealed class EawSolarThermalSystemGoo : EawContractGoo<EawSolarThermalSystem>
{
    public EawSolarThermalSystemGoo() { }
    public EawSolarThermalSystemGoo(EawSolarThermalSystem value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.solar-thermal-system";
    public override bool IsPersistent => true;
    public override string TypeName => "EawSolarThermalSystem";
    public override string TypeDescription => "Thermal-solar system.";
    protected override EawSolarThermalSystem CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawSolarThermalSystem> CreateDuplicate(EawSolarThermalSystem value) => new EawSolarThermalSystemGoo(value);
}

public sealed class EawPhotovoltaicSystemGoo : EawContractGoo<EawPhotovoltaicSystem>
{
    public EawPhotovoltaicSystemGoo() { }
    public EawPhotovoltaicSystemGoo(EawPhotovoltaicSystem value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.photovoltaic-system";
    public override bool IsPersistent => true;
    public override string TypeName => "EawPhotovoltaicSystem";
    public override string TypeDescription => "Photovoltaic system.";
    protected override EawPhotovoltaicSystem CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawPhotovoltaicSystem> CreateDuplicate(EawPhotovoltaicSystem value) => new EawPhotovoltaicSystemGoo(value);
}

public sealed class EawBatterySystemGoo : EawContractGoo<EawBatterySystem>
{
    public EawBatterySystemGoo() { }
    public EawBatterySystemGoo(EawBatterySystem value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.battery-system";
    public override bool IsPersistent => true;
    public override string TypeName => "EawBatterySystem";
    public override string TypeDescription => "Declared electrical-storage system.";
    protected override EawBatterySystem CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawBatterySystem> CreateDuplicate(EawBatterySystem value) => new EawBatterySystemGoo(value);
}

public sealed class EawChpSystemGoo : EawContractGoo<EawChpSystem>
{
    public EawChpSystemGoo() { }
    public EawChpSystemGoo(EawChpSystem value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.chp-system";
    public override bool IsPersistent => true;
    public override string TypeName => "EawChpSystem";
    public override string TypeDescription => "CHP or hydrogen fuel-cell system.";
    protected override EawChpSystem CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawChpSystem> CreateDuplicate(EawChpSystem value) => new EawChpSystemGoo(value);
}

public sealed class EawBuildingSystemsGoo : EawContractGoo<EawBuildingSystems>
{
    public EawBuildingSystemsGoo() { }
    public EawBuildingSystemsGoo(EawBuildingSystems value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.building-systems";
    public override bool IsPersistent => true;
    public override string TypeName => "EawBuildingSystems";
    public override string TypeDescription => "Aggregate technical-system graph.";
    protected override EawBuildingSystems CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawBuildingSystems> CreateDuplicate(EawBuildingSystems value) => new EawBuildingSystemsGoo(value);
}

public sealed class EawModelGoo : EawContractGoo<EawModel>
{
    public EawModelGoo() { }
    public EawModelGoo(EawModel value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.model";
    public override bool IsPersistent => true;
    public override string TypeName => "EawModel";
    public override string TypeDescription => "Complete immutable calculation input model.";
    protected override EawModel CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawModel> CreateDuplicate(EawModel value) => new EawModelGoo(value);
}

public sealed class EawDiagnosticsGoo : EawContractGoo<EawDiagnostics>
{
    public EawDiagnosticsGoo() { }
    public EawDiagnosticsGoo(EawDiagnostics value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.diagnostics";
    public override bool IsPersistent => true;
    public override string TypeName => "EawDiagnostics";
    public override string TypeDescription => "Structured diagnostics collection.";
    protected override EawDiagnostics CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawDiagnostics> CreateDuplicate(EawDiagnostics value) => new EawDiagnosticsGoo(value);

    public override string ToString()
    {
        if (Value is null) return "EawDiagnostics: null";
        if (Value.Entries.Count == 0) return $"EawDiagnostics: {Value.Summary}";
        // GH Panel invokes ToString() on the UI thread. Dumping thousands of verbose
        // per-element entries can lock or exhaust the panel's text/layout pipeline.
        // The full immutable Entries collection remains available to typed consumers.
        const int maxErrors = 12;
        const int maxWarnings = 12;
        const int maxInformation = 8;
        const int maxMessageChars = 240;
        var selected = new List<EawDiagnosticEntry>();
        selected.AddRange(Value.Entries.Where(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase)).Take(maxErrors));
        selected.AddRange(Value.Entries.Where(x => string.Equals(x.Severity, "Warning", StringComparison.OrdinalIgnoreCase)).Take(maxWarnings));
        selected.AddRange(Value.Entries.Where(x => !string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(x.Severity, "Warning", StringComparison.OrdinalIgnoreCase)).Take(maxInformation));
        var lines = selected.Select(entry =>
        {
            var message = (entry.Message ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
            if (message.Length > maxMessageChars) message = message[..(maxMessageChars - 3)] + "...";
            return $"[{entry.Code}] {entry.Severity}: {message}";
        });
        var omitted = Value.Entries.Count - selected.Count;
        var suffix = omitted > 0
            ? $"\n... {omitted} additional diagnostic entries omitted from Panel preview. Full entries retained in EawDiagnostics.Entries."
            : string.Empty;
        return $"EawDiagnostics: {Value.Summary}\n{string.Join("\n", lines)}{suffix}";
    }
}

public sealed class EawSourceClosureGoo : EawContractGoo<EawSourceClosure>
{
    public EawSourceClosureGoo() { }
    public EawSourceClosureGoo(EawSourceClosure value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.source-closure";
    public override bool IsPersistent => true;
    public override string TypeName => "EawSourceClosure";
    public override string TypeDescription => "Source-closure and reconciliation status.";
    protected override EawSourceClosure CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawSourceClosure> CreateDuplicate(EawSourceClosure value) => new EawSourceClosureGoo(value);
}

public sealed class EawResultGoo : EawContractGoo<EawResult>
{
    public EawResultGoo() { }
    public EawResultGoo(EawResult value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.result";
    public override bool IsPersistent => true;
    public override string TypeName => "EawResult";
    public override string TypeDescription => "All six calculation scenarios and evidence metadata.";
    protected override EawResult CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawResult> CreateDuplicate(EawResult value) => new EawResultGoo(value);
}

public sealed class EawScenarioResultGoo : EawContractGoo<EawScenarioResult>
{
    public EawScenarioResultGoo() { }
    public EawScenarioResultGoo(EawScenarioResult value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.scenario-result";
    public override bool IsPersistent => true;
    public override string TypeName => "EawScenarioResult";
    public override string TypeDescription => "One selected calculation scenario.";
    protected override EawScenarioResult CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawScenarioResult> CreateDuplicate(EawScenarioResult value) => new EawScenarioResultGoo(value);
}

public sealed class EawResultSummaryGoo : EawContractGoo<EawResultSummary>
{
    public EawResultSummaryGoo() { }
    public EawResultSummaryGoo(EawResultSummary value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.result-summary";
    public override bool IsPersistent => true;
    public override string TypeName => "EawResultSummary";
    public override string TypeDescription => "Annual indicator summary.";
    protected override EawResultSummary CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawResultSummary> CreateDuplicate(EawResultSummary value) => new EawResultSummaryGoo(value);
}

public sealed class EawMonthlySeriesGoo : EawContractGoo<EawMonthlySeries>
{
    public EawMonthlySeriesGoo() { }
    public EawMonthlySeriesGoo(EawMonthlySeries value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.monthly-series";
    public override bool IsPersistent => true;
    public override string TypeName => "EawMonthlySeries";
    public override string TypeDescription => "Typed 12-month metric series.";
    protected override EawMonthlySeries CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawMonthlySeries> CreateDuplicate(EawMonthlySeries value) => new EawMonthlySeriesGoo(value);
}

public sealed class EawCarrierLedgerGoo : EawContractGoo<EawCarrierLedger>
{
    public EawCarrierLedgerGoo() { }
    public EawCarrierLedgerGoo(EawCarrierLedger value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.carrier-ledger";
    public override bool IsPersistent => true;
    public override string TypeName => "EawCarrierLedger";
    public override string TypeDescription => "Carrier- and service-resolved monthly ledger.";
    protected override EawCarrierLedger CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawCarrierLedger> CreateDuplicate(EawCarrierLedger value) => new EawCarrierLedgerGoo(value);
}

public sealed class EawComplianceResultGoo : EawContractGoo<EawComplianceResult>
{
    public EawComplianceResultGoo() { }
    public EawComplianceResultGoo(EawComplianceResult value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.compliance-result";
    public override bool IsPersistent => true;
    public override string TypeName => "EawComplianceResult";
    public override string TypeDescription => "Requirement checks and compliance decision.";
    protected override EawComplianceResult CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawComplianceResult> CreateDuplicate(EawComplianceResult value) => new EawComplianceResultGoo(value);
}

public sealed class EawComparisonResultGoo : EawContractGoo<EawComparisonResult>
{
    public EawComparisonResultGoo() { }
    public EawComparisonResultGoo(EawComparisonResult value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.comparison-result";
    public override bool IsPersistent => true;
    public override string TypeName => "EawComparisonResult";
    public override string TypeDescription => "Typed comparison of two results.";
    protected override EawComparisonResult CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawComparisonResult> CreateDuplicate(EawComparisonResult value) => new EawComparisonResultGoo(value);
}

public sealed class EawValidationReplayResultGoo : EawContractGoo<EawValidationReplayResult>
{
    public EawValidationReplayResultGoo() { }
    public EawValidationReplayResultGoo(EawValidationReplayResult value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.validation-replay-result";
    public override bool IsPersistent => false;
    public override string TypeName => "EawValidationReplayResult";
    public override string TypeDescription => "Validation-only replay result.";
    protected override EawValidationReplayResult CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawValidationReplayResult> CreateDuplicate(EawValidationReplayResult value) => new EawValidationReplayResultGoo(value);
}

public sealed class EawIdentityCheckResultGoo : EawContractGoo<EawIdentityCheckResult>
{
    public EawIdentityCheckResultGoo() { }
    public EawIdentityCheckResultGoo(EawIdentityCheckResult value) : base(value) { }
    public override string ContractTypeId => "eaw.gh.identity-check-result";
    public override bool IsPersistent => true;
    public override string TypeName => "EawIdentityCheckResult";
    public override string TypeDescription => "Balance and identity verification result.";
    protected override EawIdentityCheckResult CreateValue(string summary, string valueFingerprint, bool isPlaceholder) => new(summary, valueFingerprint, isPlaceholder);
    protected override EawContractGoo<EawIdentityCheckResult> CreateDuplicate(EawIdentityCheckResult value) => new EawIdentityCheckResultGoo(value);
}
