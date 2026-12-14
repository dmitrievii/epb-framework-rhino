using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Parameters;

public abstract class EawHiddenPersistentParam<TGoo> : GH_PersistentParam<TGoo> where TGoo : class, global::Grasshopper.Kernel.Types.IGH_Goo
{
    protected EawHiddenPersistentParam(string name, string nickname, string description)
        : base(name, nickname, description, "EAW", "Parameters") { }

    // Typed parameters remain fully functional for wiring and persistence but are intentionally absent from the palette.
    public override GH_Exposure Exposure => GH_Exposure.hidden;
}

public sealed class EawProjectMetadataParam : EawHiddenPersistentParam<EawProjectMetadataGoo>
{
    public EawProjectMetadataParam() : base("EawProjectMetadata", "EawProjectMetadata", "Project metadata and immutable normative edition binding.") { }
    public override Guid ComponentGuid => new("c0d9b094-ee17-5899-a04c-01bc365d37bc");
    protected override GH_GetterResult Prompt_Singular(ref EawProjectMetadataGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawProjectMetadataGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawLocationParam : EawHiddenPersistentParam<EawLocationGoo>
{
    public EawLocationParam() : base("EawLocation", "EawLocation", "Resolved Austrian location and climate basis.") { }
    public override Guid ComponentGuid => new("b9095b7d-c5bd-5d7b-8ba9-ddf275329145");
    protected override GH_GetterResult Prompt_Singular(ref EawLocationGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawLocationGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawUseProfileParam : EawHiddenPersistentParam<EawUseProfileGoo>
{
    public EawUseProfileParam() : base("EawUseProfile", "EawUseProfile", "Resolved B 8110-5 usage profile.") { }
    public override Guid ComponentGuid => new("618a69c0-f216-5cc9-aa22-ddbf19d97b57");
    protected override GH_GetterResult Prompt_Singular(ref EawUseProfileGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawUseProfileGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawZoneUseParam : EawHiddenPersistentParam<EawZoneUseGoo>
{
    public EawZoneUseParam() : base("EawZoneUse", "EawZoneUse", "Usage profile plus explicitly permitted overrides.") { }
    public override Guid ComponentGuid => new("b15690fd-94a4-5cf5-83e5-b50654a8ef59");
    protected override GH_GetterResult Prompt_Singular(ref EawZoneUseGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawZoneUseGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawZoneParam : EawHiddenPersistentParam<EawZoneGoo>
{
    public EawZoneParam() : base("EawZone", "EawZone", "Conditioned or unconditioned model zone.") { }
    public override Guid ComponentGuid => new("c99fef6b-a936-5ec0-a61a-59ba9214c58a");
    protected override GH_GetterResult Prompt_Singular(ref EawZoneGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawZoneGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawOpaqueConstructionParam : EawHiddenPersistentParam<EawOpaqueConstructionGoo>
{
    public EawOpaqueConstructionParam() : base("EawOpaqueConstruction", "EawOpaqueConstruction", "Opaque construction definition.") { }
    public override Guid ComponentGuid => new("cd09c27f-283f-5b4e-99f1-0ce31ac54b35");
    protected override GH_GetterResult Prompt_Singular(ref EawOpaqueConstructionGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawOpaqueConstructionGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawMaterialLayerParam : EawHiddenPersistentParam<EawMaterialLayerGoo>
{
    public EawMaterialLayerParam() : base("EawMaterialLayer", "EawMaterialLayer", "Material layer contract reserved for the Phase 4.2 material library.") { }
    public override Guid ComponentGuid => new("28228edd-b7ae-5c6f-b33a-e8949058deaf");
    protected override GH_GetterResult Prompt_Singular(ref EawMaterialLayerGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawMaterialLayerGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawWindowConstructionParam : EawHiddenPersistentParam<EawWindowConstructionGoo>
{
    public EawWindowConstructionParam() : base("EawWindowConstruction", "EawWindowConstruction", "Transparent construction definition.") { }
    public override Guid ComponentGuid => new("fa3f162d-4214-52c8-a1e5-d6881e7de6bf");
    protected override GH_GetterResult Prompt_Singular(ref EawWindowConstructionGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawWindowConstructionGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawFixedShadingParam : EawHiddenPersistentParam<EawFixedShadingGoo>
{
    public EawFixedShadingParam() : base("EawFixedShading", "EawFixedShading", "Permanent geometric or declared shading definition.") { }
    public override Guid ComponentGuid => new("9729a06d-a2b0-5548-9c0e-fe20db233f26");
    protected override GH_GetterResult Prompt_Singular(ref EawFixedShadingGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawFixedShadingGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawSolarProtectionParam : EawHiddenPersistentParam<EawSolarProtectionGoo>
{
    public EawSolarProtectionParam() : base("EawSolarProtection", "EawSolarProtection", "Operable solar-protection definition.") { }
    public override Guid ComponentGuid => new("7b405315-74e3-58e6-9f12-dc037345e1f5");
    protected override GH_GetterResult Prompt_Singular(ref EawSolarProtectionGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawSolarProtectionGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawOpaqueSurfaceParam : EawHiddenPersistentParam<EawOpaqueSurfaceGoo>
{
    public EawOpaqueSurfaceParam() : base("EawOpaqueSurface", "EawOpaqueSurface", "Opaque boundary assigned to a zone.") { }
    public override Guid ComponentGuid => new("852f998a-9c28-5260-8f76-53cb742011a9");
    protected override GH_GetterResult Prompt_Singular(ref EawOpaqueSurfaceGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawOpaqueSurfaceGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawWindowParam : EawHiddenPersistentParam<EawWindowGoo>
{
    public EawWindowParam() : base("EawWindow", "EawWindow", "Transparent boundary assigned to a zone.") { }
    public override Guid ComponentGuid => new("0eb4c788-287f-5a9d-a44a-f448679b591f");
    protected override GH_GetterResult Prompt_Singular(ref EawWindowGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawWindowGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawThermalBridgeParam : EawHiddenPersistentParam<EawThermalBridgeGoo>
{
    public EawThermalBridgeParam() : base("EawThermalBridge", "EawThermalBridge", "Linear or point thermal bridge.") { }
    public override Guid ComponentGuid => new("6db56b8b-656d-50d3-8e78-e5dc8f65493a");
    protected override GH_GetterResult Prompt_Singular(ref EawThermalBridgeGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawThermalBridgeGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawBuildingParam : EawHiddenPersistentParam<EawBuildingGoo>
{
    public EawBuildingParam() : base("EawBuilding", "EawBuilding", "Complete building geometry and envelope graph.") { }
    public override Guid ComponentGuid => new("3ee3f15b-fa48-5b90-9944-893a6be7d506");
    protected override GH_GetterResult Prompt_Singular(ref EawBuildingGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawBuildingGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawVentilationParam : EawHiddenPersistentParam<EawVentilationGoo>
{
    public EawVentilationParam() : base("EawVentilation", "EawVentilation", "B 8110 ventilation and airtightness definition.") { }
    public override Guid ComponentGuid => new("2c8fa5cb-274e-5dc3-9255-f810247e097e");
    protected override GH_GetterResult Prompt_Singular(ref EawVentilationGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawVentilationGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawLightingSystemParam : EawHiddenPersistentParam<EawLightingSystemGoo>
{
    public EawLightingSystemParam() : base("EawLightingSystem", "EawLightingSystem", "H 5059 lighting definition.") { }
    public override Guid ComponentGuid => new("c2009ce2-6ddc-5227-97c8-72837fae011a");
    protected override GH_GetterResult Prompt_Singular(ref EawLightingSystemGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawLightingSystemGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawHeatEmissionParam : EawHiddenPersistentParam<EawHeatEmissionGoo>
{
    public EawHeatEmissionParam() : base("EawHeatEmission", "EawHeatEmission", "H 5056 heat-emission definition.") { }
    public override Guid ComponentGuid => new("76771fe7-6721-5a73-95c0-2c4cf9b19d8b");
    protected override GH_GetterResult Prompt_Singular(ref EawHeatEmissionGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawHeatEmissionGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawHeatingDistributionParam : EawHiddenPersistentParam<EawHeatingDistributionGoo>
{
    public EawHeatingDistributionParam() : base("EawHeatingDistribution", "EawHeatingDistribution", "H 5056 heating-distribution definition.") { }
    public override Guid ComponentGuid => new("a7589059-bc6a-5bea-9f05-858728d9ea1d");
    protected override GH_GetterResult Prompt_Singular(ref EawHeatingDistributionGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawHeatingDistributionGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawHeatingStorageParam : EawHiddenPersistentParam<EawHeatingStorageGoo>
{
    public EawHeatingStorageParam() : base("EawHeatingStorage", "EawHeatingStorage", "H 5056 heating-storage definition.") { }
    public override Guid ComponentGuid => new("b917e48c-2e04-5f96-8d02-8f5683483ba9");
    protected override GH_GetterResult Prompt_Singular(ref EawHeatingStorageGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawHeatingStorageGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawDhwSystemParam : EawHiddenPersistentParam<EawDhwSystemGoo>
{
    public EawDhwSystemParam() : base("EawDhwSystem", "EawDhwSystem", "H 5056 domestic-hot-water system definition.") { }
    public override Guid ComponentGuid => new("84d2cb17-f46e-56a4-85c9-44aec34bafb2");
    protected override GH_GetterResult Prompt_Singular(ref EawDhwSystemGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawDhwSystemGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawHeatGeneratorParam : EawHiddenPersistentParam<EawHeatGeneratorGoo>
{
    public EawHeatGeneratorParam() : base("EawHeatGenerator", "EawHeatGenerator", "Typed heating generator including carrier identity.") { }
    public override Guid ComponentGuid => new("a756356d-ef7e-541a-be50-dd32c97f9f27");
    protected override GH_GetterResult Prompt_Singular(ref EawHeatGeneratorGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawHeatGeneratorGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawHeatingSystemParam : EawHiddenPersistentParam<EawHeatingSystemGoo>
{
    public EawHeatingSystemParam() : base("EawHeatingSystem", "EawHeatingSystem", "Complete H 5056 heating/DHW system.") { }
    public override Guid ComponentGuid => new("2a91eeb4-e463-5b52-b202-b92874594c49");
    protected override GH_GetterResult Prompt_Singular(ref EawHeatingSystemGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawHeatingSystemGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawRltSystemParam : EawHiddenPersistentParam<EawRltSystemGoo>
{
    public EawRltSystemParam() : base("EawRltSystem", "EawRltSystem", "Complete H 5057 RLT system.") { }
    public override Guid ComponentGuid => new("fbacda89-a38e-5ef4-80ce-c97c2fbba344");
    protected override GH_GetterResult Prompt_Singular(ref EawRltSystemGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawRltSystemGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawCoolingDistributionParam : EawHiddenPersistentParam<EawCoolingDistributionGoo>
{
    public EawCoolingDistributionParam() : base("EawCoolingDistribution", "EawCoolingDistribution", "H 5058 cooling-distribution definition.") { }
    public override Guid ComponentGuid => new("3b750ce9-5b23-5719-9b55-2851505cc1d5");
    protected override GH_GetterResult Prompt_Singular(ref EawCoolingDistributionGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawCoolingDistributionGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawCoolingGeneratorParam : EawHiddenPersistentParam<EawCoolingGeneratorGoo>
{
    public EawCoolingGeneratorParam() : base("EawCoolingGenerator", "EawCoolingGenerator", "H 5058 cooling-generator definition.") { }
    public override Guid ComponentGuid => new("ce5830a1-0376-5462-8c6e-38b3bc32a1f1");
    protected override GH_GetterResult Prompt_Singular(ref EawCoolingGeneratorGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawCoolingGeneratorGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawCoolingSystemParam : EawHiddenPersistentParam<EawCoolingSystemGoo>
{
    public EawCoolingSystemParam() : base("EawCoolingSystem", "EawCoolingSystem", "Complete H 5058 cooling system.") { }
    public override Guid ComponentGuid => new("b5e4c08e-823c-5ccb-9b28-9ef1d6ab9535");
    protected override GH_GetterResult Prompt_Singular(ref EawCoolingSystemGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawCoolingSystemGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawSolarThermalSystemParam : EawHiddenPersistentParam<EawSolarThermalSystemGoo>
{
    public EawSolarThermalSystemParam() : base("EawSolarThermalSystem", "EawSolarThermalSystem", "Thermal-solar system.") { }
    public override Guid ComponentGuid => new("a2a04cbf-e615-5d42-90c1-f5297b5184f4");
    protected override GH_GetterResult Prompt_Singular(ref EawSolarThermalSystemGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawSolarThermalSystemGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawPhotovoltaicSystemParam : EawHiddenPersistentParam<EawPhotovoltaicSystemGoo>
{
    public EawPhotovoltaicSystemParam() : base("EawPhotovoltaicSystem", "EawPhotovoltaicSystem", "Photovoltaic system.") { }
    public override Guid ComponentGuid => new("4f1375e6-3f12-52a1-b9b2-62f1123eb884");
    protected override GH_GetterResult Prompt_Singular(ref EawPhotovoltaicSystemGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawPhotovoltaicSystemGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawBatterySystemParam : EawHiddenPersistentParam<EawBatterySystemGoo>
{
    public EawBatterySystemParam() : base("EawBatterySystem", "EawBatterySystem", "Declared electrical-storage system.") { }
    public override Guid ComponentGuid => new("5c0ccebb-2c14-5125-856a-ad90c2dd7508");
    protected override GH_GetterResult Prompt_Singular(ref EawBatterySystemGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawBatterySystemGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawChpSystemParam : EawHiddenPersistentParam<EawChpSystemGoo>
{
    public EawChpSystemParam() : base("EawChpSystem", "EawChpSystem", "CHP or hydrogen fuel-cell system.") { }
    public override Guid ComponentGuid => new("987f5feb-10c0-59b6-b5e0-dd1dd96c023d");
    protected override GH_GetterResult Prompt_Singular(ref EawChpSystemGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawChpSystemGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawBuildingSystemsParam : EawHiddenPersistentParam<EawBuildingSystemsGoo>
{
    public EawBuildingSystemsParam() : base("EawBuildingSystems", "EawBuildingSystems", "Aggregate technical-system graph.") { }
    public override Guid ComponentGuid => new("0e5f4c23-0fbf-518e-b369-d417a4f0c36f");
    protected override GH_GetterResult Prompt_Singular(ref EawBuildingSystemsGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawBuildingSystemsGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawModelParam : EawHiddenPersistentParam<EawModelGoo>
{
    public EawModelParam() : base("EawModel", "EawModel", "Complete immutable calculation input model.") { }
    public override Guid ComponentGuid => new("d7afcf95-08ba-5ec5-92b8-93110cf089cc");
    protected override GH_GetterResult Prompt_Singular(ref EawModelGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawModelGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawDiagnosticsParam : EawHiddenPersistentParam<EawDiagnosticsGoo>
{
    public EawDiagnosticsParam() : base("EawDiagnostics", "EawDiagnostics", "Structured diagnostics collection.") { }
    public override Guid ComponentGuid => new("de734800-8ae7-507e-9809-43fdc218eca4");
    protected override GH_GetterResult Prompt_Singular(ref EawDiagnosticsGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawDiagnosticsGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawSourceClosureParam : EawHiddenPersistentParam<EawSourceClosureGoo>
{
    public EawSourceClosureParam() : base("EawSourceClosure", "EawSourceClosure", "Source-closure and reconciliation status.") { }
    public override Guid ComponentGuid => new("f699bd01-4ca8-5adf-815f-4960855f49f4");
    protected override GH_GetterResult Prompt_Singular(ref EawSourceClosureGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawSourceClosureGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawResultParam : EawHiddenPersistentParam<EawResultGoo>
{
    public EawResultParam() : base("EawResult", "EawResult", "All six calculation scenarios and evidence metadata.") { }
    public override Guid ComponentGuid => new("9e3ecad5-4426-56a5-adc0-b4925bbda4ea");
    protected override GH_GetterResult Prompt_Singular(ref EawResultGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawResultGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawScenarioResultParam : EawHiddenPersistentParam<EawScenarioResultGoo>
{
    public EawScenarioResultParam() : base("EawScenarioResult", "EawScenarioResult", "One selected calculation scenario.") { }
    public override Guid ComponentGuid => new("dfd1690d-bda7-58bd-831a-e645091c4fe4");
    protected override GH_GetterResult Prompt_Singular(ref EawScenarioResultGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawScenarioResultGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawResultSummaryParam : EawHiddenPersistentParam<EawResultSummaryGoo>
{
    public EawResultSummaryParam() : base("EawResultSummary", "EawResultSummary", "Annual indicator summary.") { }
    public override Guid ComponentGuid => new("00fd63f3-e77f-5374-ac09-0e2bcd4c402b");
    protected override GH_GetterResult Prompt_Singular(ref EawResultSummaryGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawResultSummaryGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawMonthlySeriesParam : EawHiddenPersistentParam<EawMonthlySeriesGoo>
{
    public EawMonthlySeriesParam() : base("EawMonthlySeries", "EawMonthlySeries", "Typed 12-month metric series.") { }
    public override Guid ComponentGuid => new("866e2153-0ab5-5882-ba43-567ead770d70");
    protected override GH_GetterResult Prompt_Singular(ref EawMonthlySeriesGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawMonthlySeriesGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawCarrierLedgerParam : EawHiddenPersistentParam<EawCarrierLedgerGoo>
{
    public EawCarrierLedgerParam() : base("EawCarrierLedger", "EawCarrierLedger", "Carrier- and service-resolved monthly ledger.") { }
    public override Guid ComponentGuid => new("5c8c5aab-5b4e-593b-8b0d-eaccdde41d4a");
    protected override GH_GetterResult Prompt_Singular(ref EawCarrierLedgerGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawCarrierLedgerGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawComplianceResultParam : EawHiddenPersistentParam<EawComplianceResultGoo>
{
    public EawComplianceResultParam() : base("EawComplianceResult", "EawComplianceResult", "Requirement checks and compliance decision.") { }
    public override Guid ComponentGuid => new("b6368e48-868d-549f-a2bb-68f94ed84bd2");
    protected override GH_GetterResult Prompt_Singular(ref EawComplianceResultGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawComplianceResultGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawComparisonResultParam : EawHiddenPersistentParam<EawComparisonResultGoo>
{
    public EawComparisonResultParam() : base("EawComparisonResult", "EawComparisonResult", "Typed comparison of two results.") { }
    public override Guid ComponentGuid => new("26468898-e642-5f47-89eb-93bd945a5efa");
    protected override GH_GetterResult Prompt_Singular(ref EawComparisonResultGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawComparisonResultGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawValidationReplayResultParam : EawHiddenPersistentParam<EawValidationReplayResultGoo>
{
    public EawValidationReplayResultParam() : base("EawValidationReplayResult", "EawValidationReplayResult", "Validation-only replay result.") { }
    public override Guid ComponentGuid => new("107f89ed-0377-5260-b381-e7a312860fd6");
    protected override GH_GetterResult Prompt_Singular(ref EawValidationReplayResultGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawValidationReplayResultGoo> values) => GH_GetterResult.cancel;
}

public sealed class EawIdentityCheckResultParam : EawHiddenPersistentParam<EawIdentityCheckResultGoo>
{
    public EawIdentityCheckResultParam() : base("EawIdentityCheckResult", "EawIdentityCheckResult", "Balance and identity verification result.") { }
    public override Guid ComponentGuid => new("33114729-8a2c-5ec1-8af5-cd61bc2b63d7");
    protected override GH_GetterResult Prompt_Singular(ref EawIdentityCheckResultGoo value) => GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<EawIdentityCheckResultGoo> values) => GH_GetterResult.cancel;
}

public static class EawParameterFactory
{
    public static IGH_Param Create(string typeId) => typeId switch
    {
        "eaw.gh.project-metadata" => new EawProjectMetadataParam(),
        "eaw.gh.location" => new EawLocationParam(),
        "eaw.gh.use-profile" => new EawUseProfileParam(),
        "eaw.gh.zone-use" => new EawZoneUseParam(),
        "eaw.gh.zone" => new EawZoneParam(),
        "eaw.gh.opaque-construction" => new EawOpaqueConstructionParam(),
        "eaw.gh.material-layer" => new EawMaterialLayerParam(),
        "eaw.gh.window-construction" => new EawWindowConstructionParam(),
        "eaw.gh.fixed-shading" => new EawFixedShadingParam(),
        "eaw.gh.solar-protection" => new EawSolarProtectionParam(),
        "eaw.gh.opaque-surface" => new EawOpaqueSurfaceParam(),
        "eaw.gh.window" => new EawWindowParam(),
        "eaw.gh.thermal-bridge" => new EawThermalBridgeParam(),
        "eaw.gh.building" => new EawBuildingParam(),
        "eaw.gh.ventilation" => new EawVentilationParam(),
        "eaw.gh.lighting-system" => new EawLightingSystemParam(),
        "eaw.gh.heat-emission" => new EawHeatEmissionParam(),
        "eaw.gh.heating-distribution" => new EawHeatingDistributionParam(),
        "eaw.gh.heating-storage" => new EawHeatingStorageParam(),
        "eaw.gh.dhw-system" => new EawDhwSystemParam(),
        "eaw.gh.heat-generator" => new EawHeatGeneratorParam(),
        "eaw.gh.heating-system" => new EawHeatingSystemParam(),
        "eaw.gh.rlt-system" => new EawRltSystemParam(),
        "eaw.gh.cooling-distribution" => new EawCoolingDistributionParam(),
        "eaw.gh.cooling-generator" => new EawCoolingGeneratorParam(),
        "eaw.gh.cooling-system" => new EawCoolingSystemParam(),
        "eaw.gh.solar-thermal-system" => new EawSolarThermalSystemParam(),
        "eaw.gh.photovoltaic-system" => new EawPhotovoltaicSystemParam(),
        "eaw.gh.battery-system" => new EawBatterySystemParam(),
        "eaw.gh.chp-system" => new EawChpSystemParam(),
        "eaw.gh.building-systems" => new EawBuildingSystemsParam(),
        "eaw.gh.model" => new EawModelParam(),
        "eaw.gh.diagnostics" => new EawDiagnosticsParam(),
        "eaw.gh.source-closure" => new EawSourceClosureParam(),
        "eaw.gh.result" => new EawResultParam(),
        "eaw.gh.scenario-result" => new EawScenarioResultParam(),
        "eaw.gh.result-summary" => new EawResultSummaryParam(),
        "eaw.gh.monthly-series" => new EawMonthlySeriesParam(),
        "eaw.gh.carrier-ledger" => new EawCarrierLedgerParam(),
        "eaw.gh.compliance-result" => new EawComplianceResultParam(),
        "eaw.gh.comparison-result" => new EawComparisonResultParam(),
        "eaw.gh.validation-replay-result" => new EawValidationReplayResultParam(),
        "eaw.gh.identity-check-result" => new EawIdentityCheckResultParam(),
        _ => throw new ArgumentOutOfRangeException(nameof(typeId), typeId, "Unknown canonical EAW Goo type."),
    };
}