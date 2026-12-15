using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Explicit compressor-only boundary of a building-owned AHU-only cooling plant.
/// No zone cooling terminal, heat rejection auxiliary or monthly posting is inferred.</summary>
public static class AhuOnlyCoolingBinding
{
    public sealed record Source(string GeneratorId,double NominalKw,double Eer,IReadOnlyList<string> ServedZones);
    static void Need(bool b,string why){if(!b)throw new InvalidOperationException("HF7HF3HF2-RLT-HOLD: "+why);}
    /// <summary>Authoring-only RLT service coverage. A shared chiller may serve several
    /// explicitly identified air owners; each cooling zone must belong to exactly one.
    /// The legacy single-owner rule is retained. This does not admit a numerical route.</summary>
    public static bool MatchesAirOwners(EawCoolingSystemData cooling, IEnumerable<EawRltSystemData> candidates, bool heatRecoveryPresent)
    {
        ArgumentNullException.ThrowIfNull(cooling);
        ArgumentNullException.ThrowIfNull(candidates);
        var expected = cooling.ZoneIds.ToHashSet();
        if (expected.Count == 0 || expected.Count != cooling.ZoneIds.Count()) return false;
        var owners = candidates.Where(a => a.ZoneIds.Any(expected.Contains)).ToArray();
        if (owners.Length == 0 || owners.Any(a =>
            a.Conditioning != IVANCALC.Eaw.Normative.At2025.H5057_1.H5057ConditioningKind.HeatingHumidificationCooling ||
            heatRecoveryPresent != (a.HeatRecoveryKind != IVANCALC.Eaw.Normative.At2025.H5057_1.H5057HeatRecoveryKind.None))) return false;
        if (owners.Length == 1 && string.IsNullOrWhiteSpace(owners[0].PhysicalAhuOwnerId))
            return expected.All(owners[0].ZoneIds.Contains);
        // Grouped owners must be explicitly identified. No inferred partition, subset
        // or duplicate AHU is accepted as evidence for one shared physical chiller.
        if (owners.Any(a => string.IsNullOrWhiteSpace(a.PhysicalAhuOwnerId)) ||
            owners.Select(a => a.PhysicalAhuOwnerId).Distinct(StringComparer.Ordinal).Count() != owners.Length) return false;
        var served = owners.SelectMany(a => a.ZoneIds).ToArray();
        return served.Length == expected.Count && expected.SetEquals(served);
    }

    public static Source? Resolve(EawBuildingSystems s)
    {
        var rows=s.Cooling.Where(c=>!c.IsPlaceholder&&c.Data?.RltOnlyCompressorEer is not null).ToArray();
        if(rows.Length==0)return null;
        Need(rows.Length==1&&s.Cooling.Count(c=>!c.IsPlaceholder)==1&&s.PhysicalFanCoils is null,"one exclusive building chiller required");
        return ResolveDeclared(rows[0].Data!);
    }
    internal static Source ResolveDeclared(EawCoolingSystemData d)
    {
        Need(d.RltOnlyCompressorEer is not null,"explicit compressor performance source required");
        var g=d.Generator;var c=d.CoreDefinition;var eer=d.RltOnlyCompressorEer!.Value;var kw=g.RatedCapacityKilowatts;
        Need(c.SystemKind==H5058CoolingSystemKind.WaterCooledCentralCompression&&g.SystemKind==c.SystemKind&&c.CoolingTopology==H5058CoolingTopology.RltOnly&&c.StaticCoolingSystem==H5058StaticCoolingSystemKind.None&&c.StaticPumpCircuit is null&&c.StaticCoolingPumpEnergyRatio==0&&c.FinalEnergyCarrier==H5050EnergyCarrier.Electricity&&g.FinalEnergyCarrier==c.FinalEnergyCarrier&&c.CapacityResolutionMode==H5058CoolingCapacityResolutionMode.Declared&&c.GeneratorMachines is not {Count:>1}&&d.SharedHydronicCooling is null&&d.HydronicCooling is null&&d.DxCompressorEer is null&&d.DxIndoorFanWatts is null&&d.HydronicCompressorEer is null&&d.FrozenEn15316Part2Emission is null&&d.Storage is null,"explicit AHU-only topology without competing terminal/source required");
        Need(double.IsFinite(eer)&&eer>0&&double.IsFinite(kw)&&kw>0&&kw==c.NominalCoolingCapacityKilowatts&&kw==g.Machine.NominalCoolingCapacityKilowatts&&!string.IsNullOrWhiteSpace(g.Machine.Id),"explicit matching rating, identity and EER required");
        var zones=d.ZoneIds.Select(z=>z.Value).ToArray();
        Need(zones.Length>0&&zones.Distinct(StringComparer.Ordinal).Count()==zones.Length&&d.ZoneIds.ToHashSet().SetEquals(c.ZoneIds),"exact served zone roster required");
        return new(g.Machine.Id,kw,eer,zones);
    }
    public static SharedCooling.Hour Settle(Source s,int hour,double dt,CoolingCoil.Receipt coil)
    {
        var q=coil.GeneratorKwh;
        Need(double.IsFinite(dt)&&dt>0&&double.IsFinite(s.Eer)&&s.Eer>0&&double.IsFinite(s.NominalKw)&&s.NominalKw>0&&coil.GeneratorId==s.GeneratorId&&coil.NominalGeneratorKw==s.NominalKw&&double.IsFinite(q)&&q>=0&&q<=s.NominalKw*dt+1e-8&&Math.Abs(coil.RemainingGeneratorKw-Math.Max(0,s.NominalKw-q/dt))<1e-8,"accepted AHU capacity or source identity mismatch");
        var e=q/s.Eer;
        return new(hour,s.GeneratorId,s.NominalKw,dt,q,e,q+e,new Dictionary<string,double>()){AhuCoolingCoil=coil};
    }
}
