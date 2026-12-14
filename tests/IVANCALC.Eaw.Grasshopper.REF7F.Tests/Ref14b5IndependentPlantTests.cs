using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Eaw.BuildingIntegration;
using System.Reflection;
using GH_IO.Serialization;
using Grasshopper.Kernel;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;

internal static class Ref14b5IndependentPlantTests
{
    public static void Run(EawCalculationRequest request,EawOrchestrationResult parent)
    {
        int n=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS REF14B5: "+name);n++;}
        bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<1e-6;
        var original=request.Project;var ids=original.UseZones.Select(z=>z.Id).ToArray();
        ZoneId Z(ZoneId id)=>new("B-"+id.Value);
        var project=original with{Location=new ClimateLocation("Aalfang",null,547,ClimateRegion.North,7201),
            Building=original.Building with{ConditionedGrossFloorAreaSquareMetres=original.Building.ConditionedGrossFloorAreaSquareMetres*2,ConditionedGrossVolumeCubicMetres=original.Building.ConditionedGrossVolumeCubicMetres*2,ThermalEnvelopeAreaSquareMetres=original.Building.ThermalEnvelopeAreaSquareMetres*2},
            UseZones=original.UseZones.Concat(original.UseZones.Select(z=>z with{Id=Z(z.Id),Name="B-"+z.Name})).ToArray(),
            OpaqueElements=original.OpaqueElements.Concat(original.OpaqueElements.Select(x=>x with{ZoneId=Z(x.ZoneId),Id=new ElementId("B-"+x.Id.Value)})).ToArray(),
            TransparentElements=original.TransparentElements.Concat(original.TransparentElements.Select(x=>x with{ZoneId=Z(x.ZoneId),Id=new ElementId("B-"+x.Id.Value)})).ToArray(),
            LinearThermalBridges=original.LinearThermalBridges.Concat(original.LinearThermalBridges.Select(x=>x with{ZoneId=Z(x.ZoneId),Id=new ElementId("B-"+x.Id.Value)})).ToArray(),
            PointThermalBridges=original.PointThermalBridges.Concat(original.PointThermalBridges.Select(x=>x with{ZoneId=Z(x.ZoneId),Id=new ElementId("B-"+x.Id.Value)})).ToArray(),
            AirTightnessDefinitions=original.AirTightnessDefinitions.Select(x=>x with{ReferenceVolumeCubicMetres=x.ReferenceVolumeCubicMetres*2,ZoneIds=x.ZoneIds.Concat(x.ZoneIds.Select(Z)).ToArray()}).ToArray(),
            VentilationDefinitions=original.VentilationDefinitions.Select(x=>x with{ZoneIds=x.ZoneIds.Concat(x.ZoneIds.Select(Z)).ToArray()}).ToArray()};
        var a=request.SharedMonthlyPlan! with{CalculateBothActualClimates=false,IncludeReferenceVentilation=false,IncludeAllowableDesign=false,UseZoneBasedReferenceTopology=false,ReferencePipeAllocation=null,FuelCarrier=H5056EnergyCarrier.NaturalGas,HigherToLowerHeatingValueFactor=0,HeatingPumpHours=Array.Empty<double>(),HeatingPumpRating=new("G",12,"synthetic service rating")};
        var o=a.Owner;
        string S(string id)=>"B-"+id;
        string[] SS(IEnumerable<string> x)=>x.Select(S).ToArray();
        B.ComponentBoundary Boundary(B.ComponentBoundary b)=>b with{Shares=b.Shares.Select(s=>s with{ZoneId=Z(s.ZoneId)}).ToArray(),HeatRecipient=b.HeatRecipient is ZoneId z?Z(z):null};
        var b=a with{Owner=o with{BuildingEquipment=o.BuildingEquipment.Select(x=>x with{Id=S(x.Id),PlantIds=SS(x.PlantIds),ServedZoneIds=SS(x.ServedZoneIds)}).ToArray(),ZoneEmitters=o.ZoneEmitters.Select(x=>x with{ZoneId=S(x.ZoneId),EmissionId=S(x.EmissionId),PlantIds=SS(x.PlantIds),CircuitIds=SS(x.CircuitIds),GeneratorIds=SS(x.GeneratorIds),StorageIds=SS(x.StorageIds)}).ToArray()},
            Emissions=a.Emissions.Select(e=>e with{Id=Z(e.Id)}).ToArray(),Physical=a.Physical with{HeatingCircuit=Boundary(a.Physical.HeatingCircuit),DhwCircuit=Boundary(a.Physical.DhwCircuit),DhwStorage=Boundary(a.Physical.DhwStorage)},HeatingPumpRating=a.HeatingPumpRating! with{GeneratorPhysicalId="B-G"}};
        var group=new H5056IndependentMonthlyPlantGroups(new[]{a,b});
        var basis=request with{Project=project,SharedMonthlyPlan=null,IndependentMonthlyPlantGroups=group};
        EawOrchestrationResult Solve(EawCalculationRequest r){var result=new At2025EawCalculationOrchestrator().Calculate(r);if(result.Exception is not null||result.IndependentMonthlyPlantSettlement is null)throw new Exception(result.Stage+" "+result.Exception+" "+string.Join("; ",result.Diagnostics.Select(d=>d.ToString())));return result;}
        var run=Solve(basis);var receipt=run.IndependentMonthlyPlantSettlement!;
        Check(run.MonthlyDemand!.Zones.Count==4&&run.H5056DhwPreBalance!.Zones.Count==4&&run.H5056HeatingPeriods!.Zones.Count==4,"one full-building thermal balance and four unique pre-balance/period rows");
        Check(receipt.Groups.Count==2&&receipt.Groups.Select(g=>g.PlantId).Distinct().Count()==2,"two independent physical plant owners");
        Check(run.H5056HeatingDhw is null&&run.SharedMonthlyHeb is null&&run.H5050FinalEnergy is null&&!receipt.StatutoryAdmission,"no duplicate legacy or national posting");
        Check(receipt.Groups[0].Balance.Heb.ToArray().Zip(receipt.Groups[1].Balance.Heb.ToArray()).All(x=>Near(x.First,x.Second)),"identical plant/zone copies produce equal monthly HEB");
        var single=new At2025EawCalculationOrchestrator().Calculate(request with{Project=original with{Location=project.Location},SharedMonthlyPlan=a});
        if(single.Exception is not null||single.SharedMonthlyHeb is null)throw new Exception("single reference "+single.Exception);
        Check(receipt.Groups.All(g=>g.Balance.Heb.ToArray().Zip(single.SharedMonthlyHeb.Heb.ToArray()).All(x=>Near(x.First,x.Second))),"each group equals independent legacy single-plant control for identical duplicated thermal fixture");
        Check(receipt.Actual.HouseholdOrOperationalElectricity.ToArray().Zip(single.SharedMonthlyComparison!.HouseholdOrOperationalElectricity.ToArray()).All(x=>Near(x.First,2*x.Second)),"household load counted once for full BGF");
        Check(receipt.Actual.Ledger.Flows.Count==7&&receipt.Actual.Ledger.Flows.Select(f=>f.SourceId).Distinct().Count()==7,"one flow per group/service and household row");
        Check(Enumerable.Range(0,12).All(m=>Near(receipt.Actual.FinalEnergyDemand[m],2*single.SharedMonthlyComparison.FinalEnergyDemand[m])),"duplicate identical plants close whole-building EEB");
        // Use the existing physical pellet equipment source, not a case ID dispatch.
        var pellet=H5056PhysicalOperatorResolution.DescribeLegacyOperator(H5056HeatingDhwPreset.EfhPelletLowTemperature70_55);
        var bp=b with{FuelCarrier=H5056EnergyCarrier.Biomass,Generator=pellet.Generation! with{NominalPowerPerSystemKilowatts=b.Generator.NominalPowerPerSystemKilowatts},Auxiliary=pellet.Auxiliaries! with{HasHydronicHeatingDistributionPump=true,HasDhwCirculationPump=b.Physical.DhwNetwork.HasCirculation,HasDhwStorageChargingPump=true,HasDhwHeatExchangerChargingPump=false,HasHeatingStorageChargingPump=false,HasFanCoilEmission=false}};
        var mixed=group with{Groups=new[]{a,bp}};
        var pair=H5056IndependentMonthlyPlantGroups.CalculateActualPair(basis with{IndependentMonthlyPlantGroups=mixed});
        Check(pair.Count==2&&pair[0].Request.ClimateBasis==ClimateBasis.Reference&&pair[1].Request.ClimateBasis==ClimateBasis.Site,"independent RK and SK full-building runs");
        foreach(var state in pair){var r=state.IndependentMonthlyPlantSettlement!;Check(r.Actual.Ledger.Flows.Count(f=>f.Carrier==H5050EnergyCarrier.GaseousFossil)==2&&r.Actual.Ledger.Flows.Count(f=>f.Carrier==H5050EnergyCarrier.SolidBiogenic)==2,"mixed carriers preserved "+state.Request.ClimateBasis);Check(Enumerable.Range(0,12).All(m=>Near(r.Actual.HeatingEnergyDemand[m],r.Groups.Sum(g=>g.Balance.Heb[m]))),"monthly HEB closure "+state.Request.ClimateBasis);}
        var report=H5056IndependentMonthlyPlantGroups.Report(pair.Select(r=>r.IndependentMonthlyPlantSettlement!));
        Check(report.States.Count==6&&report.States.Count(s=>s.PublishedEnergy is not null)==2&&report.States.Count(s=>s.Status=="HOLD")==4&&report.RkRequirement is null,"Actual pair only; Ref/Zul explicitly HOLD");
        var homogeneous=H5050IndependentProductionExecution.Calculate(basis);
        var multi=H5050IndependentProductionExecution.Calculate(basis with{IndependentMonthlyPlantGroups=mixed});
        Console.WriteLine("REF14B6 homogeneous statuses: "+string.Join("; ",homogeneous.SixState.States.Select(s=>s.Scenario+"="+s.Status+" "+string.Join(" ",s.Holds))));
        Console.WriteLine("REF14B6 mixed statuses: "+string.Join("; ",multi.SixState.States.Select(s=>s.Scenario+"="+s.Status+" "+string.Join(" ",s.Holds))));
        Check(multi.ReferenceRuns.Count==2&&multi.SixState.States.Count(s=>s.PublishedEnergy is not null)==4,"REF14B6 mixed independent reference-ventilation pair");
        Check(multi.ReferenceRuns.All(r=>r.IndependentMonthlyPlantSettlement!.Actual.Scenario is (H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate)&&r.IndependentMonthlyPlantSettlement.Groups.Count==2),"REF14B6 reference runs use installed groups and independent ventilation");
        Check(multi.ActualRuns.Zip(pair).All(x=>x.First.IndependentMonthlyPlantSettlement!.Actual.FinalEnergyDemand.ToArray().SequenceEqual(x.Second.IndependentMonthlyPlantSettlement!.Actual.FinalEnergyDemand.ToArray())),"REF14B6 previous actual pair bit-identical");
        Check(multi.Thermal is not null&&multi.SixState.RkRequirement is {AllowableEeb:null,AllowablePeb:null,NormativeLimitAvailable:false}&&multi.Allowable is null,"REF14B6 mixed carrier thermal-only requirement, no arbitrary reference fuel");
        Check(homogeneous.Thermal is not null&&homogeneous.Allowable is not null&&homogeneous.ReferenceRuns.Count==2,"REF14B6 independently generated homogeneous reference plant");
        Check(homogeneous.Allowable!.Generator.NominalPowerPerSystemKilowatts>0&&homogeneous.Allowable.ReferenceAreaSquareMetres==project.Building.ConditionedGrossFloorAreaSquareMetres*.8,"REF14B6 independent full-building reference rating and BF");
        Check(Near(multi.Thermal!.Iteration.TargetAnnualHeatingDemand,homogeneous.Thermal!.Iteration.TargetAnnualHeatingDemand),"REF14B6 allowable thermal target independent of installed fuel");
        var ratingChanged=H5050IndependentProductionExecution.Calculate(basis with{IndependentMonthlyPlantGroups=new(new[]{a with{Generator=a.Generator with{NominalPowerPerSystemKilowatts=a.Generator.NominalPowerPerSystemKilowatts+8}},b})});
        Check(ratingChanged.Allowable is not null&&ratingChanged.Allowable.Generator==homogeneous.Allowable.Generator&&ratingChanged.Allowable.Dimensions==homogeneous.Allowable.Dimensions,"REF14B6 reference generator and geometry independent of installed rating");
        Check(homogeneous.Allowable.FullReferenceEnergyAvailable&&homogeneous.SixState.AllSixPublished&&!homogeneous.SixState.AllSixSourceClosed,"REF14B6 homogeneous six comparative states only");
        Check(homogeneous.SixState.RkRequirement is {AllowableEeb:not null,AllowablePeb:not null,NormativeLimitAvailable:false},"REF14B6 homogeneous RK EEB/PEB independent comparative requirement");
        Check(homogeneous.Allowable.ReferenceEnergy!.Scenario.FinalEnergyDemand.ToArray().SequenceEqual(ratingChanged.Allowable!.ReferenceEnergy!.Scenario.FinalEnergyDemand.ToArray())&&homogeneous.Allowable.SiteEnergy!.Scenario.FinalEnergyDemand.ToArray().SequenceEqual(ratingChanged.Allowable.SiteEnergy!.Scenario.FinalEnergyDemand.ToArray()),"REF14B6 homogeneous Zul pair independent of installed rating");
        var changed=Solve(basis with{IndependentMonthlyPlantGroups=mixed with{Groups=new[]{a,bp with{Physical=bp.Physical with{MainLengthMetres=bp.Physical.MainLengthMetres+10}}}}});
        var before=pair[0].IndependentMonthlyPlantSettlement!;var after=changed.IndependentMonthlyPlantSettlement!;
        Check(before.Groups[0].Balance.Heb.ToArray().SequenceEqual(after.Groups[0].Balance.Heb.ToArray()),"independent group edit does not alter other owner HEB");
        Check(!before.Groups[1].Balance.Heb.ToArray().SequenceEqual(after.Groups[1].Balance.Heb.ToArray()),"pipe length edit changes assigned owner HEB");
        void Reject(H5056IndependentMonthlyPlantGroups source,string name){var r=new At2025EawCalculationOrchestrator().Calculate(basis with{IndependentMonthlyPlantGroups=source});Check(r.Exception is InvalidOperationException&&r.IndependentMonthlyPlantSettlement is null,name);}
        Reject(new(new[]{a,a}),"duplicate zone/asset ownership rejected");
        Reject(new(new[]{a}),"incomplete group roster rejected");
        Reject(new(new[]{a,b with{Owner=b.Owner with{BuildingEquipment=b.Owner.BuildingEquipment.Select(e=>e.Kind=="Generator"?e with{Id="G"}:e).ToArray()}}}),"duplicate physical generator ID rejected");
        Reject(new(new[]{a,b with{Physical=b.Physical with{DhwStorage=b.Physical.DhwStorage with{HeatRecipient=ids[0]}}}}),"cross-group recovery host rejected");
        Reject(new(new[]{a,b with{HeatingPumpRating=null,HeatingPumpHours=Enumerable.Repeat(100d,12).ToArray()}}),"fixed pump hours cannot supply both independent climates");
        Reject(new(new[]{a,b with{IncludeAllowableDesign=true}}),"unqualified independent allowable design rejected");
        bool competing=false;try{_=new At2025EawCalculationOrchestrator().Calculate(basis with{SharedMonthlyPlan=a});}catch(InvalidOperationException){competing=true;}Check(competing,"competing legacy monthly owner rejected");
        var snapshot=new BuildingModelSnapshot{ModelId="REF14B5-FOUR",IsValid=true,
            Buildings=new[]{new BuildingRecord{BuildingId=a.BuildingId,GeometryRevision="G",VolumeM3=project.UseZones.Sum(z=>z.ConditionedGrossVolumeCubicMetres),ZoneIds=project.UseZones.Select(z=>z.Id.Value).ToArray()}},
            Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId=a.BuildingId,LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=project.UseZones.Select(z=>z.Id.Value).ToArray()}},
            Zones=project.UseZones.Select((z,i)=>new ZoneRecord{ZoneId=z.Id.Value,BuildingId=a.BuildingId,StoreyId="S",GeometryRevision="ZG"+i,LevelIndex=0,ComponentIndex=i,ExternalKey=z.Name,VolumeM3=z.ConditionedGrossVolumeCubicMetres,FloorAreaM2=z.ConditionedGrossFloorAreaSquareMetres}).ToArray(),
            Boundaries=project.UseZones.Select(z=>new BoundaryRecord{BoundaryId="PORT-"+z.Id.Value,BuildingId=a.BuildingId,StoreyId="S",ZoneId=z.Id.Value,GeometryRevision="BG",Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=60,NetOpaqueAreaM2=60,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3}).ToArray()};
        EawZoneAssignmentPlan Plan(ZoneManagerComponent m){var da=new GH_TestDataAccess().WithInput(0,snapshot);m.TestSolve(da);return (EawZoneAssignmentPlan)da.Data[0]!;}
        object? Edit(ZoneManagerComponent m,string method,params object?[] args)=>typeof(ZoneManagerComponent).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(m,args);
        void Configure(ZoneManagerComponent m){_=Plan(m);Edit(m,"ActivateSet","Default");Edit(m,"SetProfile",project.UseZones[0].UsageProfileId.Value);Edit(m,"SetMode","Systems");Edit(m,"ActivateSet","Default");Edit(m,"SetSystemService","Heating","NOT_INSTALLED");Edit(m,"SetSystemService","Cooling","NOT_INSTALLED");Edit(m,"SetSystemService","Ventilation","NATURAL");_=Plan(m);}
        var manager=new ZoneManagerComponent();Configure(manager);var blank=Plan(manager);
        var text=IndependentPlantAuthoring.Serialize(mixed);
        Check(EawFingerprint.Of(IndependentPlantAuthoring.Parse(text))==EawFingerprint.Of(mixed.Freeze()),"typed mixed group contract round trip");
        var created=IndependentPlantAuthoring.Create(blank,new[]{MonthlyEquipmentAuthoring.SerializeShared(a),MonthlyEquipmentAuthoring.SerializeShared(bp)});
        Check(EawFingerprint.Of(IndependentPlantAuthoring.Parse(created))==EawFingerprint.Of(mixed.Freeze()),"Building group creation transaction preserves physical input");
        Edit(manager,"SaveBuildingEquipment",created);var saved=Plan(manager);
        Check(saved.IndependentMonthlyPlantGroups is not null&&saved.BuildingOwnershipView!.BuildingEquipment.Count==10&&saved.SharedMonthlyPlan is null,"Zone Manager saves one group contract with ten physical assets");
        var graph=PhysicalGraphExecution.Describe(saved);
        Check(graph.ExecutionRoute==PhysicalGraphExecution.Route.IndependentGroups&&graph.Nodes.Count(x=>x.Kind=="Generator")==2,"ordinary physical graph exposes two generator owners");
        var chunk=new GH_Chunk();Edit(manager,"WriteMonthlyEquipment",chunk);var reopened=new ZoneManagerComponent();Configure(reopened);Edit(reopened,"ReadMonthlyEquipment",chunk);var restored=Plan(reopened);
        var canonical=CanonicalEquipment.Resolve(restored);
        Check(canonical.MonthlyRoute==PhysicalGraphExecution.Route.IndependentGroups&&canonical.Assets.Count(a=>a.Kind=="Generator")==2&&canonical.Findings.Count==0,"REF15B1 independent group canonical ownership");
        Check(CanonicalEquipment.DeclarationFingerprint(CanonicalEquipment.Resolve(saved))==CanonicalEquipment.DeclarationFingerprint(canonical),"REF15B1 independent declaration fingerprint round trip");

        Check(EawFingerprint.Of(restored.IndependentMonthlyPlantGroups)==EawFingerprint.Of(mixed.Freeze()),"saved group equipment restored through GH_Chunk");
        var model=new EawModel("REF14B5 synthetic groups","ref14b5-groups",false){CoreProject=project,ClimateBasis=request.ClimateBasis,ThermalBridgeMethod=request.Policies.ThermalBridgeMethod,AuthoringRoute="AT_NORMATIVE"};
        EawCalculationResultData Calc(EawZoneAssignmentPlan p){var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(CanonicalEquipment.BindMonthly(model,p))).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(da);return (da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data??throw new Exception("No Calculate data");}
        var data=Calc(restored);
        Check(data.IndependentMonthlyPlantSettlements?.Count==2&&data.SixStateProduction?.States.Count==6&&data.SixStateProduction.States.Count(s=>s.PublishedEnergy is not null)==4&&data.IndependentMonthlyReferenceSettlements?.Count==2&&data.IndependentAllowableThermal is not null&&data.SixStateProduction.RkRequirement is {AllowableEeb:null},"ordinary Calculate publishes four comparisons plus thermal-only Zul requirement");
        Check(data.IndependentMonthlyPlantSettlements!.Zip(pair).All(x=>x.First.Actual.FinalEnergyDemand.ToArray().SequenceEqual(x.Second.IndependentMonthlyPlantSettlement!.Actual.FinalEnergyDemand.ToArray())),"ordinary Calculate exact direct EEB parity");
        var field="/groups/1/sharedMonthly/physical/mainLengthMetres";
        Check(BuildingEquipmentAuthoring.Fields(created).Any(f=>f.Path==field&&f.Editable),"group pipe property exposed in Building editor");
        var updated=BuildingEquipmentAuthoring.Apply(created,new Dictionary<string,string>{{field,(bp.Physical.MainLengthMetres+10).ToString("R",System.Globalization.CultureInfo.InvariantCulture)}});
        Edit(reopened,"SaveBuildingEquipment",updated);var edited=Calc(Plan(reopened));
        Check(!edited.WasCacheHit&&edited.CalculationFingerprint!=data.CalculationFingerprint,"group property edit invalidates calculation cache");
        Check(edited.IndependentMonthlyPlantSettlements![0].Groups[0].Balance.Heb.ToArray().SequenceEqual(data.IndependentMonthlyPlantSettlements![0].Groups[0].Balance.Heb.ToArray())&&!edited.IndependentMonthlyPlantSettlements[0].Groups[1].Balance.Heb.ToArray().SequenceEqual(data.IndependentMonthlyPlantSettlements![0].Groups[1].Balance.Heb.ToArray()),"ordinary Building edit affects only assigned owner HEB");
        // REF14C: zone-side controls change the same saved physical equipment, not a second registry.
        var zoneId=a.Emissions[0].Id.Value;var baselineEmission=a.Emissions[0].Emission;
        var control=baselineEmission.RoomControlType==H5056RoomControlType.NoControl?H5056RoomControlType.ThermostaticValves:H5056RoomControlType.NoControl;
        var zoneText=ZoneServiceAuthoring.Edit(created,zoneId,"Control",control.ToString());
        var zoneGroups=IndependentPlantAuthoring.Parse(zoneText);
        Check(zoneGroups.Groups[0].Emissions.Single(e=>e.Id.Value==zoneId).Emission.RoomControlType==control,"REF14C typed zone emission edit");
        Check(EawFingerprint.Of(zoneGroups.Groups[1])==EawFingerprint.Of(mixed.Groups[1])&&zoneGroups.Groups[0].Generator==a.Generator&&zoneGroups.Groups[0].Emissions.Skip(1).SequenceEqual(a.Emissions.Skip(1)),"REF14C unrelated group, generator and emitters unchanged");
        Check(!ZoneServiceAuthoring.CanEdit(created,"unknown-zone","Control",control.ToString())&&!ZoneServiceAuthoring.CanEdit(created,zoneId,"Control","NotApplicable")&&!ZoneServiceAuthoring.CanEdit(created,zoneId,"EmitterType","FanCoil"),"REF14C invalid owner and unsupported topology rejected");
        Edit(manager,"EditZoneEmission",zoneId,"Control",control.ToString());var zonePlan=Plan(manager);
        Check(ZoneServiceAuthoring.Emission(zonePlan,zoneId)!.RoomControlType==control&&ZoneServiceAuthoring.Connections(zonePlan,zoneId,"SpaceHeating").Any(l=>l.Role=="Generator"),"REF14C manager commits canonical emitter and preserves links");
        var zoneData=Calc(zonePlan);
        Check(zoneData.IndependentMonthlyPlantSettlements?.Count==2&&!zoneData.WasCacheHit&&zoneData.CalculationFingerprint!=data.CalculationFingerprint,"REF14C changed emitter executes ordinary Calculate");
        Check(zoneData.IndependentMonthlyPlantSettlements![0].Groups[1].Balance.Heb.ToArray().SequenceEqual(data.IndependentMonthlyPlantSettlements![0].Groups[1].Balance.Heb.ToArray())&&!zoneData.IndependentMonthlyPlantSettlements[0].Groups[0].Balance.Heb.ToArray().SequenceEqual(data.IndependentMonthlyPlantSettlements[0].Groups[0].Balance.Heb.ToArray()),"REF14C room control changes assigned group HEB only");
        var newChunk=new GH_Chunk();Edit(manager,"WriteMonthlyEquipment",newChunk);var newManager=new ZoneManagerComponent();Configure(newManager);Edit(newManager,"ReadMonthlyEquipment",newChunk);
        Check(ZoneServiceAuthoring.Emission(Plan(newManager),zoneId)!.RoomControlType==control,"REF14C edited emitter persists in original GH_Chunk key");
        var initial=zonePlan.IndoorConditionsByZoneId[zoneId].HeatingSetpointCelsius;
        Edit(manager,"EditZoneFunctionalProperty",zoneId,"HeatingSetpoint",initial+1d);var profilePlan=Plan(manager);
        Check(profilePlan.IndoorConditionsByZoneId[zoneId].HeatingSetpointCelsius==initial+1d,"REF14C shortcut writes existing Functional set override");
        Edit(manager,"EditZoneFunctionalProperty",zoneId,"HeatingSetpoint",null);Check(Plan(manager).IndoorConditionsByZoneId[zoneId].HeatingSetpointCelsius==initial,"REF14C shortcut resets existing Functional set override");
        // REF14C2: common circuit property edits through Zone Manager and ordinary Calculate.
        var type=a.Physical.HeatingNetwork.EmitterType==H5056EmitterType.SurfaceHeating?H5056EmitterType.RadiatorOrIndividualHeater:H5056EmitterType.SurfaceHeating;
        var typeText=ZoneServiceAuthoring.EditGroup(created,zoneId,"GroupEmitterType",type.ToString());
        var typeGroups=IndependentPlantAuthoring.Parse(typeText);
        Check(typeGroups.Groups[0].Emissions.All(e=>e.Emission.EmitterType==type)&&typeGroups.Groups[0].Physical.HeatingNetwork.EmitterType==type,"REF14C2 group emitter and network atomic change");
        Check(EawFingerprint.Of(typeGroups.Groups[1])==EawFingerprint.Of(mixed.Groups[1]),"REF14C2 emitter edit isolates unrelated group");
        Check(!ZoneServiceAuthoring.CanEdit(created,zoneId,"GroupEmitterType","FanCoil")&&!ZoneServiceAuthoring.CanEdit(created,"unknown","GroupEmitterType",type.ToString()),"REF14C2 invalid type and owner rejected");
        Edit(manager,"SaveBuildingEquipment",created);Edit(manager,"EditZoneEmission",zoneId,"GroupEmitterType",type.ToString());var typeData=Calc(Plan(manager));
        Check(typeData.IndependentMonthlyPlantSettlements?.Count==2&&!typeData.WasCacheHit,"REF14C2 common emitter ordinary Calculate");
        Check(typeData.IndependentMonthlyPlantSettlements![0].Groups[1].Balance.Heb.ToArray().SequenceEqual(data.IndependentMonthlyPlantSettlements![0].Groups[1].Balance.Heb.ToArray())&&!typeData.IndependentMonthlyPlantSettlements[0].Groups[0].Balance.Heb.ToArray().SequenceEqual(data.IndependentMonthlyPlantSettlements[0].Groups[0].Balance.Heb.ToArray()),"REF14C2 common emitter changes only owning group HEB");
        var fitting=a.Physical.DhwNetwork.FittingType==H5056DhwFittingType.Thermostatic?H5056DhwFittingType.TwoHandle:H5056DhwFittingType.Thermostatic;
        var accounting=a.Physical.DhwNetwork.AccountingType==H5056DhwAccountingType.FlatRate?H5056DhwAccountingType.Individual:H5056DhwAccountingType.FlatRate;
        Edit(manager,"SaveBuildingEquipment",created);Edit(manager,"EditZoneEmission",zoneId,"GroupDhwFitting",fitting.ToString());Edit(manager,"EditZoneEmission",zoneId,"GroupDhwAccounting",accounting.ToString());var dhwPlan=Plan(manager);var d=dhwPlan.IndependentMonthlyPlantGroups!.Groups[0].Physical.DhwNetwork;
        Check(d.FittingType==fitting&&d.AccountingType==accounting&&EawFingerprint.Of(dhwPlan.IndependentMonthlyPlantGroups.Groups[1])==EawFingerprint.Of(mixed.Groups[1]),"REF14C2 common DHW values persisted in only owning contract");
        var dhwData=Calc(dhwPlan);
        Check(dhwData.IndependentMonthlyPlantSettlements?.Count==2&&!dhwData.WasCacheHit&&!dhwData.IndependentMonthlyPlantSettlements[0].Groups[0].Balance.DhwFuel.ToArray().SequenceEqual(data.IndependentMonthlyPlantSettlements![0].Groups[0].Balance.DhwFuel.ToArray()),"REF14C2 DHW outlet edit changes ordinary fuel settlement");
        var dhwChunk=new GH_Chunk();Edit(manager,"WriteMonthlyEquipment",dhwChunk);var dhwRestored=new ZoneManagerComponent();Configure(dhwRestored);Edit(dhwRestored,"ReadMonthlyEquipment",dhwChunk);
        Check(EawFingerprint.Of(Plan(dhwRestored).IndependentMonthlyPlantGroups)==EawFingerprint.Of(dhwPlan.IndependentMonthlyPlantGroups),"REF14C2 group outlet persistence");
        // Construct a valid unconditioned common network with explicit existing shares;
        // no component thermal host is moved when exchanging zone connections.
        H5056SharedMonthlyPlan Unconditioned(H5056SharedMonthlyPlan g)=>g with{Physical=g.Physical with{HeatingNetwork=g.Physical.HeatingNetwork with{DistributionLocation=H5056PipeLocation.Unconditioned,RiserLocation=H5056PipeLocation.Unconditioned},DhwNetwork=g.Physical.DhwNetwork with{DistributionLocation=H5056PipeLocation.Unconditioned,RiserLocation=H5056PipeLocation.Unconditioned,StorageLocation=H5056PipeLocation.Unconditioned},HeatingCircuit=g.Physical.HeatingCircuit with{HeatRecipient=null},DhwCircuit=g.Physical.DhwCircuit with{HeatRecipient=null},DhwStorage=g.Physical.DhwStorage with{HeatRecipient=null}}};
        var swapBasis=new H5056IndependentMonthlyPlantGroups(new[]{Unconditioned(a),Unconditioned(bp)});var swapText=IndependentPlantAuthoring.Serialize(swapBasis);var second=bp.Emissions[0].Id.Value;
        Check(!ZoneServiceAuthoring.CanSwap(swapText,zoneId,a.Emissions[1].Id.Value)&&!ZoneServiceAuthoring.CanSwap(swapText,zoneId,"unknown"),"REF14C2 same-group and unknown swaps refused");
        var swapped=IndependentPlantAuthoring.Parse(ZoneServiceAuthoring.SwapConnections(swapText,zoneId,second));
        Check(swapped.Groups[0].Emissions.Any(e=>e.Id.Value==second)&&swapped.Groups[1].Emissions.Any(e=>e.Id.Value==zoneId)&&swapped.Groups[0].Owner.ZoneEmitters.Where(e=>e.ZoneId==second).Select(e=>e.EmissionId).SequenceEqual(bp.Owner.ZoneEmitters.Where(e=>e.ZoneId==second).Select(e=>e.EmissionId)),"REF14C2 connection exchange keeps zone emitter identities");
        Check(swapped.Groups[0].Generator==swapBasis.Groups[0].Generator&&swapped.Groups[1].Generator==swapBasis.Groups[1].Generator&&swapped.Groups[0].Physical.DhwStorage.Shares.Sum(x=>x.Fraction)==swapBasis.Groups[0].Physical.DhwStorage.Shares.Sum(x=>x.Fraction),"REF14C2 exchange preserves plant ratings and loss fractions");
        var hosted=swapBasis with{Groups=new[]{swapBasis.Groups[0] with{Physical=swapBasis.Groups[0].Physical with{DhwStorage=swapBasis.Groups[0].Physical.DhwStorage with{HeatRecipient=new ZoneId(zoneId)}}},swapBasis.Groups[1]}};
        Check(!ZoneServiceAuthoring.CanSwap(IndependentPlantAuthoring.Serialize(hosted),zoneId,second),"REF14C2 component heat host exchange refused");
        Edit(manager,"SaveBuildingEquipment",swapText);Check(ZoneServiceAuthoring.SwapChoices(Plan(manager),zoneId).SetEquals(bp.Emissions.Select(e=>e.Id.Value)),"REF14C2 typed menu choices exclude same-group zones");Edit(manager,"SwapConnections",zoneId,second);var swappedPlan=Plan(manager);var swapData=Calc(swappedPlan);
        Check(swapData.IndependentMonthlyPlantSettlements?.Count==2&&ZoneServiceAuthoring.Connections(swappedPlan,zoneId,"SpaceHeating").Any(l=>l.Role=="Generator"&&l.NodeId=="B-G"),"REF14C2 exchanged connections reach ordinary Calculate");
        // REF14C3: independent outlet losses on the same physical circuit.
        Edit(manager,"SaveBuildingEquipment",created);
        Edit(manager,"EditZoneEmission",zoneId,"ZoneDhwFitting",fitting.ToString());
        Edit(manager,"EditZoneEmission",zoneId,"ZoneDhwAccounting",accounting.ToString());
        var outletPlan=Plan(manager);var outletGroups=outletPlan.IndependentMonthlyPlantGroups!;
        var outlet=outletGroups.Groups[0].Emissions.Single(e=>e.Id.Value==zoneId).DhwOutlet;
        Check(outlet?.Fitting==fitting&&outlet.Accounting==accounting&&EawFingerprint.Of(outletGroups.Groups[0].Physical)==EawFingerprint.Of(a.Physical),"REF14C3 only zone outlet values change; common physical network unchanged");
        Check(outletGroups.Groups[0].Emissions.Single(e=>e.Id.Value!=zoneId).DhwOutlet is null&&EawFingerprint.Of(outletGroups.Groups[1])==EawFingerprint.Of(mixed.Groups[1]),"REF14C3 other local outlet and independent plant remain unchanged");
        Check(!ZoneServiceAuthoring.CanEdit(created,"unknown","ZoneDhwFitting",fitting.ToString())&&!ZoneServiceAuthoring.CanEdit(created,zoneId,"ZoneDhwAccounting","999"),"REF14C3 invalid outlet owner/value rejected");
        var outletData=Calc(outletPlan);
        Check(outletData.IndependentMonthlyPlantSettlements?.Count==2&&!outletData.WasCacheHit,"REF14C3 ordinary Calculate executes local outlet contract");
        foreach(var state in outletData.IndependentMonthlyPlantSettlements!){
            var old=data.IndependentMonthlyPlantSettlements!.Single(x=>x.Actual.Scenario==state.Actual.Scenario);
            var newGroup=state.Groups[0].Balance;var oldGroup=old.Groups[0].Balance;
            var editedOutlet=newGroup.Boundary.Zones.Single(z=>z.ZoneId.Value==zoneId);var oldEdited=oldGroup.Boundary.Zones.Single(z=>z.ZoneId.Value==zoneId);
            var unchanged=newGroup.Boundary.Zones.Single(z=>z.ZoneId.Value!=zoneId);var oldUnchanged=oldGroup.Boundary.Zones.Single(z=>z.ZoneId.Value!=zoneId);
            var t=newGroup.Boundary.Timebase;var area=project.UseZones.Single(z=>z.Id.Value==zoneId).ConditionedGrossFloorAreaSquareMetres*0.8;
            var expected=Enumerable.Range(0,12).Select(m=>H5056NormativeEquationKernel.Eq28MonthlyDhwEmissionLoss(H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(fitting),H5056DhwLossCatalog.AccountingLossWattsPerSquareMetre(accounting),area,t.UsageDays[m],newGroup.Boundary.Physical.DhwDailyOperatingHours));
            Check(editedOutlet.DhwEmission.ToArray().Zip(expected).All(x=>Near(x.First,x.Second))&&!editedOutlet.DhwEmission.ToArray().SequenceEqual(oldEdited.DhwEmission.ToArray())&&unchanged.DhwEmission.ToArray().SequenceEqual(oldUnchanged.DhwEmission.ToArray()),"REF14C3 Eq28 local and other outlet isolation "+state.Actual.Scenario);
            var dd=newGroup.Components.DhwDiagnostics;var od=oldGroup.Components.DhwDiagnostics;
            Check(Enumerable.Range(0,12).All(m=>Near(dd.EmissionLosses[m],newGroup.Boundary.Zones.Sum(z=>z.DhwEmission[m]))&&Near(dd.RecoverableLosses[m],newGroup.Components.Zones.Sum(z=>z.RecoverableDhw[m])))&&dd.DistributionLosses.ToArray().SequenceEqual(od.DistributionLosses.ToArray())&&dd.StorageLosses.ToArray().SequenceEqual(od.StorageLosses.ToArray()),"REF14C3 local loss conservation and common components once "+state.Actual.Scenario);
            Check(!newGroup.DhwFuel.ToArray().SequenceEqual(oldGroup.DhwFuel.ToArray())&&state.Groups[1].Balance.Heb.ToArray().SequenceEqual(old.Groups[1].Balance.Heb.ToArray()),"REF14C3 local outlet affects only owning plant energy "+state.Actual.Scenario);
        }
        var outletChunk=new GH_Chunk();Edit(manager,"WriteMonthlyEquipment",outletChunk);var outletRestored=new ZoneManagerComponent();Configure(outletRestored);Edit(outletRestored,"ReadMonthlyEquipment",outletChunk);
        Check(EawFingerprint.Of(Plan(outletRestored).IndependentMonthlyPlantGroups)==EawFingerprint.Of(outletGroups),"REF14C3 outlet persistence");
        Edit(manager,"EditZoneEmission",zoneId,"GroupDhwFitting",fitting.ToString());Check(Plan(manager).IndependentMonthlyPlantGroups!.Groups[0].Emissions.Single(e=>e.Id.Value==zoneId).DhwOutlet==outlet,"REF14C3 circuit default cannot overwrite local outlet");
        Edit(manager,"SaveBuildingEquipment",IndependentPlantAuthoring.Serialize(outletGroups));Edit(manager,"EditZoneEmission",zoneId,"ZoneDhwFitting","Inherit");Edit(manager,"EditZoneEmission",zoneId,"ZoneDhwAccounting","Inherit");
        Check(EawFingerprint.Of(Plan(manager).IndependentMonthlyPlantGroups)==EawFingerprint.Of(mixed),"REF14C3 reset restores original physical contract");
        var resetData=Calc(Plan(manager));Check(resetData.IndependentMonthlyPlantSettlements!.Zip(data.IndependentMonthlyPlantSettlements!).All(x=>x.First.Actual.FinalEnergyDemand.ToArray().SequenceEqual(x.Second.Actual.FinalEnergyDemand.ToArray())),"REF14C3 reset restores original monthly energy bit-exact");
        var swapOutlet=ZoneServiceAuthoring.Edit(swapText,zoneId,"ZoneDhwFitting",fitting.ToString());
        var swappedOutlet=IndependentPlantAuthoring.Parse(ZoneServiceAuthoring.SwapConnections(swapOutlet,zoneId,second));
        Check(swappedOutlet.Groups[1].Emissions.Single(e=>e.Id.Value==zoneId).DhwOutlet?.Fitting==fitting&&swappedOutlet.Groups[0].Emissions.All(e=>e.DhwOutlet is null),"REF14C3 local outlet follows zone identity through circuit exchange");
        var path=Environment.GetEnvironmentVariable("REF14B5_MONTHLY_CSV");if(!string.IsNullOrWhiteSpace(path)){
            var lines=new List<string>{"climate,month,plant,carrier,heating_fuel_kWh,dhw_fuel_kWh,aux_kWh,HEB_kWh,whole_building_EEB_kWh"};
            foreach(var state in pair){var r=state.IndependentMonthlyPlantSettlement!;foreach(var g in r.Groups)for(int m=0;m<12;m++)lines.Add(FormattableString.Invariant($"{state.Request.ClimateBasis},{m+1},{g.PlantId},{g.Carrier},{g.Balance.HeatingFuel[m]:R},{g.Balance.DhwFuel[m]:R},{g.Balance.Auxiliary[m]:R},{g.Balance.Heb[m]:R},{r.Actual.FinalEnergyDemand[m]:R}"));}File.WriteAllLines(path,lines);}
        Console.WriteLine($"REF14B6 FINAL {n}/{n} PASS");
        var start=n;
        var hm=new ZoneManagerComponent();Configure(hm);Edit(hm,"SetSystemService","Heating","GAS_CONDENSING_BOILER");Edit(hm,"SetSystemService","Cooling","AIR_COOLED_ROOM_COMPRESSION");Edit(hm,"SetEmitterPower","Heating",4000d,"W");Edit(hm,"SetEmitterPower","Cooling",5000d,"W");var hp=Plan(hm);
        Check(hp.ZoneHvacLimits.Values.All(x=>x.HeatingInstalled==true&&x.CoolingInstalled==true&&x.HeatingEmitterCapWatts==4000d&&x.CoolingEmitterCapWatts==5000d),"REF14C3 inherited hourly heating/cooling ceiling");
        Edit(hm,"SetZoneCapacityOverride",zoneId,"Heating","Rated",0d);Edit(hm,"SetZoneCapacityOverride",zoneId,"Cooling","Unlimited",null);var cp=Plan(hm);
        Check(cp.ZoneHvacLimits[zoneId].HeatingEmitterCapWatts==0d&&cp.ZoneHvacLimits[zoneId].CoolingEmitterCapWatts is null&&cp.ZoneHvacLimits[zoneId].HeatingInstalled==true&&cp.ZoneHvacLimits[zoneId].CoolingInstalled==true,"REF14C3 zero and unspecified local limits distinct from absent services");
        Check(cp.ZoneHvacLimits.Where(x=>x.Key!=zoneId).All(x=>x.Value==hp.ZoneHvacLimits[x.Key]),"REF14C3 local limit leaves other zone ceilings unchanged");
        var capacityIds=cp.ZoneHvacLimits.Keys.ToHashSet(StringComparer.Ordinal);
        var accepted=new EawHourlySystemOwnershipSet(capacityIds.ToDictionary(id=>id,id=>new EawHourlyZoneSystemOwnership(id,true,true,false,false,null,null,false,"TEST",Array.Empty<string>())),Array.Empty<string>());
        var applied=EawActualHvacCapacityBridge.Apply(accepted,cp,snapshot);
        Check(applied.Covers(capacityIds)&&applied.ByZoneId[zoneId].MaximumHeatingPowerWatts==0d&&applied.ByZoneId[zoneId].MaximumCoolingPowerWatts==EawHvacCapacityLimits.UnspecifiedInstalledWatts,"REF14C3 hourly bridge accepts zero and no-rating ceilings");
        Check(! (applied.ByZoneId[zoneId] with{MaximumHeatingPowerWatts=-1}).IsValid&&! (applied.ByZoneId[zoneId] with{MaximumCoolingPowerWatts=double.NaN}).IsValid,"REF14C3 invalid rated powers still rejected");
        var cchunk=new GH_Chunk();Edit(hm,"WriteZoneCapacityOverrides",cchunk);var hm2=new ZoneManagerComponent();Configure(hm2);Edit(hm2,"SetSystemService","Heating","GAS_CONDENSING_BOILER");Edit(hm2,"SetSystemService","Cooling","AIR_COOLED_ROOM_COMPRESSION");Edit(hm2,"SetEmitterPower","Heating",4000d,"W");Edit(hm2,"SetEmitterPower","Cooling",5000d,"W");Edit(hm2,"ReadZoneCapacityOverrides",cchunk);Check(Plan(hm2).ZoneHvacLimits[zoneId]==cp.ZoneHvacLimits[zoneId],"REF14C3 capacity override persistence");
        Edit(hm,"SetZoneCapacityOverride",zoneId,"Heating","Inherit",null);Edit(hm,"SetZoneCapacityOverride",zoneId,"Cooling","Inherit",null);Check(Plan(hm).ZoneHvacLimits[zoneId]==hp.ZoneHvacLimits[zoneId],"REF14C3 restore inherited hourly ceiling");
        Edit(hm,"SetSystemService","Heating","NOT_INSTALLED");var off=Plan(hm);Check(EawActualHvacCapacityBridge.Apply(accepted,off,snapshot).ByZoneId[zoneId] is {HeatingSystemInstalled:false,MaximumHeatingPowerWatts:0d},"REF14C3 absent service zero without installed identity");
        Console.WriteLine($"REF14C3 HOURLY CAPACITY {n-start}/{n-start} PASS");

        var c4start=n;
        var vm=new ZoneManagerComponent();Configure(vm);Edit(vm,"SetSystemService","Ventilation","MECHANICAL_AIR_RENEWAL");Edit(vm,"SetVentilationAirflow","CUSTOM",400d,1d);var vp=Plan(vm);
        var vg=OrdinaryTerminals.Groups(vp.Systems!).Single(x=>x.Zones.Contains(zoneId));
        Check(vg.Zones.Length==4&&Near(vg.DesignM3h,400),"REF14C4 ordinary typed common airflow owner");
        var baseFlow=OrdinaryTerminals.Baseline(vg,snapshot);
        Edit(vm,"SetZoneTerminalFlow",zoneId,180d);var va=Plan(vm);
        var alloc=va.AirTerminalAllocations!.Single();
        Check(Near(alloc.FlowM3h[zoneId],180)&&Near(alloc.FlowM3h.Values.Sum(),400)&&va.ValueFingerprint!=vp.ValueFingerprint,"REF14C4 local edit conserves common airflow and changes plan fingerprint");
        Check(EawFingerprint.Of(vp.Systems)==EawFingerprint.Of(va.Systems),"REF14C4 no AHU duplication or generator mutation");
        var assigned=OrdinaryTerminals.Resolve(va.Systems!,snapshot,va.AirTerminalAllocations!);
        var adapter=typeof(EawActualHvacCapacityBridge).Assembly.GetType("IVANCALC.Eaw.Grasshopper.Runtime.EawHourlySystemOwnershipAdapter")!.GetMethod("Resolve",BindingFlags.Static|BindingFlags.Public)!;
        EawHourlySystemOwnershipSet Adapt(EawZoneAssignmentPlan p,IReadOnlyDictionary<string,double>? flows)=> (EawHourlySystemOwnershipSet)adapter.Invoke(null,new object?[]{p.Systems,snapshot,p.IndoorConditionsByZoneId,flows})!;
        var airflow0=Adapt(vp,null);var airflow1=Adapt(va,assigned);
        Check(Near(airflow1.ByZoneId[zoneId].MechanicalOutdoorAirflowCubicMetresPerSecond!.Value*3600,180)&&Near(airflow1.ByZoneId.Values.Sum(x=>x.MechanicalOutdoorAirflowCubicMetresPerSecond??0)*3600,400),"REF14C4 ordinary hourly ownership consumes conservative local airflow");
        Check(airflow1.ByZoneId.All(x=>x.Value.SensibleHeatRecoveryEfficiency==airflow0.ByZoneId[x.Key].SensibleHeatRecoveryEfficiency)&&airflow1.ByZoneId[zoneId].MechanicalVentilationInstalled,"REF14C4 existing heat recovery and installed ownership unchanged");
        Check(alloc.FlowM3h.Where(x=>x.Key!=zoneId).All(x=>Near(x.Value,220*baseFlow[x.Key]/(400-baseFlow[zoneId]))),"REF14C4 remaining terminal flows rescale proportionally");
        void Refuse(Action act,string name){try{act();}catch(Exception e) when(e is ArgumentException or InvalidOperationException or TargetInvocationException){Check(true,name);return;}throw new Exception(name+" unexpectedly accepted");}
        Refuse(()=>Edit(vm,"SetZoneTerminalFlow",zoneId,400d),"REF14C4 zero remaining or excessive flow refused");
        Refuse(()=>OrdinaryTerminals.Resolve(va.Systems!,snapshot,new[]{alloc with{DesignM3h=399}}),"REF14C4 stale owner rating refused");
        Refuse(()=>OrdinaryTerminals.Resolve(va.Systems!,snapshot,new[]{alloc,alloc}),"REF14C4 duplicate airflow ownership refused");
        var vc=new GH_Chunk();Edit(vm,"WriteTerminalAllocations",vc);var vm2=new ZoneManagerComponent();Configure(vm2);Edit(vm2,"SetSystemService","Ventilation","MECHANICAL_AIR_RENEWAL");Edit(vm2,"SetVentilationAirflow","CUSTOM",400d,1d);Edit(vm2,"ReadTerminalAllocations",vc);
        Check(EawFingerprint.Of(Plan(vm2).AirTerminalAllocations)==EawFingerprint.Of(va.AirTerminalAllocations),"REF14C4 terminal allocation persistence");
        Edit(vm,"SetZoneTerminalFlow",zoneId,null);var vr=Plan(vm);Check(vr.AirTerminalAllocations is null&&vr.ValueFingerprint==vp.ValueFingerprint,"REF14C4 reset restores original ownership plan");
        Edit(vm,"SetSystemService","Ventilation","NATURAL");var vn=Plan(vm);Check(OrdinaryTerminals.Groups(vn.Systems!).Count==0,"REF14C4 natural ventilation cannot own mechanical terminal");
        var heatSource=hp.Systems!.Heating.Single(x=>x.Data!.ZoneIds.Any(z=>z.Value==zoneId));
        var hData=heatSource.Data!;var hids=hData.ZoneIds.Select(z=>z.Value).ToArray();
        EawBuildingSystems Rating(double kw)=>hp.Systems! with{Heating=new[]{heatSource with{Data=hData with{ResolvedGenerationPlant=null,Generator=hData.Generator with{MaximumAvailableThermalPowerKilowatts=kw,RatedPowerKilowatts=kw}}}}};
        var cr=OrdinaryTerminals.Capacity(Rating(100),hp).Single(x=>x.Service=="Heating");
        Check(cr.EmitterWatts==hids.Length*4000&&cr.GeneratorWatts==100000&&cr.Status=="SUFFICIENT","REF14C4 declared emitter sum counted once per typed generator owner");
        Check(OrdinaryTerminals.Capacity(Rating(1),hp).Single(x=>x.Service=="Heating").Status=="UNDERSIZED","REF14C4 undersized nameplate detected without changing rating");
        var unknown=hp with{ZoneHvacLimits=hp.ZoneHvacLimits.ToDictionary(x=>x.Key,x=>x.Key==zoneId?x.Value with{HeatingEmitterCapWatts=null}:x.Value)};
        Check(OrdinaryTerminals.Capacity(Rating(100),unknown).Single(x=>x.Service=="Heating").Status=="UNRESOLVED","REF14C4 unspecified 1MW ceiling not counted as physical rating");
        var cm=new ZoneManagerComponent();Configure(cm);Edit(cm,"SetMode","Functional");Edit(cm,"ActivateSet","Default");Edit(cm,"SetProfile","OFFICE");Edit(cm,"SetMode","Systems");Edit(cm,"ActivateSet","Default");Edit(cm,"SetSystemService","Cooling","WATER_COOLED_CENTRAL_COMPRESSION");var coolingBefore=Plan(cm);
        var opts=(string[])Edit(cm,"CoolingOptions",zoneId)!;
        Console.WriteLine("REF14C4 cooling diagnostic: "+string.Join(",",opts)+"; source="+coolingBefore.Rows.First().CoolingSource+"; cooling="+string.Join(";",coolingBefore.Systems!.Cooling.Select(c=>$"{c.IsPlaceholder}/{c.Data?.CoreDefinition.CoolingTopology}/{c.Data?.CoreDefinition.StaticCoolingSystem}/{c.Data?.ZoneIds.Count}"))+"; eligible="+OrdinaryTerminals.Eligible(coolingBefore));
        Check(opts.Contains("COOLING_CEILING")&&opts.Contains("FAN_COIL")&&!opts.Contains("RLT"),"REF14C4 compatible static cooling terminal choices");
        var oldCooling=coolingBefore.Systems!.Cooling.Single(c=>c.Data!.ZoneIds.Any(z=>z.Value==zoneId)).Data!;
        Edit(cm,"SetCoolingTerminal",zoneId,"COOLING_CEILING");var coolingAfter=Plan(cm);
        var newCooling=coolingAfter.Systems!.Cooling.Single(c=>c.Data!.ZoneIds.Any(z=>z.Value==zoneId)).Data!;
        Check(newCooling.CoreDefinition.StaticCoolingSystem==H5058StaticCoolingSystemKind.CoolingCeiling16_18&&oldCooling.ZoneIds.SequenceEqual(newCooling.ZoneIds)&&oldCooling.CoreDefinition.SystemKind==newCooling.CoreDefinition.SystemKind&&coolingBefore.Systems.Cooling.Count==coolingAfter.Systems.Cooling.Count,"REF14C4 static cooling edit uses same typed owner and roster");
        Refuse(()=>Edit(cm,"SetCoolingTerminal",zoneId,"RLT"),"REF14C4 incompatible RLT terminal rejected");
        var src4=new EpbSourceReference("REF14C4", "1", EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
        var layer4=new EpbMaterialLayer("L","massive",0.20,new EpbMaterialThermalProperty(0.20,null,src4),src4){DynamicProperty=new EpbMaterialDynamicProperty(1800,900,src4)};
        var wall4=new EpbOpaqueConstruction("C","fixture wall",new IEpbConstructionLayer[]{layer4},src4);
        var dir4=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,1/0.5-0.17,1/0.5,0.5,0,0.5);
        var perf4=new EpbConstructionThermalPerformance("EN_ISO_6946",dir4 with{HeatFlowDirection=EpbHeatFlowDirection.Upward},dir4,dir4 with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,src4,Array.Empty<string>());
        var constr4=ConstructionAssignmentMaterializer.Create(snapshot,new[]{new EawAssignedOpaqueConstruction(EawConstructionRole.ExternalWall,"EXT",wall4,perf4,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.6,"Outdoors",src4,ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin:0.2*1800*900,HeatCapacitySource:"REF14C4_FIXTURE")});
        var start4=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
        var weather4=Enumerable.Range(0,8760).Select(i=>{var t=start4.AddHours(i);return new EpbWeatherSample(t,10,0.60,0,0,0,2,DayOfYear:t.DayOfYear,ClockHour:t.Hour+1);}).ToArray();
        var climate4=new EpbClimateDataset("REF14C4_8760","CUSTOM",47,15,350,weather4,src4,new EpbWeatherDatasetMetadata("REF14C4 fixture","Fixture",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,0,1,1,DayOfWeek.Wednesday,EpbDaylightSavingTreatment.NotApplicable,false,EpbWeatherTimestampMeaning.IntervalStart,"Regression","Synthetic terminal allocation fixture"));
        EawModel Assemble4(EawZoneAssignmentPlan p,EpbClimateDataset? weather=null){var da=new GH_TestDataAccess().WithInput(0,weather??climate4).WithInput(1,snapshot).WithInput(2,constr4).WithInput(3,p);new EpbModelComponent().TestSolve(da);return ((EawModelGoo)da.Data[0]!).Value;}
        var assembledBefore=Assemble4(vp);var assembledAfter=Assemble4(va);
        Check(assembledAfter.ResolvedEpbModel is {} rm4&&Near(rm4.SystemOwnership.ByZoneId[zoneId].MechanicalOutdoorAirflowCubicMetresPerSecond!.Value*3600,180)&&assembledBefore.ValueFingerprint!=assembledAfter.ValueFingerprint,"REF14C4 ordinary EPB Model consumes terminal allocation and invalidates fingerprint");
        var monthlyClimate4=new GH_TestDataAccess().WithInput(0,"AT_NORMATIVE").WithInput(2,67612).WithInput(3,750.0);new ClimateComponent().TestSolve(monthlyClimate4);
        Refuse(()=>new EpbModelComponent().TestSolve(new GH_TestDataAccess().WithInput(0,monthlyClimate4.Data[0]!).WithInput(1,snapshot).WithInput(2,constr4).WithInput(3,va)),"REF14C4 monthly route refuses hourly-only allocations");
        Console.WriteLine($"REF14C4 CHECKS {n-c4start}/{n-c4start} PASS");
        var c5start=n;
        Check(assembledAfter.RequiresHourlyTerminals&&!assembledBefore.RequiresHourlyTerminals,"REF14C5 terminal execution route frozen in EPB Model");
        Check(!EawCalculateCompleteComponent.AvailableCalculationModels(assembledAfter).Contains("MONTHLY"),"REF14C5 EPW monthly bypass unavailable for authored terminal overrides");
        var am=new ZoneManagerComponent();Configure(am);Edit(am,"SetMode","Functional");Edit(am,"ActivateSet","Default");Edit(am,"SetProfile","OFFICE");Edit(am,"SetMode","Systems");Edit(am,"ActivateSet","Default");
        Edit(am,"SetSystemService","Heating","GAS_CONDENSING_BOILER");Edit(am,"SetSystemService","Cooling","AIR_COOLED_ROOM_COMPRESSION");Edit(am,"SetSystemService","Ventilation","MECHANICAL_AIR_RENEWAL");Edit(am,"SetVentilationAirflow","CUSTOM",400d,1d);Edit(am,"SetEmitterPower","Heating",4000d,"W");Edit(am,"SetEmitterPower","Cooling",5000d,"W");
        var ap=Plan(am);var annualBase=Assemble4(ap);Console.WriteLine("REF14C5 readiness base: "+annualBase.ResolvedEpbModel!.Report);
        Edit(am,"SetZoneTerminalFlow",zoneId,180d);var annualFlow=Assemble4(Plan(am));
        Edit(am,"SetZoneCapacityOverride",zoneId,"Heating","Rated",0d);var annualZero=Assemble4(Plan(am));
        EawCalculationResultData? Annual(EawModel m,string route){var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(m)).WithInput(1,true).WithInput(2,route).WithInput(7,"OFF");new EawCalculateCompleteComponent().TestSolve(da);var r=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;Console.WriteLine("REF14C5 annual "+route+" status="+r?.Status+" complete="+r?.IsComplete+" diagnostics="+string.Join(";",r?.Diagnostics.Where(x=>x.Severity=="Error").Select(x=>x.Code+":"+x.Message)??Array.Empty<string>()));return r;}
        Check(EawCalculateCompleteComponent.AvailableCalculationModels(annualFlow).SequenceEqual(new[]{"ISO52016"}),"REF14C5 explicit terminal owner allows only ISO52016");
        Check(Annual(annualFlow,"MONTHLY") is not {IsComplete:true},"REF14C5 explicit MONTHLY request refused without fallback");
        Check(Annual(annualZero,"ISO13790") is not {IsComplete:true},"REF14C5 explicit ISO13790 request refused without fallback");
        var rb=Annual(annualBase,"ISO52016");var rf=Annual(annualFlow,"ISO52016");var rz=Annual(annualZero,"ISO52016");
        Console.WriteLine("REF14C5 annual thermal balances: "+string.Join(";",new[]{rb,rf,rz}.Select(r=>$"{r?.ThermalBalance?.AnnualHeatingNeedKilowattHours:R}/{r?.ThermalBalance?.AnnualCoolingNeedKilowattHours:R}")));
        Check(new[]{rb,rf,rz}.All(r=>r?.ThermalBalance is {} tb&&tb.Zones.Count==4&&tb.Zones.All(z=>z.Hourly is {AnnualHours:8760})),"REF14C5 full ordinary annual thermal outputs");
        Check(rf!.ThermalBalance!.Zones.Single(z=>z.ZoneId==zoneId).AnnualHeatingNeedKilowattHours!=rb!.ThermalBalance!.Zones.Single(z=>z.ZoneId==zoneId).AnnualHeatingNeedKilowattHours,"REF14C5 local airflow affects annual heating");
        Check(rz!.ThermalBalance!.Zones.Single(z=>z.ZoneId==zoneId).Hourly!.SignedLoadWatts.All(w=>w<=1e-8),"REF14C5 zero heating emitter delivers no positive hourly load");
        Check(new[]{rf,rz}.All(r=>r is {Status:"Completed",IsComplete:false}&&r.Scenarios.Count==0&&r.Diagnostics.Any(d=>d.Code=="EAW-REF14C5-NATIONAL-HOLD")),"REF14C5 thermal results retained without unqualified national posting");
        Console.WriteLine($"REF14C5 CHECKS {n-c5start}/{n-c5start} PASS");
        var c6start=n;
        var hotWeather=Enumerable.Range(0,8760).Select(i=>{var t=start4.AddHours(i);return new EpbWeatherSample(t,35,0.60,0,0,0,2,DayOfYear:t.DayOfYear,ClockHour:t.Hour+1);}).ToArray();
        var hotClimate=climate4 with{Samples=hotWeather};
        Edit(am,"SetZoneCapacityOverride",zoneId,"Heating","Inherit",null);
        Edit(am,"SetZoneCapacityOverride",zoneId,"Cooling","Rated",5000d);var hotBase=Assemble4(Plan(am),hotClimate);
        Edit(am,"SetZoneCapacityOverride",zoneId,"Cooling","Rated",100d);var hotLimited=Assemble4(Plan(am),hotClimate);
        Edit(am,"SetZoneCapacityOverride",zoneId,"Cooling","Rated",0d);var hotZero=Assemble4(Plan(am),hotClimate);
        var cb=Annual(hotBase,"ISO52016");var cl=Annual(hotLimited,"ISO52016");var cz=Annual(hotZero,"ISO52016");
        Check(new[]{cb,cl,cz}.All(r=>r?.ThermalBalance is {} tb&&tb.Zones.Count==4&&tb.Zones.All(z=>z.Hourly is {AnnualHours:8760})),"REF14C6 annual cooling thermal outputs");
        var b6=cb!.ThermalBalance!.Zones.Single(z=>z.ZoneId==zoneId);var l6=cl!.ThermalBalance!.Zones.Single(z=>z.ZoneId==zoneId);var z6=cz!.ThermalBalance!.Zones.Single(z=>z.ZoneId==zoneId);
        Check(b6.AnnualCoolingNeedKilowattHours>0&&l6.AnnualCoolingNeedKilowattHours>0&&b6.AnnualCoolingNeedKilowattHours>l6.AnnualCoolingNeedKilowattHours,"REF14C6 nonzero cooling demand and capacity limitation");
        Check(l6.Hourly!.SignedLoadWatts.All(w=>w>=-100.000001)&&z6.Hourly!.SignedLoadWatts.All(w=>w>=-1e-8),"REF14C6 100 W and zero cooling caps applied every hour");
        Check(z6.Hourly!.OperativeTemperatureCelsius.Zip(b6.Hourly!.OperativeTemperatureCelsius,(z,b)=>z-b).Any(d=>d>0.1),"REF14C6 cooling shortfall feeds back to zone operative temperatures");
        Check(new[]{cb,cl,cz}.All(r=>r is {Status:"Completed",IsComplete:false}&&r.Scenarios.Count==0),"REF14C6 annual cooling national hold retained");
        Console.WriteLine($"REF14C6 annual cooling zone kWh: {b6.AnnualCoolingNeedKilowattHours:R}/{l6.AnnualCoolingNeedKilowattHours:R}/{z6.AnnualCoolingNeedKilowattHours:R}; max operative C: {b6.Hourly!.OperativeTemperatureCelsius.Max():R}/{l6.Hourly!.OperativeTemperatureCelsius.Max():R}/{z6.Hourly!.OperativeTemperatureCelsius.Max():R}");
        Console.WriteLine($"REF14C6 CHECKS {n-c6start}/{n-c6start} PASS");
        var c8start=n;
        var sourceV=vp.Systems!.Ventilation.Single(x=>x.CoreVentilation?.ZoneIds.Contains(new ZoneId(zoneId))==true);
        var sourceR=vp.Systems.Rlt.Single(x=>x.Data?.ZoneIds.Contains(new ZoneId(zoneId))==true);
        var vz=sourceV.CoreVentilation!.ZoneIds.Take(2).ToArray();
        EawVentilation BranchV(int j,double q)=>sourceV with{CoreVentilation=sourceV.CoreVentilation! with{Id=new VentilationId("C8-"+j),ZoneIds=new[]{vz[j]},MechanicalAirFlowCubicMetresPerHour=q}};
        EawRltSystem BranchR(int j)=>sourceR with{Data=sourceR.Data! with{ZoneIds=new[]{vz[j]},DesignAirFlowCubicMetresPerHour=null}};
        var vv=new[]{BranchV(0,100),BranchV(1,300)};var rr=new[]{BranchR(0),BranchR(1)};
        var flows=VentilationSourceBinding.PartitionCustomFlow(vv,rr,600);
        Check(Near(flows["C8-0"],150)&&Near(flows["C8-1"],450)&&Near(flows.Values.Sum(),600),"REF14C8 partition one declared total in resolved automatic flow proportions");
        var cc8=new EawVentilationPhysicalCustomization("MECHANICAL_AIR_RENEWAL","CUSTOM",600,1,"TEMPLATE",null,null,"NORMATIVE_SFP",null,null,null,null,null,null,null,0,0,"TEMPLATE",null,null,"MODEL:C8");
        var fn8=typeof(ZoneAssignmentRuntime).GetMethod("ApplyVentilationCustomization",BindingFlags.Static|BindingFlags.NonPublic)!;
        var diag8=new List<EawDiagnosticEntry>();
        var pp8=((IReadOnlyList<EawVentilation> Ventilation,IReadOnlyList<EawRltSystem> Rlt))fn8.Invoke(null,new object[]{((IReadOnlyList<EawVentilation>)vv,(IReadOnlyList<EawRltSystem>)rr),cc8,diag8})!;
        Check(!diag8.Any(d=>d.Severity=="Error")&&Near(pp8.Ventilation.Sum(v=>v.CoreVentilation!.MechanicalAirFlowCubicMetresPerHour!.Value),600)&&Near(pp8.Rlt.Sum(r=>r.Data!.DesignAirFlowCubicMetresPerHour!.Value),600),"REF14C8 actual Zone Manager customization conserves both B8110 and RLT totals");
        Check(pp8.Ventilation.Zip(vv).All(x=>x.First.CoreVentilation!.Id==x.Second.CoreVentilation!.Id&&x.First.CoreVentilation.ZoneIds.SequenceEqual(x.Second.CoreVentilation.ZoneIds)),"REF14C8 preserves ventilation circuit identities and zone rosters");
        Refuse(()=>VentilationSourceBinding.PartitionCustomFlow(vv,new[]{rr[0],rr[0]},600),"REF14C8 duplicate partition owner rejected");
        var rlt8=sourceR.Data! with{ZoneIds=vz,DesignAirFlowCubicMetresPerHour=400};
        var vents8=vv.Select(v=>v.CoreVentilation!).ToArray();
        var branches8=VentilationSourceBinding.Bind(rlt8,vents8);
        Check(branches8.Count==2&&Near(branches8.Sum(b=>b.DesignFlow!.Value),400)&&branches8[0].DesignFlow==100&&branches8[1].DesignFlow==300,"REF14C8 shared pure LE typed H5057 receives branch capacity once");
        Refuse(()=>VentilationSourceBinding.Bind(rlt8 with{DesignAirFlowCubicMetresPerHour=401},vents8),"REF14C8 inconsistent physical total refused");
        Refuse(()=>VentilationSourceBinding.Bind(rlt8,vents8.Take(1).ToArray()),"REF14C8 incomplete roster refused");
        Refuse(()=>VentilationSourceBinding.Bind(rlt8 with{SystemKind=IVANCALC.Eaw.Normative.At2025.H5057_1.H5057SystemKind.VariableVolumeProcess},vents8),"REF14C8 nonlinear shared fan topology refused");
        Refuse(()=>VentilationSourceBinding.Bind(rlt8, new[]{vents8[0],vents8[1] with{ZoneIds=vents8[0].ZoneIds}}),"REF14C8 duplicate served zone refused");
        var diag9=new List<EawDiagnosticEntry>();var bind9=typeof(BuildingModelComponentRuntime).GetMethod("BindRltDefinitions",BindingFlags.Static|BindingFlags.NonPublic)!;
        var bound9=(IReadOnlyList<IVANCALC.Eaw.Normative.At2025.H5057_1.H5057RltDefinition>)bind9.Invoke(null,new object[]{new[]{sourceR with{Data=rlt8}},vents8,diag9})!;
        Check(!diag9.Any(d=>d.Severity=="Error")&&bound9.Count==2&&Near(bound9.Sum(d=>d.MaximumVolumeFlowCubicMetresPerHour!.Value),400),"REF14C8 final H5057 provider binds branch flow without repeating AHU maximum");
        var bypass8=new GH_TestDataAccess().WithInput(0,new EawModelGoo(annualFlow)).WithInput(1,true).WithInput(2,"MONTHLY").WithInput(9,"{}");new EawCalculateCompleteComponent().TestSolve(bypass8);
        var blocked8=(bypass8.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
        Check(blocked8 is not null&&blocked8.Scenarios.Count==0&&blocked8.ThermalBalance is null&&blocked8.Diagnostics.Any(d=>d.Message.Contains("REF14C8")),"REF14C8 comparison route cannot bypass explicit hourly terminal ownership");
        Console.WriteLine($"REF14C8 CHECKS {n-c8start}/{n-c8start} PASS");



    }
}
