using System.Collections.ObjectModel;
using System.Globalization;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Stage H. Zone Manager owns one immutable physical AHU topology and explicit
/// controller passport. This is NOT a substitute for independent hourly states
/// or a CO2 transport model. Never supplies invented hours or national postings.
/// </summary>
public static class En16798Part51NativeAhuAuthoring
{
    public enum DemandMode { SourceVerified, SensorCo2Hysteresis }
    public enum FrostStrategy { SourceVerified, VerifiedBypass }

    public sealed record FrozenAhu(
        En16798Part51SharedAhu.Plant Plant,
        DemandMode Demand,
        double Co2EnablePpm,
        double Co2DisablePpm,
        double DemandOutdoorFraction,
        double FrostInletThresholdC,
        FrostStrategy Frost,
        string ControlEvidence);

    public sealed record ControlHour(string AhuId,string Scenario,int Hour,
        IReadOnlyDictionary<string,double> MeasuredZoneCo2Ppm,
        string SensorEvidence,string ControlEvidence);

    public sealed record ControlResult(string AhuId,string Scenario,int Hour,
        bool DemandActive,double MinimumOutdoorFraction,bool FrostBypassRequired,
        string Status);

    private static void Hold(bool ok,string reason)
    { if(!ok)throw new InvalidOperationException("EN16798-5-1-STAGE-H HOLD: "+reason); }
    private static double Number(string text,string what)
    {
        Hold(double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out var value)&&
             double.IsFinite(value),"invalid numeric "+what);
        return value;
    }
    private static bool Between(double d,double lo,double hi)=>double.IsFinite(d)&&d>=lo&&d<=hi;

    public static void ValidateFrozen(IReadOnlyList<FrozenAhu> roster)
    {
        ArgumentNullException.ThrowIfNull(roster);
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var zoneOwner=new HashSet<string>(StringComparer.Ordinal);
        foreach(var f in roster)
        {
            var p=f.Plant;
            Hold(!string.IsNullOrWhiteSpace(p.AhuId)&&ids.Add(p.AhuId),"duplicate or empty AhuId");
            Hold(!string.IsNullOrWhiteSpace(p.EquipmentSource)&&
                (p.EquipmentSource.StartsWith("MODEL:",StringComparison.Ordinal)||
                 p.EquipmentSource.StartsWith("PRODUCT:",StringComparison.Ordinal)||
                 p.EquipmentSource.StartsWith("MEASURED:",StringComparison.Ordinal)),
                 "unverified physical AHU equipment provenance");
            Hold(p.ZoneIds is { Count: >0 }&&p.ZoneIds.All(z=>!string.IsNullOrWhiteSpace(z)&&zoneOwner.Add(z)),
                "duplicate/empty zone or zone served by multiple AHU plants");
            Hold(Between(p.AirDensityKgM3,0.1,5)&&Between(p.AirSpecificHeatKwhKgK,1e-7,0.005)&&
                 Between(p.EvaporationEnthalpyKwhKg,0.01,5),"physical air properties invalid");
            Hold(Between(p.SupplyFanPressurePa,0,100000)&&Between(p.ExtractFanPressurePa,0,100000)&&
                 Between(p.SupplyFanEfficiency,1e-8,1)&&Between(p.ExtractFanEfficiency,1e-8,1)&&
                 Between(p.SupplyFanHeatToAirFraction,0,1)&&Between(p.MinimumOutdoorAirFraction,0,1),
                 "fan passport and minimum outdoor air fraction invalid");
            Hold(!string.IsNullOrWhiteSpace(f.ControlEvidence)&&
                 (f.ControlEvidence.StartsWith("MODEL:",StringComparison.Ordinal)||
                  f.ControlEvidence.StartsWith("PRODUCT:",StringComparison.Ordinal)||
                  f.ControlEvidence.StartsWith("MEASURED:",StringComparison.Ordinal)),
                 "control passport has no independent source");
            if(p.PredictiveFrost is {} frostModel)
            {
                Hold(p.RecoveryLiquidDrainVerified,"predictive frost requires verified liquid drainage");
                E4E3D3RecoveryFrost.Validate(frostModel);
            }
            if(f.Demand==DemandMode.SensorCo2Hysteresis)
                Hold(Between(f.Co2DisablePpm,300,10000)&&Between(f.Co2EnablePpm,300,10000)&&
                     f.Co2DisablePpm<f.Co2EnablePpm&&
                     Between(f.DemandOutdoorFraction,p.MinimumOutdoorAirFraction,1),
                     "CO2 hysteresis and outdoor-air demand passport invalid");
            if(f.Frost==FrostStrategy.VerifiedBypass)
                Hold(Between(f.FrostInletThresholdC,-80,50),"frost bypass set point invalid");
        }
    }

    /// <summary>
    /// Explicit pipe-separated Zone Manager physical authoring; one row per AHU.
    /// AhuId|EquipmentSource|ZoneIds(comma)|rho|cp_kWh_kgK|hevap_kWh_kg|
    /// SupplyDeltaP_Pa|ExtractDeltaP_Pa|SupplyEta|ExtractEta|SupplyHeatFraction|
    /// MinimumOutdoorFraction|VerifiedMixingPlenum(true/false)|
    /// SOURCE_VERIFIED/CO2_HYSTERESIS|Co2EnablePpm|Co2DisablePpm|
    /// HighDemandOutdoorFraction|FrostInletThresholdC|SOURCE_VERIFIED/VERIFIED_BYPASS|ControlEvidence
    /// Legacy 20 fields are unchanged. Optional field 21 is verified recovery drain
    /// (true/false). Fields 22–26, if present, are degradation [1/kg], trigger [kg],
    /// ice limit [kg], electric defrost [kW], and independent equipment evidence.
    /// No frost coefficients are inferred from recovery efficiency.
    /// </summary>
    public static IReadOnlyList<FrozenAhu> ParseZoneManager(string? text)
    {
        if(string.IsNullOrWhiteSpace(text))return Array.Empty<FrozenAhu>();
        var list=new List<FrozenAhu>();
        foreach(var line in text.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            var a=line.Split('|',StringSplitOptions.TrimEntries);
            Hold(a.Length is 20 or 21 or 26,"AHU inventory requires 20 legacy fields, 21 with drainage, or 26 with predictive frost");
            Hold(bool.TryParse(a[12],out var plenum),"verified return-plenum flag must be true/false");
            var zones=a[2].Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            var p=new En16798Part51SharedAhu.Plant(a[0],a[1],zones,
                Number(a[3],"air density"),Number(a[4],"air cp"),Number(a[5],"evap enthalpy"),
                Number(a[6],"supply pressure"),Number(a[7],"extract pressure"),
                Number(a[8],"supply efficiency"),Number(a[9],"extract efficiency"),
                Number(a[10],"fan heat fraction"),Number(a[11],"minimum outdoor fraction"),plenum);
            if(a.Length>=21)
            {
                Hold(bool.TryParse(a[20],out var drain),"verified recovery drainage must be true/false");
                p=p with {RecoveryLiquidDrainVerified=drain};
            }
            if(a.Length==26)
                p=p with {PredictiveFrost=new E4E3D3RecoveryFrost.Model(
                    Number(a[21],"frost degradation per kg"),Number(a[22],"defrost trigger kg"),
                    Number(a[23],"maximum ice kg"),Number(a[24],"electric defrost kW"),a[25])};
            var demand=a[13] switch
            {
                "SOURCE_VERIFIED"=>DemandMode.SourceVerified,
                "CO2_HYSTERESIS"=>DemandMode.SensorCo2Hysteresis,
                _=>throw new InvalidOperationException("EN16798-5-1-STAGE-H HOLD: unsupported demand controller")
            };
            var frost=a[18] switch
            {
                "SOURCE_VERIFIED"=>FrostStrategy.SourceVerified,
                "VERIFIED_BYPASS"=>FrostStrategy.VerifiedBypass,
                _=>throw new InvalidOperationException("EN16798-5-1-STAGE-H HOLD: unsupported frost controller")
            };
            list.Add(new FrozenAhu(p,demand,Number(a[14],"CO2 enable"),
                Number(a[15],"CO2 disable"),Number(a[16],"outdoor demand fraction"),
                Number(a[17],"frost inlet set point"),frost,a[19]));
        }
        ValidateFrozen(list);
        return new ReadOnlyCollection<FrozenAhu>(list);
    }

    /// <summary>
    /// Audit control commands vs physically executed hourly plant receipts.
    /// CO2 is an independent sensor/transport output, NEVER reconstructed from
    /// occupancy or a static design target. State is continuous through each year.
    /// A demand fraction is a minimum, not a forced fan flow.
    /// </summary>
    public static IReadOnlyList<ControlResult> VerifyYear(FrozenAhu frozen,
        IReadOnlyList<En16798Part51SharedAhu.PlantHour> executedHours,
        IReadOnlyList<ControlHour>? controls)
    {
        ValidateFrozen(new[]{frozen});
        ArgumentNullException.ThrowIfNull(executedHours);
        Hold(executedHours.Count is 8760 or 8784,"incomplete AHU source year");
        if(frozen.Demand==DemandMode.SensorCo2Hysteresis)
            Hold(controls is not null&&controls.Count==executedHours.Count,
                "CO2 control requires independent complete hourly sensor series");
        if(controls is not null)Hold(controls.Count==executedHours.Count,"control evidence calendar mismatch");
        var output=new List<ControlResult>(executedHours.Count);
        var demandActive=false;
        string? scenario=null;
        for(var i=0;i<executedHours.Count;i++)
        {
            var ph=executedHours[i] ?? throw new InvalidOperationException("EN16798-5-1-STAGE-H HOLD: null physical plant hour");
            Hold(ph.Hour==i&&ph.AhuId==frozen.Plant.AhuId&&
                 ph.EquipmentSource==frozen.Plant.EquipmentSource&&ph.Scenario is "SITE" or "REFERENCE",
                 "plant hour source identity/calendar mismatch");
            Hold(ph.ControlSource==frozen.ControlEvidence,
                 "actual control source differs from frozen Zone Manager controller");
            if(scenario==null)scenario=ph.Scenario;
            Hold(scenario==ph.Scenario,"SITE and REFERENCE mixed");
            if(controls is not null)
            {
                var h=controls[i] ?? throw new InvalidOperationException("EN16798-5-1-STAGE-H HOLD: null control hour");
                Hold(h.Hour==i&&h.Scenario==scenario&&h.AhuId==ph.AhuId&&
                     !string.IsNullOrWhiteSpace(h.ControlEvidence)&&
                     h.ControlEvidence==ph.ControlSource,"control hour not independently sourced or bound");
            }
            if(frozen.Demand==DemandMode.SensorCo2Hysteresis)
            {
                var h=controls![i];
                var co2=h.MeasuredZoneCo2Ppm ?? throw new InvalidOperationException("EN16798-5-1-STAGE-H HOLD: missing CO2 sensor vector");
                Hold(
                     co2.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(frozen.Plant.ZoneIds)&&
                     !string.IsNullOrWhiteSpace(h.SensorEvidence)&&
                     (h.SensorEvidence.StartsWith("MEASURED:",StringComparison.Ordinal)||
                      h.SensorEvidence.StartsWith("MODEL:CO2_TRANSPORT:",StringComparison.Ordinal))&&
                     co2.Values.All(x=>Between(x,0,10000)),
                     "CO2 sensor/transport data incomplete or unverified");
                if(co2.Values.Any(x=>x>=frozen.Co2EnablePpm))demandActive=true;
                else if(co2.Values.All(x=>x<=frozen.Co2DisablePpm))demandActive=false;
            }
            var min=frozen.Demand==DemandMode.SensorCo2Hysteresis&&demandActive
                ? frozen.DemandOutdoorFraction : frozen.Plant.MinimumOutdoorAirFraction;
            var q=ph.OutdoorIntakeM3H+ph.RecirculationM3H;
            Hold(double.IsFinite(q)&&q>0&&double.IsFinite(ph.OutdoorIntakeM3H)&&
                 ph.OutdoorIntakeM3H>=0&&ph.OutdoorIntakeM3H/q+1e-9>=min,
                 "actual outdoor-air intake below verified controller demand");
            var bypass=frozen.Frost==FrostStrategy.VerifiedBypass&&
                ph.VerifiedFrostInletC<frozen.FrostInletThresholdC;
            Hold(frozen.Frost!=FrostStrategy.VerifiedBypass||
                 double.IsFinite(ph.VerifiedFrostInletC),"frost sensor invalid");
            Hold(!bypass||ph.RecoveryControl==En16798Part51SharedAhu.HeatRecoveryControl.Bypassed,
                 "frost-protection bypass not executed");
            output.Add(new ControlResult(ph.AhuId,ph.Scenario,i,demandActive,min,bypass,
                "CONTROL_VERIFIED:READ_ONLY:H5057_H5050_HOLD"));
        }
        return output;
    }
}
