using Grasshopper.Kernel;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Parameters;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Components;

internal static class TechnicalSystemAuthoringFactory
{
    internal static IReadOnlyList<EawZone> RequiredZones(IGH_DataAccess da, int index)
    {
        var zones = EawDataAccess.ContractList<EawZone>(da, index)
            .Where(x => !x.IsPlaceholder && x.CoreZone is not null)
            .ToArray();
        if (zones.Length == 0) throw new ArgumentException("At least one resolved EAW Zone is required.");
        if (zones.Select(x => x.CoreZone!.Id).Distinct().Count() != zones.Length)
            throw new ArgumentException("Zone list contains duplicate ZoneId values.");
        return zones;
    }

    internal static EawHeatingSystem BuildHeating(
        IReadOnlyList<EawZone> zones,
        EawHeatEmission emission,
        EawHeatingDistribution? distribution,
        EawHeatingStorage? storage,
        EawHeatGenerator generator,
        List<EawDiagnosticEntry> diagnostics)
    {
        if (emission.Data is null || emission.IsPlaceholder) throw new ArgumentException("A valid Heat Emission definition is required.");
        if (generator.Data is null || generator.IsPlaceholder) throw new ArgumentException("A valid Heat Generator is required.");

        BuildingModelComponentRuntime.ValidateSameZoneSet(zones.Select(x => x.CoreZone!.Id), emission.Data.ZoneIds, "heat emission", diagnostics);

        var preset = BuildingModelComponentRuntime.ResolveDetailedPreset(zones, generator.Data, diagnostics);
        var metadata = H5056HeatingDhwCatalog.Metadata(preset);
        BuildingModelComponentRuntime.ValidatePresetZoneFamily(metadata, zones, diagnostics);
        var overrides = generator.Data.Overrides with
        {
            HeatingFlowTemperatureCelsius = emission.Data.DesignSupplyTemperatureCelsius ?? generator.Data.Overrides.HeatingFlowTemperatureCelsius,
            HeatingReturnTemperatureCelsius = emission.Data.DesignReturnTemperatureCelsius ?? generator.Data.Overrides.HeatingReturnTemperatureCelsius,
        };
        var storageTopology = storage?.Data is null
            ? Array.Empty<H5056StorageTopologyDescriptor>()
            : new[]
            {
                new H5056StorageTopologyDescriptor(
                    H5056StorageServiceRole.SpaceHeating,
                    storage.Data.StorageTypeId,
                    storage.Data.VolumeLitres,
                    storage.Data.LocationId,
                    "Stage D detailed heating storage")
                    .Validate()
            };
        var generatorClassification = new H5056GeneratorClassification(
            generator.Data.GeneratorKind,
            generator.Data.EnergyCarrier,
            generator.Data.TypeId,
            generator.Data.YearClassId,
            generator.Data.RatedPowerKilowatts)
        {
            Section18BoilerSelector = generator.Data.Section18BoilerSelector
        };
        var definitions = zones.Select(z => new H5056HeatingDhwDefinition(
            z.CoreZone!.Id,
            preset,
            "Stage D independent Heating authoring; DHW is not embedded in the Heating object.",
            overrides)
        {
            DwellingUnitContext = new H5056DwellingUnitContext(z.NumberOfDwellingUnits).Validate(),
            StorageTopology = storageTopology,
            SurfaceHeatingEnvelopeAssociations = emission.Data.SurfaceHeatingEnvelopeAssociations
                .Where(x => x.ZoneId == z.CoreZone.Id).ToArray(),
            GeneratorClassification = generatorClassification,
            HeatingDistributionAuthoring = distribution?.Data?.CoreDefinition,
            HeatingStorageAuthoring = storage?.Data?.CoreDefinition,
        }).ToArray();
        var defaults = H5056NormativeDefaults.Resolve(metadata);
        var sourceClosed = generator.Data.SourceInputsClosed && emission.Data.SourceInputsClosed &&
                           (distribution?.Data?.SourceInputsClosed ?? true) &&
                           (storage?.Data?.SourceInputsClosed ?? true) &&
                           defaults.SourceInputsClosed;
        if (!sourceClosed)
            diagnostics.Add(EawDiagnosticsFactory.Warning(
                DiagnosticCodes.HeatingSourceInputsOpen,
                "Heating is typed and executable through a registered H 5056 route, but one or more authored subcomponents/default rows remain source-open."));
        diagnostics.Add(EawDiagnosticsFactory.Info(
            DiagnosticCodes.HeatingIndependentOwnership,
            "Stage-D Heating owns space-heating equipment only. DHW is intentionally not embedded in EawHeatingSystemData.Dhw."));

        var data = new EawHeatingSystemData(
            zones.Select(x => x.CoreZone!.Id).ToArray(),
            emission.Data,
            distribution?.Data,
            storage?.Data,
            generator.Data,
            null,
            definitions,
            preset,
            sourceClosed,
            $"Stage D Heating → {metadata.DisplayName}. {defaults.SourceNote}");
        return new EawHeatingSystem(
            $"Heating · {metadata.DisplayName}; zones={zones.Count}; source-closed={sourceClosed}",
            EawFingerprint.Of(data),
            diagnostics.Any(IsError)) { Data = data };
    }

    internal static EawDhwSystem BuildDhw(
        IReadOnlyList<EawZone> zones,
        EawHeatingDistribution? distribution,
        EawHeatingStorage? storage,
        EawHeatGenerator generator,
        bool circulation,
        List<EawDiagnosticEntry> diagnostics)
    {
        if (generator.Data is null || generator.IsPlaceholder) throw new ArgumentException("A valid Heat Generator is required for DHW.");
        var sourceClosed = generator.Data.SourceInputsClosed &&
                           (distribution?.Data?.SourceInputsClosed ?? true) &&
                           (storage?.Data?.SourceInputsClosed ?? true);
        var data = new EawDhwSystemData(
            zones.Select(x => x.CoreZone!.Id).ToArray(),
            distribution?.Data,
            storage?.Data,
            generator.Data,
            circulation,
            sourceClosed,
            "Stage D independent DHW authoring. Heating and DHW ownership are separate even when both reference the same physical generator.");
        diagnostics.Add(EawDiagnosticsFactory.Info(
            DiagnosticCodes.DhwIndependentOwnership,
            "DHW is a first-class subsystem. Sharing a Heat Generator object with Heating is permitted; embedding DHW inside Heating is not."));
        return new EawDhwSystem(
            $"DHW; zones={zones.Count}; generator={generator.Data.GeneratorKind}; circulation={circulation}",
            EawFingerprint.Of(data),
            diagnostics.Any(IsError)) { Data = data };
    }

    internal static EawCoolingGenerator BuildCoolingGenerator(
        string typeToken,
        double capacity,
        double? declaredRatio,
        string? rejection,
        List<EawDiagnosticEntry> diagnostics)
    {
        if (!double.IsFinite(capacity) || capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), "Rated cooling capacity must be finite and > 0 kW.");
        if (declaredRatio.HasValue && (!double.IsFinite(declaredRatio.Value) || declaredRatio.Value <= 0))
            throw new ArgumentOutOfRangeException(nameof(declaredRatio), "Declared EER/COP/thermal ratio must be finite and > 0.");

        var token = SystemPresetCatalog.Normalize(typeToken);
        var kind = token switch
        {
            "AIR_COOLED_ROOM_COMPRESSION" => H5058CoolingSystemKind.AirCooledRoomCompression,
            "WATER_COOLED_CENTRAL_COMPRESSION" => H5058CoolingSystemKind.WaterCooledCentralCompression,
            "RLT_PLUS_FANCOIL_COMPRESSION" => H5058CoolingSystemKind.RltPlusFanCoilCompression,
            "ABSORPTION_ACTIVATED_SLAB" => H5058CoolingSystemKind.AbsorptionActivatedSlab,
            "DISTRICT_COOLING" => H5058CoolingSystemKind.DistrictCooling,
            _ => H5058CoolingSystemKind.None,
        };
        if (kind == H5058CoolingSystemKind.None)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.CoolingGeneratorTypeUnknown, $"Unknown/source-open cooling generator type '{typeToken}'."));

        var carrier = kind switch
        {
            H5058CoolingSystemKind.AirCooledRoomCompression => H5050EnergyCarrier.Electricity,
            H5058CoolingSystemKind.WaterCooledCentralCompression => H5050EnergyCarrier.Electricity,
            H5058CoolingSystemKind.RltPlusFanCoilCompression => H5050EnergyCarrier.Electricity,
            // Source-backed H 5058-2 validation variant 4 owns this thermal-energy carrier.
            H5058CoolingSystemKind.AbsorptionActivatedSlab => H5050EnergyCarrier.DistrictHeatRenewable,
            // Stage 6E.5: physical district cooling is never renewable district HEAT.
            // Retain an unrated carrier through the H5058 ledger; H5050 conversion fails closed.
            H5058CoolingSystemKind.DistrictCooling => H5050EnergyCarrier.DistrictCoolingUnrated,
            _ => H5050EnergyCarrier.Electricity,
        };
        var machine = new H5058GeneratorMachineDefinition(
            "STAGED-CGEN-" + EawFingerprint.Short(new { token, capacity, declaredRatio, rejection }),
            capacity,
            kind,
            DeclaredEnergyEfficiencyRatio: kind is H5058CoolingSystemKind.AbsorptionActivatedSlab or H5058CoolingSystemKind.DistrictCooling ? null : declaredRatio,
            DeclaredAbsorptionThermalRatio: kind == H5058CoolingSystemKind.AbsorptionActivatedSlab ? declaredRatio : null,
            UseNormativeDefaults: !declaredRatio.HasValue);
        var sourceClosed = kind != H5058CoolingSystemKind.None &&
                           (declaredRatio.HasValue || kind is H5058CoolingSystemKind.DistrictCooling or H5058CoolingSystemKind.AbsorptionActivatedSlab);
        diagnostics.Add(EawDiagnosticsFactory.Info(
            DiagnosticCodes.CoolingGeneratorTyped,
            $"Carrier is technology-owned: {kind} → {carrier}. No independent carrier selector exists."));
        if (kind == H5058CoolingSystemKind.AbsorptionActivatedSlab)
            diagnostics.Add(EawDiagnosticsFactory.Info(
                DiagnosticCodes.CoolingGeneratorSourceOpen,
                "Absorption carrier follows the certified H 5058-2 variant-4 contract (DistrictHeatRenewable); it is not inferred from a user-selectable generic carrier."));

        var data = new EawCoolingGeneratorData(
            kind,
            carrier,
            capacity,
            declaredRatio,
            rejection,
            machine,
            sourceClosed,
            "Stage D cooling-generator authoring with technology-owned carrier semantics.");
        return new EawCoolingGenerator(
            $"{kind}; {capacity:0.###} kW; carrier={carrier}; performance={(declaredRatio?.ToString("0.###") ?? "normative")}",
            EawFingerprint.Of(data),
            diagnostics.Any(IsError)) { Data = data };
    }

    internal static EawCoolingSystem BuildCooling(
        IReadOnlyList<EawZone> zones,
        string emissionId,
        EawCoolingDistribution? distribution,
        EawHeatingStorage? storage,
        EawCoolingGenerator generator,
        EawRltSystem? rlt,
        List<EawDiagnosticEntry> diagnostics)
    {
        if (generator.Data is null || generator.IsPlaceholder) throw new ArgumentException("A valid Cooling Generator is required.");
        if (string.IsNullOrWhiteSpace(emissionId)) throw new ArgumentException("Cooling emission type is required.");
        var definition = BuildingModelComponentRuntime.BuildCoolingDefinition(
            zones.Select(x => x.CoreZone!.Id).ToArray(),
            emissionId.Trim(),
            distribution?.Data,
            storage?.Data,
            generator.Data,
            rlt?.Data,
            diagnostics);
        var sourceClosed = generator.Data.SourceInputsClosed &&
                           (distribution?.Data?.SourceInputsClosed ?? true) &&
                           (rlt?.Data?.SourceInputsClosed ?? true) &&
                           definition.SourceInputsClosed;
        var data = new EawCoolingSystemData(
            zones.Select(x => x.CoreZone!.Id).ToArray(),
            emissionId.Trim(),
            distribution?.Data,
            storage?.Data,
            generator.Data,
            rlt?.Data,
            definition,
            sourceClosed,
            definition.SourceNote);
        return new EawCoolingSystem(
            $"Cooling · {definition.SystemKind}; emission={emissionId}; zones={zones.Count}; source-closed={sourceClosed}",
            EawFingerprint.Of(data),
            diagnostics.Any(IsError)) { Data = data };
    }

    internal static bool IsError(EawDiagnosticEntry x) =>
        string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase);
}

public sealed class HeatingAssemblerComponent : GH_Component
{
    public HeatingAssemblerComponent() : base(
        "Heating", "Heating",
        "Stage-D custom Heating assembler. Space-heating equipment only; DHW is a separate subsystem connected independently to Systems.",
        "EAW", UiNormalization.SystemsPanel) { }
    public override Guid ComponentGuid => new("4ea0d5b7-7e60-5495-b701-9d09133595b1");
    public override GH_Exposure Exposure => GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        var i=p.AddParameter(new EawZoneParam(), "Zones", "Zones", "Zones served by this Heating subsystem.", GH_ParamAccess.list); p[i].Optional=false;
        i=p.AddParameter(new EawHeatEmissionParam(), "Heat Emission", "Emission", "Heat-emission subsystem.", GH_ParamAccess.item); p[i].Optional=false;
        i=p.AddParameter(new EawHeatingDistributionParam(), "Distribution", "Distribution", "Optional heating distribution.", GH_ParamAccess.item); p[i].Optional=true;
        i=p.AddParameter(new EawHeatingStorageParam(), "Storage", "Storage", "Optional space-heating storage.", GH_ParamAccess.item); p[i].Optional=true;
        i=p.AddParameter(new EawHeatGeneratorParam(), "Generator", "Generator", "Heating generator. Energy carrier belongs to this generator.", GH_ParamAccess.item); p[i].Optional=false;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddParameter(new EawHeatingSystemParam(), "Heating", "Heating", "Canonical custom Heating subsystem.", GH_ParamAccess.item);
        p.AddGenericParameter("Diagnostics", "Diagnostics", "Stage-D Heating diagnostics.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        try
        {
            var diagnostics=new List<EawDiagnosticEntry>();
            var zones=TechnicalSystemAuthoringFactory.RequiredZones(da,0);
            if(!EawDataAccess.Contract<EawHeatEmission>(da,1,out var emission)) throw new ArgumentException("Heat Emission is required.");
            EawDataAccess.Contract<EawHeatingDistribution>(da,2,out var distribution);
            EawDataAccess.Contract<EawHeatingStorage>(da,3,out var storage);
            if(!EawDataAccess.Contract<EawHeatGenerator>(da,4,out var generator)) throw new ArgumentException("Generator is required.");
            var value=TechnicalSystemAuthoringFactory.BuildHeating(zones,emission,distribution,storage,generator,diagnostics);
            da.SetData(0,new EawHeatingSystemGoo(value));
            da.SetData(1,new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Heating",diagnostics)));
            if(value.IsPlaceholder) AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Heating is fail-closed. Inspect Diagnostics.");
        }
        catch(Exception ex){ AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message); }
    }
}

public sealed class DhwAssemblerComponent : GH_Component
{
    public DhwAssemblerComponent() : base(
        "DHW", "DHW",
        "Stage-D independent domestic-hot-water subsystem. It may share a generator definition with Heating without being embedded in Heating.",
        "EAW", UiNormalization.SystemsPanel) { }
    public override Guid ComponentGuid => new("47bffcf3-beba-5fe2-a6b4-2bb0937c7a5a");
    public override GH_Exposure Exposure => GH_Exposure.quarternary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        var i=p.AddParameter(new EawZoneParam(), "Zones", "Zones", "Zones served by DHW.", GH_ParamAccess.list); p[i].Optional=false;
        i=p.AddParameter(new EawHeatingDistributionParam(), "Distribution", "Distribution", "Optional DHW distribution definition.", GH_ParamAccess.item); p[i].Optional=true;
        i=p.AddParameter(new EawHeatingStorageParam(), "Storage", "Storage", "Optional DHW storage definition.", GH_ParamAccess.item); p[i].Optional=true;
        i=p.AddParameter(new EawHeatGeneratorParam(), "Generator", "Generator", "DHW heat generator.", GH_ParamAccess.item); p[i].Optional=false;
        i=p.AddBooleanParameter("Circulation", "Circulation", "DHW circulation present.", GH_ParamAccess.item); p[i].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddParameter(new EawDhwSystemParam(), "DHW", "DHW", "Canonical custom DHW subsystem.", GH_ParamAccess.item);
        p.AddGenericParameter("Diagnostics", "Diagnostics", "Stage-D DHW diagnostics.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        try
        {
            var diagnostics=new List<EawDiagnosticEntry>();
            var zones=TechnicalSystemAuthoringFactory.RequiredZones(da,0);
            EawDataAccess.Contract<EawHeatingDistribution>(da,1,out var distribution);
            EawDataAccess.Contract<EawHeatingStorage>(da,2,out var storage);
            if(!EawDataAccess.Contract<EawHeatGenerator>(da,3,out var generator)) throw new ArgumentException("Generator is required.");
            var value=TechnicalSystemAuthoringFactory.BuildDhw(zones,distribution,storage,generator,EawDataAccess.Boolean(da,4,false),diagnostics);
            da.SetData(0,new EawDhwSystemGoo(value));
            da.SetData(1,new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("DHW",diagnostics)));
        }
        catch(Exception ex){ AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message); }
    }
}

public sealed class CoolingGeneratorComponent : GH_Component
{
    public CoolingGeneratorComponent() : base(
        "Cooling Generator", "C Generator",
        "Stage-D cooling generator. Energy carrier is resolved from the selected technology; there is no unrestricted carrier input.",
        "EAW", UiNormalization.SystemsPanel) { }
    public override Guid ComponentGuid => new("aa9358ac-637d-5707-a0fd-7f41257a2053");
    public override GH_Exposure Exposure => GH_Exposure.septenary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Generator Type", "Type", "Source-registered cooling technology.", GH_ParamAccess.item);
        p.AddNumberParameter("Rated Capacity", "Capacity", "Rated cooling capacity [kW].", GH_ParamAccess.item);
        var i=p.AddNumberParameter("EER / COP Override", "EER/COP", "Optional declared EER/COP or absorption thermal ratio.", GH_ParamAccess.item); p[i].Optional=true;
        i=p.AddTextParameter("Rejection System ID", "Rejection", "Optional source-supported heat-rejection identifier.", GH_ParamAccess.item); p[i].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddParameter(new EawCoolingGeneratorParam(), "Cooling Generator", "Generator", "Typed cooling generator with technology-owned carrier.", GH_ParamAccess.item);
        p.AddGenericParameter("Diagnostics", "Diagnostics", "Stage-D cooling-generator diagnostics.", GH_ParamAccess.item);
    }
    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,0,"Generator Type",new[]
        {
            V("Air-cooled room compression","AIR_COOLED_ROOM_COMPRESSION",true),
            V("Water-cooled central compression","WATER_COOLED_CENTRAL_COMPRESSION"),
            V("RLT + fan-coil compression","RLT_PLUS_FANCOIL_COMPRESSION"),
            V("Absorption + activated slab","ABSORPTION_ACTIVATED_SLAB"),
            V("District cooling","DISTRICT_COOLING"),
        });
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        try
        {
            var diagnostics=new List<EawDiagnosticEntry>();
            var value=TechnicalSystemAuthoringFactory.BuildCoolingGenerator(
                EawDataAccess.Text(da,0,"AIR_COOLED_ROOM_COMPRESSION"),
                EawDataAccess.Number(da,1,0),
                EawDataAccess.NullableNumber(da,2),
                string.IsNullOrWhiteSpace(EawDataAccess.Text(da,3))?null:EawDataAccess.Text(da,3),
                diagnostics);
            da.SetData(0,new EawCoolingGeneratorGoo(value));
            da.SetData(1,new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Cooling Generator",diagnostics)));
            if(value.IsPlaceholder) AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Cooling Generator is fail-closed. Inspect Diagnostics.");
        }
        catch(Exception ex){ AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message); }
    }
    private static EawValueListItemSpec V(string label,string token,bool selected=false)=>new(label,$"\"{token}\"",selected);
}

public sealed class CoolingAssemblerComponent : GH_Component
{
    public CoolingAssemblerComponent() : base(
        "Cooling", "Cooling",
        "Stage-D custom Cooling assembler. Generator carrier is already fixed by the Cooling Generator technology.",
        "EAW", UiNormalization.SystemsPanel) { }
    public override Guid ComponentGuid => new("16ae3479-5327-5c4b-b563-32105c824017");
    public override GH_Exposure Exposure => GH_Exposure.septenary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        var i=p.AddParameter(new EawZoneParam(), "Zones", "Zones", "Zones served by Cooling.", GH_ParamAccess.list); p[i].Optional=false;
        p.AddTextParameter("Emission Type ID", "Emission", "Cooling emission/topology identifier.", GH_ParamAccess.item);
        i=p.AddParameter(new EawCoolingDistributionParam(), "Distribution", "Distribution", "Optional cooling distribution.", GH_ParamAccess.item); p[i].Optional=true;
        i=p.AddParameter(new EawHeatingStorageParam(), "Storage", "Storage", "Optional source-supported thermal storage.", GH_ParamAccess.item); p[i].Optional=true;
        i=p.AddParameter(new EawCoolingGeneratorParam(), "Generator", "Generator", "Cooling generator.", GH_ParamAccess.item); p[i].Optional=false;
        i=p.AddParameter(new EawRltSystemParam(), "RLT Link", "RLT", "Optional RLT system link for combined cooling topologies.", GH_ParamAccess.item); p[i].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddParameter(new EawCoolingSystemParam(), "Cooling", "Cooling", "Canonical custom Cooling subsystem.", GH_ParamAccess.item);
        p.AddGenericParameter("Diagnostics", "Diagnostics", "Stage-D Cooling diagnostics.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        try
        {
            var diagnostics=new List<EawDiagnosticEntry>();
            var zones=TechnicalSystemAuthoringFactory.RequiredZones(da,0);
            EawDataAccess.Contract<EawCoolingDistribution>(da,2,out var distribution);
            EawDataAccess.Contract<EawHeatingStorage>(da,3,out var storage);
            if(!EawDataAccess.Contract<EawCoolingGenerator>(da,4,out var generator)) throw new ArgumentException("Cooling Generator is required.");
            EawDataAccess.Contract<EawRltSystem>(da,5,out var rlt);
            var value=TechnicalSystemAuthoringFactory.BuildCooling(zones,EawDataAccess.Text(da,1),distribution,storage,generator,rlt,diagnostics);
            da.SetData(0,new EawCoolingSystemGoo(value));
            da.SetData(1,new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Cooling",diagnostics)));
            if(value.IsPlaceholder) AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Cooling is fail-closed. Inspect Diagnostics.");
        }
        catch(Exception ex){ AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message); }
    }
}
