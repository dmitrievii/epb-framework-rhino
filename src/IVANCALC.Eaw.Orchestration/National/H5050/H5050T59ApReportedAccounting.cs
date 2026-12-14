using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
namespace IVANCALC.Eaw.Orchestration;

/// <summary>Separate AP reporting ledger. AP stores the entire compatibility heating subtotal
/// under GAS; this does not establish a physical gas or hydrogen consumption at generator level.
/// The normative H5050 result is not modified and no CHP electricity credit is manufactured.</summary>
internal static class H5050T59ApReportedAccounting
{
    public static IReadOnlyList<H5050ScenarioResult> Settle(EawProject project,H5050T59ApSelection.Receipt receipt,string source)
    {
        var household=new H5050HouseholdElectricityCalculator().Calculate(project,new At2025UsageProfileService(new At2025ClimateDataRepository()));
        var result=new List<H5050ScenarioResult>();
        foreach(var c in receipt.Actual)
        {
            MonthlyValues<EnergyKWh> Series(Func<H5050T59ApSelection.MonthReceipt,double> selector)=>new(c.Months.Select(selector).ToArray());
            var gas=Series(m=>m.HeatingSubtotal);var dhw=Series(m=>m.DirectElectricDhw);var aux=Series(m=>m.WitnessAuxiliaryElectricity??throw new InvalidOperationException("AP witness absent"));var heb=Series(m=>m.WitnessHeb??throw new InvalidOperationException("AP HEB absent"));
            for(int i=0;i<12;i++)if(Math.Abs(heb[i]-gas[i]-dhw[i]-aux[i])>1e-8)throw new InvalidOperationException("T59 reported carrier arithmetic not closed");
            string note="REF12H3 AP REPORTING ONLY — all heating subtotal recorded as GAS, not verified physical fuel; "+source;
            var ledger=new H5050EnergyCarrierLedger(Array.AsReadOnly(new[]{
                new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,gas,note),
                new H5050MonthlyEnergyFlow(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.Electricity,dhw,note),
                new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,aux,note),
                new H5050MonthlyEnergyFlow(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,household,note)}));
            var kind=c.Basis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate;
            var input=new H5050ScenarioInput(kind,ledger,heb,MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,household,receipt.Equipment.GrossFloorAreaSquareMetres,false,note);
            result.Add(new H5050ScenarioCalculator().Calculate(input));
        }
        return result.AsReadOnly();
    }
}
