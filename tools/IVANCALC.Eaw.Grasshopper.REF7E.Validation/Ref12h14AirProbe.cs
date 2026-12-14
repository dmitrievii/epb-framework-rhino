using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

internal static class Ref12h14AirProbe
{
    public static void Run(string root,string output)
    {
        var p=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects","B8110_6_2_NWG_V1","heating-1.json")));
        var loc=new At2025ClimateDataRepository().FindLocationsByName(p.Location.Municipality).Single(x=>x.ClimateRegionCode=="ZA" && p.Location.ElevationMetres>=x.ElevationMinimumMetres&&p.Location.ElevationMetres<=x.ElevationMaximumMetres);
        var z=p.UseZones.Single();var v=p.VentilationDefinitions.Single();
        p=p with {Location=p.Location with{CadastralCommunityNumber=loc.CadastralCommunityNumber},ExternalBalanceTransfers=ExternalBalanceTransfers.Empty,
            AirTightnessDefinitions=p.AirTightnessDefinitions.Select(x=>x with{AirChangeRateAt50PascalPerHour=.60}).ToArray(),
            VentilationDefinitions=new[]{v with{Mode=VentilationMode.Natural,HeatRecoveryTemperatureEfficiency=null,HeatRecoveryMoistureEfficiency=null,GroundHeatExchangerEfficiencyHeating=0,GroundHeatExchangerEfficiencyCooling=0,NightVentilationAvailable=true,SummerBypassAvailable=false,MechanicalVentilatedVolumeFraction=0}}};
        var h=new H5056HeatingDhwDefinition(z.Id,H5056HeatingDhwPreset.NwgDistrictHeating60_35,"H5057/H5058 validation upstream DHW");
        var dhw=H5056DhwLossCatalog.Resolve(h.Preset) with {DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="H5056-2 Table 42 3/3 insulation; Table 10 pre-2025 equal-diameter hypothesis; installation year not given"};
        h=h with {DhwTopology=new H5056DhwPhysicalTopology(dhw,H5056DhwGeneratorConnection.SharedHeatingGenerator,"E5D5A2-FW-"+z.Id.Value,"Diagnostic fixture hypothesis only")};
        var c=new H5058CoolingDefinition(new[]{z.Id},H5058CoolingSystemKind.AirCooledRoomCompression,"H 5058-2:2025-10 Kühlvariante 1",FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,RoomUnitKind:H5058RoomUnitKind.MultiSplit,PartLoadControlKind:H5058PartLoadControlKind.OnOffSingleZoneD,RoomFanKind:H5058RoomFanKind.ChilledWaterFanCoil6C,CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,StaticCoolingSystem:H5058StaticCoolingSystemKind.DirectExpansion,NominalCoolingCapacityKilowatts:200,BuildingUse:H5058BuildingUseKind.Office);
        var light=new EawLightingSystemDefinition(new H5059LightingDefinition(z.Id,H5059LightingMethod.Benchmark,1,H5059LuminaireType.RasterPrismatic,H5059LampType.LedUnspecified,H5059OccupancyControl.ManualOnOff,H5059ConstantLightSystem.NonDimmable,false,null,null,"H5059 office benchmark"),1,"NWG lighting");
        var model=new EawModel("Previously used NWG DX fixture","REF12H14-model",false){CoreProject=p,ClimateBasis=ClimateBasis.Reference,AuthoringRoute="AT_NORMATIVE",ThermalBridgeMethod=ThermalBridgeCalculationMethod.TemporaryPercentageDefault,HeatingDhwDefinitions=new[]{h},CoolingDefinitions=new[]{c},LightingDefinitions=new[]{light}};
        var manager=new ZoneManagerComponent();
        if(manager.Params.Input.Count!=9 || manager.Params.Input.Any(p=>p.Name.Contains("AP Air",StringComparison.Ordinal)))throw new Exception("REF12H15 removed port still registered");
        var bound=model;
        var data=new GH_TestDataAccess().WithInput(0,new EawModelGoo(bound)).WithInput(1,true).WithInput(2,"MONTHLY");
        new EawCalculateCompleteComponent().TestSolve(data);
        var result=(data.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
        if(result is not {Status:"Partial",Scenarios.Count:6}||result.IsComplete||result.SourceClosure.IsClosed||result.Scenarios.Any(x=>x.IsComplete||x.AutomaticCompliance||x.RequirementChecks.Count!=0))throw new Exception("REF12H14 GH result invalid: "+data.Data.GetValueOrDefault(1)+" "+string.Join(";",result?.Diagnostics.Select(x=>x.Message)??Array.Empty<string>()));
        var directRequest=new EawCalculationRequest(p,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(p,null,null),new[]{light},new[]{h},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault) with {InternalGainTimeBasis=MonthlyTimeBasisPolicy.CalendarMonthHours},coolingDefinitions:new[]{c});
        var direct=new At2025EawCalculationOrchestrator().Calculate(directRequest);
        foreach(var st in direct.ApEquivalentH5050Settlement!.States){
            var mapped=result.Scenarios.Single(x=>x.CoreScenario==st.Scenario);
            if(!mapped.Metrics["HWB"].Values.SequenceEqual((st.CertificateThermalState?.RawHeatingDemand??st.UsefulHeatingDemand!).ToArray())||!mapped.Metrics["KB"].Values.SequenceEqual((st.CertificateThermalState?.RawCoolingDemand??st.UsefulCoolingDemand!).ToArray())||!mapped.Metrics["EEB"].Values.SequenceEqual(st.ComparativeLedgerIndicators!.FinalEnergyDemand.ToArray())||mapped.Metrics.ContainsKey("HTEB")||mapped.Metrics.ContainsKey("KTEB"))throw new Exception("REF12H14 GH metric materialization mismatch");
        }
        var cached=EnergyAssessmentWorker.Execute(bound,allowInstalledMigration:true);if(!cached.WasCacheHit)throw new Exception("REF12H14 cache miss");
        var changed=bound with {CoolingDefinitions=new[]{c with {NominalCoolingCapacityKilowatts=220}}};
        if(EnergyAssessmentWorker.Execute(changed,allowInstalledMigration:true).WasCacheHit)throw new Exception("REF12H14 cache physical equipment not isolated");
        var wrong=EnergyAssessmentWorker.Execute(bound,allowInstalledMigration:false);if(wrong.Result.Data?.CalculationProfileId=="REF11T-AP-ComparativeServices-v1")throw new Exception("REF12H15 comparative operator entered non-monthly route");
        Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"ref12h14-gh.json"),JsonSerializer.Serialize(new{States=result.Scenarios,IsComplete=result.IsComplete,SourceClosed=result.SourceClosure.IsClosed,CacheHit=true,PhysicalChangeIsolated=true,NonMonthlyNotAutoDispatched=true,ZoneManagerInputCount=9,NoApPort=true,ExactHwbKbEebStates=6},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("REF12H14 GH native MONTHLY: six comparative DX states, no statutory claims, physical-input-isolated cache, no AP port, non-monthly unaffected");
    }
}
