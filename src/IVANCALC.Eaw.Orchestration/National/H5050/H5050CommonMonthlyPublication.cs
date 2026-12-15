using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>One final H5050 engineering-result owner for the native common
/// monthly transaction. An independently executed, carrier-reconciled result
/// may be reported without claiming that every normative authority is closed.
/// This is not a statutory or Part-2 admission and does not change any source flag.</summary>
internal static class H5050CommonMonthlyPublication
{
    internal const string ProfileId="AT2025-H5050-CommonMonthlyEngineering-v1";
    private static void Need(bool condition,string detail)
    { if(!condition)throw new InvalidOperationException("COMMON-MONTHLY-PUBLICATION-HOLD: "+detail); }
    private static bool Close(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-7+1e-10*Math.Abs(b);

    /// <summary>H5050 §7.4.2 / §7.5.2: classify fan electricity using
    /// the independently calculated reference-ventilation heating period.
    /// Never change purchased energy, actual boiler/compressor dispatch,
    /// physical device ownership or source-closure status.</summary>
    internal static IReadOnlyList<H5050ScenarioResult> ActualForPublication(
        IReadOnlyList<H5050ScenarioResult> physical,H5050SharedAllowableDesign.CommonMixedBenchmark mixed)
    {
        var rk=mixed.ReferenceFan??throw new InvalidOperationException("Missing RK reference fan allocation.");
        var sk=mixed.SiteFan??throw new InvalidOperationException("Missing SK reference fan allocation.");
        var fans=new[]{rk,sk};
        Need(physical.Count==2&&physical.Select(e=>e.Scenario).ToHashSet().SetEquals(new[]{
            H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate})&&
            rk.Scenario==H5050ScenarioKind.ReferenceVentilationReferenceClimate&&
            sk.Scenario==H5050ScenarioKind.ReferenceVentilationSiteClimate,
            "exact Actual and reference fan scenario roster");
        var result=physical.Select(e=>{
            var fan=fans.Single(f=>f.ActualWithReferenceFanClassification.Scenario==e.Scenario);
            var revised=fan.ActualWithReferenceFanClassification;
            Need(!fan.StatutoryAdmission&&!e.IsComplete&&!revised.IsComplete&&
                ReferenceEquals(e.Ledger,revised.Ledger)&&
                Close(e.GrossFloorAreaSquareMetres,revised.GrossFloorAreaSquareMetres)&&
                fan.Period.ExecutableHeatingPeriodClosed&&fan.Zones.Count>0,
                "reference fan classification must consume the exact physical carrier ledger: "+e.Scenario);
            for(int m=0;m<12;m++)
            {
                var physicalFans=e.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.Ventilation).Sum(f=>f.EnergyKilowattHours[m]);
                Need(Close(fan.HeatingFan[m]+fan.CoolingFan[m],physicalFans)&&
                    Close(fan.HeatingFan[m],fan.Zones.Sum(z=>z.HeatingFan[m]))&&
                    Close(fan.CoolingFan[m],fan.Zones.Sum(z=>z.CoolingFan[m]))&&
                    Close(revised.HeatingEnergyDemand[m]+revised.CoolingEnergyDemand[m],e.HeatingEnergyDemand[m]+e.CoolingEnergyDemand[m])&&
                    Close(revised.LightingEnergyDemand[m],e.LightingEnergyDemand[m])&&
                    Close(revised.HouseholdOrOperationalElectricity[m],e.HouseholdOrOperationalElectricity[m])&&
                    Close(revised.FinalEnergyDemand[m],e.FinalEnergyDemand[m])&&
                    Close(revised.PrimaryEnergyDemand[m],e.PrimaryEnergyDemand[m])&&
                    Close(revised.PrimaryEnergyNonRenewable[m],e.PrimaryEnergyNonRenewable[m])&&
                    Close(revised.PrimaryEnergyRenewable[m],e.PrimaryEnergyRenewable[m])&&
                    Close(revised.CarbonDioxideEquivalentKilograms[m],e.CarbonDioxideEquivalentKilograms[m]),
                    "reference fan allocation changed physical purchase or other service: "+e.Scenario+"/"+(m+1));
            }
            return revised;
        }).ToArray();
        return Array.AsReadOnly(result);
    }

    internal static H5050Result Build(EawOrchestrationResult run)
    {
        Need(run.Exception is null&&run.H5050FinalEnergy is null&&run.Request.CommonMonthlyHeatingSource is not null,
            "exclusive native common monthly owner required");
        var mixed=run.CommonMonthlyMixedReferenceBenchmark??throw new InvalidOperationException("Missing independently evaluated reference equipment.");
        var independent=mixed.IndependentReference??throw new InvalidOperationException("Missing independently evaluated real-envelope Ref: "+mixed.IndependentReferenceHold);
        var zulR=mixed.ReferenceAllowable??throw new InvalidOperationException("Missing independently evaluated Zul RK: "+mixed.AllowableAirHold);
        var zulS=mixed.SiteAllowable??throw new InvalidOperationException("Missing independently evaluated Zul SK: "+mixed.AllowableAirHold);
        var actual=run.CommonMonthlyActualPair??throw new InvalidOperationException("Missing independently evaluated Actual RK/SK.");
        Need(actual.Count==2&&actual.Select(e=>e.Scenario).ToHashSet().SetEquals(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate})&&
            mixed.ReferenceFan is not null&&mixed.SiteFan is not null&&mixed.AnnualReferenceRequirement is not null&&
            independent.Conventional.FullReferenceEnergyAvailable&&independent.Conventional.UsesRealReferenceTransmission&&
            mixed.ConventionalHeating.FullReferenceEnergyAvailable&&!mixed.ConventionalHeating.UsesRealReferenceTransmission&&
            run.CommonMonthlyReferenceThermal is {Count:4},
            "exact independent actual, real-envelope reference and allowable reference calculations required");
        var area=run.Request.Project.Building.ConditionedGrossFloorAreaSquareMetres;
        var states=ActualForPublication(actual,mixed).Concat(new[]{independent.Reference.Energy,independent.Site.Energy,zulR.Energy,zulS.Energy}).ToArray();
        Need(states.Length==6&&states.Select(e=>e.Scenario).ToHashSet().SetEquals(Enum.GetValues<H5050ScenarioKind>())&&
            states.All(e=>!e.IsComplete&&Close(e.GrossFloorAreaSquareMetres,area)),
            "exact six independent state keys, same BGF, no premature normative admission");
        foreach(var e in states)
        {
            Need(e.Ledger.Flows.Count>0&&e.Ledger.Flows.All(f=>!f.IsExport&&f.EnergyKilowattHours.ToArray().All(v=>double.IsFinite(v)&&v>=0)),
                "invalid or competing import/export ledger: "+e.Scenario);
            for(int m=0;m<12;m++)
            {
                var rows=e.Ledger.Flows;
                Need(Close(e.FinalEnergyDemand[m],rows.Where(f=>f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[m]))&&
                    Close(e.FinalEnergyDemand[m],e.HeatingEnergyDemand[m]+e.CoolingEnergyDemand[m]+e.LightingEnergyDemand[m]+e.HouseholdOrOperationalElectricity[m])&&
                    Close(e.PrimaryEnergyDemand[m],rows.Sum(f=>f.EnergyKilowattHours[m]*H5050ConversionFactorCatalog.Resolve(f.Carrier).PrimaryTotal))&&
                    Close(e.CarbonDioxideEquivalentKilograms[m],rows.Sum(f=>f.EnergyKilowattHours[m]*H5050ConversionFactorCatalog.Resolve(f.Carrier).CarbonDioxideEquivalentGramsPerKilowattHour/1000)),
                    "monthly H5050 service/carrier/conversion mismatch: "+e.Scenario+"/"+(m+1));
            }
        }
        // Keep the exact independently evaluated reference fan classification
        // of Actual (same physical ledger), Ref and Zul result owners. No
        // installed Ref fallback or six-state source-closed promotion.
        return new H5050Result(run.Request.Project.RegulatoryContext.BuildingCategory,area,
            run.Geometry?.CharacteristicLengthMetres??throw new InvalidOperationException("Missing geometry"),
            Array.AsReadOnly(states),Array.Empty<H5050RequirementResult>(),Array.Empty<Diagnostic>(),false,false)
            {ExecutionProfileId=ProfileId};
    }
}
