using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using Native=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalHourlyCalculationCoordinator;
using AT=IVANCALC.Eaw.Grasshopper.Runtime.Generation.AustrianReporting;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>National reporting contracts, never a replacement or amendment of accepted physical energy.</summary>
public static class NationalReporting
{
    public const string Schema="ivancalc.r7h6.at-national.v1";
    public sealed record Area(double ConditionedBgfM2,string Evidence);
    // Geometric floor area is not necessarily statutory Brutto-Grundfläche. Keep it separate.
    public sealed record ZoneFloorArea(string ZoneId,double FloorAreaM2,string ResolutionMethod,bool Approximate);
    public sealed record ModelFloorArea(double? TotalM2,IReadOnlyList<ZoneFloorArea> Zones,string Basis,Specific? AnnualPerModelFloorArea);
    internal static ModelFloorArea ResolveModelFloorArea(EawModel model,Indicators totals,bool full)
    {
        var zones=model.ResolvedEpbModel?.BuildingModel.Zones.OrderBy(z=>z.ZoneId,StringComparer.Ordinal).Select(z=>new ZoneFloorArea(z.ZoneId,z.FloorAreaM2,z.FloorAreaResolutionMethod,z.FloorAreaIsApproximate)).ToArray()??[];
        // An invalid or approximate geometric denominator is not admitted for specific results.
        double? sum=zones.Length>0&&zones.All(z=>double.IsFinite(z.FloorAreaM2)&&z.FloorAreaM2>0)&&double.IsFinite(zones.Sum(z=>z.FloorAreaM2))?zones.Sum(z=>z.FloorAreaM2):null;
        Specific? specific=full&&sum is double a&&zones.All(z=>!z.Approximate&&!string.IsNullOrWhiteSpace(z.ResolutionMethod)&&z.ResolutionMethod!="Unresolved")?new(totals.EebScopeSubtotalKwh/a,totals.GrossPrimaryKwh/a,totals.GrossNonRenewableKwh/a,totals.GrossRenewableKwh/a,totals.GrossCo2Kg/a):null;
        return new(sum,zones,"Frozen Building Model zone floor areas; geometric reference only, not statutory conditioned BGF",specific);
    }
    // Independently materialized H505x scenario, not a relabelled hourly physical ledger.
    public sealed record Scenario(H5050ScenarioInput Input,string Evidence,string H5056Source,string H5057Source,string H5058Source,string H5059Source);
    public sealed record Request(string AcceptedEvidenceFingerprint,Area? ConditionedArea=null,IReadOnlyList<Scenario>? Scenarios=null);
    public sealed record Indicators(double PhysicalPurchasedKwh,double HumidificationExcludedKwh,double EebScopeSubtotalKwh,double? GrossPrimaryKwh,double? GrossNonRenewableKwh,double? GrossRenewableKwh,double? GrossCo2Kg);
    public sealed record Period(string Month,int Hours,Indicators Values);
    public sealed record Specific(double EebScopeSubtotalKwhM2,double? GrossPrimaryKwhM2,double? GrossNonRenewableKwhM2,double? GrossRenewableKwhM2,double? GrossCo2KgM2);
    public sealed record ScenarioReceipt(H5050ScenarioKind Kind,string Status,string Evidence,string? InputFingerprint,IReadOnlyList<string> SubsystemSources,H5050ScenarioResult? Result,string? Hold,IReadOnlyList<H5050ConversionFactorProfile>? FactorProfiles=null)
    { public H5050ScenarioInput? AcceptedInput {get;init;} }
    public sealed record Report(string Schema,string AcceptedEvidenceFingerprint,string Status,string Compliance,string FactorBasis,string PhysicalScope,bool FullReportingYear,Area? ConditionedArea,IReadOnlyList<Period> Months,Indicators PhysicalTotals,Specific? PhysicalSpecific,IReadOnlyList<ScenarioReceipt> NormativeScenarios,IReadOnlyList<H5050ScenarioKind> MissingScenarios,IReadOnlyList<string> Holds)
    { public ModelFloorArea? GeometricFloorArea {get;init;} }
    private static void Need(bool b,string message){if(!b)throw new InvalidOperationException("E3B-HOLD: "+message);}
    private static bool Evidence(string? s)=>!string.IsNullOrWhiteSpace(s);
    private static bool Equal(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Max(Math.Abs(a),Math.Abs(b));
    public static Report Reconcile(Native.Execution e,EawModel model,AT.Options? options=null)
    {var o=options??new();var p=PhysicalExport.Reconcile(e,model);return Build(e,model,AT.Build(e,p,o),o);}
    internal static Report Build(Native.Execution e,EawModel model,AT.Report at,AT.Options options,string? reportingHold=null)
    {
        var req=options.National;var holds=new List<string>();var results=new List<ScenarioReceipt>();
        if(reportingHold is not null){holds.Add("National options rejected: "+reportingHold);req=null;}
        var periods=at.PhysicalMonths.Select(m=>{var p=at.MonthlyProjection.Single(x=>x.Period==m.Period).Totals;
            Need(m.HumidificationElectricityKwh>=0&&m.HumidificationElectricityKwh<=m.PurchasedKwh+1e-8,"Humidification scope exceeds purchased energy");
            return new Period(m.Period,m.ReportingHours,new(m.PurchasedKwh,m.HumidificationElectricityKwh,m.PurchasedKwh-m.HumidificationElectricityKwh,p.PrimaryKwh,p.NonRenewablePrimaryKwh,p.RenewablePrimaryKwh,p.Co2EquivalentKg));}).ToArray();
        var t=at.ReportingProjection;var hum=periods.Sum(x=>x.Values.HumidificationExcludedKwh);
        var totals=new Indicators(t.PurchasedKwh,hum,t.PurchasedKwh-hum,t.PrimaryKwh,t.NonRenewablePrimaryKwh,t.RenewablePrimaryKwh,t.Co2EquivalentKg);
        Need(Equal(periods.Sum(x=>x.Values.EebScopeSubtotalKwh),totals.EebScopeSubtotalKwh),"Monthly scope reconciliation");
        var clock=e.Calendar.Where(c=>!c.Initialization).Select(c=>c.IntervalStart).ToArray();
        var full=clock.Length>0&&clock[0].Month==1&&clock[0].Day==1&&clock[0].TimeOfDay==TimeSpan.Zero&&clock.Length==(DateTime.IsLeapYear(clock[0].Year)?8784:8760)&&clock.Select((c,i)=>c.EqualsExact(clock[0].AddHours(i))).All(x=>x);
        Area? area=null;Specific? specific=null;
        if(req is not null&&req.AcceptedEvidenceFingerprint!=e.AcceptedEvidenceFingerprint){holds.Add("Foreign or stale national reporting request");req=null;}
        if(req?.ConditionedArea is {} a){if(double.IsFinite(a.ConditionedBgfM2)&&a.ConditionedBgfM2>0&&Evidence(a.Evidence))area=a;else holds.Add("Conditioned BGF must be positive and source-labelled");}
        if(area is not null&&model.CoreProject is {} project&&project.Building.ConditionedGrossFloorAreaSquareMetres>0&&!Equal(area.ConditionedBgfM2,project.Building.ConditionedGrossFloorAreaSquareMetres)){holds.Add("Declared BGF conflicts with model conditioned BGF");area=null;}
        if(area is null)holds.Add("Conditioned BGF source required for specific indicators");
        if(!full)holds.Add("Physical reporting calendar is not a complete fixed-offset calendar year; annual specific indicators withheld");
        if(area is not null&&full){var a0=area.ConditionedBgfM2;specific=new(totals.EebScopeSubtotalKwh/a0,t.PrimaryKwh/a0,t.NonRenewablePrimaryKwh/a0,t.RenewablePrimaryKwh/a0,t.Co2EquivalentKg/a0);}
        if(t.UnconvertedKwh>0)holds.Add("Physical conversion factors or carrier classification unresolved");
        var scenarios=req?.Scenarios??[];
        if(scenarios.Any(s=>s is null||s.Input is null)||scenarios.Select(s=>s.Input.Scenario).Distinct().Count()!=scenarios.Count){holds.Add("Null or duplicate normative scenarios");scenarios=[];}
        foreach(var s in scenarios.OrderBy(s=>s.Input.Scenario))
        {
            var i=s.Input;var sources=new[]{s.H5056Source,s.H5057Source,s.H5058Source,s.H5059Source};
            try
            {
                Need(options.Basis!=AT.FactorBasis.NoConversion,"National factors withheld");
                Need(Enum.IsDefined(i.Scenario)&&Evidence(s.Evidence)&&sources.All(Evidence)&&Evidence(i.SourceNote),"Scenario and subsystem evidence required (explicit non-applicability allowed)");
                Need(area is not null&&Equal(i.GrossFloorAreaSquareMetres,area.ConditionedBgfM2),"Scenario BGF must match the declared conditioned BGF");
                Need(i.Ledger is not null&&i.Ledger.Flows is not null,"Scenario ledger missing");
                var flows=i.Ledger!.Flows!;
                Need(flows.All(f=>f is not null&&Enum.IsDefined(f.Use)&&Enum.IsDefined(f.Carrier)&&Evidence(f.SourceId)&&f.EnergyKilowattHours is not null&&f.EnergyKilowattHours.ToArray().All(x=>double.IsFinite(x)&&x>=0)),"Invalid or unsourced scenario flow");
                Need(flows.Select(f=>(f.SourceId,f.Use,f.Carrier,f.IsExport)).Distinct().Count()==flows.Count,"Duplicate normative flow identity");
                Need(flows.All(f=>f.IsExport==(f.Use is H5050EnergyUse.OnSiteGeneration or H5050EnergyUse.PhotovoltaicSolargebotGeneration or H5050EnergyUse.PhotovoltaicCompensationGeneration or H5050EnergyUse.PhotovoltaicOptimizationGeneration or H5050EnergyUse.PhotovoltaicTechnicalGeneration)&&(!f.IsExport||f.Carrier==H5050EnergyCarrier.Electricity)),"Unsupported or inconsistent generation/export flow");
                Need(flows.All(f=>f.Use!=H5050EnergyUse.Export&&f.Use!=H5050EnergyUse.PhotovoltaicGeneration),"Legacy aggregate PV/export is not admitted");
                Need(new[]{i.HeatingEnergyDemand,i.CoolingEnergyDemand,i.LightingEnergyDemand,i.HouseholdOrOperationalElectricity}.All(v=>v is not null&&v.ToArray().All(x=>double.IsFinite(x)&&x>=0)),"Invalid service indicator vector");
                // The independently prepared scenario owns its HHSB/BSB. Check that it is posted once.
                for(int m=0;m<12;m++)Need(Equal(i.HouseholdOrOperationalElectricity[m],flows.Where(f=>!f.IsExport&&(f.Use is H5050EnergyUse.HouseholdElectricity or H5050EnergyUse.OperationalElectricity)).Sum(f=>f.EnergyKilowattHours[m])),"Household/operational electricity vector differs from scenario ledger");
                Need(!flows.Any(f=>f.Use==H5050EnergyUse.HouseholdElectricity&&f.EnergyKilowattHours.AnnualSum>0)||!flows.Any(f=>f.Use==H5050EnergyUse.OperationalElectricity&&f.EnergyKilowattHours.AnnualSum>0),"Competing household and operational electricity scopes");
                Need(!i.Ledger.PhotovoltaicElectricalStoragePresent,"Battery dispatch not source-closed in native monthly kernel");
                if(flows.Any(f=>f.IsExport&&f.Use is H5050EnergyUse.PhotovoltaicSolargebotGeneration or H5050EnergyUse.PhotovoltaicCompensationGeneration or H5050EnergyUse.PhotovoltaicOptimizationGeneration))Need(i.Ledger.PhotovoltaicAllocationSourceClosed&&Evidence(i.Ledger.PhotovoltaicAllocationSourceNote),"Legal PV allocation requires explicit partition/cap provenance");
                var usedFactors=new Dictionary<H5050EnergyCarrier,H5050ConversionFactorProfile>();
                H5050ConversionFactorProfile Factor(H5050EnergyCarrier c){if(usedFactors.TryGetValue(c,out var p))return p;var f=options.Basis==AT.FactorBasis.ExternalMonthly?(options.MonthlyProfiles??[]).SingleOrDefault(p=>p.Carrier==c)??throw new InvalidOperationException("Missing monthly scenario factor: "+c):H5050ConversionFactorProfile.Constant(c,H5050ConversionFactorCatalog.Resolve(c));usedFactors.Add(c,f);return f;}
                if(flows.Any(f=>f.Carrier==H5050EnergyCarrier.DistrictCoolingUnrated))usedFactors.Add(H5050EnergyCarrier.DistrictCoolingUnrated,H5050DistrictCoolingConversionGate.Validate(i,i.DistrictCoolingConversionApproval));
                // Native district-cooling authority gate remains authoritative.
                var r=new H5050ScenarioCalculator().Calculate(i,Factor);
                results.Add(new(i.Scenario,"NORMATIVE_SCENARIO_REFERENCE",s.Evidence,EawFingerprint.Of(i),sources,r,null,usedFactors.Values.OrderBy(f=>f.Carrier).ToArray()){AcceptedInput=i});
                if(!i.SourceInputsClosed)holds.Add($"{i.Scenario}: upstream source closure not established");
                if(r.OnSiteElectricityAllocation is {ComponentExportAttributionSourceClosed:false})holds.Add($"{i.Scenario}: mixed PV/CHP export attribution unresolved");
            }
            catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or NotSupportedException or KeyNotFoundException){results.Add(new(i.Scenario,"HOLD",s.Evidence,null,sources,null,ex.Message));holds.Add(i.Scenario+": "+ex.Message);}
        }
        var missing=Enum.GetValues<H5050ScenarioKind>().Except(results.Where(r=>r.Result is not null).Select(r=>r.Kind)).ToArray();
        if(missing.Length>0)holds.Add("Incomplete independently materialized national scenario set");
        holds.Add("National source closure and H5050-2 numerical acceptance remain independent gates; no EPC or compliance assertion");
        return new(Schema,e.AcceptedEvidenceFingerprint!,"REFERENCE_ONLY_NATIONAL_ADMISSION_HOLD","Not evaluated",at.FactorSourceStatus,"Actual purchased carriers minus explicitly metered steam electricity is an EEB-scope subtotal only; gross PEB/CO2 reference includes steam. Household/operational, renewable and scenario adjustments are separate; no measured grid import inferred.",full,area,periods,totals,specific,results,missing,holds){GeometricFloorArea=ResolveModelFloorArea(model,totals,full)};
    }
}
