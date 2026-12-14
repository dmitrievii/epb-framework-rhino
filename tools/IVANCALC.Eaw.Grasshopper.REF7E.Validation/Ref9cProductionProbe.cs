using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

// Validation-only bridge from the preserved historical source input materializer.
// IDs and expected results are never passed to Production or used to select its operator.
internal static class Ref9cProductionProbe
{
    public static void Check(EawCalculationRequest source, string id,int table,H5050AllowableHwbDiagnostic.DesignBenchmark benchmark,
        H5056ComparisonClimateClasses? rk,H5056ComparisonClimateClasses? sk)
    {
        var method=source.ActualReferenceMethod!;
        var inputs=new H5056InstalledCatalogInputs(method.SourceId,benchmark,method.DesignOutdoorTemperatureCelsius,rk,sk,method.LocalHeatPumpEquipment);
        var model=new EawModel("Source-defined installed catalog plant",Guid.NewGuid().ToString("N"),false) {
            CoreProject=source.Project,ClimateBasis=source.ClimateBasis,AuthoringRoute="AT_NORMATIVE",
            HeatingDhwDefinitions=source.HeatingDhwDefinitions,RltDefinitions=source.RltDefinitions,
            CoolingDefinitions=source.CoolingDefinitions,LightingDefinitions=source.LightingDefinitions,
            OpaqueSolarInputs=source.OpaqueSolarInputs,ThermalBridgeMethod=source.Policies.ThermalBridgeMethod };
        var plan=CatalogAuthoringRuntime.Attach(new EawZoneAssignmentPlan("Installed equipment source",model.ValueFingerprint,false),inputs);
        model=CatalogAuthoringRuntime.Bind(model,plan);
        // Same previously qualified raw office lighting definitions as REF7E, not HEB-derived.
        if(source.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding)
        {
            var v1=benchmark==H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation;
            var lighting=new H5059LightingDefinition(source.Project.UseZones.Single().Id,
                v1?H5059LightingMethod.Benchmark:H5059LightingMethod.FastTrack,1.0,H5059LuminaireType.RasterPrismatic,H5059LampType.LedUnspecified,
                v1?H5059OccupancyControl.ManualOnOff:H5059OccupancyControl.AutoOnDimmed,
                v1?H5059ConstantLightSystem.NonDimmable:H5059ConstantLightSystem.LedL80DimmableEnclosedSurfaceClean,
                !v1,null,null,"B8110-6-2 NWG raw H5059 fixture input");
            model=model with {CoreProject=source.Project with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty},
                LightingDefinitions=new[]{new EawLightingSystemDefinition(lighting,1.0,"B8110 Table 11 standard room load")}};
        }
        try
        {
            // REF9D: transfer complete typed physical characteristics; the production input
            // contains no preset. The fixture ID remains only in the validation output join.
            var d=source.HeatingDhwDefinitions.Single();
            var selection=new H5056InstalledPhysicalSelection(d.ZoneId,d.SourceId,
                H5056PhysicalOperatorResolution.DescribeLegacyOperator(d.Preset),inputs,d.Overrides,
                d.DwellingUnitContext,d.DhwTopology,d.HeatingDistributionAuthoring,d.HeatingStorageAuthoring,d.PhotovoltaicPeakPowerPartition);
            var typedPlan=PhysicalAuthoringRuntime.Attach(new EawZoneAssignmentPlan("Physical input",model.ValueFingerprint,false),selection);
            var declaredModel=PhysicalAuthoringRuntime.Bind(model with {InstalledCatalogInputs=null,HeatingDhwDefinitions=Array.Empty<H5056HeatingDhwDefinition>()},typedPlan);
            var materialized=declaredModel.HeatingDhwDefinitions.Single();
            if(H5056PhysicalOperatorResolution.ResolveTopology(selection.Equipment)!=d.Preset || materialized.DirectEquipmentRows is not {} technology || technology.GeneratorKind!=selection.Equipment.GeneratorKind || technology.Carrier!=selection.Equipment.Carrier || technology.Services!=selection.Equipment.Services ||
               H5056ActualReferenceMethod.IsRoom(materialized)!=H5056ActualReferenceMethod.IsRoom(d.Preset) || H5056ActualReferenceMethod.IsInfrared(materialized)!=H5056ActualReferenceMethod.IsInfrared(d.Preset) ||
               H5056ActualReferenceMethod.IsElectricalHeatPump(materialized)!=H5056ActualReferenceMethod.IsElectricalHeatPump(d.Preset) || H5056ActualReferenceMethod.IsGasAbsorption(materialized)!=H5056ActualReferenceMethod.IsGasAbsorption(d.Preset) ||
               H5056ActualReferenceMethod.IsTertiary(materialized)!=H5056ActualReferenceMethod.IsTertiary(d.Preset) || H5056ActualReferenceMethod.IsTwoPipe(materialized)!=H5056ActualReferenceMethod.IsTwoPipe(d.Preset) ||
               H5056ActualReferenceMethod.IsSolarWoodchip(materialized)!=H5056ActualReferenceMethod.IsSolarWoodchip(d.Preset))throw new InvalidOperationException("REF9F physical topology receipt mismatch");
            if(declaredModel.HeatingDhwDefinitions.Single().DirectEquipmentRows is null || EawFingerprint.Of(declaredModel.HeatingDhwDefinitions.Single() with {DirectEquipmentRows=null})!=EawFingerprint.Of(d))throw new InvalidOperationException("REF9D materialized definition differs from declared source.");
            var declaredDa=new GH_TestDataAccess().WithInput(0,new EawModelGoo(declaredModel)).WithInput(1,true).WithInput(2,"MONTHLY");
            new EawCalculateCompleteComponent().TestSolve(declaredDa);
            var declared=(declaredDa.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
            if(declared is not {Status:"Partial",Scenarios.Count:2} || declared.IsComplete || declared.Scenarios.Any(r=>r.IsComplete||r.AutomaticCompliance))
                throw new InvalidOperationException("REF9D physical source calculation failed: "+declaredDa.Data.GetValueOrDefault(1));
            var component=new EawCalculateCompleteComponent();
            var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY");
            component.TestSolve(da);
            var result=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
            if(result is null || result.CalculationProfileId!="REF9C-InstalledCatalogHEB-v1" || result.Status!="Partial" || result.IsComplete || result.Scenarios.Count!=2 ||
               result.Scenarios.Any(r=>r.IsComplete||r.AutomaticCompliance||r.CarrierLedger.Count!=0||r.RequirementChecks.Count!=0||r.Metrics.ContainsKey("EEB")||r.Metrics.ContainsKey("fGEE")))
                throw new InvalidOperationException("ordinary Result missing/invalid: "+da.Data.GetValueOrDefault(1)+" "+string.Join(";",result?.Diagnostics.Select(d=>d.Message)??Array.Empty<string>()));
            var a=result.Scenarios.Single(s=>s.CoreScenario==(source.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate));
            var z=result.Scenarios.Single(s=>s.CoreScenario==H5050ScenarioKind.AllowableReferenceClimate);
            if(!declared.Scenarios.Zip(result.Scenarios).All(p=>p.First.CoreScenario==p.Second.CoreScenario && p.First.Metrics["HEB"].Values.SequenceEqual(p.Second.Metrics["HEB"].Values)))
                throw new InvalidOperationException("REF9D physical-input HEB parity failed.");
            Console.WriteLine("REF9D_PHYSICAL,"+JsonSerializer.Serialize(new {id,table,physical=true,actual=a.Metrics["HEB"].Values,allowable=z.Metrics["HEB"].Values}));
            var cached=EnergyAssessmentWorker.Execute(model,allowInstalledMigration:true);
            if(!cached.WasCacheHit || cached.Result.Data is not {} cd || !cd.Scenarios.Zip(result.Scenarios).All(p=>p.First.Metrics["HEB"].Values.SequenceEqual(p.Second.Metrics["HEB"].Values)))
                throw new InvalidOperationException("cache parity failure");
            Console.WriteLine("REF9C_PRODUCTION,"+JsonSerializer.Serialize(new {id,table,basis=source.ClimateBasis.ToString(),area=a.GrossFloorAreaSquareMetres,actual=a.Metrics["HEB"].Values,allowable=z.Metrics["HEB"].Values,cache=true}));
            var comparisonSource=source;
            var comparisonModel=declaredModel;
            if(source.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding && source.CoolingDefinitions.Count==0 && source.RltDefinitions.Count==0)
            {
                var officeProject=declaredModel.CoreProject! with {UseZones=declaredModel.CoreProject!.UseZones.Select(x=>x with {IsCooled=false}).ToArray()};
                comparisonModel=declaredModel with {CoreProject=officeProject};
                comparisonSource=source with {Project=officeProject,LightingDefinitions=comparisonModel.LightingDefinitions};
            }
            if(H5050CatalogComparisonEnergy.Supports(comparisonSource))
            {
                var qm=comparisonModel with {InstalledCatalogInputs=comparisonModel.InstalledCatalogInputs! with {IncludeComparativeEnergy=true}};
                var qda=new GH_TestDataAccess().WithInput(0,new EawModelGoo(qm)).WithInput(1,true).WithInput(2,"MONTHLY");
                new EawCalculateCompleteComponent().TestSolve(qda);
                var qr=(qda.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
                if(qr is not {Status:"Partial",Scenarios.Count:2} || qr.IsComplete || qr.CalculationProfileId!=H5050CatalogComparisonEnergy.ProfileId || qr.Scenarios.Any(r=>r.IsComplete||r.AutomaticCompliance||r.RequirementChecks.Count!=0||r.Metrics.ContainsKey("fGEE")))
                    throw new InvalidOperationException("REF9Q comparative Result contract failed: "+qda.Data.GetValueOrDefault(1));
                var qa=qr.Scenarios.Single(r=>r.CoreScenario==a.CoreScenario); var qz=qr.Scenarios.Single(r=>r.CoreScenario==z.CoreScenario);
                var officeComparison=source.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding;
                if(officeComparison){
                    if(!qa.Metrics.ContainsKey("BelEB"))throw new InvalidOperationException("REF9R lighting posting missing");
                    var direct=H5056InstalledCatalogMigration.Calculate(comparisonSource with {ActualReferenceMethod=null},qm.InstalledCatalogInputs!);
                    if(!qa.Metrics["HEB"].Values.SequenceEqual(direct.Actual.MonthlyHebKilowattHours)||!qa.Metrics["EEB"].Values.SequenceEqual(direct.Actual.ComparativeH5050!.FinalEnergyDemand.ToArray()))throw new InvalidOperationException("REF9R office direct/worker parity");
                }
                if((!officeComparison&&(!qa.Metrics["HEB"].Values.SequenceEqual(a.Metrics["HEB"].Values)||!qz.Metrics["HEB"].Values.SequenceEqual(z.Metrics["HEB"].Values)))||qa.CarrierLedger.Count==0||new[]{"EEB","PEB","PEBnr","PEBr","CO2eq"}.Any(k=>!qa.Metrics.ContainsKey(k)))
                    throw new InvalidOperationException("REF9Q HEB or carrier metrics parity failed");
                if(!EnergyAssessmentWorker.Execute(qm,allowInstalledMigration:true).WasCacheHit)throw new InvalidOperationException("REF9Q cache failed");
                Console.WriteLine("REF9Q_GH_PASS,"+JsonSerializer.Serialize(new {id,table,basis=source.ClimateBasis.ToString(),actual=qa.Metrics["HEB"].Values, eeb=qa.Metrics["EEB"].Values,zulEnergy=qz.Metrics.ContainsKey("EEB")}));
                if(H5050CatalogComparisonEnergy.SupportsReferenceVentilation(source))
                {
                    var rm=qm with {InstalledCatalogInputs=qm.InstalledCatalogInputs! with {IncludeReferenceVentilation=true}};
                    var rd=new GH_TestDataAccess().WithInput(0,new EawModelGoo(rm)).WithInput(1,true).WithInput(2,"MONTHLY");
                    new EawCalculateCompleteComponent().TestSolve(rd);
                    var rr=(rd.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
                    var refKind=source.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate;
                    if(rr is not {Status:"Partial",Scenarios.Count:3} || rr.IsComplete || rr.Scenarios.Any(r=>r.IsComplete||r.AutomaticCompliance||r.RequirementChecks.Count!=0))throw new InvalidOperationException("REF9R Ref publication failed: "+rd.Data.GetValueOrDefault(1));
                    var refState=rr.Scenarios.Single(s=>s.CoreScenario==refKind);
                    if(refState.CarrierLedger.Count==0||new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq"}.Any(k=>!refState.Metrics.ContainsKey(k))||!rr.Scenarios.Single(s=>s.CoreScenario==a.CoreScenario).Metrics["HEB"].Values.SequenceEqual(a.Metrics["HEB"].Values)||!rr.Scenarios.Single(s=>s.CoreScenario==z.CoreScenario).Metrics["HEB"].Values.SequenceEqual(z.Metrics["HEB"].Values)||!EnergyAssessmentWorker.Execute(rm,allowInstalledMigration:true).WasCacheHit)throw new InvalidOperationException("REF9R Ref parity/cache failed");
                    Console.WriteLine("REF9R_GH_PASS,"+JsonSerializer.Serialize(new{id,table,basis=source.ClimateBasis.ToString(),heb=refState.Metrics["HEB"].Values,eeb=refState.Metrics["EEB"].Values}));
                    if(source.ClimateBasis==ClimateBasis.Reference)
                    {
                        var sm=rm with {InstalledCatalogInputs=rm.InstalledCatalogInputs! with {IncludeAllClimateStates=true}};
                        var sd=new GH_TestDataAccess().WithInput(0,new EawModelGoo(sm)).WithInput(1,true).WithInput(2,"MONTHLY");
                        new EawCalculateCompleteComponent().TestSolve(sd);
                        var sr=(sd.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
                        if(sr is not {Status:"Partial",Scenarios.Count:6}||sr.Scenarios.Select(x=>x.CoreScenario).Distinct().Count()!=6||sr.Scenarios.Any(r=>r.IsComplete||r.AutomaticCompliance||r.RequirementChecks.Count!=0||r.CarrierLedger.Count==0||new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq"}.Any(k=>!r.Metrics.ContainsKey(k)))||!EnergyAssessmentWorker.Execute(sm,allowInstalledMigration:true).WasCacheHit)throw new InvalidOperationException("REF9R six-state Calculate failed: "+sd.Data.GetValueOrDefault(1));
                        var skZ=sr.Scenarios.Single(x=>x.CoreScenario==H5050ScenarioKind.AllowableSiteClimate);
                        if(skZ.Metrics["HEB"].Values.SequenceEqual(qz.Metrics["HEB"].Values))throw new InvalidOperationException("REF9R site reference copied RK");
                        if(!sr.Scenarios.Single(x=>x.CoreScenario==H5050ScenarioKind.AllowableReferenceClimate).Metrics["HEB"].Values.SequenceEqual(qz.Metrics["HEB"].Values)||!sr.Scenarios.Single(x=>x.CoreScenario==a.CoreScenario).Metrics["HEB"].Values.SequenceEqual(a.Metrics["HEB"].Values))throw new InvalidOperationException("REF9R six-state RK parity");
                        Console.WriteLine("REF9R_SIX_PASS,"+JsonSerializer.Serialize(new{id,table,states=sr.Scenarios.Select(x=>new{kind=x.CoreScenario.ToString(),heb=x.Metrics["HEB"].Values,eeb=x.Metrics["EEB"].Values})}));
                    }
                }
            }
            if((table==5 || table==6) && source.ClimateBasis==ClimateBasis.Reference)
            {
                var e=selection.Equipment;
                void CheckVariation(string name,H5056PhysicalEquipmentCharacteristics equipment)
                {
                    var edit=selection with {Equipment=equipment};
                    var editPlan=PhysicalAuthoringRuntime.Attach(new EawZoneAssignmentPlan("Direct physical edit",model.ValueFingerprint,false),edit);
                    var editModel=PhysicalAuthoringRuntime.Bind(model with {InstalledCatalogInputs=null,HeatingDhwDefinitions=Array.Empty<H5056HeatingDhwDefinition>()},editPlan);
                    var eda=new GH_TestDataAccess().WithInput(0,new EawModelGoo(editModel)).WithInput(1,true).WithInput(2,"MONTHLY");
                    new EawCalculateCompleteComponent().TestSolve(eda);
                    var er=(eda.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
                    if(er is not {Status:"Partial",Scenarios.Count:2} || er.IsComplete || er.Scenarios[0].Metrics["HEB"].Values.SequenceEqual(a.Metrics["HEB"].Values) || !er.Scenarios[1].Metrics["HEB"].Values.SequenceEqual(z.Metrics["HEB"].Values))
                        throw new InvalidOperationException("REF9G "+name+" variation failed: "+eda.Data.GetValueOrDefault(1));
                    if(!EnergyAssessmentWorker.Execute(editModel,allowInstalledMigration:true).WasCacheHit)throw new InvalidOperationException("REF9G edit cache failed");
                    Console.WriteLine("REF9G_VARIATION_PASS,"+JsonSerializer.Serialize(new {id,name,actual=er.Scenarios[0].Metrics["HEB"].Values,allowable=er.Scenarios[1].Metrics["HEB"].Values,oldActual=a.Metrics["HEB"].Values,oldAllowable=z.Metrics["HEB"].Values}));
                }
                if(table==5)CheckVariation("generator_rating",e with {Generation=e.Generation! with {NominalPowerPerSystemKilowatts=e.Generation!.NominalPowerPerSystemKilowatts*1.5}});
                CheckVariation("auxiliary_age",e with {Auxiliaries=e.Auxiliaries! with {ComponentAge=H5056AuxiliaryComponentAge.From2004}});
                if(table==5)
                {
                    CheckVariation("heating_main_insulation",e with {Distribution=e.Distribution! with {DistributionInsulation=H5056PipeInsulationRatio.None}});
                    CheckVariation("dhw_storage_volume",e with {Dhw=e.Dhw! with {StorageVolumeLitres=500}});
                }
                else
                    CheckVariation("heating_branch_insulation",e with {Distribution=e.Distribution! with {BranchInsulation=H5056PipeInsulationRatio.ThreeThirds}});
                void Reject(Action action){try{action();}catch(InvalidOperationException){return;}throw new InvalidOperationException("REF9G negative check failed");}
                Reject(()=>H5056PhysicalOperatorResolution.ResolveDirect(e with {Generation=e.Generation! with {NominalPowerPerSystemKilowatts=double.NaN}}));
                if(table==6)
                {
                    Reject(()=>H5056PhysicalOperatorResolution.ResolveDirect(e with {Dhw=e.Dhw! with {StorageVolumeLitres=300}}));
                    Reject(()=>H5056PhysicalOperatorResolution.ResolveDirect(e with {Generation=e.Generation! with {NominalPowerPerSystemKilowatts=36}}));
                }
                else
                {
                    var edit=(selection with {Equipment=e with {Generation=e.Generation! with {NominalPowerPerSystemKilowatts=18}}}).Materialize();
                    Reject(()=>H5056PhysicalOperatorResolution.ValidateBoundRows(edit with {Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:12)}));
                    var pipe=(selection with {Equipment=e with {Distribution=e.Distribution! with {DistributionInsulation=H5056PipeInsulationRatio.None}}}).Materialize();
                    Reject(()=>H5056PhysicalOperatorResolution.ValidateBoundRows(pipe with {HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionInsulation:H5056PipeInsulationRatio.OneThird)}));
                }
                Console.WriteLine("REF9G_NEGATIVE_PASS,"+id);
            }
            if(table==6 && source.ClimateBasis==ClimateBasis.Reference)
            {
                // Same model identity, changed source criterion -> distinct cache key;
                // legacy route must not be used to replace a rejected catalog calculation.
                var changed=model with {InstalledCatalogInputs=inputs with {DesignBenchmark=benchmark==H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation?H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding:H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation}};
                var second=EnergyAssessmentWorker.Execute(changed,allowInstalledMigration:true);
                if(second.WasCacheHit || second.Result.Data?.Status!="Partial" || second.Result.Data.Scenarios[1].Metrics["HEB"].Values.SequenceEqual(z.Metrics["HEB"].Values))throw new InvalidOperationException("cache source sensitivity failure");
                var invalid=model with {InstalledCatalogInputs=inputs with {SiteDesignOutdoorTemperatureCelsius=double.NaN}};
                // invalid source is rejected in the solver (rather than a legacy fallback).
                var rejected=EnergyAssessmentWorker.Execute(invalid,allowInstalledMigration:true);
                if(rejected.WasCacheHit || rejected.ReferenceCompatible is not null || rejected.Result.Data?.Status!="Failed")throw new InvalidOperationException("invalid source accepted");
                var conflicting=EnergyAssessmentWorker.Execute(model with {HebStudy=EawHebStudy.FromSettings(EawReferenceCompatibleSettings.FromRequest(source))},allowInstalledMigration:true);
                if(conflicting.ReferenceCompatible is not null || conflicting.Result.Data?.Status!="Failed")throw new InvalidOperationException("competing study accepted");
                Console.WriteLine("REF9C_NEGATIVE_PASS,source criterion cache separation; invalid source refused; competing study refused");
                void Refuse(Action act){try{act();}catch(InvalidOperationException){return;}throw new InvalidOperationException("REF9D invalid owner or physical input admitted");}
                Refuse(()=>PhysicalAuthoringRuntime.Attach(typedPlan,selection));
                Refuse(()=>PhysicalAuthoringRuntime.Bind(model,typedPlan));
                Refuse(()=>PhysicalAuthoringRuntime.Bind(model with {InstalledCatalogInputs=null,HeatingDhwDefinitions=new[]{d with {SourceId="Conflicting owner"}}},typedPlan));
                Refuse(()=>H5056PhysicalOperatorResolution.Resolve(selection.Equipment with {ThermalAndRenewableParameters=selection.Equipment.ThermalAndRenewableParameters with {HeatingFlowTemperatureCelsius=12345}}));
                Refuse(()=>CatalogAuthoringRuntime.Attach(typedPlan,inputs));
                Console.WriteLine("REF9D_NEGATIVE_PASS,duplicate; competing catalog; conflicting source; unsupported physical input; competing attach");
                // A physically changed room-control class is not an exact legacy signature.
                var changedControl=selection with {Equipment=selection.Equipment with {Emission=selection.Equipment.Emission with {RoomControlType=H5056RoomControlType.ManualValves}}};
                Refuse(()=>H5056PhysicalOperatorResolution.Resolve(changedControl.Equipment));
                var changedPlan=PhysicalAuthoringRuntime.Attach(new EawZoneAssignmentPlan("Changed control",model.ValueFingerprint,false),changedControl);
                var changedModel=PhysicalAuthoringRuntime.Bind(model with {InstalledCatalogInputs=null,HeatingDhwDefinitions=Array.Empty<H5056HeatingDhwDefinition>()},changedPlan);
                var changedRows=changedModel.HeatingDhwDefinitions.Single().DirectEquipmentRows!;
                if(changedRows.Emission.RoomControlType!=H5056RoomControlType.ManualValves || changedRows.Emission.SourceTranscribed)throw new InvalidOperationException("REF9E direct control receipt wrong");
                var directDa=new GH_TestDataAccess().WithInput(0,new EawModelGoo(changedModel)).WithInput(1,true).WithInput(2,"MONTHLY");
                new EawCalculateCompleteComponent().TestSolve(directDa);
                var direct=(directDa.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
                if(direct is not {Status:"Partial",Scenarios.Count:2} || direct.IsComplete || direct.Scenarios[0].Metrics["HEB"].Values.SequenceEqual(a.Metrics["HEB"].Values) || !direct.Scenarios[1].Metrics["HEB"].Values.SequenceEqual(z.Metrics["HEB"].Values))
                    throw new InvalidOperationException("REF9E changed physical control must affect Actual, not independent Zul.");
                // REF7 actual comparison rejects standalone legacy emission overlays. The
                // new direct row is the admitted physical parameter. Verify the direction
                // from the existing Eq.65 Table 22 coefficients, not a fixture target.
                if(H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(H5056RoomControlType.ManualValves)<=H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(selection.Equipment.Emission.RoomControlType) || direct.Scenarios[0].Metrics["HEB"].Values.Sum()<=a.Metrics["HEB"].Values.Sum())
                    throw new InvalidOperationException("REF9E manual control sensitivity wrong");
                var guiOwner=d with {HeatingEmissionAuthoring=new H5056HeatingEmissionAuthoringDefinition(RoomControlType:H5056RoomControlType.ManualValves,SourceId:"ZONE_MANAGER: explicit control")};
                var guiModel=PhysicalAuthoringRuntime.Bind(model with {InstalledCatalogInputs=null,HeatingDhwDefinitions=new[]{guiOwner}},typedPlan);
                var guiDa=new GH_TestDataAccess().WithInput(0,new EawModelGoo(guiModel)).WithInput(1,true).WithInput(2,"MONTHLY");
                new EawCalculateCompleteComponent().TestSolve(guiDa);
                var gui=(guiDa.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
                if(gui is not {Status:"Partial",Scenarios.Count:2} || !direct.Scenarios.Zip(gui.Scenarios).All(p=>p.First.Metrics["HEB"].Values.SequenceEqual(p.Second.Metrics["HEB"].Values)))throw new InvalidOperationException("REF9E zone control binding parity failed");
                var cachedDirect=EnergyAssessmentWorker.Execute(changedModel,allowInstalledMigration:true);
                if(!cachedDirect.WasCacheHit)throw new InvalidOperationException("REF9E direct row cache readback failed");
                var badRows=changedRows with {Defaults=changedRows.Defaults with {HeatingFlowTemperatureCelsius=12345}};
                var badModel=changedModel with {HeatingDhwDefinitions=new[]{changedModel.HeatingDhwDefinitions.Single() with {DirectEquipmentRows=badRows}}};
                var rejectedDirect=EnergyAssessmentWorker.Execute(badModel,allowInstalledMigration:true);
                if(rejectedDirect.WasCacheHit || rejectedDirect.Result.Data?.Status!="Failed")throw new InvalidOperationException("REF9E mutated row bypassed validation");
                // REF9F: independent Table 24 accounting authoring, no topology remap.
                var accounting=selection with {Equipment=selection.Equipment with {Emission=selection.Equipment.Emission with {HeatingCostAccountingType=H5056HeatingCostAccountingType.FlatRate}}};
                if(H5056PhysicalOperatorResolution.ResolveTopology(accounting.Equipment)!=d.Preset || H5056PhysicalOperatorResolution.ResolveDirect(accounting.Equipment)!=d.Preset)
                    throw new InvalidOperationException("REF9F: accounting changed technology selection");
                Refuse(()=>H5056PhysicalOperatorResolution.Resolve(accounting.Equipment));
                Refuse(()=>H5056PhysicalOperatorResolution.ResolveTopology(accounting.Equipment with {Carrier=H5056EnergyCarrier.Hydrogen}));
                var unsupported=accounting.Equipment with {ThermalAndRenewableParameters=accounting.Equipment.ThermalAndRenewableParameters with {HeatingFlowTemperatureCelsius=12345}};
                if(H5056PhysicalOperatorResolution.ResolveTopology(unsupported)!=d.Preset)throw new InvalidOperationException("REF9F: numeric value incorrectly selected route");
                Refuse(()=>H5056PhysicalOperatorResolution.ResolveDirect(unsupported));
                var accPlan=PhysicalAuthoringRuntime.Attach(new EawZoneAssignmentPlan("Changed accounting",model.ValueFingerprint,false),accounting);
                var accModel=PhysicalAuthoringRuntime.Bind(model with {InstalledCatalogInputs=null,HeatingDhwDefinitions=Array.Empty<H5056HeatingDhwDefinition>()},accPlan);
                if(accModel.HeatingDhwDefinitions.Single().DirectEquipmentRows!.Emission.SourceTranscribed)throw new InvalidOperationException("REF9F: changed row borrowed source receipt");
                var accDa=new GH_TestDataAccess().WithInput(0,new EawModelGoo(accModel)).WithInput(1,true).WithInput(2,"MONTHLY");
                new EawCalculateCompleteComponent().TestSolve(accDa);
                var acc=(accDa.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
                if(acc is not {Status:"Partial",Scenarios.Count:2} || acc.Scenarios[0].Metrics["HEB"].Values.Sum()<=a.Metrics["HEB"].Values.Sum() || !acc.Scenarios[1].Metrics["HEB"].Values.SequenceEqual(z.Metrics["HEB"].Values))
                    throw new InvalidOperationException("REF9F: independent accounting sensitivity or Zul isolation failure");
                var accGuiOwner=d with {HeatingEmissionAuthoring=new H5056HeatingEmissionAuthoringDefinition(HeatingCostAccountingType:H5056HeatingCostAccountingType.FlatRate,SourceId:"ZONE_MANAGER: explicit accounting")};
                var accGuiModel=PhysicalAuthoringRuntime.Bind(model with {InstalledCatalogInputs=null,HeatingDhwDefinitions=new[]{accGuiOwner}},typedPlan);
                var accGuiDa=new GH_TestDataAccess().WithInput(0,new EawModelGoo(accGuiModel)).WithInput(1,true).WithInput(2,"MONTHLY");
                new EawCalculateCompleteComponent().TestSolve(accGuiDa);
                var accGui=(accGuiDa.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
                if(accGui is not {Status:"Partial",Scenarios.Count:2} || !acc.Scenarios.Zip(accGui.Scenarios).All(p=>p.First.Metrics["HEB"].Values.SequenceEqual(p.Second.Metrics["HEB"].Values)))
                    throw new InvalidOperationException("REF9F: editor accounting binding parity failure");
                if(!EnergyAssessmentWorker.Execute(accModel,allowInstalledMigration:true).WasCacheHit)throw new InvalidOperationException("REF9F: accounting cache failed");
                var wrongTech=accModel.HeatingDhwDefinitions.Single();
                var forged=accModel with {HeatingDhwDefinitions=new[]{wrongTech with {DirectEquipmentRows=wrongTech.DirectEquipmentRows! with {Carrier=H5056EnergyCarrier.Hydrogen}}}};
                var wrong=EnergyAssessmentWorker.Execute(forged,allowInstalledMigration:true);
                if(wrong.WasCacheHit || wrong.Result.Data?.Status!="Failed")throw new InvalidOperationException("REF9F: forged technology bypassed worker validation");
                Console.WriteLine("REF9F_ACCOUNTING_PASS,"+JsonSerializer.Serialize(new {id,actual=acc.Scenarios[0].Metrics["HEB"].Values,allowable=acc.Scenarios[1].Metrics["HEB"].Values,oldActual=a.Metrics["HEB"].Values,oldAllowable=z.Metrics["HEB"].Values}));
                Console.WriteLine("REF9E_DIRECT_PASS,"+JsonSerializer.Serialize(new {id,actual=direct.Scenarios[0].Metrics["HEB"].Values,allowable=direct.Scenarios[1].Metrics["HEB"].Values,oldActual=a.Metrics["HEB"].Values,oldAllowable=z.Metrics["HEB"].Values}));
            }
        }
        catch(Exception ex)
        {
            Console.WriteLine("REF9C_PRODUCTION_ERROR,"+JsonSerializer.Serialize(new {id,table,error=ex.ToString()}));
        }
    }
}
