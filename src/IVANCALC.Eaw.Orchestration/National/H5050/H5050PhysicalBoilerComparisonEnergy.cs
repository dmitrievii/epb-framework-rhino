using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Carrier conversion of the explicitly selected non-statutory physical-boiler HEB study.
/// Restricted to the admitted residential, heating/DHW-only boiler topology. This never writes
/// H5050FinalEnergy, requirements, compliance or fGEE; no carrier may be borrowed from a preset.</summary>
internal static class H5050PhysicalBoilerComparisonEnergy
{
    public const string PelletProfileId="AT2025-H5050-PhysicalPelletComparisonOnly-v1";
    public const string ProfileId="AT2025-H5050-PhysicalGasComparisonOnly-v1";
    public const string DistrictProfileId="AT2025-H5050-PhysicalDistrictComparisonOnly-v1";
    public const string HeatPumpProfileId="AT2025-H5050-PhysicalHeatPumpComparisonOnly-v1";
    internal static H5050EnergyCarrier Carrier(H5056HeatingDhwDefinition d)=>H5056ActualReferenceMethod.IsPhysicalHeatPump(d)?H5050EnergyCarrier.Electricity:H5056ActualReferenceMethod.IsPhysicalDistrict(d)?H5050EnergyCarrier.DistrictHeatNonRenewable:
        H5056ActualReferenceMethod.IsPhysicalPellet(d)?H5050EnergyCarrier.SolidBiogenic:H5050EnergyCarrier.GaseousFossil;
    private static readonly double[] Days={31,28,31,30,31,30,31,31,30,31,30,31};

    public static H5050ScenarioResult Calculate(EawOrchestrationResult run)
    {
        if(!H5056ActualReferenceMethod.IsPhysicalActualPlant(run.Request.HeatingDhwDefinitions.Single()) ||
            run.Request.ActualReferenceMethod is null || run.H5050FinalEnergy is not null ||
            run.EffectiveProject.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse ||
            run.H5056HeatingDhw is not {Zones.Count:1} heating || run.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))
            throw new InvalidOperationException("REF7I comparative carrier conversion requires a completed physical EFH boiler HEB state.");
        var zone=heating.Zones.Single();
        if(zone.GeneratorClassification is not {IndependentProductionGenerator:true,Fuel:H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.Biomass or H5056EnergyCarrier.DistrictHeat or H5056EnergyCarrier.Electricity} || zone.FinalBalance is null ||
            (!H5056ActualReferenceMethod.IsPhysicalHeatPump(run.Request.HeatingDhwDefinitions.Single()) && !H5056ActualReferenceMethod.IsPhysicalDistrict(run.Request.HeatingDhwDefinitions.Single()) && (
            zone.Ledger.GenerationFinalEnergyGaseousHeating.AnnualSum+zone.Ledger.GenerationFinalEnergyGaseousDhw.AnnualSum+zone.Ledger.GenerationFinalEnergySolidBiogenicHeating.AnnualSum+zone.Ledger.GenerationFinalEnergySolidBiogenicDhw.AnnualSum<=0)))
            throw new InvalidOperationException("REF7I physical boiler generation ledger missing; no preset carrier fallback.");
        if(H5056ActualReferenceMethod.IsPhysicalHeatPump(run.Request.HeatingDhwDefinitions.Single()) &&
            ((zone.Ledger.GenerationFinalEnergyElectricityHeating.AnnualSum<=0 && (run.Request.HeatingDhwDefinitions.Single().PhysicalHeatPumpServices?.EffectiveBackup is null || zone.Ledger.GenerationFinalEnergySolidBiogenicHeating.AnnualSum+zone.Ledger.GenerationFinalEnergyGaseousHeating.AnnualSum<=0)) || zone.Ledger.GenerationFinalEnergyElectricityDhw.AnnualSum<=0)) throw new InvalidOperationException("REF7K: physical heat-pump electricity ledger missing.");
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var baseElectricity=new H5050HouseholdElectricityCalculator().Calculate(run.EffectiveProject,profiles);
        var diagnostics=new List<Diagnostic>();
        var ledger=H5050MonthlyServiceSettlement.FromNative(run.EffectiveProject,heating,null,
            new H5050ExternalSystemEnergy(HouseholdOrOperationalElectricity:baseElectricity),Days,diagnostics);
        if(diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error || x.Code=="EAW-H5050-LEDGER-CARRIER-001"))
            throw new InvalidOperationException("REF7I physical boiler carrier closure: "+string.Join("; ",diagnostics.Select(x=>x.Message)));
        var carrier=Carrier(run.Request.HeatingDhwDefinitions.Single());
        var scenario=run.Request.ComparisonReferenceVentilation
            ? (run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate)
            : (run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate);
        return Check(H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(scenario,ledger,zone.HeatingEnergyDemandKilowattHours,
            MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,baseElectricity,
            run.EffectiveProject.Building.ConditionedGrossFloorAreaSquareMetres,false,"Physical boiler HEB comparison only; HHSB and carrier conversion from existing H5050 equations.")),carrier,run.Request.HeatingDhwDefinitions.Single().PhysicalHeatPumpServices?.EffectiveBackup is not null,
            run.Request.HeatingDhwDefinitions.Single().PhysicalHeatPumpServices?.EffectiveBackup?.Carrier==H5056EnergyCarrier.NaturalGas?H5050EnergyCarrier.GaseousFossil:H5050EnergyCarrier.SolidBiogenic,
            run.Request.HeatingDhwDefinitions.Single().PhysicalHeatPumpServices?.SecondaryBoiler is not null);
    }

    // Shared and independent plant sets both post the same three service
    // contributions per resolved physical generator. Caller supplies the
    // existing auxiliary owner label; household electricity remains building-owned.
    internal static IReadOnlyList<H5050MonthlyEnergyFlow> PlantCarrierFlows(
        H5056SharedMonthlyBuildingBalance.Result balance,H5056EnergyCarrier fuel,string auxiliaryOwner)
    {
        var carrier=fuel switch
        {
            H5056EnergyCarrier.NaturalGas=>H5050EnergyCarrier.GaseousFossil,
            H5056EnergyCarrier.Biomass=>H5050EnergyCarrier.SolidBiogenic,
            _=>throw new InvalidOperationException("Unsupported comparative plant fuel carrier.")
        };
        return Array.AsReadOnly(new H5050MonthlyEnergyFlow[]{
            new(H5050EnergyUse.SpaceHeating,carrier,balance.HeatingFuel,balance.Boundary.GeneratorId+"/space heating"),
            new(H5050EnergyUse.DomesticHotWater,carrier,balance.DhwFuel,balance.Boundary.GeneratorId+"/DHW"),
            new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,balance.Auxiliary,auxiliaryOwner+"/shared auxiliary")});
    }

    /// <summary>REF9M: post the existing closed building service ledger to the same
    /// comparative H5050 carrier kernel. The source must declare natural gas; no preset fallback.</summary>
    internal static H5050ScenarioResult CalculateShared(EawOrchestrationResult run,IUsageProfileService profiles)
    {
        var plan=run.Request.SharedMonthlyPlan;
        var h=run.SharedMonthlyHeb;
        if(plan?.FuelCarrier is not (H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.Biomass)||h is null||h.StatutoryAdmission||run.H5050FinalEnergy is not null||run.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))
            throw new InvalidOperationException("REF9P-HOLD: shared gas/pellet ledger source required");
        var carrier=plan.FuelCarrier==H5056EnergyCarrier.Biomass?H5050EnergyCarrier.SolidBiogenic:H5050EnergyCarrier.GaseousFossil;
        var household=new H5050HouseholdElectricityCalculator().Calculate(run.EffectiveProject,profiles);
        var ledger=new H5050MonthlyServiceSettlement(PlantCarrierFlows(h,plan.FuelCarrier.Value,plan.BuildingId).Append(
            new H5050MonthlyEnergyFlow(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,household,plan.BuildingId+"/HHSB")).ToArray()).Freeze();
        var scenario=run.Request.ComparisonReferenceVentilation
            ?(run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate)
            :(run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate);
        return Check(H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(scenario,ledger,h.Heb,MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,household,run.EffectiveProject.Building.ConditionedGrossFloorAreaSquareMetres,false,"Shared physical boiler comparison only.")),carrier) with{ExecutionProfileId=carrier==H5050EnergyCarrier.SolidBiogenic?"REF9P-SharedPelletComparison-v1":"REF9M-SharedMonthlyComparison-v1"};
    }

    public static H5050ScenarioResult Check(H5050ScenarioResult s,H5050EnergyCarrier carrier,bool logwoodBackup=false,H5050EnergyCarrier backupCarrier=H5050EnergyCarrier.SolidBiogenic,bool typedSecondary=false)
    {
        if(carrier is not (H5050EnergyCarrier.GaseousFossil or H5050EnergyCarrier.SolidBiogenic or H5050EnergyCarrier.DistrictHeatNonRenewable or H5050EnergyCarrier.Electricity) || s.IsComplete || !Enum.IsDefined(s.Scenario) ||
            s.ReferenceRequirementBoundary?.NormativeLimitAvailable==true || s.CoolingEnergyDemand.AnnualSum!=0 || s.LightingEnergyDemand.AnnualSum!=0 ||
            s.Ledger.Flows.Any(f=>f.IsExport || f.ResidentialCoolingFanOutsideNormativeScope ||
                (f.Carrier!=carrier && f.Carrier!=H5050EnergyCarrier.Electricity && !(logwoodBackup && f.Carrier==backupCarrier && f.Use==H5050EnergyUse.SpaceHeating)) ||
                f.Use is not (H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation or H5050EnergyUse.HouseholdElectricity) ||
                (f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater ? f.Carrier!=carrier && !(logwoodBackup && f.Carrier==backupCarrier && f.Use==H5050EnergyUse.SpaceHeating) : f.Carrier!=H5050EnergyCarrier.Electricity)))
            throw new InvalidOperationException("REF7I comparative boiler ledger scope or statutory admission violation.");
        static void Equal(double a,double b){if(!double.IsFinite(a)||!double.IsFinite(b)||Math.Abs(a-b)>1e-6)throw new InvalidOperationException($"REF7I comparison carrier closure mismatch: {a:R} vs {b:R}.");}
        for(int i=0;i<12;i++)
        {
            var baseEnergy=s.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.HouseholdElectricity).Sum(f=>f.EnergyKilowattHours[i]);
            var fuel=s.Ledger.Flows.Where(f=>f.Carrier==(logwoodBackup?backupCarrier:carrier) && f.Carrier!=H5050EnergyCarrier.Electricity).Sum(f=>f.EnergyKilowattHours[i]);
            var electricity=s.Ledger.Flows.Where(f=>f.Carrier==H5050EnergyCarrier.Electricity).Sum(f=>f.EnergyKilowattHours[i]);
            Equal(baseEnergy,s.HouseholdOrOperationalElectricity[i]);
            Equal(fuel+electricity-baseEnergy,s.HeatingEnergyDemand[i]);
            Equal(fuel+electricity,s.FinalEnergyDemand[i]);
            Equal(s.PrimaryEnergyDemand[i],s.PrimaryEnergyNonRenewable[i]+s.PrimaryEnergyRenewable[i]);
            var gf=H5050ConversionFactorCatalog.Resolve(logwoodBackup?backupCarrier:carrier);
            var ef=H5050ConversionFactorCatalog.Resolve(H5050EnergyCarrier.Electricity);
            Equal(s.CarbonDioxideEquivalentKilograms[i],(fuel*gf.CarbonDioxideEquivalentGramsPerKilowattHour+electricity*ef.CarbonDioxideEquivalentGramsPerKilowattHour)/1000d);
        }
        return s with {ExecutionProfileId=typedSecondary?"AT2025-H5050-PhysicalSecondaryBivalentComparisonOnly-v1":logwoodBackup?"AT2025-H5050-PhysicalAlternativeBivalentComparisonOnly-v1":carrier==H5050EnergyCarrier.Electricity?HeatPumpProfileId:carrier==H5050EnergyCarrier.DistrictHeatNonRenewable?DistrictProfileId:carrier==H5050EnergyCarrier.SolidBiogenic?PelletProfileId:ProfileId,CompletenessNote="Comparison only; H5056 compatibility assumptions not normatively admitted; no fGEE or certificate."};
    }
}
