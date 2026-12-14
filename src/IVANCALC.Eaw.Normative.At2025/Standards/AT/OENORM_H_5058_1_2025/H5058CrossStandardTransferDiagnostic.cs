using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

/// <summary>Diagnostic transfer of previously computed H5057 quantities. Full building state
/// must be recomputed with matching inputs, not reconstructed by replacing demand alone.</summary>
public static class H5058CrossStandardTransferDiagnostic
{
    public static H5057RltResult Transfer(H5057RltResult original, MonthlyDemandResult demand,
        IReadOnlyList<double> expectedHeating, IReadOnlyList<double> expectedCooling,
        IReadOnlyList<double> fanHeating, IReadOnlyList<double> fanCooling,
        IReadOnlyList<double> coilHeating, IReadOnlyList<double> coilCooling, IReadOnlyList<double> steam)
    {
        var z = demand.Zones.Single(); var r = original.Zones.Single();
        if (z.ZoneId != r.ZoneId) throw new ArgumentException("Mismatched zone identity.");
        foreach (var v in new[]{expectedHeating,expectedCooling,fanHeating,fanCooling,coilHeating,coilCooling,steam})
            if(v.Count!=12 || v.Any(x=>!double.IsFinite(x)||x<0)) throw new ArgumentException("Invalid monthly transfer.");
        for(int m=0;m<12;m++)
            if(Math.Abs(z.HeatingDemand[m]-expectedHeating[m])>1e-6 || Math.Abs(z.CoolingDemand[m]-expectedCooling[m])>1e-6)
                throw new ArgumentException("Frozen demand and recomputed building state disagree.");
        return original with { Zones = new[]{r with {
            FanFinalEnergyHeating=new MonthlyValues<EnergyKWh>(fanHeating), FanFinalEnergyCooling=new MonthlyValues<EnergyKWh>(fanCooling),
            UsefulHeatingConditioning=new MonthlyValues<EnergyKWh>(coilHeating), UsefulCoolingConditioning=new MonthlyValues<EnergyKWh>(coilCooling),
            UsefulHumidification=new MonthlyValues<EnergyKWh>(steam), SourceInputsClosed=false,
            CoverageNote="E5D5B frozen numerical transfer: source, airflow capacity, Qcorr and ownership HOLD.",
            MonthlyFanReceipts=Array.Empty<H5057MonthlyFanReceipt>(), SiteCharacteristicCandidates=Array.Empty<H5057SiteCharacteristicReceipt>()
        }}, SourceSurfaceClosed=false, H5057_2NumericallyAccepted=false, ExecutionProfileId="E5D5B-FROZEN-NONPOSTING"};
    }
}
