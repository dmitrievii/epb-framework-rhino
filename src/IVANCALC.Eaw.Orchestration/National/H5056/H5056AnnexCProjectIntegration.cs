using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

public sealed record H5056AnnexCProjectIteration(int Pass,double RecoveryResidualKWh,double? HeatingResidualKWh);
public sealed record H5056AnnexCProjectClosure(IReadOnlyList<H5056AnnexCProjectIteration> Iterations,
    string ExchangerId,string StoreId,IReadOnlyList<string> PumpIds,double InstalledExchangerKw,double InstalledDhwChargingKw,
    string Source)
{
    public bool StatutoryAdmission => false;
}

/// <summary>Reuse the B8110 and full H5056 operators; iterate only the Eq.21 transfer.
/// No Part 2 target is used, no substituted heating-period convention.</summary>
internal static class H5056AnnexCProjectIntegration
{
    public static void Validate(EawCalculationRequest request)
    {
        EawReferenceCompatibleRequestGuard.Validate(request);
        if(request.HeatingDhwDefinitions.Count!=1 || request.Project.UseZones.Count!=1 ||
            request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.MultiFamilyHouse ||
            request.Project.VentilationDefinitions.Any(x=>x.Mode!=VentilationMode.Natural) ||
            request.RltDefinitions.Count!=0 || request.CoolingDefinitions.Count!=0 || request.LightingDefinitions.Count!=0 ||
            request.PhotovoltaicDefinitions.Count!=0 || request.Project.ExternalBalanceTransfers.ZoneTransfers.Count!=0 ||
            request.PreBalanceTransfers.ExternalBalanceTransfers.ZoneTransfers.Count!=0 || request.PreBalanceTransfers.RltAirChangeTransfers.Count!=0 ||
            request.PreBalanceTransfers.LightingInputs.Count!=0)
            throw new InvalidOperationException("REF8D: one actual residential MFH zone, natural ventilation, no competing external heat gains or service postings required.");
        var d=request.HeatingDhwDefinitions.Single();
        var plant=d.AnnexCProjectPlant??throw new InvalidOperationException("REF8D missing plant");
        plant.Validate(d);
        if (plant.NationalSupplyClass is not null &&
            (request.ClimateOverride is not null || request.ExternalSystemEnergy != new IVANCALC.Eaw.Normative.At2025.H5050_1.H5050ExternalSystemEnergy() ||
             request.DistrictCoolingConversionApproval is not null || request.ComparisonReferenceVentilation))
            throw new InvalidOperationException("REF8E: independently resolved RK/SK and exclusively owned national carrier inputs required; competing overrides refused.");
    }

    public static H5056HeatingDhwResult Close(EawOrchestrationResult run,IUsageProfileService profiles,H5056ExecutionContext context,
        H5056HeatingDhwResult result,CancellationToken cancellation)
    {
        Validate(run.Request);
        var d=run.Request.HeatingDhwDefinitions.Single();var plant=d.AnnexCProjectPlant!;
        var history=new List<H5056AnnexCProjectIteration>();
        H5056ZonePreBalanceResult Update(H5056ZonePreBalanceResult p,H5056ZoneHeatingDhwSystemResult z)
        {
            var recovered=z.RecoverableDhwLossesKilowattHours;
            var losses=z.DhwLosses??throw new InvalidOperationException("REF8D no project loss receipt");
            var operatingHours=plant.CirculationPump.MonthlyHours.Sum();
            var br=p.RecoverableDhwBreakdown with {
                EmissionControlEquivalentPowerWatts=1000*losses.EmissionLosses.AnnualSum/operatingHours,
                BranchLineEquivalentPowerWatts=1000*losses.BranchTemperatureChangeLosses.AnnualSum/operatingHours,
                ConditionedDistributionAndRiserEquivalentPowerWatts=1000*losses.ConditionedDistributionLosses.AnnualSum/operatingHours,
                StorageRecoverableAnnualKilowattHours=losses.ConditionedStorageLosses.AnnualSum,
                TotalRecoverableEquivalentPowerWatts=1000*recovered.AnnualSum/operatingHours,
                PipeSourceOwnership="REF8D prior iteration project pipe receipt; converged final monthly data in DhwLosses"};
            return p with {RecoverableDhwLossesKilowattHours=recovered,RecoverableDhwBreakdown=br};
        }
        result=MonthlyHeatRecovery.Solve(run,profiles,context,run.Climate!,run.H5056HeatingPeriods!,result,
            Update,(calendar,_)=>calendar,(pass,recovery,heat)=>history.Add(new(pass,recovery,heat)),
            "REF8D Annex C Eq.21 project recovery",cancellation);
        run.AnnexCProjectClosure=new(history.ToArray(),plant.ExchangerId,plant.StoreId,
            new[]{plant.HeatingPump.PhysicalId,plant.CirculationPump.PhysicalId,plant.StorageChargingPump.PhysicalId},
            plant.InstalledExchangerKw,plant.InstalledDhwChargingKw,
            "REF8D: converged B8110/H5056 Eq.21 project feedback; declared pump energy; monthly capacity screening only; not statutory admission");
        return result with {Zones=result.Zones.Select(x=>x with {ExecutionProfileId=H5056AnnexCProjectPlant.ProfileId,
            CompleteHeatingEnergyDemandCalculated=false,ValidationCaseNumericallyAccepted=false,Readiness=x.Readiness.WithRuntimeEvidence(false,true)}).ToArray()};
    }
}
