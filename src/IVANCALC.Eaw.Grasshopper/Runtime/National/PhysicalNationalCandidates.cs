using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.BuildingIntegration;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>WP21-R2D: convert independent accepted Stage-C physical device-hours
/// into candidate source components of the ORIGINAL H5056/H5050 materializer.
/// This does not create a carrier ledger, or certify the national result.
/// Each candidate is accepted only after the existing native H5056 sources
/// and the original post-commit H5050 readback independently agree.</summary>
public static class PhysicalNationalCandidates
{
    public sealed record Prepared(
        IReadOnlyList<H5050NativeHeatPumpCandidate> HeatPumps,
        IReadOnlyList<H5050NativeBoilerCandidate> Boilers,
        IReadOnlyList<H5050NativeAcceptedHydronicPumpCandidate> Pumps,
        IReadOnlyList<string> Holds,string PhysicalSha256,int AnnualHours,
        IReadOnlyList<string> ExpectedGeneratorIds,IReadOnlyList<string> ExpectedPumpIds);

    private static InvalidOperationException Hold(string code)=>new("WP21-R2D-SOURCE-HOLD:"+code);
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static MonthlyValues<EnergyKWh> Month(double[] input,int[] monthIndex)
    {
        if(input.Length!=monthIndex.Length||monthIndex.Length is not (8760 or 8784))throw Hold("MONTH_AXIS_LENGTH");
        var result=new double[12];
        for(int h=0;h<input.Length;h++)
        {
            if(monthIndex[h] is <1 or >12 || !double.IsFinite(input[h]) || input[h]<0)
                throw Hold("INVALID_SOURCE_HOUR_OR_MONTH");
            result[monthIndex[h]-1]+=input[h];
        }
        return new(result);
    }
    public sealed record LightingPreparation(
        IReadOnlyList<H5050NativeAcceptedLuminaireCandidate> Candidates,
        IReadOnlyList<string> Holds,string PhysicalLightingSha256);

    public static LightingPreparation FromAcceptedLighting(
        EawIso52016HourlyMaterialization materialization,
        IReadOnlyList<IReadOnlyDictionary<string,EawIso52016GlobalNativeControls.LightingHour>>? accepted,
        IReadOnlyList<EawLuminaireBinding> frozen)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(frozen);
        if(accepted is null)
            return new(Array.Empty<H5050NativeAcceptedLuminaireCandidate>(),
                new[]{"LIGHTING:NO_ACCEPTED_NATIVE_CONTROL_HOURS"},string.Empty);
        var first=materialization.InputsByZoneId.Values.First();
        int start=first.InitializationHours,n=first.AnnualHours;
        var months=first.Boundary.MonthIndexOneBased;
        if(n is not (8760 or 8784) || months is null||months.Count!=start+n||
           accepted.Count!=start+n ||
           materialization.InputsByZoneId.Values.Any(x=>x.InitializationHours!=start||
                x.AnnualHours!=n||!x.Boundary.MonthIndexOneBased!.SequenceEqual(months)))
            throw Hold("LIGHTING_DIFFERENT_YEAR_OR_CALENDAR");
        var claimed=new HashSet<string>(StringComparer.Ordinal);
        var names=accepted.SelectMany(x=>x.Keys).ToHashSet(StringComparer.Ordinal);
        foreach(var f in frozen)f.Validate();
        if(frozen.Select(f=>f.ZoneId).Distinct(StringComparer.Ordinal).Count()!=frozen.Count ||
           frozen.Select(f=>f.DeviceId).Distinct(StringComparer.Ordinal).Count()!=frozen.Count)
            throw Hold("LIGHTING_DUPLICATE_FROZEN_LUMINAIRE_ID");
        var candidates=new List<H5050NativeAcceptedLuminaireCandidate>();
        var holds=new List<string>();
        var proof=new StringBuilder("WP21-R2D-LUX-V1\n");
        foreach(var zone in names.OrderBy(x=>x,StringComparer.Ordinal))
        {
            var binding=frozen.SingleOrDefault(f=>f.ZoneId==zone);
            if(binding is null)
            {
                holds.Add("LIGHTING:NO_FROZEN_SINGLE_LUMINAIRE:"+zone);
                continue;
            }
            if(!claimed.Add(binding.DeviceId))throw Hold("LIGHTING_SHARED_LUMINAIRE_OWNER");
            var energies=new double[n];
            for(int h=0;h<accepted.Count;h++)
            {
                if(!accepted[h].TryGetValue(zone,out var hour) ||
                   !Near(hour.EffectiveRatedInputWatts,binding.RatedInputWatts)||
                   !double.IsFinite(hour.ElectricPowerFraction)||
                   hour.ElectricPowerFraction<0||hour.ElectricPowerFraction>1)
                    throw Hold("LIGHTING_DEVICE_POWER_OR_HOUR_MISMATCH:"+zone+":"+h);
                if(h>=start)
                {
                    var dt=first.Boundary.DurationSeconds[h];
                    if(!double.IsFinite(dt)||dt<=0)throw Hold("LIGHTING_DURATION_INVALID");
                    energies[h-start]=hour.EffectiveRatedInputWatts*hour.ElectricPowerFraction*
                        dt/3_600_000d;
                    proof.Append(zone).Append('|').Append(binding.DeviceId).Append('|').Append(h)
                         .Append('|').Append(energies[h-start].ToString("R",CultureInfo.InvariantCulture)).Append('\n');
                }
            }
            candidates.Add(new(H5050ScenarioKind.RealSiteClimate,zone,binding.DeviceId,
                binding.H5059SegmentSourceId,binding.RatedInputWatts,
                binding.ExclusiveDeviceEvidence,Month(energies,months.Skip(start).ToArray()),
                string.Empty));
        }
        foreach(var b in frozen)
            if(!names.Contains(b.ZoneId))throw Hold("LIGHTING_FROZEN_DEVICE_HAS_NO_ACCEPTED_ZONE:"+b.ZoneId);
        var hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(proof.ToString()))).ToLowerInvariant();
        return new(candidates.Select(c=>c with{AcceptedSourceSha256=hash}).ToArray(),
            holds,hash);
    }

    public static Prepared FromAcceptedHydronicBalance(
        IReadOnlyList<FixedSpeedSingleBranchHydronicHourSource.HourReceipt> accepted,
        HydronicAcceptedHourAudit.Proof audit,
        EawIso52016HourlyMaterialization materialization,
        EawBuildingSystems systems)
    {
        ArgumentNullException.ThrowIfNull(accepted);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(systems);
        var inputs=materialization.InputsByZoneId;
        var first=inputs.Values.First();
        int start=first.InitializationHours, annual=first.AnnualHours,total=start+annual;
        var fullMonths=first.Boundary.MonthIndexOneBased;
        if(annual is not (8760 or 8784)||total!=first.Boundary.Count||
           fullMonths is null||fullMonths.Count!=total||
           inputs.Values.Any(z=>z.InitializationHours!=start||z.AnnualHours!=annual||
               !z.Boundary.MonthIndexOneBased!.SequenceEqual(fullMonths))||
           accepted.Count!=total*inputs.Count||audit.Receipts!=accepted.Count||
           audit.AnnualHours!=annual||audit.PreparedHours!=total||
           audit.PhysicalReceiptSha256.Length!=64||audit.FullAcCertified)
            throw Hold("NOT_AN_INDEPENDENTLY_AUDITED_SOURCE_YEAR");
        var months=fullMonths.Skip(start).ToArray();
        var hp=new List<H5050NativeHeatPumpCandidate>();
        var boiler=new List<H5050NativeBoilerCandidate>();
        var pumps=new List<H5050NativeAcceptedHydronicPumpCandidate>();
        var holds=new List<string>();
        var registered=new HashSet<string>(StringComparer.Ordinal);
        var pumpIds=new HashSet<string>(StringComparer.Ordinal);
        var candidateRosters=systems.PhysicalDeviceNodes.Where(d=>d.Owner=="DISTRIBUTION").ToArray();
        foreach(var zone in inputs.Keys.OrderBy(z=>z,StringComparer.Ordinal))
        {
            var all=accepted.Where(r=>r.ZoneId==zone).OrderBy(r=>r.PreparedHour).ToArray();
            if(all.Length!=total||all.Where((r,i)=>r.PreparedHour!=i).Any()||
               all.Select(r=>r.GeneratorId).Distinct(StringComparer.Ordinal).Count()!=1||
               all.Select(r=>r.PumpId).Distinct(StringComparer.Ordinal).Count()!=1||
               all.Select(r=>r.SystemId).Distinct(StringComparer.Ordinal).Count()!=1)
                throw Hold("MISSING_DUPLICATE_OR_REASSIGNED_DEVICE_HOUR:"+zone);
            var sample=all[0];
            if(pumpIds.Contains(sample.GeneratorId)||!registered.Add(sample.GeneratorId)||
               !pumpIds.Add(sample.PumpId)||registered.Contains(sample.PumpId))throw Hold("DUPLICATE_CROSS_SERVICE_DEVICE_ID");
            var source=all.Skip(start).ToArray();
            var heat=Month(source.Select(x=>x.GeneratedHeatKwh).ToArray(),months);
            var fuel=Month(source.Select(x=>x.GeneratorCarrierKwh).ToArray(),months);
            var pumpEnergy=Month(source.Select(x=>x.PumpElectricityKwh).ToArray(),months);
            var plant=systems.Heating.SingleOrDefault(x=>x.Data is not null &&
                x.Data.ZoneIds.Select(z=>z.Value).SequenceEqual(new[]{zone}))?.Data;
            var oneGenerator=plant?.ResolvedGenerationPlant?.Generators;
            if(oneGenerator is null||oneGenerator.Count!=1||oneGenerator[0].Id!=sample.GeneratorId)
                throw Hold("FROZEN_GENERATOR_IDENTITY_OR_ZONE_ABSENT:"+zone);
            var generator=oneGenerator[0];
            if(source.Any(r=>r.Carrier!=generator.Carrier || r.SystemId!=sample.SystemId ||
               !Near(r.GeneratedHeatKwh+r.PumpHeatToWaterKwh,r.RoomHeatKwh)))
                throw Hold("CARRIER_OR_ROOM_WATER_GENERATOR_IDENTITY_CHANGED:"+zone);
            if(generator.Kind==H5056GeneratorKind.HeatPump && generator.Carrier==H5056EnergyCarrier.Electricity)
            {
                var extraction=Enumerable.Range(0,12).Select(m=>heat[m]-fuel[m]).ToArray();
                if(extraction.Any(q=>q< -1e-7))throw Hold("HP_FIRST_LAW_MONTH:"+zone);
                hp.Add(new(H5050ScenarioKind.RealSiteClimate,sample.SystemId,sample.GeneratorId,
                    null,zone,null,heat,MonthlyValues<EnergyKWh>.Zero,fuel,
                    new(extraction.Select(x=>Math.Max(0,x))),MonthlyValues<EnergyKWh>.Zero,
                    MonthlyValues<EnergyKWh>.Zero,
                    "EN15316-4-2:PHYSICAL_VERIFIED:WP21-R2D:"+audit.PhysicalReceiptSha256));
            }
            else if(generator.Kind is H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler &&
                     generator.Carrier is H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.HeatingOil or H5056EnergyCarrier.Biomass)
            {
                var carrier=generator.Carrier switch {
                    H5056EnergyCarrier.NaturalGas=>H5050EnergyCarrier.GaseousFossil,
                    H5056EnergyCarrier.HeatingOil=>H5050EnergyCarrier.LiquidFossil,
                    _=>H5050EnergyCarrier.SolidBiogenic};
                boiler.Add(new(H5050ScenarioKind.RealSiteClimate,sample.SystemId,sample.GeneratorId,
                    zone,carrier,heat,fuel,MonthlyValues<EnergyKWh>.Zero,
                    "EN15316-4-1:PHYSICAL_VERIFIED:WP21-R2D:"+audit.PhysicalReceiptSha256));
            }
            else throw Hold("UNSUPPORTED_NATIVE_GENERATOR_FAMILY:"+zone);
            var matches=candidateRosters.Where(d=>d.DeviceId==sample.PumpId &&
                d.ZoneIds.SequenceEqual(new[]{zone}) && d.UnitCount==1 &&
                d.ScenarioId==H5050ScenarioKind.RealSiteClimate.ToString() &&
                d.NormativeComponentPath==$"H5056/{zone}/HEATING_HYDRONIC_DISTRIBUTION").ToArray();
            if(matches.Length==1)
            {
                matches[0].Validate();
                if(candidateRosters.Count(d=>d.NormativeComponentPath==matches[0].NormativeComponentPath)!=1)
                    throw Hold("PUMP_COMPONENT_SHARED_BY_MULTIPLE_DEVICES:"+zone);
                // Hardware evidence must be independently authored; the motor
                // ID embedded in an ISO receipt is not a normative binding.
                var evidence=matches[0].Source.StartsWith("ZONE_MANAGER:EXCLUSIVE_DEVICE:",
                    StringComparison.Ordinal)?matches[0].Source:null;
                if(evidence is not null)
                    pumps.Add(new(H5050ScenarioKind.RealSiteClimate,zone,sample.PumpId,
                        matches[0].NormativeComponentPath,evidence,pumpEnergy,audit.PhysicalReceiptSha256));
                else holds.Add("PUMPS:MISSING_EXCLUSIVE_STAGE5E_IDENTITY:"+zone);
            }
            else holds.Add("PUMPS:NO_SINGLE_DEVICE_H5056_COMPONENT_BINDING:"+zone);
        }
        if(hp.Count+boiler.Count!=inputs.Count)throw Hold("GENERATOR_ROSTER_INCOMPLETE");
        if(pumps.Count!=pumpIds.Count)holds.Add("PUMPS:NOT_ALL_PHYSICAL_PUMP_DEVICES_NATIONALLY_BOUND");
        holds.Add("LIGHTING:H5059_PER_LUMINAIRE_DEVICE_SOURCE_NOT_CLOSED");
        holds.Add("AC:ONLY_REAL_SITE_PHYSICAL_YEAR_NO_ALL_DEVICE_SOURCE_CLOSURE");
        return new(hp,boiler,pumps,holds.Distinct(StringComparer.Ordinal).ToArray(),
            audit.PhysicalReceiptSha256,annual,
            registered.OrderBy(x=>x,StringComparer.Ordinal).ToArray(),
            pumpIds.OrderBy(x=>x,StringComparer.Ordinal).ToArray());
    }
}
