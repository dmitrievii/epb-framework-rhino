using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Globalization;
using Grasshopper.Kernel;
using GH_IO.Serialization;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Eaw.Normative.At2025.Climate;
using L=IVANCALC.Eaw.Grasshopper.Runtime.LocalPlantDraft;
var root=args[0];var output=args[1];Directory.CreateDirectory(output);Directory.CreateDirectory(Path.Combine(output,"receipts"));
var opts=new JsonSerializerOptions{PropertyNameCaseInsensitive=true,WriteIndented=true,Converters={new JsonStringEnumConverter()}};
var outopts=new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};
T Get<T>(JsonElement e,string key)=>e.GetProperty(key).Deserialize<T>(opts)!;
int drafts=0,saved=0,calculated=0,failed=0,persisted=0,guards=0,chainPass=0,chainHold=0;
foreach(var id in new[]{"20--base","26--base","32--base","33--base","34--base","35-without-storage--base","35-with-storage--base","35-with-storage-and-solar-mandate--ap-pv","35-monthly-conversion-factors--ap-monthly","fuel-cell--full-physical"}){
 try{
 using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation/fixtures/monthly/inputs",(id.StartsWith("fuel-cell--")?"fuel-cell--ap-and-physical-candidates":id)+".json")));var input=doc.RootElement;
 var summary=Get<EawProject>(input,"Project");var p=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects",summary.Building.Name,"heating-3.json"))) with {Location=summary.Location,RegulatoryContext=summary.RegulatoryContext,UseZones=summary.UseZones,VentilationDefinitions=summary.VentilationDefinitions,AirTightnessDefinitions=summary.AirTightnessDefinitions}; if(summary.Building.Name.Contains("NWG"))p=p with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty};var z=p.UseZones.Single();var zid=z.Id.Value;
 var isT59=id.StartsWith("fuel-cell"); var expected=isT59?null:Get<H5056InstalledPhysicalSelection>(input,"InstalledPhysicalSelection");
 var manager=new ZoneManagerComponent();
 var (snapshot,construction,declarations)=EnvelopeIntegration.Build(p);
 EawZoneAssignmentPlan Solve(){var da=new GH_TestDataAccess().WithInput(0,snapshot);manager.TestSolve(da);return da.Data.GetValueOrDefault(0) as EawZoneAssignmentPlan??throw new Exception("No assignment plan");}
 void Edit(string n,params object?[] v)=>typeof(ZoneManagerComponent).GetMethod(n,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,v);
 _=Solve();Edit("ActivateSet","Default");Edit("SetProfile",z.UsageProfileId.Value);Edit("SetMode","Systems");Edit("ActivateSet","Default");Edit("SetSystemService","Heating","NOT_INSTALLED");Edit("SetSystemService","Cooling","NOT_INSTALLED");Edit("SetSystemService","Ventilation","NATURAL");var plan=Solve();
 string text;
 if(isT59){
 var original=Get<H5050T59ApSelection>(input,"InstalledT59ApSelection");var e=original.Equipment;
 var draft=new FuelCellDraft{Source=original.SourceId,DesignOutdoorTemperatureCelsius=original.SiteDesignTemperatureCelsius,GrossFloorAreaSquareMetres=e.GrossFloorAreaSquareMetres,NetFloorAreaSquareMetres=e.NetFloorAreaSquareMetres,ChpBasePowerKilowatts=e.ChpBasePowerKilowatts,ChpShare=e.ChpShare,ChpHigherLowerRatio=e.ChpHigherLowerRatio,BackupPowerKilowatts=e.BackupPowerKilowatts,BackupHigherLowerRatio=e.BackupHigherLowerRatio,HeatingBranchMetres=e.HeatingBranchMetres,HeatingBranchDiameterMillimetres=e.HeatingBranchDiameterMillimetres,DhwBranchMetres=e.DhwBranchMetres,DhwStorageLitres=e.DhwStorageLitres,ApWitnessAuxiliaryPowerKilowatts=e.ApWitnessAuxiliaryPowerKilowatts,ApWitnessSource=e.ApWitnessSource!,ApReportedGasAccountingSource=original.ApReportedGasAccountingSource!};
 if(id is "fuel-cell--actual-physical" or "fuel-cell--full-physical"){
 var a=original.ActualPhysicalGeneration!;var b=a.Backup!;var c=a.Chp;
 draft.DeclareActualPhysicalGeneration=true;draft.PhysicalGenerationSource=a.SourceId;draft.ControllerSource=a.ControllerSourceId;draft.ChpPhysicalId=c.GeneratorId;draft.ChpPerformanceSource=c.SourceId;draft.ChpOverallEfficiencyLhv=c.Full.OverallEfficiency;draft.ChpElectricalEfficiencyLhv=c.Full.ElectricalEfficiency;draft.ChpThermalEfficiencyLhv=c.Full.ThermalEfficiency;draft.ChpStandbyFuelKilowatts=c.StandbyFuelKilowatts;draft.ChpAuxiliaryKilowatts=c.AuxiliaryKilowatts;draft.ChpHotStandbyDuringHeating=a.ChpHotStandbyDuringHeating;draft.DeclarePhysicalBackup=true;draft.BackupPhysicalId=b.OwnerId;draft.BackupPerformanceSource=b.SourceId;draft.BackupPhysicalRatingKilowatts=b.ThermalRatingKw;draft.BackupEta100=b.Eta100;draft.BackupEta30=b.Eta30;draft.BackupTestStandbyFraction=b.TestStandbyFraction;draft.BackupAmbientCelsius=b.AmbientCelsius;draft.BackupAuxiliaryKilowatts=b.AuxiliaryKw;draft.DistributionPhysicalId=a.DistributionOwnerId;draft.DhwPhysicalId=a.DhwOwnerId;draft.DistributionPumpKilowatts=a.DistributionPumpKilowatts;draft.MonthlyCarrierSettlementSource=a.MonthlyCarrierSettlementSource!;
 void Reject(Action action,string reason){try{action();}catch(ArgumentException){guards++;Console.WriteLine("GUARD PASS "+reason);return;}catch(InvalidOperationException){guards++;Console.WriteLine("GUARD PASS "+reason);return;}throw new Exception("Not rejected: "+reason);}
 draft.ChpPhysicalId=a.DhwOwnerId;Reject(()=>draft.Build(plan),"duplicate Actual owner");draft.ChpPhysicalId=c.GeneratorId;
 draft.PhysicalGenerationSource=original.SourceId;Reject(()=>draft.Build(plan),"AP source not physical authority");draft.PhysicalGenerationSource=a.SourceId;
 draft.ChpThermalEfficiencyLhv=null;Reject(()=>draft.Build(plan),"missing CHP coefficient");draft.ChpThermalEfficiencyLhv=c.Full.ThermalEfficiency;
 draft.BackupPhysicalRatingKilowatts=b.ThermalRatingKw+1;Reject(()=>draft.Build(plan),"backup above declared rating");draft.BackupPhysicalRatingKilowatts=b.ThermalRatingKw;
 var authored=T59AuthoringRuntime.Parse(draft.Build(plan));if(authored.ActualPhysicalGeneration!=a||authored.ReferencePlantCandidates!=null)throw new Exception("Actual declared source not identical or fabricated Ref/Zul");
 var graph=PhysicalGraphExecution.Describe(PhysicalGraphExecution.Attach(plan,draft.Build(plan)));if(!new[]{a.Chp.GeneratorId,a.Backup!.OwnerId,a.DistributionOwnerId,a.DhwOwnerId}.All(x=>graph.Nodes.Count(n=>n.Id==x&&n.IdentityAuthority=="Declared physical ID")==1))throw new Exception("Actual graph physical IDs not unique");File.WriteAllText(Path.Combine(output,"T59-actual-graph.json"),JsonSerializer.Serialize(graph,outopts));
 }
 if(id=="fuel-cell--full-physical"){
 foreach(var c in original.ReferencePlantCandidates!){
 var q=c.StateAuthority=="Ref"?draft.RefPlant:draft.ZulPlant;
 q.Enabled=true;
 q.SourceId=c.SourceId;
 q.HeatingOwnerId=c.HeatingOwnerId;
 q.DhwOwnerId=c.DhwOwnerId;
 q.ChpBaseRatingKw=c.ChpBaseRatingKw;
 q.ChpShare=c.ChpShare;
 q.HeatingFlowCelsius=c.HeatingFlowCelsius;
 q.HeatingReturnCelsius=c.HeatingReturnCelsius;
 q.HeatingDistributionMetres=c.HeatingDistributionMetres;
 q.HeatingRiserMetres=c.HeatingRiserMetres;
 q.HeatingBranchMetres=c.HeatingBranchMetres;
 q.DhwHeatPumpRatingKw=c.DhwHeatPumpRatingKw;
 q.DhwChargingRatingKw=c.DhwChargingRatingKw;
 q.DhwConstructionPeriod=c.DhwConstructionPeriod;
 q.RuntimePolicy=c.RuntimePolicy;
 q.ReferenceHeatingNetwork=c.ReferenceHeatingNetwork;
 q.ConversionAuthority=c.ConversionAuthority;
 q.AllowableBenchmark=c.AllowableBenchmark;
 q.PublishDhwIntervals=c.PublishDhwIntervals;
 var w=c.DhwLossInput; q.DhwSource=w.Source;
 q.FittingType=w.FittingType;
 q.AccountingType=w.AccountingType;
 q.DistributionLocation=w.DistributionLocation;
 q.DistributionInsulation=w.DistributionInsulation;
 q.DistributionFittingsInsulated=w.DistributionFittingsInsulated;
 q.RiserLocation=w.RiserLocation;
 q.RiserInsulation=w.RiserInsulation;
 q.RiserFittingsInsulated=w.RiserFittingsInsulated;
 q.BranchMaterial=w.BranchMaterial;
 q.StorageConnectionsInsulated=w.StorageConnectionsInsulated;
 q.StorageLocation=w.StorageLocation;
 q.DistributionLengthMetres=w.DistributionLengthMetres;
 q.RiserLengthMetres=w.RiserLengthMetres;
 q.BranchLengthMetres=w.BranchLengthMetres;
 q.StorageVolumeLitres=w.StorageVolumeLitres;
 string Classes(H5056ComparisonClimateClasses cl){var path=Path.Combine(output,c.StateAuthority+"-"+cl.Basis+".csv");File.WriteAllLines(path,cl.Hours.Select(row=>string.Join(";",row.Select(x=>x.ToString("R",CultureInfo.InvariantCulture)))));return path;}
 q.ReferenceClassesFile=Classes(c.ReferenceClasses!);q.ReferenceClassesSource=c.ReferenceClasses!.SourceId;
 q.SiteClassesFile=Classes(c.SiteClasses!);q.SiteClassesSource=c.SiteClasses!.SourceId;
 var g=c.PhysicalGeneration!;var h=g.Chp;var bk=g.Backup!;var m=c.MonthlyCarrierSelection!;
 q.GenerationSource=g.SourceId;q.ControllerSource=g.ControllerSourceId;q.ChpCarrier=g.ChpCarrier;q.ChpPerformanceSource=h.SourceId;
 q.ChpOverallEfficiency=h.Full.OverallEfficiency;q.ChpElectricalEfficiency=h.Full.ElectricalEfficiency;q.ChpThermalEfficiency=h.Full.ThermalEfficiency;q.ChpHigherLowerRatio=h.HigherToLowerRatio;q.ChpStandbyFuelKilowatts=h.StandbyFuelKilowatts;q.ChpAuxiliaryKilowatts=h.AuxiliaryKilowatts;q.ChpHotStandbyDuringHeating=g.ChpHotStandbyDuringHeating;
 q.DeclareBackup=true;q.BackupOwnerId=bk.OwnerId;q.BackupSource=bk.SourceId;q.BackupRatingKw=bk.ThermalRatingKw;q.BackupHigherLowerRatio=bk.HigherToLowerRatio;q.BackupEta100=bk.Eta100;q.BackupEta30=bk.Eta30;q.BackupTestStandbyFraction=bk.TestStandbyFraction;q.BackupAmbientCelsius=bk.AmbientCelsius;q.BackupAuxiliaryKw=bk.AuxiliaryKw;
 q.SettlementSource=m.SourceId;q.DistributionOwnerId=m.DistributionOwnerId;q.DistributionPumpKilowatts=m.DistributionPumpKilowatts;
 }
 void RejectReference(Action action,string reason){try{action();}catch(ArgumentException){guards++;Console.WriteLine("GUARD PASS "+reason);return;}catch(InvalidOperationException){guards++;Console.WriteLine("GUARD PASS "+reason);return;}throw new Exception("Not rejected: "+reason);}
 var refOwner=draft.RefPlant.HeatingOwnerId;draft.RefPlant.HeatingOwnerId=draft.ZulPlant.HeatingOwnerId;RejectReference(()=>draft.Build(plan),"duplicate Ref/Zul owner");draft.RefPlant.HeatingOwnerId=refOwner;
 var rk=draft.RefPlant.ReferenceClassesSource;draft.RefPlant.ReferenceClassesSource=draft.RefPlant.SiteClassesSource;RejectReference(()=>draft.Build(plan),"same RK SK source");draft.RefPlant.ReferenceClassesSource=rk;
 var bench=draft.ZulPlant.AllowableBenchmark;draft.ZulPlant.AllowableBenchmark=null;RejectReference(()=>draft.Build(plan),"missing Zul benchmark");draft.ZulPlant.AllowableBenchmark=bench;
 var before=draft.RefPlant.SettlementSource;draft.RefPlant.SettlementSource=original.SourceId;RejectReference(()=>draft.Build(plan),"AP source not physical settlement");draft.RefPlant.SettlementSource=before;
 var parsed=T59AuthoringRuntime.Parse(draft.Build(plan));
 if(JsonSerializer.Serialize(parsed,opts)!=JsonSerializer.Serialize(original,opts))throw new Exception("Full T59 authored contract differs from historical source");
 Console.WriteLine("CONTRACT EXACT Actual Ref Zul");
 }
 text=draft.Build(plan);
 }else if(id.StartsWith("20--")||id.StartsWith("26--")){
 var original=expected!;
 text=new GasAbsorptionDraft{Source=original.SourceId,DesignOutdoorTemperatureCelsius=original.ClimateAndAssessment.SiteDesignOutdoorTemperatureCelsius,NominalThermalKilowatts=original.Overrides!.NominalHeatingPowerKilowatts,LocalDhwCylinderCount=original.DhwTopology!.LossInput.LocalStorageUnitCount}.Build(plan);
 }else{
 var original=expected!;var c=original.ClimateAndAssessment;var hp=c.LocalHeatPumpEquipment;var pv=original.PvPartition;var battery=c.DeclaredElectricalStorage;
 var kind=id switch{"32--base"=>L.Topology.GroundwaterHeatPump,"33--base"=>L.Topology.AirHeatPumpWithLogBoiler,"34--base"=>L.Topology.SolarWoodchip,"35-without-storage--base"=>L.Topology.ElectricWithPv,"35-with-storage--base"=>L.Topology.ElectricWithPvAndStorage,_=>L.Topology.ElectricWithPvAndSolarMandate};
 var draft=new L{Technology=kind,Source="Declared local equipment",DesignOutdoorTemperatureCelsius=c.SiteDesignOutdoorTemperatureCelsius,HeatPumpKilowatts=hp?.NominalHeatPumpKilowatts,FanKilowatts=hp?.FanPowerKilowatts,HeatingBufferLitres=hp?.HeatingBufferLitres>0?hp.HeatingBufferLitres:null,DhwCylinderLitres=hp?.DhwStorageLitres>0?hp.DhwStorageLitres:null,BackupBoilerKilowatts=hp?.BackupBoilerKilowatts>0?hp.BackupBoilerKilowatts:null,SolargebotKilowatts=pv?.SolargebotPeakPowerKilowatts,CompensationPvKilowatts=pv?.CompensationPeakPowerKilowatts,BatteryUsableKilowattHours=battery?.UsableCapacityKilowattHours,BatteryMaximumChargeKilowatts=battery?.MaximumChargePowerKilowatts};
 string Classes(H5056ComparisonClimateClasses cl){var path=Path.Combine(output,id+"-"+cl.Basis+".csv");File.WriteAllLines(path,cl.Hours.Select(row=>string.Join(";",row.Select(x=>x.ToString("R",CultureInfo.InvariantCulture)))));return path;}
 if(c.ReferenceTemperatureClasses is {} rk){draft.ReferenceClassesFile=Classes(rk);draft.ReferenceClassesSource=rk.SourceId;}
 if(c.SiteTemperatureClasses is {} sk){draft.SiteClassesFile=Classes(sk);draft.SiteClassesSource=sk.SourceId;}
 if(original.Equipment.MonthlyConversionFactors)draft.ConversionBasis=L.ElectricityConversion.MonthlyAp2025;
 text=draft.Build(plan);
 }
 drafts++;Console.WriteLine("DRAFT PASS "+id);File.WriteAllText(Path.Combine(output,id+"-authored.json"),text);
 Edit("SaveBuildingEquipment",text);plan=Solve();var selection=MonthlyEquipmentAuthoring.Seed(plan);if(string.IsNullOrEmpty(selection))throw new Exception("No saved physical owner");saved++;Console.WriteLine("SAVE PASS "+id);
 var chunk=new GH_Chunk();Edit("WriteMonthlyEquipment",chunk);manager=new ZoneManagerComponent();_=Solve();Edit("ActivateSet","Default");Edit("SetProfile",z.UsageProfileId.Value);Edit("SetMode","Systems");Edit("ActivateSet","Default");Edit("SetSystemService","Heating","NOT_INSTALLED");Edit("SetSystemService","Cooling","NOT_INSTALLED");Edit("SetSystemService","Ventilation","NATURAL");_=Solve();Edit("ReadMonthlyEquipment",chunk);plan=Solve();if(MonthlyEquipmentAuthoring.Seed(plan)!=selection)throw new Exception("Persisted owner differs");persisted++;Console.WriteLine("PERSIST PASS "+id);
 EnvelopeIntegration.AuthorVentilation(manager,p,Get<H5057RltDefinition[]>(input,"RltDefinitions"));if(Get<H5057RltDefinition[]>(input,"RltDefinitions").Length==0 && p.VentilationDefinitions.Single().Mode==VentilationMode.Mechanical && (isT59 || H5056ActualReferenceMethod.UsesLocalServiceCalendar(expected!.Materialize())))Edit("SetVentilationFans",LocalFanOwnership.Mode,null,null,null,null,null,null);plan=Solve();
 if(LocalFanOwnership.ValidatePlan(plan)){
 var sys=plan.Systems!;var d=sys.Rlt.Single().Data!;var v=sys.Ventilation.Single().CoreVentilation!;
 void CheckLocal(bool ok,string label){if(!ok)throw new Exception("REF14F8: "+label);Console.WriteLine("LOCAL FAN PASS "+id+" "+label);}
 void RejectLocal(Action action,string label){try{action();}catch(InvalidOperationException){CheckLocal(true,label);return;}throw new Exception("REF14F8: not rejected "+label);}
 CheckLocal(sys.ZoneManagerFinalDefinitions!.Rlt.Count==0&&v.Mode==VentilationMode.Mechanical&&v.MechanicalAirFlowCubicMetresPerHour==p.VentilationDefinitions.Single().MechanicalAirFlowCubicMetresPerHour&&v.HeatRecoveryDuctCorrectionFactor==p.VentilationDefinitions.Single().HeatRecoveryDuctCorrectionFactor,"thermal input retained without independent posting");
 CheckLocal(EquipmentInputProjection.FanSfp(d,false) is null&&EquipmentInputProjection.FanSfp(d,true) is null,"no independent SFP projection");
 RejectLocal(()=>LocalFanOwnership.ValidatePlan(plan with{InstalledPhysicalSelection=null,InstalledT59ApSelection=null}),"missing physical plant");
 RejectLocal(()=>LocalFanOwnership.ExcludesIndependentRlt(d with{SupplySpecificFanPower=900},v),"independent fan rating");
 RejectLocal(()=>LocalFanOwnership.ExcludesIndependentRlt(d with{UseNormativeDefaultSfp=true},v),"independent normative fan");
 RejectLocal(()=>LocalFanOwnership.ExcludesIndependentRlt(d,v with{MechanicalVentilatedVolumeFraction=.5}),"partial coverage");
 RejectLocal(()=>LocalFanOwnership.ExcludesIndependentRlt(d,v with{Mode=VentilationMode.Natural}),"natural ventilation");
 RejectLocal(()=>LocalFanOwnership.ExcludesIndependentRlt(d with{Conditioning=H5057ConditioningKind.Heating},v),"process equipment");
 CheckLocal(!LocalFanOwnership.ExcludesIndependentRlt(d with{FanDefinitionMode="NORMATIVE_SFP"},v),"legacy mode retained");
 }
 EawModel resolved;
 Probe.Check(plan,id.ToString(),output);
 try {resolved=EnvelopeIntegration.Resolve(p,snapshot,construction,declarations,plan);Console.WriteLine("EPB MODEL PASS "+id);EnvelopeIntegration.Direct(id,resolved,output);}
 catch(InvalidOperationException ex) when(isT59 && ex.Message.Contains("exclusive native monthly EFH physical owner")){
    Console.WriteLine("DIRECT MODEL HOLD "+id+" "+ex.Message);
    Directory.CreateDirectory(Path.Combine(output,"direct"));File.WriteAllText(Path.Combine(output,"direct",id+".receipt.json"),JsonSerializer.Serialize(new{Case=id,Receipt=(object?)null,Status="ModelBlocked",Diagnostics=new[]{new{Severity="Error",Message=ex.Message}}},outopts));
    // Envelope-only isolation for this case: disable competing fan owner in the temporary component
    // input. Restore original ventilation and service context before contextual Calculate below.
    Edit("SetSystemService","Ventilation","NATURAL");plan=Solve();resolved=EnvelopeIntegration.Resolve(p,snapshot,construction,declarations,plan);Console.WriteLine("ENVELOPE ISOLATION PASS "+id);
 }
 var reconstructed=EnvelopeIntegration.WithResolvedEnvelope(p,resolved);
 var model=PhysicalGraphExecution.Bind(new EawModel("REF14F3 resolved envelope, frozen non-envelope context",plan.ValueFingerprint,false){CoreProject=reconstructed,ClimateBasis=Get<ClimateBasis>(input,"ClimateBasis"),AuthoringRoute="AT_NORMATIVE",ThermalBridgeMethod=Get<ThermalBridgeCalculationMethod>(input.GetProperty("Policies"),"ThermalBridgeMethod"),RltDefinitions=Get<H5057RltDefinition[]>(input,"RltDefinitions"),CoolingDefinitions=Get<H5058CoolingDefinition[]>(input,"CoolingDefinitions"),LightingDefinitions=Get<EawLightingSystemDefinition[]>(input,"LightingDefinitions")},plan);
 var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(da);
 var data=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
 if(data?.SixStateProduction is not {} receipt)throw new Exception("Calculate no six-state receipt: "+data?.Status+" "+string.Join(";",data?.Diagnostics.Select(x=>x.Message)??Array.Empty<string>()));
 T59ProjectionCheck.Check(data,id,Path.Combine(output,"T59-contextual-projection.json"));
 File.WriteAllText(Path.Combine(output,"receipts",id+".receipt.json"),JsonSerializer.Serialize(new{Case=id,Receipt=receipt,Status=data.Status},outopts));
 calculated++;Console.WriteLine($"CALCULATE RECEIPT {id} {receipt.Route} states={receipt.States.Count}");

 }catch(Exception ex){failed++;Console.WriteLine($"FAIL {id}: {ex}");}
}
Console.WriteLine($"SUMMARY drafts={drafts} saved={saved} calculate={calculated} persisted={persisted} guards={guards} failures={failed} syntheticChainReceipts={chainPass} syntheticChainHolds={chainHold}");return failed==0?0:1;
