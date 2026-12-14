using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;
using IVANCALC.Eaw.BuildingIntegration;

// Reuse REF12B physical input and independent core operator. No target is used to dispatch.
internal static class Ref13aProductionProbe
{
    public static void Run(string root,string output)
    {
        var p=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects","B8110_6_2_EFH_V1","heating-3.json")));
        var repo=new At2025ClimateDataRepository();
        var loc=repo.FindLocationsByName(p.Location.Municipality).Single(x=>p.Location.ElevationMetres>=x.ElevationMinimumMetres&&p.Location.ElevationMetres<=x.ElevationMaximumMetres);
        p=p with{Location=p.Location with{CadastralCommunityNumber=loc.CadastralCommunityNumber},RegulatoryContext=p.RegulatoryContext with {AssessmentType=AssessmentType.MajorRenovation}};
        var z=p.UseZones.Single();
        var rows=H5056PhysicalOperatorResolution.DescribeLegacyOperator(H5056HeatingDhwPreset.EfhGasCombination70_55);
        using var ap=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation","REF12A","ap2266-inputs.json")));
        var h=ap.RootElement.GetProperty("heating");var w=ap.RootElement.GetProperty("dhw");
        static double N(JsonElement j,string key)=>j.GetProperty(key).GetDouble();
        var dhw=rows.Dhw! with {DistributionInsulation=H5056PipeInsulationRatio.None,RiserInsulation=H5056PipeInsulationRatio.None,DistributionAndRiserApplicable=false,DistributionLengthMetres=N(w,"lengthVertLeit"),RiserLengthMetres=N(w,"lengthSteigLeit"),BranchLengthMetres=N(w,"lengthStichLeit"),SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="AP2266 actual DHW record"};
        var source=new H5056InstalledPhysicalSelection(z.Id,"Declared local gas from recovered physical fields",rows with {Generation=rows.Generation! with {NominalPowerPerSystemKilowatts=N(h,"P_H_KN")}},new H5056InstalledCatalogInputs("Declared design",H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,-13.4))
        {HeatingDistribution=new H5056HeatingDistributionAuthoringDefinition(DistributionLocation:H5056PipeLocation.Unconditioned,RiserLocation:H5056PipeLocation.Unconditioned,DistributionInsulation:H5056PipeInsulationRatio.None,RiserInsulation:H5056PipeInsulationRatio.None,BranchInsulation:H5056PipeInsulationRatio.None,DistributionFittingsInsulated:false,RiserFittingsInsulated:false,BranchFittingsInsulated:false,DistributionLengthMetres:N(h,"lengthVertLeit"),RiserLengthMetres:N(h,"lengthSteigLeit"),BranchLengthMetres:N(h,"lengthAnbLeit"),DesignFlowTemperatureCelsius:70,DesignReturnTemperatureCelsius:55,SourceId:"AP2266 actual heating record"),DhwTopology=new H5056DhwPhysicalTopology(dhw,H5056DhwGeneratorConnection.SharedHeatingGenerator,"physical-gas-combi","AP2266 actual DHW record")};
        var def=source.Materialize();
        if(!H5056ActualReferenceMethod.IsDeclaredLocalInstantaneousGas(def))throw new Exception("REF13A fixture is not the previously admitted physical input");
        var climateDa=new GH_TestDataAccess().WithInput(0,"AT_NORMATIVE").WithInput(2,loc.CadastralCommunityNumber).WithInput(3,p.Location.ElevationMetres).WithInput(5,-13.4);
        new ClimateComponent().TestSolve(climateDa);
        var context=(EawClimateContextDefinition)climateDa.Data[0]!;
        var evidence=new List<object>();
        foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
        {
            var model=new EawModel("REF13A ordinary authored gas",Guid.NewGuid().ToString("N"),false){CoreProject=p,ClimateBasis=basis,AuthoringRoute="AT_NORMATIVE",HeatingDhwDefinitions=new[]{def},ThermalBridgeMethod=ThermalBridgeCalculationMethod.TemporaryPercentageDefault,ClimateContext=context};
            if(model.InstalledCatalogInputs is not null||model.InstalledPhysicalSelection is not null||model.HebStudy is not null)throw new Exception("REF13A test is not ordinary Calculate");
            var req=new EawCalculationRequest(p,basis,null,null,null,new[]{def},EawCalculationPolicies.Production(model.ThermalBridgeMethod)){SiteDesignTemperature=new EawSiteDesignTemperature(-13.4,loc.CadastralCommunityNumber,p.Location.ElevationMetres,context.DeclaredSiteDesignTemperatureSource!)};
            var direct=new At2025EawCalculationOrchestrator().Calculate(req);
            if(direct.InstalledCatalogExecution is null||direct.H5050FinalEnergy?.ValidatedProduction is null||!direct.SixStateProduction.AllSixPublished)throw new Exception("REF13A direct local gas activation failed");
            var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY");
            new EawCalculateCompleteComponent().TestSolve(da);
            var got=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
            if(got is not {Status:"Partial",Scenarios.Count:6,SixStateProduction:{AllSixPublished:true}}||got.IsComplete||got.Scenarios.Any(x=>x.IsComplete||x.AutomaticCompliance))throw new Exception("REF13A ordinary Calculate did not activate all six states: "+da.Data.GetValueOrDefault(1)+" "+string.Join(";",got?.Diagnostics.Select(x=>x.Message)??Array.Empty<string>()));
            var expected=direct.SixStateProduction;
            var reqBinding=got.SixStateProduction.RkRequirement;
            var zulRk=expected.States.Single(s=>s.Scenario==H5050ScenarioKind.AllowableReferenceClimate).PublishedEnergy!;
            var coreReq=direct.H5050FinalEnergy!.Requirements.Single();
            if(reqBinding is not {Basis:H5050ScenarioKind.AllowableReferenceClimate,NormativeLimitAvailable:false,FgeeApplicable:false} ||
                reqBinding.AllowableHwb!=coreReq.AllowableReferenceHeatingDemandKilowattHoursPerSquareMetreYear ||
                reqBinding.AllowableEeb!=zulRk.FinalEnergyKilowattHoursPerSquareMetreYear || reqBinding.AllowablePeb!=zulRk.PrimaryEnergyKilowattHoursPerSquareMetreYear ||
                JsonSerializer.Serialize(reqBinding)!=JsonSerializer.Serialize(expected.RkRequirement))throw new Exception("REF13C ordinary gas requirement ownership mismatch");
            Console.WriteLine($"REF13C ordinary gas {basis}: independent RK requirement matches core and Zul ledger; no compliance PASS");
            int checks=0;
            foreach(var st in expected.States)
            {
                var actual=got.SixStateProduction.States.Single(s=>s.Scenario==st.Scenario);
                var metrics=got.Scenarios.Single(s=>s.CoreScenario==st.Scenario).Metrics;
                var e=st.PublishedEnergy!;
                foreach(var (name,values) in new[]{("HEB",e.HeatingEnergyDemand.ToArray()),("EEB",e.FinalEnergyDemand.ToArray()),("PEB",e.PrimaryEnergyDemand.ToArray()),("PEBnr",e.PrimaryEnergyNonRenewable.ToArray()),("PEBr",e.PrimaryEnergyRenewable.ToArray()),("CO2eq",e.CarbonDioxideEquivalentKilograms.ToArray())})
                {
                    if(!metrics[name].Values.SequenceEqual(values))throw new Exception("REF13A ordinary direct/Calculate mismatch: "+st.Scenario+" "+name);
                    checks+=12;
                }
                if(JsonSerializer.Serialize(actual)!=JsonSerializer.Serialize(st))throw new Exception("REF13A state receipt mismatch");
            }
            var hit=EnergyAssessmentWorker.Execute(model,allowInstalledMigration:true);
            if(!hit.WasCacheHit)throw new Exception("REF13A native cache regression");
            var cacheBefore=EnergyAssessmentWorker.CachedResultCount;
            using(var scope=(IDisposable)typeof(EnergyAssessmentWorker).GetMethod("BeginValidationCacheIsolation",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)!.Invoke(null,null)!)
            {
                for(int repetition=0;repetition<2;repetition++)
                {
                    var isolated=EnergyAssessmentWorker.Execute(model,allowInstalledMigration:true);
                    if(isolated.WasCacheHit||isolated.Result.Data is not {} d||JsonSerializer.Serialize(d.SixStateProduction)!=JsonSerializer.Serialize(got.SixStateProduction))throw new Exception("HF2 isolated calculation did not execute freshly with identical results");
                }
                if(EnergyAssessmentWorker.CachedResultCount!=cacheBefore)throw new Exception("HF2 isolated calculation polluted cache");
            }
            if(!EnergyAssessmentWorker.Execute(model,allowInstalledMigration:true).WasCacheHit||EnergyAssessmentWorker.CachedResultCount!=cacheBefore)throw new Exception("HF2 ordinary cache not restored");
            Console.WriteLine($"HF2 {basis} cache isolation: two fresh results, existing production entry preserved PASS");
            var actuals=got.SixStateProduction.GetEngineeringActual();
            if(actuals.Count!=2||actuals.Any(x=>x.Authority!=H5050SixStateProductionReceipt.ActualAuthority.Published))throw new Exception("REF13A ordinary Actual accessor");
            evidence.Add(new{basis=basis.ToString(),checks,states=got.SixStateProduction,cacheHit=hit.WasCacheHit});
            Console.WriteLine($"REF13A ordinary local gas {basis}: 6 states; {checks} monthly metric values; direct/Calculate equality and cache PASS");
        }
        Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"ref13a-ordinary-gas.json"),JsonSerializer.Serialize(evidence,new JsonSerializerOptions{WriteIndented=true}));
    }
}
