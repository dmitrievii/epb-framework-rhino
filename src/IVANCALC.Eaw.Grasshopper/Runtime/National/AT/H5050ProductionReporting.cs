using System.Globalization;
using System.Text;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using Gh = IVANCALC.Eaw.Grasshopper.Enums;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Output-only projection of the six-state receipt. Never calculates energy or
/// promotes restricted accounting; a missing metric is null, not zero.</summary>
public static class H5050ProductionReporting
{
    public static readonly IReadOnlyList<H5050ScenarioKind> Order=Array.AsReadOnly(new[]{
        H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate,
        H5050ScenarioKind.ReferenceVentilationReferenceClimate,H5050ScenarioKind.ReferenceVentilationSiteClimate,
        H5050ScenarioKind.AllowableReferenceClimate,H5050ScenarioKind.AllowableSiteClimate});
    public static H5050ScenarioKind Core(Gh.CalculationScenario s)=>s switch {
        Gh.CalculationScenario.Real_RK=>H5050ScenarioKind.RealReferenceClimate,
        Gh.CalculationScenario.Real_SK=>H5050ScenarioKind.RealSiteClimate,
        Gh.CalculationScenario.Reference_RK=>H5050ScenarioKind.ReferenceVentilationReferenceClimate,
        Gh.CalculationScenario.Reference_SK=>H5050ScenarioKind.ReferenceVentilationSiteClimate,
        Gh.CalculationScenario.Allowable_RK=>H5050ScenarioKind.AllowableReferenceClimate,
        Gh.CalculationScenario.Allowable_SK=>H5050ScenarioKind.AllowableSiteClimate,
        _=>throw new ArgumentOutOfRangeException(nameof(s))};
    public static string Label(H5050ScenarioKind s)=>s switch {
        H5050ScenarioKind.RealReferenceClimate=>"Actual RK",H5050ScenarioKind.RealSiteClimate=>"Actual SK",
        H5050ScenarioKind.ReferenceVentilationReferenceClimate=>"Ref RK",H5050ScenarioKind.ReferenceVentilationSiteClimate=>"Ref SK",
        H5050ScenarioKind.AllowableReferenceClimate=>"Zul RK",H5050ScenarioKind.AllowableSiteClimate=>"Zul SK",
        _=>throw new ArgumentOutOfRangeException(nameof(s))};
    public sealed record Row(string State,string Status,string Authority,double? Hwb,double? Heb,double? Keb,double? Eeb,double? Peb,double? Pebnr,double? Pebr,double? Co2eq,bool SourceClosed,bool AutomaticCompliance,IReadOnlyList<string> Holds)
    {
        public string MethodologyAdmission {get;init;}="NOT_PUBLISHED";
    }
    public sealed record Report(string Route,IReadOnlyList<Row> States,H5050ProductionRequirementBinding? RkRequirement,IReadOnlyList<Row> SeparateCandidates);
    // Use the existing mapped projection when available (it preserves service-specific
    // metrics). Only create an otherwise missing equipment-only / AP accounting view
    // from the explicitly owned energy ledger, never from a physical candidate.
    private static IReadOnlyDictionary<string,EawMetricSeriesData> WithPostedFlowInputs(Dictionary<string,EawMetricSeriesData> metrics,H5050ScenarioResult energy)
    {
        foreach(var (prefix,use) in new[]{("SYS.HEATING",H5050EnergyUse.SpaceHeating),("SYS.DHW",H5050EnergyUse.DomesticHotWater)})
        {
            if(!metrics.ContainsKey(prefix+".USEFUL"))continue;
            var rows=energy.Ledger.Flows.Where(f=>!f.IsExport&&f.Use==use).ToArray();
            if(rows.Length==0)continue; // shared plant input cannot be inferred per service
            var posted=Enumerable.Range(0,12).Select(i=>rows.Sum(f=>f.EnergyKilowattHours[i])).ToArray();
            var key=prefix+".POSTED_FINAL";
            metrics[key]=new(key,posted,"kWh");
            // Legacy H5056 loss-only rows can have zero generator imports while the
            // carrier settlement supplies the real input. Do not present an unavailable
            // generator breakdown as an independently calculated zero.
            if(metrics.TryGetValue(prefix+".GENERATOR_FINAL",out var generator)&&generator.Values.All(v=>Math.Abs(v)<1e-12)&&posted.Any(v=>v>1e-12))metrics.Remove(prefix+".GENERATOR_FINAL");
        }
        return metrics;
    }
    private static void ValidateRoster(H5050SixStateProductionReceipt receipt)
    {
        if(receipt.States.Count!=Order.Count||!receipt.States.Select(x=>x.Scenario).ToHashSet().SetEquals(Order))
            throw new InvalidOperationException("Six-state reporting: missing, duplicate or unknown scenario");
        foreach(var state in receipt.States)
        {
            if((state.PublishedEnergy is not null&&!state.MonthlyResultAdmitted)||
                new[]{state.ApReporting,state.EquipmentOnly,state.PhysicalCandidate,state.OverCapacityAccountingCandidate}
                    .Any(x=>x is not null&&x.Scenario!=state.Scenario))
                throw new InvalidOperationException("Six-state reporting: mismatched energy identity "+state.Scenario);
        }
    }
    public static EawScenarioResultData? Select(EawCalculationResultData data,H5050ScenarioKind kind)
    {
        var mapped=data.Scenarios.SingleOrDefault(x=>x.CoreScenario==kind);
        var receipt=data.SixStateProduction;
        if(receipt is null)return mapped; // frozen legacy/other calculation mode
        ValidateRoster(receipt);
        // A present six-state receipt is authoritative, including its HOLDs. A missing
        // state or mismatched ledger must not silently fall back to a legacy mapped row.
        var state=receipt.States.SingleOrDefault(x=>x.Scenario==kind)
            ?? throw new InvalidOperationException("Six-state reporting: missing scenario "+kind);
        if((state.PublishedEnergy is not null&&!state.MonthlyResultAdmitted)||
            (state.ApReporting is not null&&state.ApReporting.Scenario!=kind)||
            (state.EquipmentOnly is not null&&state.EquipmentOnly.Scenario!=kind))
            throw new InvalidOperationException("Six-state reporting: competing or mismatched energy identity "+kind);
        var e=state.PublishedEnergy??state.ApReporting??state.EquipmentOnly;
        if(e is not null)
        {
            if(mapped is not null && mapped.Metrics.TryGetValue("EEB",out var existing) && existing.Values.SequenceEqual(e.FinalEnergyDemand.ToArray()))
            {
                var resolvedMetrics=mapped.Metrics.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
                foreach(var flow in e.SystemFlowMetrics)resolvedMetrics[flow.Key]=new EawMetricSeriesData(flow.Key,flow.Value.ToArray(),"kWh");
                if(receipt.Route=="NativeCommonMonthly"&&state.PublishedEnergy is not null&&!state.SourceClosed)
                {
                    // Keep independently executed certificate HWB, but the
                    // residential analogue is heating-only. Its zero cooling
                    // is not a physical KB result. Equipment cooling and
                    // coverage remain visible in SYS.COOLING.*.
                    if(e.BuildingDemandState is null){resolvedMetrics.Remove("HWB");resolvedMetrics.Remove("KB");}
                    else if(e.BuildingDemandState.IsNwgResidentialAnalogue)resolvedMetrics.Remove("KB");
                    if(e.TechnicalEnergyState is null){resolvedMetrics.Remove("HTEB");resolvedMetrics.Remove("KTEB");
                        resolvedMetrics["BefEB"]=new("BefEB",Enumerable.Range(0,12).Select(m=>e.Ledger.Flows.Where(f=>!f.IsExport&&f.Use==H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[m])).ToArray(),"kWh");}
                }
                return mapped with {Metrics=WithPostedFlowInputs(resolvedMetrics,e),CompletenessNote=state.Status+"; "+mapped.CompletenessNote,AutomaticCompliance=mapped.AutomaticCompliance && state.SourceClosed};
            }
            // AP and equipment-only ledgers are not a physical building balance.
            var v=AustrianEnergyAssessmentCoordinator.ToScenario(e,Array.Empty<EawRequirementCheckData>(),OibBuildingMeasure.NewBuilding);
            var keys=new HashSet<string>(new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq","OperationalElectricity"},StringComparer.OrdinalIgnoreCase);
            if(state.EquipmentOnly is not null){keys.Add("KEB");keys.Add("BelEB");}
            var metrics=v.Metrics.Where(x=>keys.Contains(x.Key)||x.Key.StartsWith("SYS.",StringComparison.Ordinal)).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
            if(e.BuildingDemandState is not null && state.ApReporting is null){metrics["HWB"]=v.Metrics["HWB"];metrics["KB"]=v.Metrics["KB"];}
            return v with {CompletenessNote=(state.ApReporting is not null?"AP_REPORTING_ONLY":state.Status)+"; "+e.CompletenessNote,
                Metrics=WithPostedFlowInputs(metrics,e),IsComplete=false,AutomaticCompliance=false};
        }
        // Retain genuine building/HEB results but prevent leaked legacy national posting.
        if(mapped is null)return null;
        var retained=mapped.Metrics.Where(x=>x.Key is "HWB" or "KB" or "HWBRef" or "HWBRefNormalized" or "UsefulHeatingWithDhwRecovery" || (x.Key=="HEB"&&state.HebOnly is not null&&x.Value.Values.SequenceEqual(state.HebOnly))).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
        return mapped with {Metrics=retained,CarrierLedger=Array.Empty<EawCarrierLedgerRowData>(),RequirementChecks=Array.Empty<EawRequirementCheckData>(),IsComplete=false,AutomaticCompliance=false,CompletenessNote=state.Status+"; "+string.Join("; ",state.Holds)};
    }
    public static double? Specific(EawScenarioResultData? s,string key)=>s is not null&&s.GrossFloorAreaSquareMetres>0&&s.Metrics.TryGetValue(key,out var v)?v.Annual/s.GrossFloorAreaSquareMetres:null;
    public static Report? Build(EawCalculationResultData data)
    {
        var receipt=data.SixStateProduction;if(receipt is null)return null;
        ValidateRoster(receipt);
        var rows=new List<Row>();var candidates=new List<Row>();
        foreach(var kind in Order)
        {
            var st=receipt.States.Single(s=>s.Scenario==kind);var s=Select(data,kind);
            var authority=st.ApReporting is not null && st.PublishedEnergy is null?"AP_REPORTING_ONLY":st.Status;
            rows.Add(new(Label(kind),authority,st.PlantAuthority??string.Empty,Specific(s,"HWB"),Specific(s,"HEB"),Specific(s,"KEB"),Specific(s,"EEB"),Specific(s,"PEB"),Specific(s,"PEBnr"),Specific(s,"PEBr"),Specific(s,"CO2eq"),st.SourceClosed,s?.AutomaticCompliance==true,st.Holds){MethodologyAdmission=st.MethodologyAdmission});
            void Candidate(H5050ScenarioResult? c,string status)
            {if(c is not null)candidates.Add(new(Label(kind),status,st.PlantAuthority??string.Empty,null,c.HeatingDemandKilowattHoursPerSquareMetreYear,null,c.FinalEnergyKilowattHoursPerSquareMetreYear,c.PrimaryEnergyKilowattHoursPerSquareMetreYear,c.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear,c.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear,c.CarbonDioxideEquivalentKilogramsPerSquareMetreYear,false,false,st.Holds));}
            Candidate(st.PhysicalCandidate,"PHYSICAL_CANDIDATE");Candidate(st.OverCapacityAccountingCandidate,"OVER_CAPACITY_ACCOUNTING_CANDIDATE");
        }
        return new(receipt.Route,rows.AsReadOnly(),receipt.RkRequirement,candidates.AsReadOnly());
    }
    public static string Format(double? v)=>v?.ToString("G17",CultureInfo.InvariantCulture)??string.Empty;
    private static string Quote(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
    public static string StateCsv(Report report)
    {
        var sb=new StringBuilder("state,status,authority,hwb_kwh_m2a,heb_kwh_m2a,keb_kwh_m2a,eeb_kwh_m2a,peb_kwh_m2a,pebnr_kwh_m2a,pebr_kwh_m2a,co2eq_kg_m2a,source_closed,automatic_compliance,holds,methodology_admission\n");
        foreach(var r in report.States.Concat(report.SeparateCandidates))
            sb.AppendJoin(',',new[]{Quote(r.State),Quote(r.Status),Quote(r.Authority),Format(r.Hwb),Format(r.Heb),Format(r.Keb),Format(r.Eeb),Format(r.Peb),Format(r.Pebnr),Format(r.Pebr),Format(r.Co2eq),r.SourceClosed.ToString(),r.AutomaticCompliance.ToString(),Quote(string.Join("; ",r.Holds)),Quote(r.MethodologyAdmission)}).Append('\n');
        return sb.ToString();
    }
    public static string RequirementCsv(Report report)
    {
        var header="basis,measure,path,hwb_kwh_m2a,eeb_kwh_m2a,peb_kwh_m2a,normative_limit_available,authority,engineering_eeb_kwh_m2a,engineering_peb_kwh_m2a\n";
        var r=report.RkRequirement;
        return header+(r is null?"Zul RK,,,,,,False,\"No independent requirement authority available\",,\n":string.Join(',',new[]{"Zul RK",r.Measure.ToString(),r.Path.ToString(),Format(r.AllowableHwb),Format(r.AllowableEeb),Format(r.AllowablePeb),r.NormativeLimitAvailable.ToString(),Quote(r.Authority),Format(r.EngineeringAllowableEeb),Format(r.EngineeringAllowablePeb)})+"\n");
    }
}
