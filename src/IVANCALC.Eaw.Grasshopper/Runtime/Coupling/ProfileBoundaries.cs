using System.Text.Json.Serialization;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Iso52016Part3;
using Ivancalc.Epb.En15193;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;
using I=IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport;
using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using Native=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalHourlyCalculationCoordinator;
using Env=IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnvironmentalMaterializer;
using Hydro=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HydronicMaterializer;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Opt-in compact source passports. Materialize reporting-year boundaries from already resolved
/// hourly profiles. Existing D9 operators remain the sole physical execution owners.</summary>
public static class ProfileBoundaries
{
    public sealed record AirZone([property:JsonRequired] string ZoneId, [property:JsonRequired] double MinimumSupplyM3H, [property:JsonRequired] double InitialHumidityKgKg, [property:JsonRequired] V.Input ExteriorTemplate, [property:JsonRequired] double SiteWindMultiplier, [property:JsonRequired] string Evidence)
    { [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<WindowSchedule>? WindowAvailability {get;init;}
      [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public NightZoneControl? NightControl {get;init;}
      [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public AhuVavControl.Control? Vav {get;init;} }
    public sealed record NightZoneControl([property:JsonRequired] IReadOnlyList<bool> Available24,[property:JsonRequired] double HeatingCriterionC,[property:JsonRequired] double CoolingCriterionC,[property:JsonRequired] string Evidence);
    public sealed record GroundSection([property:JsonRequired] double WallC,[property:JsonRequired] double UaWattsPerK,[property:JsonRequired] string Evidence);
    public sealed record NightAirPath([property:JsonRequired] double SupplyM3H,[property:JsonRequired] bool VerifiedRecoveryBypass,[property:JsonRequired] bool VerifiedGroundBypass,[property:JsonRequired] string Evidence);
    public sealed record WindowSchedule([property:JsonRequired] string Id,[property:JsonRequired] IReadOnlyList<bool> Open24);
    public sealed record AirUnit([property:JsonRequired] string AhuId, [property:JsonRequired] double MinimumOutdoorFraction, [property:JsonRequired] double OutdoorCo2Ppm, [property:JsonRequired] double PressurePa, [property:JsonRequired] double Co2ReferenceDensityKgM3, [property:JsonRequired] double SensibleRecoveryEfficiency, [property:JsonRequired] double MoistureRecoveryEfficiency, [property:JsonRequired] double RecoveryTemperatureLimitC, [property:JsonRequired] double RecoveryAuxiliaryKw, [property:JsonRequired] double ControlKw, [property:JsonRequired] bool VerifiedFrostBypass, [property:JsonRequired] bool VerifiedNoInterzoneAirflow, [property:JsonRequired] IReadOnlyList<AirZone> Zones, [property:JsonRequired] string Evidence)
    { [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<G.HeatRecoveryControl>? RecoveryControl24 {get;init;}
      // One declared calendar supplies the whole-hour CAV states; no duration-derived timing.
      [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IVANCALC.Eaw.Normative.At2025.H5057_1.H5057CommonCavCalendar? CommonCavCalendar {get;init;}
      // Independent, explicitly sourced H5057 month-axis intervals. Never consumed by the hourly scheduler.
      [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IVANCALC.Eaw.Normative.At2025.H5057_1.H5057CommonCavCalendar? NormativeCavCalendar {get;init;}
      [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IVANCALC.Eaw.Normative.At2025.H5057_1.H5057AirHeatingDefinition? NormativeAirHeating {get;init;}
      [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public GroundSection? GroundHeatExchanger {get;init;}
      [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public NightAirPath? NightPath {get;init;}
      // Same explicit interval schema, but not a statutory CAV fan-hours projection.
      [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IVANCALC.Eaw.Normative.At2025.H5057_1.H5057CommonCavCalendar? VavCalendar {get;init;}
      [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public AhuSourceRegistry.Sections? ActiveSections {get;init;} }
    public sealed record Light([property:JsonRequired] string ZoneId, [property:JsonRequired] double ConstantLightFactor, [property:JsonRequired] double DaylightFactor, [property:JsonRequired] double ControlStandbyW, [property:JsonRequired] double EmergencyStandbyW, [property:JsonRequired] IReadOnlyList<double> EmergencyChargeHours24, [property:JsonRequired] double OperationHeatFraction, [property:JsonRequired] double StandbyHeatFraction, [property:JsonRequired] double RadiantFraction, [property:JsonRequired] string Evidence);
    public sealed record Comfort([property:JsonRequired] string ZoneId, [property:JsonRequired] IReadOnlyList<bool> CoolingClothing24, [property:JsonRequired] IReadOnlyList<double> VelocityMS24, [property:JsonRequired] IReadOnlyList<double>? VapourPressurePa24, [property:JsonRequired] string Evidence);
    public sealed record Dhw([property:JsonRequired] string TankId, [property:JsonRequired] IReadOnlyList<string> ZoneIds, [property:JsonRequired] IReadOnlyList<double> DailyDrawFractions24, [property:JsonRequired] double ColdCelsius, [property:JsonRequired] double TapCelsius, [property:JsonRequired] string Evidence);
    public sealed record DeskSource([property:JsonRequired] string ZoneId,[property:JsonRequired] IReadOnlyList<double> Lux24,[property:JsonRequired] string Evidence,[property:JsonRequired] bool InitialOn);
    public sealed record AdaptiveSource([property:JsonRequired] string ControlId,[property:JsonRequired] string ZoneId,[property:JsonRequired] string ElementId,[property:JsonRequired] Iso52016Part3AdaptiveControlSettings Settings,[property:JsonRequired] IReadOnlyList<Iso52016Part3AdaptiveStateBinding> States,[property:JsonRequired] IReadOnlyList<Iso52016Part3HourlyControlSignal> Signals24,[property:JsonRequired] string Evidence)
    {
        public EawAdaptiveControlDefinition Definition()=>new(ControlId,ElementId,Settings,new(States),null,Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1,Evidence);
    }
    public sealed record AdvancedSource([property:JsonRequired] IReadOnlyList<DeskSource> Daylight,[property:JsonRequired] IReadOnlyList<AdaptiveSource> Adaptive,[property:JsonRequired] IReadOnlyList<string> CoupledLightingIds,[property:JsonRequired] string Evidence);
    public sealed record Passport(IReadOnlyList<AirUnit>? Air=null,IReadOnlyList<Light>? Lighting=null,IReadOnlyList<Comfort>? ComfortZones=null,IReadOnlyList<Dhw>? DomesticHotWater=null)
    { [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public AdvancedSource? Advanced {get;init;}
      [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IVANCALC.Eaw.Normative.At2025.H5056_1.H5056CanonicalNwgNetwork.AuthoredEvidence? NormativeNetworkEvidence {get;init;} }
    private static void ValidateAdvanced(AdvancedSource? a,IEnumerable<string> zones)
    {
        if(a is null)return;
        Need(Evidence(a.Evidence)&&a.Daylight is not null&&a.Adaptive is not null&&a.CoupledLightingIds is not null,"Missing advanced source roster/provenance");
        Need(a.Daylight!.All(d=>d is not null&&zones.Contains(d.ZoneId)&&Evidence(d.Evidence)&&Daily(d.Lux24,NN))&&a.Daylight!.Select(d=>d.ZoneId).Distinct().Count()==a.Daylight!.Count,"Invalid/duplicate task-lux source");
        Need(a.Adaptive!.All(d=>d is not null&&zones.Contains(d.ZoneId)&&Evidence(d.Evidence)&&d.Settings is not null&&d.States is {Count:>0}&&d.States.All(x=>x is not null&&x.ElementId==d.ElementId&&x.State is not null)&&d.Signals24 is {Count:24}&&d.Signals24.All(x=>x is not null&&x.DaylightMode!="AUTO")),"Invalid adaptive source or unsupported automatic shading daylight feedback");
        Need(a.Adaptive!.Select(d=>d.ZoneId).Distinct().Count()==a.Adaptive!.Count&&a.Adaptive!.Select(d=>d.ControlId).Distinct().Count()==a.Adaptive!.Count&&a.CoupledLightingIds!.All(x=>!string.IsNullOrWhiteSpace(x))&&a.CoupledLightingIds!.Distinct().Count()==a.CoupledLightingIds!.Count,"Duplicate advanced source owner");
        foreach(var d in a.Adaptive!){d.Definition().Validate();foreach(var signal in d.Signals24)signal.Validate();}
    }
    private static void ValidateAirSchedule(AirUnit a,H.FrozenAhu frozen)
    {
        a.CommonCavCalendar?.ValidateStructure(frozen.Plant.ZoneIds);
        a.VavCalendar?.ValidateStructure(frozen.Plant.ZoneIds);
        Need(a.VavCalendar is null||a.CommonCavCalendar is null&&a.Zones.All(z=>z.Vav is not null),"VAV calendar requires exact VAV roster and no CAV calendar");
        if(a.Zones.Any(z=>z.Vav is not null))
        {
            Need(a.Zones.All(z=>z.Vav is not null)&&a.CommonCavCalendar is null&&a.GroundHeatExchanger is null&&(a.NightPath is null&&a.Zones.All(z=>z.NightControl is null)||a.VavCalendar is not null)&&a.MinimumOutdoorFraction==1&&frozen.Plant.MinimumOutdoorAirFraction==1&&frozen.Demand==H.DemandMode.SourceVerified&&frozen.Plant.PredictiveFrost is null,"VAV requires exact exclusive full-outdoor control roster");
            foreach(var z in a.Zones)AhuVavControl.Validate(z.Vav!,z.MinimumSupplyM3H);
        }
        if(a.GroundHeatExchanger is not null||a.NightPath is not null||a.Zones.Any(z=>z.NightControl is not null))
        {
            Need((a.CommonCavCalendar is not null||a.VavCalendar is not null&&a.GroundHeatExchanger is null)&&a.MinimumOutdoorFraction==1&&frozen.Plant.MinimumOutdoorAirFraction==1&&frozen.Demand==H.DemandMode.SourceVerified&&frozen.Frost==H.FrostStrategy.SourceVerified&&frozen.Plant.PredictiveFrost is null,"Physical outdoor treatment requires canonical full-outdoor fixed CAV");
            if(a.GroundHeatExchanger is {} ground){Need(Evidence(ground.Evidence),"Ground source provenance missing");PhysicalOutdoorAirTreatment.Validate(new PhysicalOutdoorAirTreatment.GroundInput(ground.WallC,ground.UaWattsPerK,ground.Evidence));}
            Need(a.NightPath is null?a.Zones.All(z=>z.NightControl is null):a.Zones.Count==1&&a.Zones[0].NightControl is not null,"Night airflow and zone control must have a single matched owner");
            if(a.NightPath is {} path)
            {
                var zone=a.Zones.Single().NightControl!;
                Need(zone.Available24 is {Count:24}&&zone.Available24.Any(x=>x)&&Evidence(zone.Evidence)&&Evidence(path.Evidence)&&a.RecoveryAuxiliaryKw==0&&a.ControlKw==0&&(a.GroundHeatExchanger is null||path.VerifiedGroundBypass),"Incomplete night schedule, bypass or auxiliary source");
                PhysicalOutdoorAirTreatment.Validate(new PhysicalOutdoorAirTreatment.NightInput(true,path.SupplyM3H,zone.HeatingCriterionC,zone.CoolingCriterionC,path.VerifiedRecoveryBypass,path.VerifiedGroundBypass,path.Evidence+"; "+zone.Evidence));
            }
        }
        if(a.RecoveryControl24 is {} schedule)Need(schedule.Count==24&&schedule.All(x=>Enum.IsDefined(x))&&(frozen.Plant.PredictiveFrost is null||schedule.All(x=>x is G.HeatRecoveryControl.Uncontrolled or G.HeatRecoveryControl.Bypassed)),"Invalid recovery schedule or incompatible predictive frost control");
        foreach(var z in a.Zones)if(z.WindowAvailability is {} windows)Need(windows.All(w=>w is not null&&w.Open24 is {Count:24})&&Exact(windows.Select(w=>w.Id),z.ExteriorTemplate.Windows.Select(w=>w.Id)),"Window availability must cover the exact exterior window roster");
    }
    /// <summary>Persistent independent source definitions, without a stale weather axis or snapshot ID.</summary>
    public static string Save(Passport value)=>System.Text.Json.JsonSerializer.Serialize(value);
    public static Passport? Parse(string? text)
    {
        if(string.IsNullOrWhiteSpace(text))return null;
        // Reuse the strict boundary parser, including required exterior path fields.
        var wrapped="{\"SnapshotFingerprint\":\"draft\",\"Evidence\":\"MODEL:authoring\",\"WeatherTimestamps\":[],\"Dhw\":[],\"Profiles\":"+text+"}";
        var result=HourlyBoundaryResolution.Parse(wrapped).Profiles??throw new InvalidOperationException("E5C3-HOLD: Missing profile passport.");
        return result.Air is null&&result.Lighting is null&&result.ComfortZones is null&&result.DomesticHotWater is null&&result.Advanced is null&&result.NormativeNetworkEvidence is null?null:result;
    }
    public static Passport? Merge(Passport? stored,Passport? incoming)
    {
        if(stored is null)return incoming;if(incoming is null)return stored;
        T? One<T>(T? a,T? b,string family) where T:class {Need(a is null||b is null,"Competing persistent and external "+family+" source owners");return a??b;}
        return new(One(stored.Air,incoming.Air,"air"),One(stored.Lighting,incoming.Lighting,"lighting"),One(stored.ComfortZones,incoming.ComfortZones,"comfort"),One(stored.DomesticHotWater,incoming.DomesticHotWater,"DHW")){Advanced=One(stored.Advanced,incoming.Advanced,"advanced envelope/daylight"),NormativeNetworkEvidence=One(stored.NormativeNetworkEvidence,incoming.NormativeNetworkEvidence,"normative distribution evidence")};
    }
    // Validate roster and static values at authoring time; weather/profile/solver checks remain in Materialize.
    public static void ValidateAuthoring(Passport? p,IEnumerable<string> zones,IReadOnlyList<H.FrozenAhu> ahus,IEnumerable<string> cylinders)
    {
        if(p is null)return;
        var ids=zones.ToArray();ValidateAdvanced(p.Advanced,ids);
        if(p.Air is {} air)
        {
            Need(air.All(a=>a is not null&&a.Zones is not null&&a.Zones.All(z=>z is not null&&z.ExteriorTemplate is not null)),"Null air source row");
            Need(air.Count>0&&Exact(air.Select(a=>a.AhuId),ahus.Select(a=>a.Plant.AhuId))&&Exact(air.SelectMany(a=>a.Zones.Select(z=>z.ZoneId)),ids),"Air source ownership must cover authored AHUs and zones");
            foreach(var a in air)
            {
                var frozen=ahus.Single(x=>x.Plant.AhuId==a.AhuId);
                Need(Exact(a.Zones.Select(z=>z.ZoneId),frozen.Plant.ZoneIds)&&Evidence(a.Evidence)&&a.VerifiedNoInterzoneAirflow&&a.MinimumOutdoorFraction>0&&Fraction(a.MinimumOutdoorFraction)&&a.MinimumOutdoorFraction>=frozen.Plant.MinimumOutdoorAirFraction&&NN(a.OutdoorCo2Ppm)&&a.OutdoorCo2Ppm<=1e6&&a.PressurePa is >=30000 and <=115000&&NN(a.Co2ReferenceDensityKgM3)&&a.Co2ReferenceDensityKgM3>0&&Fraction(a.SensibleRecoveryEfficiency)&&Fraction(a.MoistureRecoveryEfficiency)&&double.IsFinite(a.RecoveryTemperatureLimitC)&&NN(a.RecoveryAuxiliaryKw)&&NN(a.ControlKw),"Invalid air passport: "+a.AhuId);
                Need(!a.VerifiedFrostBypass||frozen.Frost==H.FrostStrategy.VerifiedBypass,"Unverified frost bypass");
                foreach(var z in a.Zones){var t=z.ExteriorTemplate;Need(Evidence(z.Evidence)&&NN(z.MinimumSupplyM3H)&&z.MinimumSupplyM3H>0&&NN(z.InitialHumidityKgKg)&&z.InitialHumidityKgKg<.1&&NN(z.SiteWindMultiplier)&&t.ZoneId==z.ZoneId&&t.Scenario=="SITE"&&Math.Abs(t.ReferenceDensityKgM3-frozen.Plant.AirDensityKgM3)<1e-8&&t.PrescribedPaths is {Count:0}&&t.PressurePaths is not null&&t.Windows is not null&&t.PressurePaths.All(x=>x is not null&&Evidence(x.Source))&&t.Windows.All(x=>x is not null&&Evidence(x.Source)),"Invalid zone exterior passport: "+z.ZoneId);}
                ValidateAirSchedule(a,frozen);
                AhuNormativeProjection.ValidateGroupedNormativeHeater(a);
                if(a.NormativeCavCalendar is {} normative)
                {
                    Need(AhuSourceRegistry.Present(p)&&air.Count>1&&a.Zones.Count>1&&
                        a.Zones.All(z=>z.Vav is null)&&a.CommonCavCalendar is not null&&
                        !string.IsNullOrWhiteSpace(normative.SourceId)&&normative.SourceId!=a.CommonCavCalendar.SourceId,
                        "separate normative CAV intervals require a shared grouped CAV owner and independent source provenance: "+a.AhuId);
                    normative.ValidateStructure(frozen.Plant.ZoneIds);
                }
            }
        }
        _=AhuSourceRegistry.ResolveTopology(p,ids,ahus);
        if(p.Lighting is {} lights)Need(lights.Count>0&&lights.All(l=>l is not null&&ids.Contains(l.ZoneId)&&Evidence(l.Evidence)&&Fraction(l.ConstantLightFactor)&&Fraction(l.DaylightFactor)&&NN(l.ControlStandbyW)&&NN(l.EmergencyStandbyW)&&Daily(l.EmergencyChargeHours24,Fraction)&&Fraction(l.OperationHeatFraction)&&Fraction(l.StandbyHeatFraction)&&Fraction(l.RadiantFraction))&&lights.Select(l=>l.ZoneId).Distinct().Count()==lights.Count,"Invalid or duplicate lighting passport");
        if(p.ComfortZones is {} comfort)Need(comfort.All(c=>c is not null&&Evidence(c.Evidence)&&c.CoolingClothing24 is {Count:24}&&Daily(c.VelocityMS24,NN)&&(ahus.Count>0?c.VapourPressurePa24 is null:Daily(c.VapourPressurePa24,NN)))&&Exact(comfort.Select(c=>c.ZoneId),ids),"Invalid comfort passport or zone coverage");
        if(p.DomesticHotWater is {} dhw)Need(dhw.Count>0&&dhw.All(d=>d is not null&&Evidence(d.Evidence)&&d.ZoneIds is {Count:>0}&&d.ZoneIds.All(ids.Contains)&&Daily(d.DailyDrawFractions24,Fraction)&&Math.Abs(d.DailyDrawFractions24.Sum()-1)<1e-10&&double.IsFinite(d.ColdCelsius)&&double.IsFinite(d.TapCelsius)&&d.TapCelsius>=d.ColdCelsius)&&Exact(dhw.Select(d=>d.TankId),cylinders)&&dhw.SelectMany(d=>d.ZoneIds).Distinct().Count()==dhw.Sum(d=>d.ZoneIds.Count),"Invalid DHW passport or duplicate zone owner");
    }
    // Resolve only source-owned values. The physical solver remains responsible for
    // mass flow, actual night activation, enthalpy and condensation checks.
    public static (PhysicalOutdoorAirTreatment.GroundInput? Ground,PhysicalOutdoorAirTreatment.NightInput? Night) ResolveOutdoorHour(AirUnit a,int localHour)
    {
        Need(localHour is >=0 and <24,"invalid local hour");
        var ground=a.GroundHeatExchanger is {} g?new PhysicalOutdoorAirTreatment.GroundInput(g.WallC,g.UaWattsPerK,g.Evidence):null;
        if(ground is not null){Need(Evidence(ground.Evidence),"ground source provenance missing");PhysicalOutdoorAirTreatment.Validate(ground);}
        if(a.NightPath is not {} n){Need(a.Zones.All(z=>z.NightControl is null),"night zone has no physical path");return(ground,null);}
        Need(a.Zones.Count==1&&a.Zones[0].NightControl is not null,"night path has no unique zone control");
        var c=a.Zones[0].NightControl!;
        Need(c.Available24 is {Count:24}&&Evidence(c.Evidence)&&Evidence(n.Evidence)&&(ground is null||n.VerifiedGroundBypass),"invalid night schedule, bypass or source");
        var night=new PhysicalOutdoorAirTreatment.NightInput(c.Available24[localHour],n.SupplyM3H,c.HeatingCriterionC,c.CoolingCriterionC,n.VerifiedRecoveryBypass,n.VerifiedGroundBypass,n.Evidence+"; "+c.Evidence);
        PhysicalOutdoorAirTreatment.Validate(night);return(ground,night);
    }
    public sealed record Result(Native.Sources? Supplemental,Env.Passport Environment,IReadOnlyList<Hydro.DhwProfile> Dhw);
    private static void Need(bool ok,string detail){if(!ok)throw new InvalidOperationException("E5C2-HOLD: "+detail);}
    private static bool Evidence(string? s)=>s is not null&&(s.StartsWith("MODEL:",StringComparison.Ordinal)&&s.Length>6||s.StartsWith("MEASURED:",StringComparison.Ordinal)&&s.Length>9);
    private static bool NN(double x)=>double.IsFinite(x)&&x>=0;
    private static bool Fraction(double x)=>NN(x)&&x<=1;
    private static bool Exact(IEnumerable<string> a,IEnumerable<string> b)=>a.OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(b.OrderBy(x=>x,StringComparer.Ordinal))&&a.Distinct(StringComparer.Ordinal).Count()==a.Count();
    private static double Required(double? value,string label){Need(value is double x&&NN(x),"Missing/invalid "+label);return value!.Value;}
    private static bool Daily(IReadOnlyList<double>? x,Func<double,bool> test)=>x is {Count:24}&&x.All(test);
    private static string ProfileEvidence(EawIso52016HourlyMaterialization m,string z)
    {
        var p=m.ResolvedModel.OperatingContextByZoneId[z].OperatingProfile;
        Need(!string.IsNullOrWhiteSpace(p.Id)&&!string.IsNullOrWhiteSpace(p.Provenance.StandardId),"Unresolved profile provenance: "+z);
        return $"MODEL:resolved profile {p.Id}; {p.Provenance.StandardId}; {p.Provenance.Edition}; {p.Provenance.Clause}; {p.Provenance.Table}";
    }
    // State values already include hourly occupancy modulation. Do not apply it again.
    public static (double MoistureKgH,double Co2KgH) Emissions(EpbHourlyOperatingState state,double areaM2,double co2DensityKgM3)
    {
        Need(NN(areaM2)&&areaM2>0&&NN(co2DensityKgM3)&&co2DensityKgM3>0,"Invalid emissions conversion basis");
        var water=Required(state.MoistureProductionGm2h,"hourly moisture production")*areaM2/1000;
        var co2=Required(state.Co2ProductionLm2h,"hourly CO2 production")*areaM2/1000*co2DensityKgM3;
        Need(NN(water)&&NN(co2),"Nonfinite emissions");return (water,co2);
    }
    public static Result Materialize(EawModel model,EawIso52016HourlyMaterialization m,Passport p,Native.Sources? source,Env.Passport environment,IReadOnlyList<Hydro.DhwProfile> dhw)
    {
        AhuSourceRegistry.RequireExecutionReady(p);
        var sys=model.PhysicalEquipmentSnapshot?.Plan.Systems??throw new InvalidOperationException("E5C2-HOLD: missing frozen research systems");
        Need(p.Air?.Any(a=>a.GroundHeatExchanger is not null||a.NightPath is not null||a.Zones.Any(z=>z.NightControl is not null||z.Vav is not null))!=true,"outdoor treatment or VAV passport not admitted through research route");
        return MaterializeCore(model,m,p,source,environment,dhw,sys,false);
    }
    // The monthly correction and availability flags are not physical hourly sources.
    // Reject them even without an explicit CAV calendar, and even when the legacy
    // ownership adapter could not resolve a positive night airflow (controller Off).
    internal static void RequireSupportedOrdinaryAirBoundary(EawBuildingSystems sys)
    {
        var air=sys.PhysicalProfileSources?.Air;
        if(AhuSourceRegistry.Present(sys.PhysicalProfileSources))
        {
            _=AhuNormativeProjection.BindOrdinaryOwners(sys);
            return;
        }
        var groundDeclared=sys.Ventilation.Any(v=>v.CoreVentilation is {} c&&(c.GroundHeatExchangerEfficiencyHeating!=0||c.GroundHeatExchangerEfficiencyCooling!=0))||sys.Rlt.Any(r=>r.Data is {} d&&(d.GroundHeatExchangerEfficiencyHeating!=0||d.GroundHeatExchangerEfficiencyCooling!=0));
        if(groundDeclared&&!(air is {Count:1}&&air[0].GroundHeatExchanger is not null))
            throw new InvalidOperationException("HF7HF1D-GROUND-HX-HOLD: monthly ground correction is not a resolved hourly ground-air heat exchanger source.");
        if(air?.Any(a=>a.GroundHeatExchanger is not null)==true)
            Need(air.Count==1&&air[0].CommonCavCalendar is not null&&groundDeclared,"physical ground source requires matching canonical monthly ground declaration and CAV calendar");
        var nightDeclared=sys.Ventilation.Any(v=>v.CoreVentilation?.NightVentilationAvailable==true);
        var nightSource=air?.Any(a=>a.NightPath is not null||a.Zones.Any(z=>z.NightControl is not null))==true;
        if(nightDeclared||nightSource)
            Need(nightDeclared&&air is {Count:1}&&air[0].NightPath is not null&&air[0].Zones.Count==1&&air[0].Zones[0].NightControl is not null&&(air[0].CommonCavCalendar is not null||air[0].VavCalendar is not null)&&sys.Ventilation.Count==1&&sys.Ventilation[0].CoreVentilation is {NightVentilationAvailable:true,SummerBypassAvailable:true} c&&c.ZoneIds.Count==1&&c.ZoneIds[0].Value==air[0].Zones[0].ZoneId,"HF7HF1D-NIGHT-HOLD: physical night path, verified bypass and exact normative zone declaration must agree");
    }
    internal static EawRltSystemData ResolveCavCalendarOwner(EawBuildingSystems sys,AirUnit a)
    {
        var owners=sys.Rlt.Select(v=>v.Data).Where(c=>c is not null&&Exact(c.ZoneIds.Select(z=>z.Value),a.Zones.Select(z=>z.ZoneId))).ToArray();
        var group=AhuSourceRegistry.Present(sys.PhysicalProfileSources);
        if((!group&&sys.Rlt.Count!=1)||owners.Length!=1||owners[0] is not {} c||c.CanonicalSharedProcessProjection!=(a.Zones.Count>1)||c.SystemKind!=IVANCALC.Eaw.Normative.At2025.H5057_1.H5057SystemKind.ConstantVolumeProcess||a.CommonCavCalendar is not {} calendar||!calendar.SameSource(c.CommonCavCalendar)||c.DesignAirFlowCubicMetresPerHour is not double design||Math.Abs(design-a.Zones.Sum(z=>z.MinimumSupplyM3H))>1e-8||(c.GroundHeatExchangerEfficiencyHeating!=0||c.GroundHeatExchangerEfficiencyCooling!=0)&&a.GroundHeatExchanger is null)
            throw new InvalidOperationException("HF7HF1D-CAV-OWNER-HOLD: exact single or shared CAV owner, calendar and design flow required.");
        return c;
    }
    internal static Result MaterializeOrdinaryAir(EawModel model,EawIso52016HourlyMaterialization m,Passport p)
    {
        var sys=model.Systems??throw new InvalidOperationException("HF2D-B-HOLD: missing frozen systems");
        if(AhuSourceRegistry.Present(p))
        {
            Need(AhuProfileSources.IsGroupAirOnly(sys),"exclusive active group passport required");
            _=AhuSourceRegistry.ValidateResolved(sys,m.InputsByZoneId.Keys.ToArray());
        }
        else AhuSourceRegistry.RequireExecutionReady(p);
        RequireSupportedOrdinaryAirBoundary(sys);
        return MaterializeCore(model,m,p,null,new Env.Passport([],[],[],[],"MODEL:ordinary AHU source"),[],sys,true);
    }
    private static Result MaterializeCore(EawModel model,EawIso52016HourlyMaterialization m,Passport p,Native.Sources? source,Env.Passport environment,IReadOnlyList<Hydro.DhwProfile> dhw,EawBuildingSystems sys,bool ordinaryAir)
    {
        Need(p.Air?.All(a=>a is not null&&a.Zones is not null&&a.Zones.All(z=>z is not null&&z.ExteriorTemplate is not null))!=false&&p.Lighting?.All(l=>l is not null)!=false&&p.ComfortZones?.All(c=>c is not null)!=false&&p.DomesticHotWater?.All(d=>d is not null&&d.ZoneIds is not null)!=false,"Null compact passport row");
        var first=m.InputsByZoneId.Values.First();int init=first.InitializationHours,annual=first.AnnualHours;
        var ids=m.InputsByZoneId.Keys.ToArray();
        Need(m.IsReady&&annual>0&&m.PreparedWeatherSamples.Count==init+annual,"Unprepared profile calendar");
        var weather=m.PreparedWeatherSamples.Skip(init).ToArray();
        var profileEvidence=new Dictionary<string,string>(StringComparer.Ordinal);
        double Area(string id)=>m.InputsByZoneId[id].Zone.UsefulFloorAreaSquareMetres;
        EpbHourlyOperatingState State(string id,int h)=>m.OperatingStatesByZoneId[id][init+h];
        string Profile(string id){if(!profileEvidence.TryGetValue(id,out var evidence))profileEvidence.Add(id,evidence=ProfileEvidence(m,id));return evidence;}
        int Local(string id,int h)=>State(id,h).SourceHour1To24-1;
        Native.Sources S()=>source??new("MODEL:E5C2 compact profile materialization");
        ValidateAdvanced(p.Advanced,ids);
        if(p.Advanced is {} advanced)
        {
            Need(environment.Daylight.Count==0&&environment.Adaptive.Count==0&&environment.CoupledLightingIds.Count==0,"Competing advanced environmental source owner");
            foreach(var a in advanced.Adaptive)Need(m.InputsByZoneId.TryGetValue(a.ZoneId,out var z)&&z.Elements.Any(e=>e.ElementId==a.ElementId),"Adaptive element is not owned by declared zone: "+a.ElementId);
            environment=environment with {Daylight=advanced.Daylight.Select(d=>new Env.Desk(d.ZoneId,Enumerable.Range(0,annual).Select(h=>d.Lux24[Local(d.ZoneId,h)]).ToArray(),d.Evidence,d.InitialOn)).ToArray(),Adaptive=advanced.Adaptive.Select(a=>new Env.Adaptive(a.Definition(),Enumerable.Range(0,annual).Select(h=>a.Signals24[Local(a.ZoneId,h)]).ToArray(),a.Evidence)).ToArray(),CoupledLightingIds=advanced.CoupledLightingIds};
        }
        if(p.Air is {} air)
        {
            Need(source?.AhuDemands is null&&source?.AhuHours is null&&source?.InitialHumidity is null&&source?.ExteriorAirflow is null&&model.NativeEn16798Part51AirNetworkDemandsByAhuId.Count==0&&model.NativeEn16798Part51AirNetworkHourSourcesByAhuId.Count==0&&model.NativeEn16798Part51InitialHumidityKgKgByZoneId.Count==0&&model.NativeEn16798Part7PhysicalAirflowByZoneId.Count==0,"Competing ventilation source owner");
            Need(annual is 8760 or 8784&&air.Count>0&&Exact(air.Select(a=>a.AhuId),sys.NativeAhus.Select(a=>a.Plant.AhuId))&&Exact(ids,air.SelectMany(a=>a.Zones.Select(z=>z.ZoneId))),"Air source coverage must match frozen AHUs and all thermal zones");
            var demands=new Dictionary<string,IReadOnlyList<J.Demand>>(StringComparer.Ordinal);var hours=new Dictionary<string,IReadOnlyList<J2.HourSource>>(StringComparer.Ordinal);var exterior=new Dictionary<string,IReadOnlyList<V.Input>>(StringComparer.Ordinal);var humidity=new Dictionary<string,double>(StringComparer.Ordinal);
            var groupOwners=ordinaryAir&&AhuSourceRegistry.Present(p)?AhuNormativeProjection.BindOrdinaryOwners(sys):null;
            foreach(var a in air)
            {
                var frozen=sys.NativeAhus.Single(x=>x.Plant.AhuId==a.AhuId);
                Need(Exact(a.Zones.Select(z=>z.ZoneId),frozen.Plant.ZoneIds)&&Evidence(a.Evidence)&&Fraction(a.MinimumOutdoorFraction)&&a.MinimumOutdoorFraction>0&&a.MinimumOutdoorFraction>=frozen.Plant.MinimumOutdoorAirFraction&&NN(a.OutdoorCo2Ppm)&&a.OutdoorCo2Ppm<=1e6&&a.PressurePa is >=30000 and <=115000&&NN(a.Co2ReferenceDensityKgM3)&&a.Co2ReferenceDensityKgM3>0&&Fraction(a.SensibleRecoveryEfficiency)&&Fraction(a.MoistureRecoveryEfficiency)&&double.IsFinite(a.RecoveryTemperatureLimitC)&&NN(a.RecoveryAuxiliaryKw)&&NN(a.ControlKw),"Invalid AHU independent source passport: "+a.AhuId);
                Need(!a.VerifiedFrostBypass||frozen.Frost==H.FrostStrategy.VerifiedBypass,"Unverified automatic frost bypass");
                Need(a.VerifiedNoInterzoneAirflow,"Compact AHU source requires verified absence of interzone air transfer; use independently sourced typed transfers otherwise");
                foreach(var z in a.Zones)
                {
                    var t=z.ExteriorTemplate;var system=m.ResolvedModel.SystemOwnership.ByZoneId[z.ZoneId];
                    Need(Evidence(z.Evidence)&&NN(z.MinimumSupplyM3H)&&z.MinimumSupplyM3H>0&&NN(z.InitialHumidityKgKg)&&z.InitialHumidityKgKg<.1&&NN(z.SiteWindMultiplier)&&system.MechanicalVentilationInstalled&&system.NightVentilationControl==EawNightVentilationControlMode.Off,"Missing mechanical demand owner, positive minimum flow or unsupported night ventilation: "+z.ZoneId);
                    Need(t.ZoneId==z.ZoneId&&t.Scenario=="SITE"&&Math.Abs(t.ReferenceDensityKgM3-frozen.Plant.AirDensityKgM3)<1e-8&&t.PrescribedPaths is {Count:0}&&t.PressurePaths is not null&&t.Windows is not null&&t.PressurePaths.All(x=>x is not null&&Evidence(x.Source))&&t.Windows.All(x=>x is not null&&Evidence(x.Source)),"Exterior template must have matching reference density and no prescribed mechanical paths: "+z.ZoneId);
                    humidity.Add(z.ZoneId,z.InitialHumidityKgKg);_=Profile(z.ZoneId);
                    if(z.WindowAvailability is {} windowSchedule)Need(windowSchedule.All(q=>q is not null&&q.Open24 is {Count:24})&&Exact(windowSchedule.Select(q=>q.Id),t.Windows!.Select(q=>q.Id)),"Window availability must cover the exact exterior window roster");
                    exterior.Add(z.ZoneId,weather.Select((w,h)=>t with {Hour=h,OutdoorTemperatureK=w.DryBulbTemperatureC+273.15,SiteWindSpeedMS=Required(w.WindSpeedMs,"weather wind")*z.SiteWindMultiplier,Windows=z.WindowAvailability is null?t.Windows!:t.Windows!.Where(path=>z.WindowAvailability.Single(q=>q.Id==path.Id).Open24[Local(z.ZoneId,h)]).ToArray()}).ToArray());
                }
                ValidateAirSchedule(a,frozen);
                AhuNormativeProjection.ValidateGroupedNormativeHeater(a);
                var vav=a.Zones.Any(z=>z.Vav is not null);
                if(vav)
                {
                    var owner=groupOwners is not null?groupOwners[a.AhuId]:sys.Rlt.Count==1?sys.Rlt[0].Data:null;
                    Need(ordinaryAir&&(groupOwners is not null||air.Count==1)&&owner is not null&&owner.SystemKind==IVANCALC.Eaw.Normative.At2025.H5057_1.H5057SystemKind.VariableVolumeProcess&&Exact(owner.ZoneIds.Select(z=>z.Value),a.Zones.Select(z=>z.ZoneId))&&owner.DesignAirFlowCubicMetresPerHour is double design&&Math.Abs(design-a.Zones.Sum(z=>z.Vav!.MaximumSupplyM3H))<1e-8&&(groupOwners is not null||sys.HeatingCoil is { } vavHeat&&vavHeat.AhuId==a.AhuId&&sys.CoolingCoil is {MoistCoil:{HeatingChangeover:true}} vavCool&&vavCool.AhuId==a.AhuId),"VAV requires exact canonical wet changeover owner and design maximum");
                }
                // The common source owns actual whole-hour operating states, not minimum-flow overrides.
                bool[][]? mask=null;
                bool[][]? vavMask=null;
                if(a.VavCalendar is {} vc)
                {
                    Need(vav&&ordinaryAir&&annual==8760&&Enumerable.Range(0,annual).All(h=>{var date=new DateOnly(2001,1,1).AddDays(h/24);return a.Zones.All(z=>{var state=State(z.ZoneId,h);return state.SourceHour1To24==h%24+1&&state.Date.Month==date.Month&&state.Date.Day==date.Day;});}),"VAV calendar requires full Jan-Dec non-leap local-hour axis");
                    vavMask=CavCalendar.Compile(vc,a.Zones.Select(z=>z.ZoneId).ToArray(),annual);
                }
                if(a.CommonCavCalendar is {} calendar)
                {
                    _=ResolveCavCalendarOwner(sys,a);
                    // Admit only the already implemented exact wet changeover route, never a dry coil
                    // that assumes positive air mass. Night/ground combinations remain separately held.
                    var heatingOnly=sys.HeatingCoil is {Humidifier:{Evaporative:false},Hydronic:null,ReheatWaterSide:null} && sys.CoolingCoil is null;
                    var wetChangeover=groupOwners is not null||sys.CoolingCoil is {MoistCoil:{HeatingChangeover:true}} cooling && cooling.AhuId==a.AhuId &&
                        sys.HeatingCoil is not null && a.GroundHeatExchanger is null && a.NightPath is null && a.Zones.All(z=>z.NightControl is null);
                    if(!ordinaryAir||(groupOwners is null&&(air.Count!=1||sys.HeatingCoil is not {} coil||coil.AhuId!=a.AhuId||!(heatingOnly||wetChangeover)))||
                       frozen.Demand!=H.DemandMode.SourceVerified||!(frozen.Frost==H.FrostStrategy.SourceVerified||wetChangeover&&a.VerifiedFrostBypass&&frozen.Frost==H.FrostStrategy.VerifiedBypass)||frozen.Plant.PredictiveFrost is not null||a.MinimumOutdoorFraction!=1||frozen.Plant.MinimumOutdoorAirFraction!=1||a.RecoveryAuxiliaryKw!=0||a.ControlKw!=0)
                        throw new InvalidOperationException("HF7HF1A-CAV-HOLD: only canonical full-outdoor fixed CAV heating/steam or exact wet changeover with matching design total and source calendar, no standby or predictive frost is admitted.");
                    var graph=sys.NativeAirNetworks.Single(g=>g.AhuId==a.AhuId);
                    Need(graph.Ducts.Where(d=>d.Kind==J.PathKind.Recirculation).All(d=>d.DesignOpening==0),"CAV calendar requires closed recirculation");
                    Need(annual==8760&&Enumerable.Range(0,annual).All(h=>{var date=new DateOnly(2001,1,1).AddDays(h/24);return a.Zones.All(z=>{var state=State(z.ZoneId,h);return state.SourceHour1To24==h%24+1&&state.Date.Month==date.Month&&state.Date.Day==date.Day;});}),"CAV calendar requires full Jan-Dec non-leap local-hour axis");
                    mask=CavCalendar.Compile(calendar,a.Zones.Select(z=>z.ZoneId).ToArray(),annual);
                }
                var ds=new J.Demand[annual];var hs=new J2.HourSource[annual];
                for(int h=0;h<annual;h++)
                {
                    var w=weather[h];var pressure=ordinaryAir?AhuProfileSources.Pressure(w,a.PressurePa,(m.ResolvedModel.Climate.Metadata?.SourceKind==IVANCALC.Epb.Core.Climate.EpbWeatherSourceKind.EpwExternal||m.ResolvedModel.Climate.SourceKind=="EPW_EXTERNAL")):a.PressurePa;
                    var x=ordinaryAir?AhuProfileSources.Humidity(w,pressure):Required(w.MoistureMixingRatioKgKg,"weather humidity ratio");var target=new Dictionary<string,double>(StringComparer.Ordinal);var moisture=new Dictionary<string,double>(StringComparer.Ordinal);var co2=new List<I.ZoneCo2Source>();
                    foreach(var z in a.Zones)
                    {
                        var id=z.ZoneId;var state=State(id,h);var volume=Required(m.ScheduledVentilationAirflowCubicMetresPerSecondByZoneId[id][init+h],"scheduled mechanical outdoor airflow")*3600;
                        target.Add(id,mask is null?Math.Max(z.MinimumSupplyM3H,volume/a.MinimumOutdoorFraction):mask[h][Array.FindIndex(a.Zones.ToArray(),q=>q.ZoneId==id)]?z.MinimumSupplyM3H:0);
                        var e=Emissions(state,Area(id),a.Co2ReferenceDensityKgM3);moisture.Add(id,e.MoistureKgH);co2.Add(new(id,e.Co2KgH,Profile(id)+"; "+a.Evidence));
                    }
                    ds[h]=new("SITE",h,1,target.Values.Sum(),a.MinimumOutdoorFraction,target,null,a.Evidence+"; scheduled mechanical outdoor demand, not actual flow")
                    {MaximumContinuityResidualM3H=ordinaryAir?AhuProfileSources.MoistAirContinuityM3H:null,FixedCavCalendar=mask is not null,
                     VavAvailability=vavMask is null?null:a.Zones.Select((z,i)=>(z,i)).ToDictionary(p=>p.z.ZoneId,p=>vavMask[h][p.i],StringComparer.Ordinal),
                     PhysicalVav=vav?a.Zones.ToDictionary(z=>z.ZoneId,z=>new AhuVavControl.ZoneCommand(z.Vav!,Required(State(z.ZoneId,h).MinOperativeTemperatureC,"VAV heating criterion"),Required(State(z.ZoneId,h).MaxOperativeTemperatureC,"VAV cooling criterion")),StringComparer.Ordinal):null};
                    var outdoor=ResolveOutdoorHour(a,Local(a.Zones[0].ZoneId,h));
                    hs[h]=new("SITE",h,a.OutdoorCo2Ppm,w.DryBulbTemperatureC,x,pressure,w.DryBulbTemperatureC,x,a.SensibleRecoveryEfficiency,a.MoistureRecoveryEfficiency,a.RecoveryControl24?[Local(a.Zones[0].ZoneId,h)]??G.HeatRecoveryControl.Uncontrolled,a.RecoveryTemperatureLimitC,w.DryBulbTemperatureC,w.DryBulbTemperatureC,x,x,false,0,a.RecoveryAuxiliaryKw,0,a.ControlKw,co2,moisture,[],"MODEL:E5C2 assembled AHU source; "+a.Evidence+"; "+string.Join("; ",a.Zones.Select(z=>Profile(z.ZoneId)))){PassiveAirTreatment=true,FullMoistAirChain=true,ExecuteVerifiedFrostBypass=a.VerifiedFrostBypass,PhysicalGround=outdoor.Ground,PhysicalNight=outdoor.Night};
                }
                demands.Add(a.AhuId,ds);hours.Add(a.AhuId,hs);
            }
            source=S() with {AhuDemands=demands,AhuHours=hours,InitialHumidity=humidity,ExteriorAirflow=exterior};
        }
        if(p.Lighting is {} lights)
        {
            Need(source?.Lighting is null&&model.NativeEn15193Lighting is null&&lights.Count>0&&Exact(lights.Select(l=>l.ZoneId),sys.FrozenLuminaires.Select(l=>l.ZoneId)),"Competing/incomplete lighting source owner");
            var rows=new Dictionary<string,IReadOnlyList<LightingHourInput>>(StringComparer.Ordinal);
            foreach(var l in lights)
            {
                var lamp=sys.FrozenLuminaires.Single(x=>x.ZoneId==l.ZoneId);lamp.Validate();var profile=m.ResolvedModel.OperatingContextByZoneId[l.ZoneId].OperatingProfile;
                Need(Evidence(l.Evidence)&&Fraction(l.ConstantLightFactor)&&Fraction(l.DaylightFactor)&&NN(l.ControlStandbyW)&&NN(l.EmergencyStandbyW)&&Daily(l.EmergencyChargeHours24,Fraction)&&Fraction(l.OperationHeatFraction)&&Fraction(l.StandbyHeatFraction)&&Fraction(l.RadiantFraction),"Invalid lighting passport: "+l.ZoneId);
                var active=profile.LightingRuntimeControl?.Kind==EpbLightingRuntimeControlKind.IlluminanceClosedLoop;
                Need(profile.LightingRuntimeControl is null||profile.LightingRuntimeControl.Kind==EpbLightingRuntimeControlKind.ProfileSchedule||active,"Unsupported lighting control: "+l.ZoneId);
                var desk=environment.Daylight.Any(d=>d.ZoneId==l.ZoneId);var coupled=environment.CoupledLightingIds.Contains(lamp.DeviceId);
                Need(active?desk!=coupled&&l.ConstantLightFactor==1&&l.DaylightFactor==1:!desk&&!coupled,"Task-lux control requires exactly one daylight owner and neutral factors: "+l.ZoneId);
                Need(m.SolarHeightDegrees.Count==init+annual,"Missing daylight classification axis");
                rows.Add(l.ZoneId,weather.Select((w,h)=>{var factor=State(l.ZoneId,h).LightingFactor;Need(Fraction(factor)&&double.IsFinite(m.SolarHeightDegrees[init+h]),"Invalid hourly lighting factor/solar height");var day=m.SolarHeightDegrees[init+h]>0?1d:0d;return new LightingHourInput(l.ZoneId,lamp.DeviceId,l.Evidence+"; "+Profile(l.ZoneId),w.Timestamp.ToUniversalTime(),1,lamp.RatedInputWatts,l.ConstantLightFactor,active?1:factor,day,l.DaylightFactor,1-day,l.ControlStandbyW,l.EmergencyStandbyW,l.EmergencyChargeHours24[Local(l.ZoneId,h)],l.OperationHeatFraction,l.StandbyHeatFraction,l.RadiantFraction);}).ToArray());
            }
            source=S() with {Lighting=new(rows,"MODEL:E5C2 resolved lighting profile with explicit equipment factors")};
        }
        if(p.ComfortZones is {} comfort)
        {
            Need(environment.Comfort.Count==0&&comfort.Count>0&&Exact(ids,comfort.Select(c=>c.ZoneId)),"Competing/incomplete comfort source");
            var hasAir=sys.NativeAhus.Count>0;
            environment=environment with {Comfort=comfort.Select(c=>{Need(Evidence(c.Evidence)&&c.CoolingClothing24 is {Count:24}&&Daily(c.VelocityMS24,NN)&&(hasAir?c.VapourPressurePa24 is null:Daily(c.VapourPressurePa24,NN)),"Invalid comfort schedules or competing humidity source: "+c.ZoneId);return new Env.ComfortZone(c.ZoneId,Enumerable.Range(0,annual).Select(h=>c.CoolingClothing24[Local(c.ZoneId,h)]).ToArray(),Enumerable.Range(0,annual).Select(h=>c.VelocityMS24[Local(c.ZoneId,h)]).ToArray(),c.Evidence,c.VapourPressurePa24 is null?null:Enumerable.Range(0,annual).Select(h=>c.VapourPressurePa24[Local(c.ZoneId,h)]).ToArray(),c.VapourPressurePa24 is null?null:c.Evidence);}).ToArray()};
        }
        if(p.DomesticHotWater is {} hot)
        {
            Need(dhw.Count==0&&(annual is 8760 or 8784)&&hot.Count>0&&hot.SelectMany(d=>d.ZoneIds).Distinct(StringComparer.Ordinal).Count()==hot.Sum(d=>d.ZoneIds.Count),"Competing DHW source, duplicate zone allocation or nonannual calendar");
            var assigned=hot.SelectMany(d=>d.ZoneIds).ToHashSet(StringComparer.Ordinal);
            foreach(var id in ids.Where(id=>!assigned.Contains(id)))
                Need(Required(m.ResolvedModel.OperatingContextByZoneId[id].OperatingProfile.DomesticHotWaterLm2Year,"unassigned zone DHW declaration: "+id)==0,"Unassigned positive DHW profile demand: "+id);
            // D9 accepts repeating 24h volume profiles. Preserve annual litres, not an inferred weekday pattern.
            dhw=hot.Select(d=>{Need(Evidence(d.Evidence)&&d.ZoneIds.Count>0&&d.ZoneIds.All(ids.Contains)&&Daily(d.DailyDrawFractions24,Fraction)&&Math.Abs(d.DailyDrawFractions24.Sum()-1)<1e-10&&double.IsFinite(d.ColdCelsius)&&double.IsFinite(d.TapCelsius)&&d.TapCelsius>=d.ColdCelsius,"Invalid DHW zone allocation/daily shape");double litres=d.ZoneIds.Sum(z=>Required(m.ResolvedModel.OperatingContextByZoneId[z].OperatingProfile.DomesticHotWaterLm2Year,"annual profile DHW litres")*Area(z));return new Hydro.DhwProfile(d.TankId,d.DailyDrawFractions24.Select(f=>f*litres/(annual/24d)).ToArray(),d.ColdCelsius,d.TapCelsius,d.Evidence+"; repeating daily allocation of annual physical profile litres; "+string.Join("; ",d.ZoneIds.Select(Profile)));}).ToArray();
        }
        return new(source,environment,dhw);
    }
}
