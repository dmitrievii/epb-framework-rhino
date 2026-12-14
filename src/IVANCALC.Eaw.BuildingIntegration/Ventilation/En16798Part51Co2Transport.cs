using System.Collections.ObjectModel;
using System.Globalization;
using G = IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using H = IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using V = IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Stage I: physically conservative well-mixed zonal CO2 transport and a causal
/// AHU demand/receipt loop. A complete hour is executed from the *actual*
/// EN16798-7 flow and Stage G AHU receipt. The demand for hour h uses the
/// calculated zone concentrations at the end of hour h-1 (no future leakage).
/// The controller verifies physical execution; it does not fabricate fan
/// curves, multi-zone pressure paths, ISO52016 temperatures, or H5050 postings.
/// Concentrations are dry-air molar ppm; source rates are kg CO2 / h.
/// The transfer time-step is solved analytically for constant hourly flows.
/// This implementation is a physical transport method, NOT a claimed formula
/// from EN 16798-5-1 or a substitute for a calibrated occupancy CO2 source.
/// </summary>
public static class En16798Part51Co2Transport
{
    public const double DryAirMolarMassKgMol = 0.0289652;
    public const double Co2MolarMassKgMol = 0.0440095;
    public const double PpmPerMassFraction = 1_000_000d * DryAirMolarMassKgMol / Co2MolarMassKgMol;
    private static void Hold(bool condition, string why)
    { if(!condition) throw new InvalidOperationException("EN16798-5-1-STAGE-I HOLD: " + why); }
    private static double Nonnegative(double value,string why)
    { Hold(double.IsFinite(value)&&value>=0,why);return value; }
    private static double Positive(double value,string why)
    { Hold(double.IsFinite(value)&&value>0,why);return value; }
    private static bool Close(double actual,double expected,double tolerance=1e-7) =>
        double.IsFinite(actual)&&Math.Abs(actual-expected)<=tolerance*Math.Max(1d,Math.Max(Math.Abs(actual),Math.Abs(expected)));

    public sealed record ZonePassport(string ZoneId, double VolumeM3, double DryAirDensityKgM3,
        double InitialCo2Ppm, string IndependentSource);
    public sealed record ZoneCo2Source(string ZoneId, double Co2KgPerHour, string IndependentSource);
    /// <summary>Physically sourced internal air link, directed from FromZone to ToZone.</summary>
    public sealed record InterzoneTransfer(string Id,string FromZone,string ToZone,double DryAirKgPerHour,string IndependentSource);
    /// <summary>Additional hourly CO2 boundary from a source-backed zone model.
    /// Actual AHU and EN16798-7 hours are resolved separately from standard Calculate.
    /// Neither outdoor air nor CO2 generation is inferred from a required n_vent.</summary>
    public sealed record HourCo2Boundary(string Scenario,int Hour,
        IReadOnlyList<ZoneCo2Source> Co2Generation,
        IReadOnlyList<InterzoneTransfer> InterzoneAir,
        double OutdoorCo2Ppm,string IndependentSource);
    public sealed record HourInput(G.PlantHour PhysicalPlantHour,
        IReadOnlyList<G.ZoneHour> ExecutedZoneHours,
        IReadOnlyList<ZoneCo2Source> Co2Generation,
        IReadOnlyList<InterzoneTransfer> InterzoneAir,
        double OutdoorCo2Ppm,double DurationHours,string IndependentSource,
        En16798Part51AirNetwork.Result? PhysicalNetwork=null);
    public sealed record ZoneResult(string ZoneId,int Hour,double StartPpm,double EndPpm,
        double GenerationCo2Kg,double IncomingCo2Kg,double OutgoingCo2Kg,
        double StoredCo2DeltaKg,double ResidualKg);
    public sealed record HourResult(string AhuId,string Scenario,int Hour,bool HighCo2Demand,
        double MinimumOutdoorFraction,double ActualOutdoorFraction,
        double SupplyCo2Ppm,double ReturnCo2Ppm,G.Receipt PhysicalAhu,
        IReadOnlyList<ZoneResult> Zones,string Status);
    public sealed record YearResult(string AhuId,string Scenario,int Hours,
        IReadOnlyList<HourResult> Hourly,IReadOnlyDictionary<string,double> FinalCo2Ppm,
        double TotalCo2GeneratedKg,double MaximumCo2ConservationResidualKg,
        double PhysicalFanElectricKwh,string Status);

    /// <summary>Zone Manager static authoring: ZoneId|VolumeM3|DryAirDensityKgM3|
    /// InitialCo2Ppm|MODEL:PhysicalSource; ... . No invented defaults.</summary>
    public static IReadOnlyList<ZonePassport> ParseZoneManagerZones(string? inventory)
    {
        if(string.IsNullOrWhiteSpace(inventory))return Array.Empty<ZonePassport>();
        var result=new List<ZonePassport>();var ids=new HashSet<string>(StringComparer.Ordinal);
        double Read(string x,string description)
        {
            Hold(double.TryParse(x,NumberStyles.Float,CultureInfo.InvariantCulture,out var value)&&
                 double.IsFinite(value),"invalid zone passport "+description);
            return value;
        }
        foreach(var row in inventory.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            var a=row.Split('|',StringSplitOptions.TrimEntries);
            Hold(a.Length==5&&a[0].Length>0&&ids.Add(a[0]),"invalid/duplicate CO2 zone passport");
            var p=new ZonePassport(a[0],Read(a[1],"volume"),Read(a[2],"density"),
                Read(a[3],"initial CO2"),a[4]);
            Positive(p.VolumeM3,"volume must be positive");
            Positive(p.DryAirDensityKgM3,"density must be positive");
            Hold(p.InitialCo2Ppm>=0&&p.InitialCo2Ppm<=1_000_000&&
                 (p.IndependentSource.StartsWith("MODEL:",StringComparison.Ordinal)||
                  p.IndependentSource.StartsWith("MEASURED:",StringComparison.Ordinal)),
                  "unverified volume/density/CO2 baseline");
            result.Add(p);
        }
        return new ReadOnlyCollection<ZonePassport>(result);
    }

    /// <summary>One native hour, with positive source flow, no speculative fan or moisture operation.</summary>
    public static HourResult Step(H.FrozenAhu frozen,IReadOnlyList<ZonePassport> passports,
        IReadOnlyDictionary<string,double> previousPpm,bool priorHighDemand,HourInput source)
    {
        ArgumentNullException.ThrowIfNull(frozen);ArgumentNullException.ThrowIfNull(passports);
        ArgumentNullException.ThrowIfNull(previousPpm);ArgumentNullException.ThrowIfNull(source);
        var plant=frozen.Plant;
        Hold(passports.Count==plant.ZoneIds.Count && passports.Select(z=>z.ZoneId)
            .ToHashSet(StringComparer.Ordinal).SetEquals(plant.ZoneIds) &&
            passports.Select(z=>z.ZoneId).Distinct(StringComparer.Ordinal).Count()==passports.Count,
            "missing/duplicate zone volume or unknown zone");
        foreach(var z in passports)
        {
            Positive(z.VolumeM3,"zone volume must be independently sourced");
            Hold(Close(z.DryAirDensityKgM3,plant.AirDensityKgM3,1e-6),
                "variable zone density requires separate mass-conserving transport method");
            Hold(!string.IsNullOrWhiteSpace(z.IndependentSource)&&
                 (z.IndependentSource.StartsWith("MODEL:",StringComparison.Ordinal)||
                  z.IndependentSource.StartsWith("MEASURED:",StringComparison.Ordinal)),
                "zone air-mass evidence missing");
        }
        Hold(previousPpm.Count==passports.Count&&
             previousPpm.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(plant.ZoneIds)&&
             previousPpm.Values.All(v=>double.IsFinite(v)&&v>=0&&v<=1_000_000),
             "initial/current CO2 state missing or invalid");
        Hold(!string.IsNullOrWhiteSpace(source.IndependentSource)&&
             source.IndependentSource.StartsWith("MODEL:",StringComparison.Ordinal),
             "independent physical hour source missing");
        var hours=Positive(source.DurationHours,"hour duration");
        Hold(hours<=24,"hour duration outside accepted physics boundary");
        var outdoor=Nonnegative(source.OutdoorCo2Ppm,"outside CO2");
        Hold(outdoor<=1_000_000,"unphysical outside CO2");
        var h=source.PhysicalPlantHour ?? throw new InvalidOperationException("EN16798-5-1-STAGE-I HOLD: missing plant hour");
        Hold(h is not null&&h.AhuId==plant.AhuId&&h.EquipmentSource==plant.EquipmentSource&&
             h.ControlSource==frozen.ControlEvidence,
             "physical AHU or frozen controller identity differs");
        var high=priorHighDemand;
        if(frozen.Demand==H.DemandMode.SensorCo2Hysteresis)
        {
            if(previousPpm.Values.Any(v=>v>=frozen.Co2EnablePpm))high=true;
            else if(previousPpm.Values.All(v=>v<=frozen.Co2DisablePpm))high=false;
        }
        else high=false;
        var commanded=frozen.Demand==H.DemandMode.SensorCo2Hysteresis && high
            ? frozen.DemandOutdoorFraction : plant.MinimumOutdoorAirFraction;
        // Evaluating Stage G verifies original fan/coil/heat-recovery energy and
        // zone receipt/plant source identity WITHOUT generating H5050 electricity.
        var receipt=G.Evaluate(plant,h!,source.ExecutedZoneHours,hours,source.PhysicalNetwork);
        Hold(receipt.OutdoorFraction+1e-9>=commanded,
             "native AHU did not execute CO2 controller required outdoor fraction");
        if(frozen.Frost==H.FrostStrategy.VerifiedBypass)
        {
            Hold(double.IsFinite(h!.VerifiedFrostInletC),"frost sensor unavailable");
            Hold(h!.VerifiedFrostInletC>=frozen.FrostInletThresholdC ||
                h!.RecoveryControl==G.HeatRecoveryControl.Bypassed,
                "required frost bypass not physically executed");
        }
        Hold(source.Co2Generation.Count==passports.Count&&
             source.Co2Generation.Select(x=>x.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(plant.ZoneIds)&&
             source.Co2Generation.Select(x=>x.ZoneId).Distinct(StringComparer.Ordinal).Count()==passports.Count,
             "complete independent zone CO2 generation required");
        foreach(var e in source.Co2Generation)
        {
            Nonnegative(e.Co2KgPerHour,"zone CO2 generation");
            Hold(!string.IsNullOrWhiteSpace(e.IndependentSource)&&
                (e.IndependentSource.StartsWith("MODEL:",StringComparison.Ordinal)||
                 e.IndependentSource.StartsWith("MEASURED:",StringComparison.Ordinal)),
                "no source evidence for CO2 release");
        }
        var flowByZone=source.ExecutedZoneHours.ToDictionary(x=>x.ZoneId,StringComparer.Ordinal);
        var rho=plant.AirDensityKgM3;
        var totalExtract=0d;var totalReturnCo2=0d;
        foreach(var zone in plant.ZoneIds)
        {
            var flow=flowByZone[zone].Boundary.Airflow;
            var m=flow.Receipts.Where(x=>x.Category==V.PathCategory.MechanicalExtract)
                .Sum(x=>Math.Max(0d,-x.SignedMassKgH));
            totalExtract+=m;totalReturnCo2+=m*previousPpm[zone];
        }
        Hold(totalExtract>0&&Close(totalExtract,receipt.PlantExtractM3H*rho),
             "return-air CO2 mixing cannot use a different mass balance");
        var returnPpm=totalReturnCo2/totalExtract;
        var inletPpm=(receipt.OutdoorIntakeM3H*outdoor+receipt.RecirculationM3H*returnPpm)
            /receipt.PlantSupplyM3H;
        var results=TransportZones(passports,previousPpm,flowByZone,source.InterzoneAir,source.Co2Generation,outdoor,inletPpm,hours,h!.Hour);
        return new HourResult(plant.AhuId,h!.Scenario,h!.Hour,high,commanded,
            receipt.OutdoorFraction,inletPpm,returnPpm,receipt,new ReadOnlyCollection<ZoneResult>(results),
            "PHYSICAL_CO2_CONSERVED; AHU_EXECUTED_FROM_SOURCE; H5057_H5050_READ_ONLY_HOLD");
    }

    // Same conservative zone transport is used when the plant is off. No G mixing
    // calculation is performed at zero mass flow.
    internal static IReadOnlyList<ZoneResult> TransportOff(IReadOnlyList<ZonePassport> passports,
        IReadOnlyDictionary<string,double> previousPpm,IReadOnlyList<G.ZoneHour> zones,
        IReadOnlyList<ZoneCo2Source> generation,double outdoor,double hours,int hour)
    {
        Hold(zones.All(z=>z.Boundary.Airflow.Receipts.Where(r=>r.Category is V.PathCategory.MechanicalSupply or V.PathCategory.MechanicalExtract).All(r=>r.SignedMassKgH==0)),"off AHU has mechanical flow");
        return TransportZones(passports,previousPpm,zones.ToDictionary(x=>x.ZoneId,StringComparer.Ordinal),Array.Empty<InterzoneTransfer>(),generation,outdoor,outdoor,hours,hour);
    }
    private static List<ZoneResult> TransportZones(IReadOnlyList<ZonePassport> passports,IReadOnlyDictionary<string,double> previousPpm,
        IReadOnlyDictionary<string,G.ZoneHour> flowByZone,IReadOnlyList<InterzoneTransfer> transfersInput,
        IReadOnlyList<ZoneCo2Source> generationInput,double outdoor,double inletPpm,double hours,int hour)
    {
        var transfers=transfersInput ?? throw new InvalidOperationException("EN16798-5-1-STAGE-I HOLD: interzone transfer inventory missing");
        var transferIds=new HashSet<string>(StringComparer.Ordinal);
        var incoming=new Dictionary<string,double>(StringComparer.Ordinal);
        var outgoing=new Dictionary<string,double>(StringComparer.Ordinal);
        var transported=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var edge in transfers)
        {
            Hold(transferIds.Add(edge.Id)&&!string.IsNullOrWhiteSpace(edge.Id)&&
                 edge.FromZone!=edge.ToZone&&previousPpm.ContainsKey(edge.FromZone)&&
                 previousPpm.ContainsKey(edge.ToZone)&&
                 !string.IsNullOrWhiteSpace(edge.IndependentSource)&&
                 (edge.IndependentSource.StartsWith("MODEL:PRESSURE_NETWORK:",StringComparison.Ordinal)||
                  edge.IndependentSource.StartsWith("MEASURED:",StringComparison.Ordinal)),
                "interzone airflow missing independent pressure-network identity");
            var mass=Nonnegative(edge.DryAirKgPerHour,"interzone air mass");
            incoming[edge.ToZone]=incoming.GetValueOrDefault(edge.ToZone)+mass;
            outgoing[edge.FromZone]=outgoing.GetValueOrDefault(edge.FromZone)+mass;
            transported[edge.ToZone]=transported.GetValueOrDefault(edge.ToZone)+mass*previousPpm[edge.FromZone];
        }
        var generation=generationInput.ToDictionary(x=>x.ZoneId,x=>x.Co2KgPerHour,StringComparer.Ordinal);
        var results=new List<ZoneResult>();
        foreach(var zone in passports)
        {
            var air=flowByZone[zone.ZoneId].Boundary.Airflow;
            var mech=air.Receipts.Where(x=>x.Category==V.PathCategory.MechanicalSupply)
                .Sum(x=>Math.Max(0,x.SignedMassKgH));
            var uncontrolled=air.Receipts.Where(x=>x.Category!=V.PathCategory.MechanicalSupply &&
                x.Category!=V.PathCategory.MechanicalExtract)
                .Sum(x=>Math.Max(0,x.SignedMassKgH));
            var massIn=air.Receipts.Sum(x=>Math.Max(0,x.SignedMassKgH))+incoming.GetValueOrDefault(zone.ZoneId);
            var massOut=air.Receipts.Sum(x=>Math.Max(0,-x.SignedMassKgH))+outgoing.GetValueOrDefault(zone.ZoneId);
            Hold(Close(massIn,massOut,1e-6),
                "unbalanced interzone/EN16798-7 dry-air network: "+zone.ZoneId);
            var airMass=zone.VolumeM3*zone.DryAirDensityKgM3;
            var inputPpmMassPerHour=mech*inletPpm+uncontrolled*outdoor+
                transported.GetValueOrDefault(zone.ZoneId);
            var sourcePpmMassPerHour=generation[zone.ZoneId]*PpmPerMassFraction;
            var forcing=inputPpmMassPerHour+sourcePpmMassPerHour;
            var old=previousPpm[zone.ZoneId];
            double next,integral;
            if(massOut>1e-12)
            {
                var rate=massOut/airMass;
                var x=rate*hours;
                // Avoid catastrophic cancellation when the hourly ventilation
                // rate is very small; phi and psi are entire functions at x=0.
                var phi=x<1e-4
                    ? 1-x/2+x*x/6-x*x*x/24+x*x*x*x/120
                    : (1-Math.Exp(-x))/x;
                var psi=x<1e-4
                    ? 0.5-x/6+x*x/24-x*x*x/120+x*x*x*x/720
                    : (1-phi)/x;
                var slope=(forcing-massOut*old)/airMass;
                next=old+slope*hours*phi;
                integral=old*hours+slope*hours*hours*psi;
            }
            else
            {
                var slope=forcing/airMass;
                next=old+slope*hours;
                integral=old*hours+0.5*slope*hours*hours;
            }
            Hold(double.IsFinite(next)&&next>=0&&next<=1_000_000,"CO2 transport became nonphysical");
            var sourceKg=generation[zone.ZoneId]*hours;
            var incomingKg=inputPpmMassPerHour*hours/PpmPerMassFraction;
            var outgoingKg=massOut*integral/PpmPerMassFraction;
            var deltaKg=airMass*(next-old)/PpmPerMassFraction;
            var residual=deltaKg-(sourceKg+incomingKg-outgoingKg);
            Hold(Math.Abs(residual)<=1e-9*Math.Max(1d,Math.Abs(sourceKg)+Math.Abs(incomingKg)+Math.Abs(outgoingKg)),
                 "CO2 mass conservation failed");
            results.Add(new ZoneResult(zone.ZoneId,hour,old,next,sourceKg,incomingKg,
                outgoingKg,deltaKg,residual));
        }
        return results;
    }
    public sealed record NativeControlCommand(string AhuId,string Scenario,int Hour,
        bool HighCo2Demand,double MinimumOutdoorFraction,
        IReadOnlyDictionary<string,double> PreviousZoneCo2Ppm,string ControlEvidence);

    /// <summary>
    /// Hour-by-hour callback integration: controller issues a command before the
    /// physically executed network/AHU hour is requested. Implementations MUST
    /// solve the physical EN16798-7/AHU plant states from source-backed passports,
    /// not echo copied receipts. The runtime checks their physical execution.
    /// This is a connector contract, not a substitute for the native executor.
    /// </summary>
    public static YearResult DispatchYear(H.FrozenAhu frozen,IReadOnlyList<ZonePassport> passports,
        string scenario,int hours,Func<NativeControlCommand,HourInput> nativeExecute)
    {
        H.ValidateFrozen(new[]{frozen});
        ArgumentNullException.ThrowIfNull(nativeExecute);
        Hold(scenario is "SITE" or "REFERENCE"&&hours is 8760 or 8784,
            "invalid independent native dispatch scenario/calendar");
        var ppm=passports.ToDictionary(z=>z.ZoneId,z=>Nonnegative(z.InitialCo2Ppm,"initial CO2"),StringComparer.Ordinal);
        var results=new List<HourResult>(hours);
        var high=false;double totalG=0,maxResidual=0,fan=0;
        for(int i=0;i<hours;i++)
        {
            if(frozen.Demand==H.DemandMode.SensorCo2Hysteresis)
            {
                if(ppm.Values.Any(v=>v>=frozen.Co2EnablePpm))high=true;
                else if(ppm.Values.All(v=>v<=frozen.Co2DisablePpm))high=false;
            }
            else high=false;
            var min=high?frozen.DemandOutdoorFraction:frozen.Plant.MinimumOutdoorAirFraction;
            var command=new NativeControlCommand(frozen.Plant.AhuId,scenario,i,high,min,
                new ReadOnlyDictionary<string,double>(new Dictionary<string,double>(ppm,StringComparer.Ordinal)),
                frozen.ControlEvidence);
            var frame=nativeExecute(command);
            Hold(frame is not null&&frame.PhysicalPlantHour is not null&&
                 frame.PhysicalPlantHour.Hour==i&&frame.PhysicalPlantHour.Scenario==scenario,
                "native source did not execute requested hour/scenario");
            var receipt=Step(frozen,passports,ppm,high,frame!);
            Hold(receipt.HighCo2Demand==high&&Close(receipt.MinimumOutdoorFraction,min),
                 "controller/source feedback not causally consistent");
            foreach(var z in receipt.Zones)
            {
                ppm[z.ZoneId]=z.EndPpm;
                totalG+=z.GenerationCo2Kg;
                maxResidual=Math.Max(maxResidual,Math.Abs(z.ResidualKg));
            }
            fan+=receipt.PhysicalAhu.TotalFanElectricKwh;
            results.Add(receipt);
        }
        return new YearResult(frozen.Plant.AhuId,scenario,hours,
            new ReadOnlyCollection<HourResult>(results),new ReadOnlyDictionary<string,double>(ppm),
            totalG,maxResidual,fan,
            "CAUSAL_CO2_CONTROL_AND_PHYSICAL_AHU_RECEIPTS_VERIFIED; " +
            "HOLD: pressure-network source callback, full ISO52016 iteration and native H5057/H5050 ownership");
    }

    /// <summary>Continuous 8760/8784-hour independent SITE or REFERENCE year.
    /// The source must supply actual executed EN16798-7 / Stage G receipts;
    /// no monthly-to-hourly synthesis or implicit fan-speed assumptions.</summary>
    public static YearResult RunYear(H.FrozenAhu frozen,IReadOnlyList<ZonePassport> passports,
        IReadOnlyList<HourInput> sourceHours)
    {
        H.ValidateFrozen(new[]{frozen});
        ArgumentNullException.ThrowIfNull(sourceHours);
        Hold(sourceHours.Count is 8760 or 8784,"annual CO2/AHU source hours incomplete");
        Hold(passports.Count==frozen.Plant.ZoneIds.Count,"zone passport cardinality differs");
        var ppm=passports.ToDictionary(z=>z.ZoneId,z=>Nonnegative(z.InitialCo2Ppm,"initial CO2"),StringComparer.Ordinal);
        var result=new List<HourResult>(sourceHours.Count);
        var high=false;string? scenario=null;
        double totalG=0,maxResidual=0,fan=0;
        for(int i=0;i<sourceHours.Count;i++)
        {
            var input=sourceHours[i] ?? throw new InvalidOperationException("EN16798-5-1-STAGE-I HOLD: missing hour");
            Hold(input.PhysicalPlantHour is not null&&
                 input.PhysicalPlantHour.Hour==i&& (input.PhysicalPlantHour.Scenario is "SITE" or "REFERENCE"),
                "physical calendar or scenario invalid");
            scenario ??=input.PhysicalPlantHour!.Scenario;
            Hold(scenario==input.PhysicalPlantHour!.Scenario,"SITE/REFERENCE sources mixed");
            var hour=Step(frozen,passports,ppm,high,input);
            high=hour.HighCo2Demand;
            fan+=hour.PhysicalAhu.TotalFanElectricKwh;
            foreach(var z in hour.Zones)
            {
                ppm[z.ZoneId]=z.EndPpm;
                totalG+=z.GenerationCo2Kg;
                maxResidual=Math.Max(maxResidual,Math.Abs(z.ResidualKg));
            }
            result.Add(hour);
        }
        return new YearResult(frozen.Plant.AhuId,scenario!,sourceHours.Count,
            new ReadOnlyCollection<HourResult>(result),
            new ReadOnlyDictionary<string,double>(ppm),totalG,maxResidual,fan,
            "CO2_TRANSPORT_AND_AHU_EXECUTION_VERIFIED; " +
            "HOLD: native fan-curve actuation, thermal/CO2 iterative co-simulation and " +
            "full H5057/H5050 original device postings not closed");
    }
}
