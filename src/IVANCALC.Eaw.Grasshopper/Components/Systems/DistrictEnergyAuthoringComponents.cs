using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Epb.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Explicit, persisted Grasshopper Panel-based district supplier authoring.
/// Every field must be specified by its source; no informative Annex B values are synthesized.</summary>
public sealed class DistrictNetworkAuthoringComponent : GH_Component
{
    public DistrictNetworkAuthoringComponent() : base(
        "District Energy Network Authoring", "District Network",
        "EN 15316-4-5 frozen supplier/network/meter configuration. Connect a JSON object with the complete En15316Part45DistrictAuthoring schema. SourceProvenance must start ZONE_MANAGER:. Connect output to Zone Manager → District Networks; do not use Calculate to author static data.",
        "EAW", "03 Assignments") { }
    public override Guid ComponentGuid=>new("77aec72c-3a18-5a18-b8cf-0faf7b3f4821");
    public override GH_Exposure Exposure=>GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p) =>
        p.AddTextParameter("Supplier Configuration JSON", "JSON", "Complete JSON object of En15316Part45DistrictAuthoring. Mandatory IDs, Annex A/national method references, source-provenance and all weighting factors. No defaults.",GH_ParamAccess.item);
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Frozen Network","Network","Validated immutable supply contract for Zone Manager → District Networks.",GH_ParamAccess.item);
        p.AddTextParameter("Status","Status","Frozen contract identification; NO numerical indicator is calculated here.",GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var json=EawDataAccess.Text(da,0,string.Empty);
        if(string.IsNullOrWhiteSpace(json))throw new InvalidOperationException("EN45-6E4-AUTHORING_EMPTY: supply JSON must be authored explicitly");
        En15316Part45DistrictAuthoring authored;
        try { authored=JsonSerializer.Deserialize<En15316Part45DistrictAuthoring>(json)
              ??throw new JsonException("No supplier authoring object"); }
        catch(JsonException ex) {throw new InvalidOperationException("EN45-6E4-AUTHORING_JSON: "+ex.Message,ex);}
        var frozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(authored);
        da.SetData(0,frozen);
        da.SetData(1,$"FROZEN {frozen.Authoring.DistrictEnergySystemId}; {frozen.Authoring.DeliveredCarrier}; meter={frozen.Authoring.BuildingDeliveryMeterId}; no values invented");
    }
}

/// <summary>Physical per-zone meter source evidence is dynamic and MUST NOT be stored as static Zone Manager configuration.
/// This component transports numerical results already computed and independently sourced for exactly 12 periods.</summary>
public sealed class DistrictMonthlyReceiptComponent : GH_Component
{
    public DistrictMonthlyReceiptComponent() : base(
        "District Energy Monthly Receipt","District Receipt",
        "Connect the SAME frozen network object as Zone Manager, twelve separately sourced monthly deliveries and EN15316-4-5 results; output goes to EPB Model → District Receipts. A separate component is required for each zone and Site/Reference climate.",
        "EAW","06 Calculate") { }
    public override Guid ComponentGuid=>new("37db8be4-aa1f-50b8-8f5d-4773eb4e27c1");
    public override GH_Exposure Exposure=>GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Frozen Network","Network","Same object connected to Zone Manager → District Networks.",GH_ParamAccess.item);
        p.AddTextParameter("Climate Scenario","Scenario","RealSiteClimate or RealReferenceClimate (not both in the same component).",GH_ParamAccess.item);
        p.AddTextParameter("Zone ID","Zone","Stable H5056 ZoneId with exclusive energy service ownership.",GH_ParamAccess.item);
        p.AddTextParameter("Month Keys","Months","12 yyyy-MM month tokens in January–December order.",GH_ParamAccess.list);
        p.AddTextParameter("Deliveries JSON","Deliveries","JSON array of 12 En15316Part45DeliveryRequest values, each referencing matching meter, scenario, zone and month.",GH_ParamAccess.item);
        p.AddTextParameter("Indicators JSON","Indicators","JSON array of 12 computed En15316Part45NumericalIndicators values; NEVER default or estimate missing factors.",GH_ParamAccess.item);
        p.AddTextParameter("National Carrier","Carrier","Explicit H5050 district heating national carrier name, e.g. DistrictHeatRenewable; independent of EN45 RER/CHR. District cooling remains blocked.",GH_ParamAccess.item);
        p.AddTextParameter("National Choice Evidence","Evidence","Explicit NATIONAL:... source reference matching frozen national choice sheet.",GH_ParamAccess.item);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("District Receipt","Receipt","Typed, non-additive verified network candidate for EPB Model → District Receipts.",GH_ParamAccess.item);
        p.AddTextParameter("Status","Status","12-month receipt count and identity.",GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var frozen=ZoneAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,0)) as En15316Part45FrozenDistrictEnergyContract
            ??throw new InvalidOperationException("EN45-6E4-RECEIPT_FROZEN: valid network object required");
        En15316Part45FrozenDistrictEnergyValidator.Validate(frozen);
        var scenarioText=EawDataAccess.Text(da,1,string.Empty);
        if(!Enum.TryParse<H5050ScenarioKind>(scenarioText,false,out var scenario) || scenario is not (H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.RealReferenceClimate))
            throw new InvalidOperationException("EN45-6E4-RECEIPT_SCENARIO: real reference or site climate mandatory");
        var zone=EawDataAccess.Text(da,2,string.Empty);
        var months=EawDataAccess.TextList(da,3).ToArray();
        var deliveries=ReadJson<En15316Part45DeliveryRequest>(EawDataAccess.Text(da,4,string.Empty),"DELIVERIES");
        var indicators=ReadJson<En15316Part45NumericalIndicators>(EawDataAccess.Text(da,5,string.Empty),"INDICATORS");
        var carrierName=EawDataAccess.Text(da,6,string.Empty);
        if(!Enum.TryParse<H5050EnergyCarrier>(carrierName,false,out var national))
            throw new InvalidOperationException("EN45-6E4-RECEIPT_CARRIER: explicit H5050 carrier required");
        var source=EawDataAccess.Text(da,7,string.Empty);
        if(string.IsNullOrWhiteSpace(zone)||months.Length!=12||deliveries.Length!=12||indicators.Length!=12)
            throw new InvalidOperationException("EN45-6E4-RECEIPT_MONTHS: zone and 12 receipts/indicators/month keys mandatory");
        for(int i=0;i<12;i++)
        {
            En15316Part45FrozenDistrictEnergyValidator.ValidateDelivery(frozen,deliveries[i]);
            if(deliveries[i].ClimateScenarioId!=scenarioText || deliveries[i].BuildingServiceOwnerId!=zone ||
               !deliveries[i].MeterOrDesignDataReceipt.Contains(months[i],StringComparison.Ordinal) ||
               indicators[i].ClimateScenarioId!=scenarioText ||
               indicators[i].BuildingDeliveryMeterId!=frozen.Authoring.BuildingDeliveryMeterId ||
               indicators[i].DistrictEnergySystemId!=frozen.Authoring.DistrictEnergySystemId ||
               indicators[i].TimeStep!=En15316Part45TimeStep.Monthly ||
               Math.Abs(indicators[i].DeliveredKilowattHours-deliveries[i].DeliveredKilowattHours)>1e-8*Math.Max(1,deliveries[i].DeliveredKilowattHours))
                throw new InvalidOperationException($"EN45-6E4-RECEIPT_ID: source identity or delivered energy mismatch at month {i+1}");
        }
        var candidate=new H5050NativeDistrictEnergyCandidate(scenario,zone,frozen,Array.AsReadOnly(deliveries),
            Array.AsReadOnly(indicators),national,source){MonthPeriodKeys=Array.AsReadOnly(months)};
        da.SetData(0,candidate);
        da.SetData(1,$"{frozen.Authoring.DistrictEnergySystemId}/{zone}/{scenario}: 12 monthly energy receipts, no national factor substitution");
    }
    private static T[] ReadJson<T>(string json,string label)
    {
        try{return JsonSerializer.Deserialize<T[]>(json)??throw new JsonException("Null array");}
        catch(JsonException ex){throw new InvalidOperationException("EN45-6E4-RECEIPT_"+label+": "+ex.Message,ex);}
    }
}
