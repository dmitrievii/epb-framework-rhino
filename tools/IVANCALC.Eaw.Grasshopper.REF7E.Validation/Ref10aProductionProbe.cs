using IVANCALC.Analysis.Contracts;
using System.Reflection;
using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Orchestration;

// Validation-only assembly. The imported B8110 project retains its exact source geometry
// and all thermal input rows. The synthetic snapshot is used ONLY to exercise the real
// Zone Manager component's installed-equipment port and profile/zone ownership. No
// diagnostic solver is run to determine whether production should be called.
internal static class Ref10aProductionProbe
{
    private static readonly Dictionary<int,(double[] Values,double Area)> AllowableRk=new();
    public static ExecutionResult Allowable(int table)
    {
        if(!AllowableRk.TryGetValue(table,out var v))throw new InvalidOperationException("REF10A: independent RK result absent from preceding ordinary Calculate run.");
        return new(true,"EXECUTED_REF10A_PRODUCTION_ZUL_RK",v.Values.Sum()/v.Area,Array.Empty<string>(),new[]{"NONSTATUTORY"},MonthlyHeb:v.Values);
    }
    public static ExecutionResult Actual(EawCalculationRequest source,string id,int table,H5050AllowableHwbDiagnostic.DesignBenchmark benchmark,
        H5056ComparisonClimateClasses? rk,H5056ComparisonClimateClasses? sk)
    {
        var method=source.ActualReferenceMethod!;
        var inputs=new H5056InstalledCatalogInputs(method.SourceId,benchmark,method.DesignOutdoorTemperatureCelsius,rk,sk,method.LocalHeatPumpEquipment);
        var zone=source.Project.UseZones.Single(); var zid=zone.Id.Value;
        var d=source.HeatingDhwDefinitions.Single();
        var selection=new H5056InstalledPhysicalSelection(d.ZoneId,d.SourceId,
            H5056PhysicalOperatorResolution.DescribeLegacyOperator(d.Preset),inputs,d.Overrides,
            d.DwellingUnitContext,d.DhwTopology,d.HeatingDistributionAuthoring,d.HeatingStorageAuthoring,d.PhotovoltaicPeakPowerPartition);
        var snapshot=new BuildingModelSnapshot {
            ModelId="REF10A-PORT-"+Guid.NewGuid().ToString("N"),IsValid=true,
            Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=zone.ConditionedGrossVolumeCubicMetres,ZoneIds=new[]{zid}}},
            Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{zid}}},
            Zones=new[]{new ZoneRecord{ZoneId=zid,BuildingId="B",StoreyId="S",GeometryRevision="ZG",LevelIndex=0,ComponentIndex=0,ExternalKey=zone.Name,VolumeM3=zone.ConditionedGrossVolumeCubicMetres,FloorAreaM2=zone.ConditionedGrossFloorAreaSquareMetres}},
            Boundaries=new[]{new BoundaryRecord{BoundaryId="PORT-ONLY",BuildingId="B",StoreyId="S",ZoneId=zid,GeometryRevision="BG",Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=60,NetOpaqueAreaM2=60,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3}}
        };
        var manager=new ZoneManagerComponent();
        EawZoneAssignmentPlan Solve(object? equipment=null)
        {
            var da=new GH_TestDataAccess().WithInput(0,snapshot);
            if(equipment is not null)da.WithInput(6,equipment);
            manager.TestSolve(da);
            return (EawZoneAssignmentPlan)da.Data[0]!;
        }
        void Edit(string name,params object[] values)=>typeof(ZoneManagerComponent).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,values);
        _=Solve(); Edit("ActivateSet","Default"); Edit("SetProfile",zone.UsageProfileId.Value);
        Edit("SetMode","Systems"); Edit("ActivateSet","Default");
        Edit("SetSystemService","Heating","NOT_INSTALLED"); Edit("SetSystemService","Cooling","NOT_INSTALLED"); Edit("SetSystemService","Ventilation","NATURAL");
        var external=Solve(selection);
        var storedContract=InstalledEquipmentAuthoring.Serialize(selection);
        var fieldRows=EquipmentFieldEditor.Read(storedContract);
        storedContract=EquipmentFieldEditor.Apply(storedContract,fieldRows.ToDictionary(f=>f.Path,f=>f.Value));
        Console.WriteLine($"REF10C_FIELD_ROUNDTRIP,{id},{fieldRows.Count}");
        Edit("SetInstalledMonthlyEquipment",storedContract);
        var plan=Solve();
        if(EawFingerprint.Of(external.InstalledPhysicalSelection)!=EawFingerprint.Of(plan.InstalledPhysicalSelection))
            throw new InvalidOperationException("REF10B: stored equipment changed the port contract.");
        if(plan.IsPlaceholder || plan.HebStudy is not null || plan.InstalledCatalogInputs is not null || plan.InstalledPhysicalSelection is not {} frozen || plan.Rows.Count!=1 || plan.Rows[0].ZoneId!=zid || plan.Rows[0].UseProfileId!=zone.UsageProfileId.Value ||
            EawFingerprint.Of(frozen)!=EawFingerprint.Of(selection.Freeze()))
            throw new InvalidOperationException("REF10A: real Zone Manager port did not publish the source equipment/profile.");
        var model=new EawModel("Imported source project with Zone Manager installed equipment",Guid.NewGuid().ToString("N"),false) {
            CoreProject=source.Project,ClimateBasis=source.ClimateBasis,AuthoringRoute="AT_NORMATIVE",RltDefinitions=source.RltDefinitions,
            CoolingDefinitions=source.CoolingDefinitions,LightingDefinitions=source.LightingDefinitions,OpaqueSolarInputs=source.OpaqueSolarInputs,ThermalBridgeMethod=source.Policies.ThermalBridgeMethod
        };
        // Preserve the established raw office lighting input, not a HEB-based value.
        if(source.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding)
        {
            var v1=benchmark==H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation;
            var lighting=new H5059LightingDefinition(zone.Id,v1?H5059LightingMethod.Benchmark:H5059LightingMethod.FastTrack,1.0,H5059LuminaireType.RasterPrismatic,H5059LampType.LedUnspecified,
                v1?H5059OccupancyControl.ManualOnOff:H5059OccupancyControl.AutoOnDimmed,
                v1?H5059ConstantLightSystem.NonDimmable:H5059ConstantLightSystem.LedL80DimmableEnclosedSurfaceClean,!v1,null,null,"B8110-6-2 NWG raw H5059 fixture input");
            model=model with {CoreProject=source.Project with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty},LightingDefinitions=new[]{new EawLightingSystemDefinition(lighting,1.0,"B8110 Table 11 standard room load")}};
        }
        // The exact B8110 project is preserved rather than regenerated from the port-only snapshot.
        // Test the same single-partition binding used by Stage-C for all source fixtures.
        var partition=new EawRegulatoryPartition("REF10A-SOURCE",model.CoreProject!.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding?"NonResidential":"Residential",model.CoreProject.RegulatoryContext.BuildingCategory,
            new[]{zid},model.CoreProject,model.OpaqueSolarInputs,model.LightingDefinitions,model.HeatingDhwDefinitions,model.RltDefinitions,model.CoolingDefinitions);
        model=model with {RegulatoryPartitions=new[]{partition}};
        var bound=PhysicalAuthoringRuntime.Bind(model,plan);
        if(bound.HebStudy is not null || bound.InstalledCatalogInputs is null || bound.HeatingDhwDefinitions.Single().DirectEquipmentRows is null ||
            EawFingerprint.Of(bound.HeatingDhwDefinitions.Single() with {DirectEquipmentRows=null})!=EawFingerprint.Of(d) ||
            !ReferenceEquals(bound.HeatingDhwDefinitions,bound.RegulatoryPartitions.Single().HeatingDhwDefinitions))
            throw new InvalidOperationException("REF10A: binding changed source definition or partition authority.");
        var daCalc=new GH_TestDataAccess().WithInput(0,new EawModelGoo(bound)).WithInput(1,true).WithInput(2,"MONTHLY");
        new EawCalculateCompleteComponent().TestSolve(daCalc);
        var result=(daCalc.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
        if(result is not {Status:"Partial",Scenarios.Count:2} || result.IsComplete || result.Scenarios.Any(r=>r.IsComplete||r.AutomaticCompliance) || result.CalculationProfileId!="REF9C-InstalledCatalogHEB-v1")
            throw new InvalidOperationException("REF10A: ordinary Calculate failed: "+daCalc.Data.GetValueOrDefault(1)+" "+string.Join(";",result?.Diagnostics.Select(x=>x.Message)??Array.Empty<string>()));
        var a=result.Scenarios.Single(s=>s.CoreScenario==(source.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate));
        var z=result.Scenarios.Single(s=>s.CoreScenario==H5050ScenarioKind.AllowableReferenceClimate);
        var actual=a.Metrics["HEB"].Values.ToArray();var allowable=z.Metrics["HEB"].Values.ToArray();
        if(actual.Length!=12 || allowable.Length!=12 || actual.Concat(allowable).Any(x=>!double.IsFinite(x)||x<0))throw new InvalidOperationException("REF10A: monthly result invalid.");
        if(source.ClimateBasis==ClimateBasis.Reference)AllowableRk.Add(table,(allowable,z.GrossFloorAreaSquareMetres));
        else if(!AllowableRk.TryGetValue(table,out var saved)||!saved.Values.SequenceEqual(allowable))throw new InvalidOperationException("REF10A: RK allowable depends on actual climate selection.");
        var cached=EnergyAssessmentWorker.Execute(bound,allowInstalledMigration:true);
        if(!cached.WasCacheHit || cached.Result.Data is not {} cd || !cd.Scenarios.Zip(result.Scenarios).All(p=>p.First.Metrics["HEB"].Values.SequenceEqual(p.Second.Metrics["HEB"].Values)))throw new InvalidOperationException("REF10A: worker cache did not return ordinary receipt.");
        var tampered=bound with {RegulatoryPartitions=new[]{bound.RegulatoryPartitions.Single() with {HeatingDhwDefinitions=Array.Empty<H5056HeatingDhwDefinition>()}}};
        var bad=EnergyAssessmentWorker.Execute(tampered,allowInstalledMigration:true);
        if(bad.WasCacheHit || bad.Result.Data?.Status!="Failed")throw new InvalidOperationException("REF10A: stale partition admitted, including possible cache bypass.");
        Console.WriteLine("REF10A_PRODUCTION,"+JsonSerializer.Serialize(new {id,table,basis=source.ClimateBasis.ToString(),area=a.GrossFloorAreaSquareMetres,actual,allowable,zoneManagerPort=true,storedEquipment=true,partitionParity=true,cache=true,stalePartitionRefused=true}));
        return new(true,"EXECUTED_REF10A_PRODUCTION_ACTUAL",actual.Sum()/a.GrossFloorAreaSquareMetres,Array.Empty<string>(),new[]{"NONSTATUTORY"},MonthlyHeb:actual);
    }
}
