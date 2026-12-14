using IVANCALC.Eaw.Core.Model;
namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Non-posting aggregation of existing characteristic-based process receipts.
/// No common mixed-air solution, capacity inference or carrier settlement is asserted.</summary>
public static class H5057CommonAirTreatmentSettlement
{
    public sealed record Branch(string VentilationId,double HeatingKwh,double CoolingKwh,double SteamUsefulKwh,double HeatingCorrectionKwh);
    public sealed record Month(int Index,double HeatingKwh,double CoolingKwh,double SteamUsefulKwh,double HeatingCorrectionKwh,IReadOnlyList<Branch> Branches);
    public sealed record Candidate(string OwnerKey,IReadOnlyList<Month> Months)
    {
        public bool SourceInputsClosed => false;
        public double AnnualHeatingKwh=>Months.Sum(m=>m.HeatingKwh);
        public double AnnualCoolingKwh=>Months.Sum(m=>m.CoolingKwh);
        public double AnnualSteamUsefulKwh=>Months.Sum(m=>m.SteamUsefulKwh);
        public double AnnualHeatingCorrectionKwh=>Months.Sum(m=>m.HeatingCorrectionKwh);
    }
    private static void Require(bool c,string message)
    { if(!c)throw new InvalidOperationException("HF2A-HF2 common treatment HOLD: "+message); }
    public static Candidate Evaluate(H5057CommonFanSettlement.Candidate fan,IReadOnlyList<H5057RltDefinition> definitions,H5057RltResult raw,ClimateBasis basis)
    {
        Require(basis==ClimateBasis.Reference,"site climate transformation not admitted for common treatment");
        Require(definitions.Count>=2&&fan.Months.Count==12,"exact shared roster and common fan candidate required");
        var first=definitions[0];
        var dry=first.Humidifier is {Kind:H5057HumidifierKind.None,Requirement:H5057HumidityRequirement.None};
        Require(definitions.Select(d=>d.VentilationId).Distinct().Count()==definitions.Count&&
            (dry||first.HumidifierKind==H5057HumidifierKind.Steam),"explicit dry or steam process and unique branch roster required");
        Require(definitions.All(d=>d.SharedFanOwner?.OwnerKey==fan.OwnerKey&&d.SystemKind==first.SystemKind&&d.Conditioning==first.Conditioning&&(d.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling||(dry&&d.Conditioning==H5057ConditioningKind.Heating))&&d.HumidifierKind==first.HumidifierKind&&d.Humidifier==first.Humidifier&&d.HeatRecoveryKind==first.HeatRecoveryKind&&d.HeatRecoveryFraction==first.HeatRecoveryFraction&&d.MoistureRecoveryFraction==first.MoistureRecoveryFraction&&d.HeatingSupplyTemperatureLimitCelsius==first.HeatingSupplyTemperatureLimitCelsius&&d.CoolingSupplyTemperatureLimitCelsius==first.CoolingSupplyTemperatureLimitCelsius&&d.AirHeating==first.AirHeating&&d.FrostProtection is null&&d.GroundHeatExchangerHeatingEfficiency==0&&d.GroundHeatExchangerCoolingEfficiency==0&&!d.UseLoadResolvedKvsCharacteristics&&!d.UseCatalogSiteClimateConversion&&!d.UseAnnualProcessCharacteristic&&d.MonthlyProcessCharacteristics is null&&d.ProcessCharacteristicVariantNumber is null),"incompatible or unsupported common process characteristics");
        Require((dry||first.Humidifier is {SourceInputsClosed:true})&&first.AirHeating is {SourceInputsClosed:true},"missing typed treatment topology");
        var catalog=H5057RltCalculator.ResolveProcessCharacteristics(first);
        Require(catalog is {Count:12},"missing supported monthly process characteristic rows; no fallback or extrapolation");
        var zones=definitions.OrderBy(d=>d.VentilationId.Value,StringComparer.Ordinal).Select(d=>raw.Zones.Single(z=>z.VentilationId==d.VentilationId)).ToArray();
        Require(zones.All(z=>!z.SourceInputsClosed&&raw.OperatingPeriods.Single(p=>p.ZoneId==z.ZoneId).SourceInputsClosed),"missing typed periods or unexpected source status");
        var months=new List<Month>();
        for(int m=0;m<12;m++)
        {
            var branches=zones.Select(z=>new Branch(z.VentilationId.Value,z.UsefulHeatingConditioning[m],z.UsefulCoolingConditioning[m],z.UsefulHumidification[m],z.AirHeatingDemandCorrection[m])).ToArray();
            Require(branches.All(b=>double.IsFinite(b.HeatingKwh)&&b.HeatingKwh>=0&&double.IsFinite(b.CoolingKwh)&&b.CoolingKwh>=0&&double.IsFinite(b.SteamUsefulKwh)&&b.SteamUsefulKwh>=0&&double.IsFinite(b.HeatingCorrectionKwh)),"invalid process receipt");
            Require(!dry||branches.All(b=>b.SteamUsefulKwh==0),"dry process cannot carry humidification energy");
            Require(fan.Months[m].Branches.Select(b=>b.VentilationId).ToHashSet(StringComparer.Ordinal).SetEquals(branches.Select(b=>b.VentilationId)),"fan and process rosters differ");
            months.Add(new(m,branches.Sum(b=>b.HeatingKwh),branches.Sum(b=>b.CoolingKwh),branches.Sum(b=>b.SteamUsefulKwh),branches.Sum(b=>b.HeatingCorrectionKwh),branches));
        }
        return new(fan.OwnerKey,months);
    }
}
