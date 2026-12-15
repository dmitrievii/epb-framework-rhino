using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Parameters;
using IVANCALC.Epb.Core.Performance;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;

namespace IVANCALC.Eaw.Grasshopper.Components;

public sealed class EawProjectMetadataComponent : EawContractComponent
{
    private const string Id = "eaw.project.metadata";
    public EawProjectMetadataComponent() : base(Id) { }
    public override Guid ComponentGuid => new("527da24b-48bb-5084-8fad-fcd82efb02c5");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawProjectLocationComponent : EawContractComponent
{
    private const string Id = "eaw.project.location";
    public EawProjectLocationComponent() : base(Id) { }
    public override Guid ComponentGuid => new("8c74158e-5813-5bd7-bc3e-1333cf7ba874");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Retired from the public workflow; Climate owns location + climate authoring.
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}


public sealed class EawProjectModelComponent : EawContractComponent
{
    private const string Id = "eaw.project.model";
    public EawProjectModelComponent() : base(Id) { }
    public override Guid ComponentGuid => new("41f58211-c0fe-50a9-853e-6498bedf3dcc");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage C legacy shim; canonical production successor is EPB Model.
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawGeometryZoneComponent : EawContractComponent
{
    private const string Id = "eaw.geometry.zone";
    public EawGeometryZoneComponent() : base(Id) { }
    public override Guid ComponentGuid => new("fe5794e8-9e8c-5957-9f40-f5b1698693a5");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawGeometryMaterialLayerComponent : EawContractComponent
{
    private const string Id = "eaw.geometry.material-layer";
    public EawGeometryMaterialLayerComponent() : base(Id) { }
    public override Guid ComponentGuid => new("82c31ea0-9f78-5f5d-a4cf-699955557173");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawGeometryOpaqueConstructionComponent : EawContractComponent
{
    private const string Id = "eaw.geometry.opaque-construction";
    public EawGeometryOpaqueConstructionComponent() : base(Id) { }
    public override Guid ComponentGuid => new("06abd34e-c0f0-58d8-9599-e4fff91f94b7");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,4,"Mass Distribution",new[]
        {
            new EawValueListItemSpec("Auto — layer pattern","\"AUTO\"",true),
            new EawValueListItemSpec("I — mass inside","\"I\"",false),
            new EawValueListItemSpec("E — mass outside","\"E\"",false),
            new EawValueListItemSpec("IE — mass both sides","\"IE\"",false),
            new EawValueListItemSpec("D — distributed","\"D\"",false),
            new EawValueListItemSpec("M — manual special","\"M\"",false),
        });
        EawCanvasControlFactory.ScheduleValueList(document,this,5,"Surface Colour",new[]
        {
            new EawValueListItemSpec("Light — αsol=0.30","\"LIGHT\"",false),
            new EawValueListItemSpec("Intermediate — αsol=0.60","\"INTERMEDIATE\"",true),
            new EawValueListItemSpec("Dark — αsol=0.90","\"DARK\"",false),
        });
    }
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawGeometryWindowConstructionComponent : EawContractComponent
{
    private const string Id = "eaw.geometry.window-construction";
    public EawGeometryWindowConstructionComponent() : base(Id) { }
    public override Guid ComponentGuid => new("bee7dd61-24eb-5dc9-ac42-65608b436ac4");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawGeometryFixedShadingComponent : EawContractComponent
{
    private const string Id = "eaw.geometry.fixed-shading";
    public EawGeometryFixedShadingComponent() : base(Id) { }
    public override Guid ComponentGuid => new("4b37d4b2-07b1-52aa-8642-0304710e789d");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawGeometrySolarProtectionComponent : EawContractComponent
{
    private const string Id = "eaw.geometry.solar-protection";
    public EawGeometrySolarProtectionComponent() : base(Id) { }
    public override Guid ComponentGuid => new("90b6ceb3-2dc9-5c09-8228-0ded93377df5");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawGeometryOpaqueSurfaceComponent : EawContractComponent
{
    private const string Id = "eaw.geometry.opaque-surface";
    public EawGeometryOpaqueSurfaceComponent() : base(Id) { }
    public override Guid ComponentGuid => new("e22df672-f344-50f1-8569-545362bc56c1");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawGeometryWindowComponent : EawContractComponent
{
    private const string Id = "eaw.geometry.window";
    public EawGeometryWindowComponent() : base(Id) { }
    public override Guid ComponentGuid => new("b840362e-9b1a-51ef-8a07-d206e2eb627c");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawGeometryThermalBridgeComponent : EawContractComponent
{
    private const string Id = "eaw.geometry.thermal-bridge";
    public EawGeometryThermalBridgeComponent() : base(Id) { }
    public override Guid ComponentGuid => new("edeb7e0c-da66-5092-bb95-67ebcfecbb1d");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawGeometryBuildingComponent : EawContractComponent
{
    private const string Id = "eaw.geometry.building";
    public EawGeometryBuildingComponent() : base(Id) { }
    public override Guid ComponentGuid => new("00e58afa-264c-5d82-b120-15279d1e0410");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawProfileZoneUseComponent : EawContractComponent
{
    private const string Id = "eaw.profile.zone-use";
    public EawProfileZoneUseComponent() : base(Id) { }
    public override Guid ComponentGuid => new("b7c9d519-5726-576f-92bc-d1bd7ba846c9");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawProfileVentilationComponent : EawContractComponent
{
    private const string Id = "eaw.profile.ventilation";
    public EawProfileVentilationComponent() : base(Id) { }
    public override Guid ComponentGuid => new("13b06907-5e5d-5b1f-ae9f-a04f8e73a58f");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawProfileLightingComponent : EawContractComponent
{
    private const string Id = "eaw.profile.lighting";
    public EawProfileLightingComponent() : base(Id) { }
    public override Guid ComponentGuid => new("599a7219-ac12-5b22-819d-30ea74fe34bb");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemPresetsComponent : EawContractComponent
{
    private const string Id = "eaw.system.presets";
    public EawSystemPresetsComponent() : base(Id) { }
    public override Guid ComponentGuid => new("b2f02952-56c2-5b9f-88c5-efa966c8cab5");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage D compatibility shim; replaced by canonical Systems
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 5, "Thermal Bridge Policy", new[]
        {
            new EawValueListItemSpec("Automatic", "\"AUTOMATIC\"", true),
            new EawValueListItemSpec("Normative Simplified", "\"NORMATIVE SIMPLIFIED\"", false),
            new EawValueListItemSpec("Detailed ψ/χ", "\"DETAILED\"", false),
        });
    }
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemBuildingSystemsComponent : EawContractComponent
{
    private const string Id = "eaw.system.building-systems";
    public EawSystemBuildingSystemsComponent() : base(Id) { }
    public override Guid ComponentGuid => new("832df45b-03a9-5704-8b97-d6b6655e04b1");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage D compatibility shim; replaced by canonical Systems
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawUniversalUnpackComponent : EawContractComponent
{
    private const string Id = "eaw.utility.unpack";
    public EawUniversalUnpackComponent() : base(Id) { }
    public override Guid ComponentGuid => new("47b1c57a-4ba7-51fe-9d00-99d15f8024f9");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawRenewableSolarThermalComponent : EawContractComponent
{
    private const string Id = "eaw.renewable.solar-thermal";
    public EawRenewableSolarThermalComponent() : base(Id) { }
    public override Guid ComponentGuid => new("d16dad9e-e013-531f-81a2-372d20bfbd92");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage D compatibility shim; replaced by canonical renewable authoring
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawRenewablePhotovoltaicComponent : EawContractComponent
{
    private const string Id = "eaw.renewable.photovoltaic";
    public EawRenewablePhotovoltaicComponent() : base(Id) { }
    public override Guid ComponentGuid => new("1a3c6ac4-d8fa-5a7f-943f-56b05c47eccd");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage D compatibility shim; replaced by canonical renewable authoring
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawRenewableBatteryComponent : EawContractComponent
{
    private const string Id = "eaw.renewable.battery";
    public EawRenewableBatteryComponent() : base(Id) { }
    public override Guid ComponentGuid => new("4d5e1f71-6642-501c-9c26-547c4e382fed");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawRenewableChpFuelCellComponent : EawContractComponent
{
    private const string Id = "eaw.renewable.chp-fuel-cell";
    public EawRenewableChpFuelCellComponent() : base(Id) { }
    public override Guid ComponentGuid => new("5faa939b-9c36-5976-b921-d67f794e7184");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawCalculateValidateModelComponent : EawContractComponent
{
    private const string Id = "eaw.calculate.validate-model";
    public EawCalculateValidateModelComponent() : base(Id) { }
    public override Guid ComponentGuid => new("8029d20a-3cf9-5695-9d0d-b968c0f4c219");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawCalculateCompleteComponent : EawTaskContractComponent<EnergyAssessmentExecution>
{
    private const string Id = "eaw.calculate.complete";
    private string _lastModelAvailabilityKey = string.Empty;
    private EawCalculationResultData? _ref14d3Inspection;
    internal IReadOnlyList<PropertyValue> ReferenceEquipmentInspection()=>EquipmentResultProjection.ReferenceRows(_ref14d3Inspection);
#if !GRASSHOPPER_STUBS
    protected override void AppendAdditionalComponentMenuItems(System.Windows.Forms.ToolStripDropDown menu)
    {
        base.AppendAdditionalComponentMenuItems(menu);
        var item=new System.Windows.Forms.ToolStripMenuItem("Inspect Ref / Zul — last completed result"){Enabled=_ref14d3Inspection?.NwgIndependentComparison is not null};
        item.Click+=(_,_)=>EquipmentDialog.Show("Ref / Zul — last completed result",ReferenceEquipmentInspection(),Array.Empty<EquipmentInputProjection.Curve>(),_=>false,_=>{},ReferenceEquipmentInspection);
        menu.Items.Add(item);
    }
#endif
    public EawCalculateCompleteComponent() : base(Id) { }
    public override Guid ComponentGuid => new("fa3c305d-a701-5479-bcc3-73e5e9c327ce");
    protected override void RegisterInputParams(GH_InputParamManager pManager)
    {
        // Keep the frozen Model/Run slots intact for existing documents. Calculation Model is the first
        // Phase-7.22 extension input and the Stage-E/Solar controls follow it.
        RegisterContractInputs(pManager, Id);
        var modelIndex=pManager.AddTextParameter("Calculation Model","Calculation Model","Available models are filtered by the connected Model: MONTHLY for AT_NORMATIVE or HOURLY_EPW; ISO52016 and ISO13790 only for HOURLY_EPW with resolved hourly operating profiles.",GH_ParamAccess.item);
        pManager[modelIndex].Optional=true;
        var index=pManager.AddGenericParameter("Adaptive Control","Adaptive Control","Optional Stage-E typed adaptive controls. Available only for ISO52016 hourly calculation.",GH_ParamAccess.list);
        pManager[index].Optional=true;
        var avfIndex=pManager.AddGenericParameter("Active Facade Control","AVF Control","Optional Stage-E typed automatic AVF Table-34 controls. Available only for ISO52016 hourly calculation.",GH_ParamAccess.list);
        pManager[avfIndex].Optional=true;
        var solarIndex=pManager.AddGenericParameter("Solar Irradiation","Solar","Optional EXTERNAL hourly incident irradiation source. Leave disconnected for normal calculations: built-in ISO 52010 is automatic. Connect Solar Irradiation only for the External Raytracing workflow.",GH_ParamAccess.item);
        pManager[solarIndex].Optional=true;
        var traceIndex=pManager.AddGenericParameter("Validation Trace Settings","Trace Settings","Optional opt-in validation instrumentation for ISO52016 hourly, native MONTHLY and ISO13790 legacy calculation routes. Leave disconnected/OFF for the normal low-memory path.",GH_ParamAccess.item);
        pManager[traceIndex].Optional=true;
        var performanceIndex=pManager.AddTextParameter("Performance Mode","Perf Mode","OFF, STANDARD, or DEEP. Profiles actual calculation and writes JSON/CSV/TXT files in the Windows temporary IVANCALC_EAW_Performance directory.",GH_ParamAccess.item);
        pManager[performanceIndex].Optional=true;
        var physicalIndex=pManager.AddGenericParameter("Physical Inputs","Physical Inputs","Leave disconnected for complete static hydronics and no independent sources. Otherwise connect a snapshot-bound reporting-year Boundary (typed or compact profile/hydronic JSON) or an explicit legacy typed R7H6NativeCalculate.Request.",GH_ParamAccess.item);
        pManager[physicalIndex].Optional=true;
        var comparisonIndex=pManager.AddTextParameter("HEB Comparison Settings","HEB Settings","Optional explicit non-statutory Actual/Allowable comparison JSON. Leave disconnected for ordinary calculation.",GH_ParamAccess.item);
        pManager[comparisonIndex].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager pManager)
    {
        RegisterContractOutputs(pManager, Id);
        pManager.AddGenericParameter("Validation Trace","Trace","Small validation-trace handle. Payload remains outside the ordinary Result object and preserves the calculation model's real temporal basis (hourly or monthly).",GH_ParamAccess.item);
        pManager.AddTextParameter("Performance Report","Performance","Bounded performance summary and path to full JSON/CSV/TXT reports; safe to connect to Grasshopper Panel.",GH_ParamAccess.item);
        pManager.AddTextParameter("Physical Preflight","Preflight","Research route status, snapshot fingerprint and full configuration findings. Run=false executes preflight only.",GH_ParamAccess.item);
        pManager.AddGenericParameter("Physical Result","Physical Result","R7H6NativeCalculate.Execution with structured preflight and accepted coupled result; no legacy EAW Result is emitted for this route.",GH_ParamAccess.item);
        pManager.AddGenericParameter("HEB Comparison Result","HEB Comparison","Non-statutory comparison receipt; never an EAW Result or H5050 certificate.",GH_ParamAccess.item);
        pManager.AddNumberParameter("HEB Comparison Monthly","HEB Month","12 monthly HEB values [kWh]; comparison only.",GH_ParamAccess.list);
        pManager.AddNumberParameter("HEB Comparison Specific","HEB Specific","Annual comparison HEB [kWh/(m² a)].",GH_ParamAccess.item);
        pManager.AddGenericParameter("HEB Study Result","HEB Study","Atomic non-statutory HEB study: actual RK/SK and independent allowable RK, if selected. Not fGEE or EAW certificate.",GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,2,"Calculation Model",CalculationModelSpecs(new[]{"MONTHLY"},"MONTHLY"));
    }

    public static IReadOnlyList<string> AvailableCalculationModels(EawModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if(AhuSourceRegistry.NativeMonthlyComponentScope(model))return new[]{"MONTHLY"};
        if(model.PhysicalResearchOnly||model.PhysicalEquipmentSnapshot is not null||model.Systems?.StaticEnvironmentalEquipment is not null||model.Systems?.StaticHydronicEquipment is not null||(model.Systems?.PhysicalProfileSources is not null&&!AhuProfileSources.IsOrdinaryAirOnly(model.Systems)))return new[]{PhysicalHourlyCalculationCoordinator.Route};
        var climate=model.ClimateContext;
        var resolved=model.ResolvedEpbModel;
        // Canonical HOURLY_EPW normally retains the unified Climate context. The Stage-C compatibility
        // input also accepts a native EpbClimateDataset directly; in that case ClimateContext is null,
        // but the exact hourly dataset is still owned by ResolvedEpbModel. Do not hide the hourly solvers
        // merely because the wrapper was bypassed.
        var hourlyClimate=climate is { Mode:EawClimateModeKind.HourlyEpw, TemporalResolution:EawClimateTemporalResolution.Hourly, HourlyDataset:not null }
            || (resolved is not null && string.Equals(model.AuthoringRoute,"HOURLY_EPW",StringComparison.OrdinalIgnoreCase) && resolved.Climate.Samples.Count>0);
        var hourlyProfiles=resolved is not null && resolved.BuildingModel.Zones.Count>0 && resolved.BuildingModel.Zones.All(z=>
            resolved.UseByZoneId.TryGetValue(z.ZoneId,out var use) && use.OperatingProfile is not null &&
            resolved.OperatingContextByZoneId.ContainsKey(z.ZoneId));
        if(model.RequiresHourlyTerminals || CoupledPlantHourCoordinator.RequiresSameHourPlant(model))
            return hourlyClimate && resolved is {IsResolved:true} && hourlyProfiles ? new[]{"ISO52016"} : Array.Empty<string>();
        if(hourlyClimate && resolved is not null)
        {
            // MONTHLY is available in two explicit forms:
            // 1) AT/B8110 use profiles: EPW -> monthly climate/ISO52010 -> native AT monthly demand + H505x.
            // 2) non-AT hourly operating profiles (e.g. SIA2024): canonical monthly demand.
            // The second route never fabricates a B8110 usage profile or substitutes hourly demand sums.
            var allAtUses=resolved.BuildingModel.Zones.All(z=>resolved.UseByZoneId.TryGetValue(z.ZoneId,out var use)&&use.Profile is not null);
            var anyNonAtHourlyUse=BuildingEnergyCalculationCoordinator.HasNonAustrianHourlyUse(resolved);
            var monthlyReady=allAtUses
                ? model.Systems is not null && resolved.MonthlyAtBridgeReady
                : anyNonAtHourlyUse && resolved.IsResolved && hourlyProfiles;
            var rows=new List<string>();
            if(monthlyReady) rows.Add("MONTHLY");
            if(resolved.IsResolved && hourlyProfiles){rows.Add("ISO52016");rows.Add("ISO13790");}
            return rows;
        }
        // R7G R2: SIA2024 + site AT_NORMATIVE climate is a genuine twelve-month calculation.
        // Admit only when the monthly input context owns every zone and the monthly climate pair.
        if(model.SiaAtNormativeMonthly is { MonthlyAtBridgeReady:true }) return new[]{"MONTHLY"};
        if(model.CoreProject is not null) return new[]{"MONTHLY"};
        // Unresolved AT_NORMATIVE + non-AT authoring retains its strict calculation hold.
        if(climate is { Mode:EawClimateModeKind.AtNormative, TemporalResolution:EawClimateTemporalResolution.Monthly }) return Array.Empty<string>();
        return Array.Empty<string>();
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        _ref14d3Inspection=null;
        if (!EawDataAccess.Contract<EawModel>(da, 0, out var model))
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da, AustrianEnergyAssessmentCoordinator.InvalidModelExecution());
            return;
        }

        var nativeCommonMonthly=AhuSourceRegistry.NativeMonthlyComponentScope(model);
        var comparisonJson=string.Empty;
        var legacyComparison=da.GetData(9,ref comparisonJson) || Params.Input[9].Sources.Count>0;
        if(nativeCommonMonthly&&legacyComparison)
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,
                "Common native MONTHLY source cannot be replaced by an explicit comparison calculation."));return;
        }
        if((model.InstalledCatalogInputs is not null || model.SharedMonthlyPlan is not null || model.IndependentMonthlyPlantGroups is not null || model.InstalledT59ApSelection is not null) && (legacyComparison || model.HebStudy is not null))
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"REF9C: competing installed catalog inputs and HEB Study/Settings."));return;
        }
        if((model.RequiresHourlyTerminals || CoupledPlantHourCoordinator.RequiresSameHourPlant(model)) && (legacyComparison || model.HebStudy is not null))
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"REF14C8: explicit hourly terminals or same-hour plant cannot be bypassed by comparison execution."));return;
        }
        if(legacyComparison || model.HebStudy is not null)
        {
            SolveReferenceComparison(da,model,legacyComparison?comparisonJson:null);return;
        }
        da.SetData(7,null);da.SetDataList(8,Array.Empty<double>());da.SetData(9,null);da.SetData(10,null);

        var available=AvailableCalculationModels(model);
        var availabilityKey=string.Join("|",available);
        var requested=EawDataAccess.Text(da,2,available.FirstOrDefault()??string.Empty).Trim().ToUpperInvariant().Replace(" ",string.Empty).Replace("-",string.Empty);
        requested=requested switch { "ISO520161"=>"ISO52016", "ISO137902008"=>"ISO13790", "AT2025"=>"MONTHLY", _=>requested };
        if((model.SharedMonthlyPlan is not null || model.IndependentMonthlyPlantGroups is not null || model.InstalledT59ApSelection is not null) && (requested!="MONTHLY" || !available.Contains("MONTHLY") || model.PhysicalResearchOnly || model.PhysicalEquipmentSnapshot is not null || Unwrap(EawDataAccess.Object(da,8)) is not null))
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"REF9L requires native MONTHLY; no alternate route or fallback."));return;
        }
        if(nativeCommonMonthly && (requested!="MONTHLY"||available.Count!=1||available[0]!="MONTHLY"||Unwrap(EawDataAccess.Object(da,8)) is not null))
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,
                "Common native MONTHLY source requires explicit MONTHLY; no hourly, research or fallback route."));return;
        }
        if(!nativeCommonMonthly&&(model.Systems?.PassiveAhuCoupling==true || AhuSourceRegistry.Present(model.Systems?.PhysicalProfileSources)) && (requested!="ISO52016" || available.Count!=1 || available[0]!="ISO52016" || Unwrap(EawDataAccess.Object(da,8)) is not null))
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,AhuMonthlySources.Explain(model.Systems!)));return;
        }
        // Research requests are intercepted BEFORE the legacy availability fallback.
        // A bound research-only Model can never execute an ordinary Calculate route.
        if(requested==PhysicalHourlyCalculationCoordinator.Route||model.PhysicalResearchOnly||model.PhysicalEquipmentSnapshot is not null||model.Systems?.StaticEnvironmentalEquipment is not null||model.Systems?.StaticHydronicEquipment is not null||(model.Systems?.PhysicalProfileSources is not null&&!AhuProfileSources.IsOrdinaryAirOnly(model.Systems))||Unwrap(EawDataAccess.Object(da,8)) is not null)
        {
            if(_lastModelAvailabilityKey!=availabilityKey)
            {
                _lastModelAvailabilityKey=availabilityKey;
                EawCanvasControlFactory.ScheduleRefreshValueList(OnPingDocument(),this,2,"Calculation Model",CalculationModelSpecs(available,available.Contains(requested)?requested:available.FirstOrDefault()??string.Empty));
            }
            SolvePhysical(da,model,requested);return;
        }
        if(!string.Equals(_lastModelAvailabilityKey,availabilityKey,StringComparison.Ordinal))
        {
            _lastModelAvailabilityKey=availabilityKey;
            var selected=available.Contains(requested,StringComparer.OrdinalIgnoreCase)?requested:available.FirstOrDefault()??string.Empty;
            EawCanvasControlFactory.ScheduleRefreshValueList(OnPingDocument(),this,2,"Calculation Model",CalculationModelSpecs(available,selected));
        }
        if(available.Count==0)
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"No calculation model is available. Connect a resolved AT_NORMATIVE or HOURLY_EPW climate. Hourly ISO52016/ISO13790 additionally require an hourly operating profile for every zone."));
            return;
        }
        if(!nativeCommonMonthly&&(model.RequiresHourlyTerminals || CoupledPlantHourCoordinator.RequiresSameHourPlant(model)) && requested!="ISO52016")
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"REF14C5/C6: local terminal overrides or explicit same-hour plant require ISO52016 hourly. No alternate calculation route or fallback."));return;
        }
        if(!available.Contains(requested,StringComparer.OrdinalIgnoreCase))
        {
            var fallback=available[0];
            AddRuntimeMessage(GH_RuntimeMessageLevel.Remark,$"Calculation Model '{requested}' is not available for the connected climate/profile capabilities; using '{fallback}'.");
            requested=fallback;
        }

        var ordinaryRoute = BuildingEnergyCalculationCoordinator.ResolveOrdinaryRoute(model, requested);

        // Run gates *all* numerical preprocessing, including the EPW -> MONTHLY
        // bridge (ISO 52010 hourly solar transposition). Previously this guard
        // followed MaterializeMonthlyClimate, so Run=false still incurred the
        // full EPW solar calculation for every GH solution.
        if (!EawDataAccess.Boolean(da, 1, true))
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,
                BuildingEnergyCalculationCoordinator.NotRunOrdinary(model, ordinaryRoute));
            return;
        }

        var adaptiveRaw = EawDataAccess.ObjectList(da, 3).Select(Unwrap).Where(x => x is not null).ToArray();
        if (adaptiveRaw.Any(x => x is not EawAdaptiveControlDefinition))
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da, AustrianEnergyAssessmentCoordinator.UnsupportedAdaptiveExecution(model, "Adaptive Control input accepts only Stage-E Adaptive Control definitions; raw signal plans and arbitrary objects are not accepted by canonical Calculate."));
            return;
        }
        var adaptiveControls = adaptiveRaw.Cast<EawAdaptiveControlDefinition>().ToArray();
        var avfRaw = EawDataAccess.ObjectList(da, 4).Select(Unwrap).Where(x => x is not null).ToArray();
        if (avfRaw.Any(x => x is not EawAvfControlDefinition))
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da, AustrianEnergyAssessmentCoordinator.UnsupportedAdaptiveExecution(model, "Active Facade Control input accepts only Stage-E automatic AVF control definitions; raw Table-34 signal plans and arbitrary objects are not accepted by canonical Calculate."));
            return;
        }
        var avfControls = avfRaw.Cast<EawAvfControlDefinition>().ToArray();

        EawIncidentSolarField? incidentSolarField = null;
        var solarRaw = Unwrap(EawDataAccess.Object(da, 5));
        if (solarRaw is EawSolarIrradiationSelection selection)
        {
            if (!selection.IsReady)
            {
                AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da, AustrianEnergyAssessmentCoordinator.UnsupportedSolarExecution(model, "Solar Irradiation selection is not ready: " + string.Join("; ", selection.Diagnostics)));
                return;
            }
            incidentSolarField = selection.Method == EawSolarIrradianceMethod.ExternalRaytracing ? selection.IncidentField : null;
        }
        else if (solarRaw is EawIncidentSolarField field)
        {
            if (!field.IsReady)
            {
                AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da, AustrianEnergyAssessmentCoordinator.UnsupportedSolarExecution(model, "External incident solar field is not ready: " + string.Join("; ", field.Diagnostics)));
                return;
            }
            incidentSolarField = field;
        }
        else if (solarRaw is not null)
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da, AustrianEnergyAssessmentCoordinator.UnsupportedSolarExecution(model, "Solar Irradiation input accepts only the typed Solar Irradiation selection / EawIncidentSolarField. Arbitrary arrays, shading factors and untyped results are not silently accepted."));
            return;
        }

        EawHourlyTraceSettings? traceSettings=null;
        var traceRaw=Unwrap(EawDataAccess.Object(da,6));
        if(traceRaw is EawHourlyTraceSettings settings)
        {
            try{settings.Validate();traceSettings=settings;}
            catch(Exception ex)
            {
                AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"Validation Trace Settings are invalid: "+ex.Message));
                return;
            }
        }
        else if(traceRaw is not null)
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"Validation Trace Settings input accepts only EawHourlyTraceSettings from the Validation Trace Settings component."));
            return;
        }

        if(model.Systems?.PhysicalFanCoils is not null && (requested!="ISO52016" || !FanCoilAuthoring.HourlyScope(model)))
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"HF7-HF2B-HF1-HOLD: physical fan coil declared; coupled thermal, moisture and shared chiller execution is not admitted"));
            return;
        }
        // Active AHU ownership was admitted before fallback. The selected
        // native MONTHLY or hourly ISO52016 source route cannot be replaced.
        if(requested!="ISO52016" && (adaptiveControls.Length>0 || avfControls.Length>0))
        {
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,AustrianEnergyAssessmentCoordinator.UnsupportedAdaptiveExecution(model,$"Adaptive/AVF controls belong to ISO52016 hourly calculation and are not silently applied to {requested}."));
            return;
        }
        var performanceRaw=EawDataAccess.Text(da,7,"STANDARD").Trim();
        var profileMode=performanceRaw.ToUpperInvariant() switch
        {
            "OFF" or "FALSE" or "0"=>EpbProfileMode.Off,
            "DEEP"=>EpbProfileMode.Deep,
            _=>EpbProfileMode.Standard
        };
        // A GH task component solves twice; consume the completed task without recomputing
        // the potentially expensive EPW bridge on its post-solve invocation.
        if(!InPreSolve && GetSolveResults(da,out EnergyAssessmentExecution completed))
        {
            _ref14d3Inspection=completed.Result.Data;
            AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,completed);
            da.SetData(3,completed.HourlyTrace);
            da.SetData(4,completed.PerformanceReport?.Summary??"Performance: not enabled");
            return;
        }
        EnergyAssessmentExecution Compute() => BuildingEnergyCalculationCoordinator.ExecuteOrdinary(
            model, ordinaryRoute, adaptiveControls, avfControls, incidentSolarField, traceSettings, CancelToken);
        EnergyAssessmentExecution ProfiledCompute()
        {
            if(profileMode==EpbProfileMode.Off)return Compute();
            using var session=EpbExecutionProfiler.Begin(requested+(ordinaryRoute==BuildingEnergyCalculationCoordinator.OrdinaryRoute.SiaMonthly?"-SIA-CANONICAL-MONTHLY":""),profileMode);
            EnergyAssessmentExecution result;
            try
            {
                using(var entire=EpbExecutionProfiler.Measure("Calculate"))result=Compute();
            }
            catch
            {
                session.Complete("Exception");
                throw;
            }
            EpbExecutionProfiler.Gauge("building.zones",model.ResolvedEpbModel?.BuildingModel.Zones.Count ?? model.SiaAtNormativeMonthly?.BuildingModel.Zones.Count ?? model.CoreProject?.UseZones.Count ?? 0);
            return result with{PerformanceReport=session.Complete(result.Status.ToString())};
        }
        if(InPreSolve)
        {
            TaskList.Add(Task.Run(ProfiledCompute,CancelToken));
            return;
        }
        var execution=ProfiledCompute();
        _ref14d3Inspection=execution.Result.Data;
        AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,execution);
        da.SetData(3,execution.HourlyTrace);
        da.SetData(4,execution.PerformanceReport?.Summary??"Performance: not enabled");
    }

    private void SolveReferenceComparison(IGH_DataAccess da,EawModel model,string? json)
    {
        void Emit(EnergyAssessmentExecution e)
        {
            da.SetData(0,null);da.SetData(1,"HEB COMPARISON ONLY · "+e.Status);da.SetData(2,new EawDiagnosticsGoo(e.Diagnostics));
            da.SetData(3,null);da.SetData(4,null);da.SetData(5,null);da.SetData(6,null);
            da.SetData(7,e.ReferenceCompatible);
            da.SetDataList(8,e.ReferenceCompatible?.MonthlyHebKilowattHours??Array.Empty<double>());
            da.SetData(9,e.ReferenceCompatible?.AnnualHebSpecific);
            da.SetData(10,e.HebStudy);
            if(e.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Failed)AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Diagnostics.Summary);
        }
        if(!EawDataAccess.Boolean(da,1,true)) { Emit(ReferenceComparisonRuntime.Status("Run=false; no comparison executed.",IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.NotRun));return; }
        var requested=EawDataAccess.Text(da,2,"MONTHLY").Trim().ToUpperInvariant();
        if(requested is not ("MONTHLY" or "AT2025") || EawDataAccess.ObjectList(da,3).Count>0 || EawDataAccess.ObjectList(da,4).Count>0 ||
            Unwrap(EawDataAccess.Object(da,5)) is not null || Unwrap(EawDataAccess.Object(da,6)) is not null || Unwrap(EawDataAccess.Object(da,8)) is not null)
        {Emit(ReferenceComparisonRuntime.Status("Explicit native MONTHLY comparison cannot be combined with adaptive, AVF, external solar, trace or physical inputs.",IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Failed));return;}
        if(json is not null && model.HebStudy is not null){Emit(ReferenceComparisonRuntime.Status("Competing Zone Manager HEB study and legacy settings input.",IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Failed));return;}
        if(!InPreSolve && GetSolveResults(da,out EnergyAssessmentExecution done)){Emit(done);return;}
        EnergyAssessmentExecution Compute()=>json is null?ReferenceComparisonRuntime.ExecuteAuthored(model,CancelToken):ReferenceComparisonRuntime.Execute(model,json,CancelToken);
        if(InPreSolve){TaskList.Add(Task.Run(Compute,CancelToken));return;}
        Emit(Compute());
    }

    private void SolvePhysical(IGH_DataAccess da,EawModel model,string requested)
    {
        void Emit(PhysicalHourlyCalculationCoordinator.Execution x)
        {
            da.SetData(0,null);da.SetData(1,PhysicalHourlyCalculationCoordinator.Route+" · "+x.State);da.SetData(2,new EawDiagnosticsGoo(x.Diagnostics()));
            da.SetData(3,null);da.SetData(4,"Research route: legacy performance/trace outputs are not used.");da.SetData(5,x.Summary);da.SetData(6,x);
            if(x.State is PhysicalHourlyCalculationCoordinator.Status.Hold or PhysicalHourlyCalculationCoordinator.Status.Failed)AddRuntimeMessage(GH_RuntimeMessageLevel.Error,x.Message);
        }
        if(requested!=PhysicalHourlyCalculationCoordinator.Route){Emit(PhysicalHourlyCalculationCoordinator.Hold(model,"D4A-012","Calculation Model","Research inputs cannot use a legacy model.","Select R7H6PHYSICAL explicitly."));return;}
        if(!InPreSolve&&GetSolveResults(da,out EnergyAssessmentExecution done)&&done.PhysicalResearch is {} accepted){Emit(accepted);return;}
        var raw=Unwrap(EawDataAccess.Object(da,8));
        HourlyBoundaryResolution.Boundary? boundary=null;
        if(raw is HourlyBoundaryResolution.Boundary b)boundary=b;
        else if(raw is string text&&text.TrimStart().StartsWith("{",StringComparison.Ordinal))
        {
            try{boundary=HourlyBoundaryResolution.Parse(text);}
            catch(Exception ex) when(ex is System.Text.Json.JsonException or InvalidOperationException)
            {Emit(PhysicalHourlyCalculationCoordinator.Hold(model,"E5C1-INPUT","Physical Inputs",ex.Message,"Supply a valid snapshot-bound reporting-year profile/hydronic boundary JSON."));return;}
        }
        else if(raw is not null&&raw is not PhysicalHourlyCalculationCoordinator.Request){Emit(PhysicalHourlyCalculationCoordinator.Hold(model,"D4A-013","Physical Inputs","Input is not a typed physical research request or boundary.","Supply R7H6NativeCalculate.Request or a reporting-year boundary."));return;}
        bool resolve=boundary is not null||raw is null&&(model.Systems?.StaticHydronicEquipment is not null||model.Systems?.PhysicalProfileSources is not null);
        if(EawDataAccess.ObjectList(da,3).Count>0||EawDataAccess.ObjectList(da,4).Count>0||Unwrap(EawDataAccess.Object(da,6)) is not null){Emit(PhysicalHourlyCalculationCoordinator.Hold(model,"D4A-014","Legacy Inputs","Competing adaptive/AVF or validation trace input.","Disconnect legacy controls/trace; use the research passport."));return;}
        var solarRaw=Unwrap(EawDataAccess.Object(da,5));EawIncidentSolarField? solar=null;
        if(solarRaw is EawSolarIrradiationSelection {IsReady:true} sel)solar=sel.Method==EawSolarIrradianceMethod.ExternalRaytracing?sel.IncidentField:null;
        else if(solarRaw is EawIncidentSolarField {IsReady:true} f)solar=f;
        else if(solarRaw is not null){Emit(PhysicalHourlyCalculationCoordinator.Hold(model,"D4A-015","Solar","Unresolved or untyped solar source.","Connect a ready typed solar selection or leave disconnected."));return;}
        var run=EawDataAccess.Boolean(da,1,true);
        PhysicalHourlyCalculationCoordinator.Execution Compute()=>resolve?PhysicalHourlyCalculationCoordinator.ExecuteResolved(model,boundary,run,solar,CancelToken):PhysicalHourlyCalculationCoordinator.Execute(model,raw as PhysicalHourlyCalculationCoordinator.Request,run,solar,CancelToken);
        if(InPreSolve){TaskList.Add(Task.Run(()=>AustrianEnergyAssessmentCoordinator.NotRunExecution(model) with {PhysicalResearch=Compute()}));return;}
        Emit(Compute());
    }

    private static EawValueListItemSpec[] CalculationModelSpecs(IEnumerable<string> available,string selected)
    {
        var set=available.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rows=new List<EawValueListItemSpec>();
        if(set.Contains("MONTHLY")) rows.Add(new EawValueListItemSpec("Monthly","\"MONTHLY\"",selected=="MONTHLY"));
        if(set.Contains("ISO52016")) rows.Add(new EawValueListItemSpec("ISO 52016-1 · hourly","\"ISO52016\"",selected=="ISO52016"));
        if(set.Contains("ISO13790")) rows.Add(new EawValueListItemSpec("ISO 13790 · hourly (legacy)","\"ISO13790\"",selected=="ISO13790"));
        if(set.Contains(PhysicalHourlyCalculationCoordinator.Route))rows.Add(new EawValueListItemSpec("R7H6 Physical · research only","\"R7H6PHYSICAL\"",selected==PhysicalHourlyCalculationCoordinator.Route));
        return rows.ToArray();
    }

    private static object? Unwrap(object? value)
    {
        object? current=value;
        for(var i=0;i<5&&current is not null;i++)
        {
            if(current is IGH_Goo goo)
            {
                var next=goo.ScriptVariable();
                if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}
            }
            break;
        }
        return current;
    }
}

public sealed class EawResultScenarioSelectorComponent : EawContractComponent
{
    private const string Id = "eaw.result.scenario-selector";
    public EawResultScenarioSelectorComponent() : base(Id) { }
    public override Guid ComponentGuid => new("dc9362cc-97ca-53fd-bf4a-de618dbb1684");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawResultSummaryComponent : EawContractComponent
{
    private const string Id = "eaw.result.summary";
    public EawResultSummaryComponent() : base(Id) { }
    public override Guid ComponentGuid => new("2cb78c58-e931-5536-a882-c3d12c255688");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawResultMonthlyComponent : EawContractComponent
{
    private const string Id = "eaw.result.monthly";
    public EawResultMonthlyComponent() : base(Id) { }
    public override Guid ComponentGuid => new("86c14ed0-2a1b-5b26-a381-255edfa8ffe4");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawResultCarrierLedgerComponent : EawContractComponent
{
    private const string Id = "eaw.result.carrier-ledger";
    public EawResultCarrierLedgerComponent() : base(Id) { }
    public override Guid ComponentGuid => new("5fd0f8a8-4500-5f14-873c-d99798ef75dc");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawResultComplianceComponent : EawContractComponent
{
    private const string Id = "eaw.result.compliance";
    public EawResultComplianceComponent() : base(Id) { }
    public override Guid ComponentGuid => new("10f550bb-a365-5c8c-a4eb-085b19e7e03d");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawResultComparisonComponent : EawContractComponent
{
    private const string Id = "eaw.result.comparison";
    public EawResultComparisonComponent() : base(Id) { }
    public override Guid ComponentGuid => new("207cfa30-da27-524e-9222-0fcf1ebcb9b2");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawResultExportComponent : EawContractComponent
{
    private const string Id = "eaw.result.export";
    public EawResultExportComponent() : base(Id) { }
    // The frozen 10-input layout and GUID remain loadable by existing .gh files.
    // New documents use EawResultExportV2Component with Model in slot 1.
    public override GH_Exposure Exposure => GH_Exposure.hidden;
    public override Guid ComponentGuid => new("61b34f69-9138-5c55-995f-84609f03baab");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

/// <summary>
/// V3.3 export UI. New GUID prevents Grasshopper from silently rewiring old .gh
/// documents when Model moves from legacy slot 6 to the requested slot 1.
/// Uses the same export implementation, ZIP schema and fail-closed provenance gate.
/// </summary>
public class EawResultExportV2Component : GH_Component
{
    public EawResultExportV2Component()
        : base("Result Export", "Result Export",
            "Exports the calculated Result and its originating frozen EPB Model. Model must match the Result's source or execution fingerprint; MONTHLY+EPW bridges preserve both identities. Run=false is safe.",
            "EAW", "07 Results") { }

    public override Guid ComponentGuid => new("7e0f20a9-b169-5ae8-9f38-90d53c5eb739");
    public override GH_Exposure Exposure => GH_Exposure.hidden;
    protected virtual int FormatPortIndex => 2;
    protected virtual int RunPortIndex => 5;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddParameter(EawParameterFactory.Create("eaw.gh.result"), "Result", "Result",
            "Calculate Result (frozen result data).", GH_ParamAccess.item);
        p.AddGenericParameter("Model", "Model",
            "Same frozen EPB Model connected to Calculate; source lineage is verified even when the solver uses an internal EPW monthly bridge.", GH_ParamAccess.item);
        p[1].Optional = true;
        p.AddTextParameter("Format", "Format", "Csv, JsonEvidence, PdfReportData or ZipEvidenceBundle (default).", GH_ParamAccess.item);
        p[2].Optional = true;
        p.AddTextParameter("Path", "Path", "Output directory or full ZIP path.", GH_ParamAccess.item);
        p[3].Optional = true;
        p.AddBooleanParameter("Include Evidence", "Evidence", "Include diagnostic evidence in native result.json.", GH_ParamAccess.item);
        p[4].Optional = true;
        p.AddBooleanParameter("Run", "Run", "Write output only when True.", GH_ParamAccess.item);
        p[5].Optional = true;
        p.AddGenericParameter("Validation Trace", "Trace", "Optional Calculate trace handle; leave disconnected without Trace Settings.", GH_ParamAccess.item);
        p[6].Optional = true;
        p.AddTextParameter("Building ID", "Building ID", "Stable building identifier for variant comparisons.", GH_ParamAccess.item);
        p[7].Optional = true;
        p.AddTextParameter("Variant Name", "Variant", "Optional variant label.", GH_ParamAccess.item);
        p[8].Optional = true;
        p.AddBooleanParameter("Include Visualization", "Visualization", "Include visualization datasets in ZIP (default True).", GH_ParamAccess.item);
        p[9].Optional = true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddTextParameter("Files", "Files", "Created output file paths.", GH_ParamAccess.list);
        p.AddParameter(EawParameterFactory.Create("eaw.gh.diagnostics"), "Diagnostics", "Diagnostics",
            "Export diagnostics, including source/execution-model provenance failures.", GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, FormatPortIndex, "Format", new[]
        {
            new EawValueListItemSpec("ZIP Evidence Bundle", "\"ZipEvidenceBundle\"", true),
            new EawValueListItemSpec("CSV", "\"Csv\"", false),
            new EawValueListItemSpec("JSON Evidence", "\"JsonEvidence\"", false),
            new EawValueListItemSpec("PDF Report Data", "\"PdfReportData\"", false),
        });
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, RunPortIndex, "Export", false);
    }

    protected override void SolveInstance(IGH_DataAccess da) => AustrianEnergyAssessmentCoordinator.TrySolveExportV2(da);
}

/// <summary>
/// Export V3 exposes Result, Model, Trace as its first three inputs. A separate
/// GUID preserves existing V2/legacy .gh wires when the port order changes.
/// </summary>
public sealed class EawResultExportV3Component : EawResultExportV2Component
{
    public override Guid ComponentGuid => new("5d3e17e4-b427-5e40-9fc8-0a2ebd8141f0");
    public override GH_Exposure Exposure => GH_Exposure.primary;
    protected override int FormatPortIndex => 3;
    protected override int RunPortIndex => 6;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddParameter(EawParameterFactory.Create("eaw.gh.result"), "Result", "Result",
            "Calculated legacy Result from the same Calculate execution. Leave disconnected for physical research export.", GH_ParamAccess.item);
        p[0].Optional = true;
        p.AddGenericParameter("Model", "Model", "Frozen EPB Model connected to Calculate.", GH_ParamAccess.item);
        p[1].Optional = true;
        p.AddGenericParameter("Validation Trace", "Trace",
            "Optional Trace output from the same Calculate execution (final Result bound by Calculate).", GH_ParamAccess.item);
        p[2].Optional = true;
        p.AddTextParameter("Format", "Format", "Csv, JsonEvidence, PdfReportData or ZipEvidenceBundle (default).", GH_ParamAccess.item);
        p[3].Optional = true;
        p.AddTextParameter("Path", "Path", "Output directory or full ZIP path.", GH_ParamAccess.item);
        p[4].Optional = true;
        p.AddBooleanParameter("Include Evidence", "Evidence", "Include source diagnostics.", GH_ParamAccess.item);
        p[5].Optional = true;
        p.AddBooleanParameter("Run", "Run", "Export only when True.", GH_ParamAccess.item);
        p[6].Optional = true;
        p.AddTextParameter("Building ID", "Building ID", "Building identity for design comparisons.", GH_ParamAccess.item);
        p[7].Optional = true;
        p.AddTextParameter("Variant Name", "Variant", "Optional variant label.", GH_ParamAccess.item);
        p[8].Optional = true;
        p.AddBooleanParameter("Include Visualization", "Visualization", "Include visualization datasets (default True).", GH_ParamAccess.item);
        p[9].Optional = true;
        p.AddGenericParameter("Physical Result", "Physical Result", "Accepted R7H6PHYSICAL Calculate result. Use ZIP Evidence Bundle with matching EPB Model; separate Austrian reference projection, no compliance report.", GH_ParamAccess.item);
        p[10].Optional = true;
        p.AddGenericParameter("National Reporting Options", "AT Options", "Optional typed R7H6AustrianReporting.Options; source-labelled BGF, factors and independent H505x scenarios. Never changes physical result.", GH_ParamAccess.item);
        p[11].Optional = true;
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        object? raw=EawDataAccess.Object(da,10);
        object? nationalRaw=EawDataAccess.Object(da,11);
        if(raw is null&&nationalRaw is null){AustrianEnergyAssessmentCoordinator.TrySolveExportV3(da);return;}
        for(int i=0;i<5&&raw is IGH_Goo g;i++){var next=g.ScriptVariable();if(next is null||ReferenceEquals(next,raw))break;raw=next;}
        try
        {
            if(raw is not PhysicalHourlyCalculationCoordinator.Execution x||!EawDataAccess.Contract<EawModel>(da,1,out var model)||EawDataAccess.Object(da,0) is not null||EawDataAccess.Object(da,2) is not null)throw new InvalidOperationException("D4B-HOLD: Matching Model and physical result required; disconnect legacy Result and Trace.");
            var format=EawDataAccess.Text(da,3,"ZipEvidenceBundle");if(!string.Equals(format,"ZipEvidenceBundle",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("D4B-HOLD: Physical research export supports ZIP Evidence Bundle only.");
            for(int i=0;i<5&&nationalRaw is IGH_Goo ng;i++){var next=ng.ScriptVariable();if(next is null||ReferenceEquals(next,nationalRaw))break;nationalRaw=next;}
            if(nationalRaw is not null&&nationalRaw is not AustrianReporting.Options)throw new InvalidOperationException("E3B-HOLD: National Reporting Options must be the typed physical reporting contract.");
            var options=(AustrianReporting.Options?)nationalRaw??new();
            var run=EawDataAccess.Boolean(da,6,false);
            var outcome=PhysicalExport.Process(x,model,run,EawDataAccess.Text(da,4),EawDataAccess.Text(da,7),EawDataAccess.Text(da,8),options);
            var summary=outcome.Summary;var national=outcome.National;
            var files=outcome.Path is {} written?new[]{written}:Array.Empty<string>();
            da.SetDataList(0,files);da.SetData(1,new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("R7H6 Physical Export",new[]{EawDiagnosticsFactory.Info("D4B-OK",$"Physical evidence reconciled: {summary.ReportingHours} reporting hours; {summary.InitializationHours} initialization hours. "+(run?"ZIP written.":"Run is false; no files written.")),EawDiagnosticsFactory.Info("E3B-NATIONAL",national.Status+": "+string.Join("; ",national.Holds))})));
        }
        catch(Exception ex){da.SetDataList(0,Array.Empty<string>());da.SetData(1,new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("R7H6 Physical Export",new[]{EawDiagnosticsFactory.Error("D4B-HOLD",ex.Message)})));AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);}
    }
}

public sealed class EawAuditInterpretationProfileComponent : EawContractComponent
{
    private const string Id = "eaw.audit.interpretation-profile";
    public EawAuditInterpretationProfileComponent() : base(Id) { }
    public override Guid ComponentGuid => new("9aafca73-3a00-5c78-b9e2-924e29a3b8b0");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawAuditSourceClosureComponent : EawContractComponent
{
    private const string Id = "eaw.audit.source-closure";
    public EawAuditSourceClosureComponent() : base(Id) { }
    public override Guid ComponentGuid => new("cefcf435-891a-55bb-a2d8-ae9667dd3894");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawAuditValidationReplayComponent : EawContractComponent
{
    private const string Id = "eaw.audit.validation-replay";
    public EawAuditValidationReplayComponent() : base(Id) { }
    public override Guid ComponentGuid => new("c8154fe8-8d42-5038-bf5f-8258473900ad");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawAuditIdentityCheckComponent : EawContractComponent
{
    private const string Id = "eaw.audit.identity-check";
    public EawAuditIdentityCheckComponent() : base(Id) { }
    public override Guid ComponentGuid => new("1a6bc3e3-137f-5ca5-becb-4195fbbb8c7b");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawAuditEvidenceExportComponent : EawContractComponent
{
    private const string Id = "eaw.audit.evidence-export";
    public EawAuditEvidenceExportComponent() : base(Id) { }
    public override Guid ComponentGuid => new("00540b0b-3187-5d3b-8d59-984e457b1800");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedHeatEmissionComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.heat-emission";
    public EawSystemAdvancedHeatEmissionComponent() : base(Id) { }
    public override Guid ComponentGuid => new("d798dd2d-245d-5036-b5f4-553a124096de");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedHeatingDistributionComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.heating-distribution";
    public EawSystemAdvancedHeatingDistributionComponent() : base(Id) { }
    public override Guid ComponentGuid => new("fe080fe1-4de8-5ee7-b1c3-485a9eddbcc0");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedHeatingStorageComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.heating-storage";
    public EawSystemAdvancedHeatingStorageComponent() : base(Id) { }
    public override Guid ComponentGuid => new("9826915e-50f5-5476-814a-5f78f558216c");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedDhwSystemComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.dhw-system";
    public EawSystemAdvancedDhwSystemComponent() : base(Id) { }
    public override Guid ComponentGuid => new("7a1b3641-ceb8-579c-822e-b19768798480");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage D compatibility shim; replaced by independent DHW assembler
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedBoilerComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.boiler";
    public EawSystemAdvancedBoilerComponent() : base(Id) { }
    public override Guid ComponentGuid => new("e34b73e8-0904-562f-89a8-afd3b6126158");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedHeatPumpComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.heat-pump";
    public EawSystemAdvancedHeatPumpComponent() : base(Id) { }
    public override Guid ComponentGuid => new("c9388ba5-18f5-58c6-a93a-ea064f3a1f72");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedDistrictHeatComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.district-heat";
    public EawSystemAdvancedDistrictHeatComponent() : base(Id) { }
    public override Guid ComponentGuid => new("ab537570-e002-5014-8883-3b7aade4f817");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedElectricHeatingComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.electric-heating";
    public EawSystemAdvancedElectricHeatingComponent() : base(Id) { }
    public override Guid ComponentGuid => new("6672b2ec-5fde-5f04-82f9-6801e2d7ae65");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedBivalentGeneratorComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.bivalent-generator";
    public EawSystemAdvancedBivalentGeneratorComponent() : base(Id) { }
    public override Guid ComponentGuid => new("dd14f4e5-0703-50dd-b6da-0f18e65e4f60");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedHeatingSystemComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.heating-system";
    public EawSystemAdvancedHeatingSystemComponent() : base(Id) { }
    public override Guid ComponentGuid => new("8096e5c2-f066-5ec8-90be-e8ef073e1601");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage D compatibility shim; legacy component embeds DHW
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedRltUnitComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.rlt-unit";
    public EawSystemAdvancedRltUnitComponent() : base(Id) { }
    public override Guid ComponentGuid => new("60dd4d5b-390b-54c1-99c7-fd9b75746bf6");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedCoolingDistributionComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.cooling-distribution";
    public EawSystemAdvancedCoolingDistributionComponent() : base(Id) { }
    public override Guid ComponentGuid => new("1bf47df8-3a47-5390-9ce6-17a2f06f8249");
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedCoolingGeneratorComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.cooling-generator";
    public EawSystemAdvancedCoolingGeneratorComponent() : base(Id) { }
    public override Guid ComponentGuid => new("63be83e0-ff39-5a9d-b7dc-26f797a9ca47");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage D compatibility shim; legacy component exposes unrestricted carrier
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public sealed class EawSystemAdvancedCoolingSystemComponent : EawContractComponent
{
    private const string Id = "eaw.system.advanced.cooling-system";
    public EawSystemAdvancedCoolingSystemComponent() : base(Id) { }
    public override Guid ComponentGuid => new("d7564e56-05d9-5be9-ad12-933f45e613fa");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage D compatibility shim; replaced by canonical Cooling assembler
    protected override void RegisterInputParams(GH_InputParamManager pManager) => RegisterContractInputs(pManager, Id);
    protected override void RegisterOutputParams(GH_OutputParamManager pManager) => RegisterContractOutputs(pManager, Id);
    protected override void SolveInstance(IGH_DataAccess da) => SolveShell(da);
}

public static class EawCanonicalComponentRegistry
{
    public static IReadOnlyDictionary<string, Type> ComponentTypes { get; } = new Dictionary<string, Type>(StringComparer.Ordinal)
    {
        ["eaw.project.metadata"] = typeof(EawProjectMetadataComponent),
        ["eaw.project.location"] = typeof(EawProjectLocationComponent),
        ["eaw.project.model"] = typeof(EawProjectModelComponent),
        ["eaw.geometry.zone"] = typeof(EawGeometryZoneComponent),
        ["eaw.geometry.material-layer"] = typeof(EawGeometryMaterialLayerComponent),
        ["eaw.geometry.opaque-construction"] = typeof(EawGeometryOpaqueConstructionComponent),
        ["eaw.geometry.window-construction"] = typeof(EawGeometryWindowConstructionComponent),
        ["eaw.geometry.fixed-shading"] = typeof(EawGeometryFixedShadingComponent),
        ["eaw.geometry.solar-protection"] = typeof(EawGeometrySolarProtectionComponent),
        ["eaw.geometry.opaque-surface"] = typeof(EawGeometryOpaqueSurfaceComponent),
        ["eaw.geometry.window"] = typeof(EawGeometryWindowComponent),
        ["eaw.geometry.thermal-bridge"] = typeof(EawGeometryThermalBridgeComponent),
        ["eaw.geometry.building"] = typeof(EawGeometryBuildingComponent),
        ["eaw.profile.zone-use"] = typeof(EawProfileZoneUseComponent),
        ["eaw.profile.ventilation"] = typeof(EawProfileVentilationComponent),
        ["eaw.profile.lighting"] = typeof(EawProfileLightingComponent),
        ["eaw.profile.building-use-template"] = typeof(BuildingUseTemplateComponent),
        ["eaw.system.presets"] = typeof(EawSystemPresetsComponent),
        ["eaw.system.building-systems"] = typeof(EawSystemBuildingSystemsComponent),
        ["phase722.systems"] = typeof(SystemsComponent),
        ["phase722.system.advanced.heating"] = typeof(HeatingAssemblerComponent),
        ["phase722.system.advanced.dhw"] = typeof(DhwAssemblerComponent),
        ["phase722.system.advanced.cooling-generator"] = typeof(CoolingGeneratorComponent),
        ["phase722.system.advanced.cooling"] = typeof(CoolingAssemblerComponent),
        ["phase722.renewable.photovoltaic"] = typeof(PhotovoltaicComponent),
        ["phase722.renewable.solar-thermal"] = typeof(SolarThermalComponent),
        ["eaw.utility.unpack"] = typeof(EawUniversalUnpackComponent),
        ["eaw.renewable.solar-thermal"] = typeof(EawRenewableSolarThermalComponent),
        ["eaw.renewable.photovoltaic"] = typeof(EawRenewablePhotovoltaicComponent),
        ["eaw.renewable.battery"] = typeof(EawRenewableBatteryComponent),
        ["eaw.renewable.chp-fuel-cell"] = typeof(EawRenewableChpFuelCellComponent),
        ["eaw.calculate.validate-model"] = typeof(EawCalculateValidateModelComponent),
        ["eaw.calculate.complete"] = typeof(EawCalculateCompleteComponent),
        ["eaw.physics.solar-geometry-exchange"] = typeof(EawSolarGeometryExchangeComponent),
        ["eaw.physics.solar-irradiation"] = typeof(EawSolarIrradiationComponent),
        ["eaw.result.scenario-selector"] = typeof(EawResultScenarioSelectorComponent),
        ["eaw.result.summary"] = typeof(EawResultSummaryComponent),
        ["eaw.result.monthly"] = typeof(EawResultMonthlyComponent),
        ["eaw.result.carrier-ledger"] = typeof(EawResultCarrierLedgerComponent),
        ["eaw.result.compliance"] = typeof(EawResultComplianceComponent),
        ["eaw.result.comparison"] = typeof(EawResultComparisonComponent),
        ["eaw.result.export"] = typeof(EawResultExportComponent),
        ["eaw.audit.interpretation-profile"] = typeof(EawAuditInterpretationProfileComponent),
        ["eaw.audit.source-closure"] = typeof(EawAuditSourceClosureComponent),
        ["eaw.audit.validation-replay"] = typeof(EawAuditValidationReplayComponent),
        ["eaw.audit.identity-check"] = typeof(EawAuditIdentityCheckComponent),
        ["eaw.audit.evidence-export"] = typeof(EawAuditEvidenceExportComponent),
        ["eaw.system.advanced.heat-emission"] = typeof(EawSystemAdvancedHeatEmissionComponent),
        ["eaw.system.advanced.heating-distribution"] = typeof(EawSystemAdvancedHeatingDistributionComponent),
        ["eaw.system.advanced.heating-storage"] = typeof(EawSystemAdvancedHeatingStorageComponent),
        ["eaw.system.advanced.dhw-system"] = typeof(EawSystemAdvancedDhwSystemComponent),
        ["eaw.system.advanced.boiler"] = typeof(EawSystemAdvancedBoilerComponent),
        ["eaw.system.advanced.heat-pump"] = typeof(EawSystemAdvancedHeatPumpComponent),
        ["eaw.system.advanced.district-heat"] = typeof(EawSystemAdvancedDistrictHeatComponent),
        ["eaw.system.advanced.electric-heating"] = typeof(EawSystemAdvancedElectricHeatingComponent),
        ["eaw.system.advanced.bivalent-generator"] = typeof(EawSystemAdvancedBivalentGeneratorComponent),
        ["eaw.system.advanced.heating-system"] = typeof(EawSystemAdvancedHeatingSystemComponent),
        ["eaw.system.advanced.rlt-unit"] = typeof(EawSystemAdvancedRltUnitComponent),
        ["eaw.system.advanced.cooling-distribution"] = typeof(EawSystemAdvancedCoolingDistributionComponent),
        ["eaw.system.advanced.cooling-generator"] = typeof(EawSystemAdvancedCoolingGeneratorComponent),
        ["eaw.system.advanced.cooling-system"] = typeof(EawSystemAdvancedCoolingSystemComponent),
    };
}