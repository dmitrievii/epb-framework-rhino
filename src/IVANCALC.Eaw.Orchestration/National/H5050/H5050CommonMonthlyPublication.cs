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
        var states=actual.Concat(new[]{independent.Reference.Energy,independent.Site.Energy,zulR.Energy,zulS.Energy}).ToArray();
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
        // Keep the exact originating ledgers, not a reconstruction, an installed
        // Ref fallback, or a six-state source-closed promotion.
        return new H5050Result(run.Request.Project.RegulatoryContext.BuildingCategory,area,
            run.Geometry?.CharacteristicLengthMetres??throw new InvalidOperationException("Missing geometry"),
            Array.AsReadOnly(states),Array.Empty<H5050RequirementResult>(),Array.Empty<Diagnostic>(),false,false)
            {ExecutionProfileId=ProfileId};
    }
}
