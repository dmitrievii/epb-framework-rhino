using IVANCALC.Eaw.Core.Primitives;
using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

// Validation-side input authoring only. No expected output, case ID or comparison mode
// is passed to the production calculation. The post-1994 class uses its lower-bound
// representative year, not an asserted installation year.
internal static class Ref8fBoilerProbe
{
    internal static H5056HeatingDhwDefinition Materialize(ZoneId zone)
    {
        const H5056HeatingDhwPreset preset=H5056HeatingDhwPreset.EfhGasCombination70_55;
        const string src="H5056-2:2025 Table 2; transcribed source rows; representative class year 1994";
        var generation=H5056HeatingGenerationCatalog.Resolve(preset);
        var dhw=H5056DhwLossCatalog.Resolve(preset);
        var distribution=H5056HeatingDistributionCatalog.Resolve(preset);
        var emission=H5056HeatingEmissionCatalog.Resolve(preset);
        return new(zone,preset,src,new H5056SystemOverrides(NominalHeatingPowerKilowatts:generation.NominalPowerPerSystemKilowatts)) {
            GeneratorClassification=new(H5056GeneratorKind.CombinationBoiler,H5056EnergyCarrier.NaturalGas,"GAS_COMBINATION_BOILER","1994+",generation.NominalPowerPerSystemKilowatts) {
                IndependentProductionGenerator=true, ConstructionYear=1994, Section18BoilerFamily=H5056Section18BoilerFamily.CombinationInstantaneous,
                BoilerInstallation=new(generation.Placement,generation.Modulating,H5056AuxiliaryBurnerFanType.GasOrOil,H5056AuxiliaryComponentAge.Before2004,src) },
            DhwTopology=new(dhw,H5056DhwGeneratorConnection.SharedHeatingGenerator,"INSTALLED-GAS",src),
            HeatingDistributionAuthoring=new(distribution.DistributionLocation,distribution.RiserLocation,distribution.DistributionInsulation,distribution.RiserInsulation,distribution.BranchInsulation,
                distribution.DistributionFittingsInsulated,distribution.RiserFittingsInsulated,distribution.BranchFittingsInsulated,SharedTwoPipeDistribution:distribution.SharedTwoPipeDistribution,SourceId:distribution.Source,DesignFlowTemperatureCelsius:distribution.DesignFlowTemperatureCelsius,DesignReturnTemperatureCelsius:distribution.DesignReturnTemperatureCelsius),
            HeatingEmissionAuthoring=new(emission.RoomControlType,emission.EmitterType,emission.HeatingCostAccountingType,emission.Source)
        };
    }
    internal static void Run(string root,IEnumerable<(string id,EawProject project,ClimateBasis basis)> cases)
    {
        int checks=0;
        void Check(bool ok,string label){if(!ok)throw new InvalidOperationException("REF8F "+label);checks++;}
        var opts=new JsonSerializerOptions{WriteIndented=false};
        foreach(var (id,project,basis) in cases)
        {
            var d=Materialize(project.UseZones.Single().Id);
            Check(H5056ActualReferenceMethod.IsPhysicalInstantaneousGas(d),"physical topology predicate");
            var request=new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{d},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
            Check(request.ActualReferenceMethod is null && request.ReferenceComparisonMethod is null,"ordinary request");
            Console.WriteLine("REF8F_INPUT,"+id+","+JsonSerializer.Serialize(d,opts));
            var actuals=new Dictionary<string,H5056ZoneHeatingDhwSystemResult>();
            foreach(var (label,def) in new[]{("CatalogDefault",new H5056HeatingDhwDefinition(d.ZoneId,d.Preset,d.SourceId)),("PhysicalLegacy",d with {GeneratorClassification=d.GeneratorClassification! with {BoilerInstallation=null}}),("PhysicalDefault",d),("PhysicalFanNew",d with {GeneratorClassification=d.GeneratorClassification! with {BoilerInstallation=d.GeneratorClassification!.BoilerInstallation! with {BurnerFanAge=H5056AuxiliaryComponentAge.From2004}}}),("PhysicalNoFan",d with {GeneratorClassification=d.GeneratorClassification! with {BoilerInstallation=d.GeneratorClassification!.BoilerInstallation! with {BurnerFanType=H5056AuxiliaryBurnerFanType.None,BurnerFanAge=null}}})})
            {
                var run=new At2025EawCalculationOrchestrator().Calculate(request with {HeatingDhwDefinitions=new[]{def}});
                var zone=run.H5056HeatingDhw?.Zones.SingleOrDefault();
                Console.WriteLine("REF8F_RESULT,"+JsonSerializer.Serialize(new {id,label,basis=basis.ToString(),area=project.Building.ConditionedGrossFloorAreaSquareMetres,exception=run.Exception?.ToString(),stage=run.Stage,diagnostics=run.Diagnostics.Select(x=>new{x.Code,x.Message}).ToArray(),
                    complete=zone?.CompleteHeatingEnergyDemandCalculated,profile=zone?.ExecutionProfileId,readiness=zone?.Readiness,gen=zone?.HeatingGeneration?.Months,period=zone?.HeatingPeriod?.Months,eds=zone?.AnnualEdsGLedgerKilowattHours(),heb=zone?.HeatingEnergyDemandKilowattHours.ToArray(),hwb=zone?.UsefulSpaceHeatingDemandKilowattHours.ToArray(),dhw=zone?.UsefulDhwHeatDemandKilowattHours.ToArray(),gasH=zone?.Ledger.GenerationFinalEnergyGaseousHeating.ToArray(),gasW=zone?.Ledger.GenerationFinalEnergyGaseousDhw.ToArray(),auxH=zone?.Ledger.AuxiliaryEnergyHeating.ToArray(),auxW=zone?.Ledger.AuxiliaryEnergyDhw.ToArray(),
                    nationalClosed=run.H5050FinalEnergy?.SourceSurfaceClosed,nationalAccepted=run.H5050FinalEnergy?.H5050_2NumericallyAccepted,states=run.H5050FinalEnergy?.Scenarios.Select(s=>new{state=s.Scenario.ToString(),s.IsComplete,heb=s.HeatingEnergyDemand.ToArray(),eeb=s.FinalEnergyDemand.ToArray()}).ToArray()},opts));
                Check(run.Request.ActualReferenceMethod is null && run.Request.ReferenceComparisonMethod is null,"no comparison request");
                Check(run.Exception is null && zone is not null,"ordinary physical calculation completed");
                if(zone is not null){actuals.Add(label,zone);Check(zone.HeatingEnergyDemandKilowattHours.ToArray().All(double.IsFinite),"finite HEB");Check(zone.HeatingEnergyDemandKilowattHours.ToArray().Length==12,"12 months");}
            }
            var physical=actuals["PhysicalDefault"]; var catalog=actuals["CatalogDefault"]; var legacy=actuals["PhysicalLegacy"];
            Check(physical.HeatingGeneration!.Months.All(m=>m.GeneratorRoomTemperatureCelsius==20),"declared conditioned placement");
            Check(physical.HeatingGeneration.Months.Zip(legacy.HeatingGeneration!.Months,(a,b)=>a.GeneratorRoomTemperatureCelsius!=b.GeneratorRoomTemperatureCelsius).Any(x=>x),"placement changes resolved generator temperature");
            Check(physical.HeatingGeneration.Months.Zip(catalog.HeatingGeneration!.Months,(a,b)=>Math.Abs(a.GeneratorRoomTemperatureCelsius-b.GeneratorRoomTemperatureCelsius)<1e-8).All(x=>x),"catalog and physical placement agree");
            Check(physical.HeatingGeneration.Months.All(m=>m.NominalPowerPerSystemKilowatts==24 && m.Modulating),"declared rating and modulation");
            Check(!physical.CompleteHeatingEnergyDemandCalculated,"no promotion of unresolved Eq114");
            Check(actuals["PhysicalFanNew"].Ledger.AuxiliaryEnergyHeating.AnnualSum!=physical.Ledger.AuxiliaryEnergyHeating.AnnualSum,"burner age affects auxiliary energy");
            Check(actuals["PhysicalNoFan"].Ledger.AuxiliaryEnergyHeating.AnnualSum<physical.Ledger.AuxiliaryEnergyHeating.AnnualSum,"no fan affects auxiliary energy");
            foreach(var bad in new[]{d.GeneratorClassification!.BoilerInstallation! with {BurnerFanAge=null},d.GeneratorClassification!.BoilerInstallation! with {BurnerFanType=H5056AuxiliaryBurnerFanType.SolidFuel}})
            {
                var invalid=new At2025EawCalculationOrchestrator().Calculate(request with {HeatingDhwDefinitions=new[]{d with {GeneratorClassification=d.GeneratorClassification! with {BoilerInstallation=bad}}}});
                Check(invalid.Exception is not null && invalid.H5050FinalEnergy is null,"invalid installation rejected");
            }
        }
        Console.WriteLine($"REF8F checks {checks}/{checks}");
    }
}
