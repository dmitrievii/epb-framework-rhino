using System.Text.Json;
using Thermal=IVANCALC.Eaw.Normative.At2025.H5056_1;
using NationalEnergy=IVANCALC.Eaw.Normative.At2025.H5050_1;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Core.TechnicalSystems;
public static class ReportCheck {
 public static void Replay(EawModel model,GH_TestDataAccess da)
 {
    var replay=EnergyAssessmentWorker.ReplayHistoricalComparison(model);
    AustrianEnergyAssessmentCoordinator.EmitCompleteResult(da,replay);
 }
 // Recalculate with an independent cache scope and freshly materialized service
 // rows. No contextual envelope, saved catalogue mirror or golden output enters Calculate.
 public static void VerifyPhysical(EawModel model,string id,string output)
 {
  try { VerifyCold(model,id,output); }
  catch(Exception failure)
  {
      Console.WriteLine($"Physical check failed {id}: {failure}");
      throw;
  }
 }
 private static void VerifyCold(EawModel model,string id,string output)
 {
  var isolation=typeof(EnergyAssessmentWorker).GetMethod("BeginValidationCacheIsolation",
      System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)
      ??throw new InvalidOperationException("Cold calculation isolation missing");
  using var scope=(IDisposable)isolation.Invoke(null,null)!;
  // The actual EPB Model output is the authority. Never clear a legacy owner
  // or repair its service definitions inside qualification. This distinguishes
  // real direct component execution from a test-side materialization.
  var physical=model;
  if(physical.InstalledCatalogInputs is not null)
      throw new InvalidOperationException("Direct EPB Model contains a legacy catalogue input: "+id);
  if(physical.InstalledPhysicalSelection is {} owner)
  {
   var rows=new[]{owner.Materialize()};
   if(EawFingerprint.Of(physical.HeatingDhwDefinitions)!=EawFingerprint.Of(rows))
       throw new InvalidOperationException("Direct EPB Model has divergent physical heating rows: "+id);
   PhysicalAuthoringRuntime.RequirePartitionParity(physical);
  }
  CanonicalH505xCalculateRuntime.AssertCalculatePayload(physical);
  var adapter=physical.CanonicalH505xNumericalAdapter??throw new InvalidOperationException("Direct EPB Model missing numerical adapter: "+id);
  var finalHeating=adapter.FinalHeatingDhwDefinitions??adapter.HeatingDhwDefinitions;
  if(EawFingerprint.Of(finalHeating)!=EawFingerprint.Of(physical.HeatingDhwDefinitions))
      throw new InvalidOperationException("Direct EPB Model heating not released by final numerical adapter: "+id);
  if(physical.InstalledPhysicalSelection is not null||physical.InstalledT59ApSelection is not null)
  {
      if(adapter.NumericalBindingStatus!=CanonicalH505xCalculateRuntime.ImportedHeatingBindingStatus||adapter.HeatingDhwDefinitions.Count!=0)
          throw new InvalidOperationException("Imported local heating final authority missing or competing: "+id);
      bool rejected=false;
      try{CanonicalH505xCalculateRuntime.AssertCalculatePayload(physical with{
          CanonicalH505xNumericalAdapter=adapter with{FinalHeatingDhwDefinitions=Array.Empty<IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatingDhwDefinition>()}});}
      catch(InvalidOperationException){rejected=true;}
      if(!rejected)throw new InvalidOperationException("Stale imported numerical adapter was accepted: "+id);
  }
  var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(physical)).WithInput(1,true).WithInput(2,"MONTHLY");
  new EawCalculateCompleteComponent().TestSolve(da);
  var live=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
  if(live is null||live.WasCacheHit||live.SixStateProduction is not {Route:"Native"} native||
     native.NationalAssessment is not {} national||native.InstalledServiceGraph is not {} network||
     !ReferenceEquals(national.Receipt.InstalledServiceGraph,network)||
     native.States.Count!=6||native.States.Any(s=>!ReferenceEquals(s.PublishedEnergy,
         national.Receipt.States.Single(other=>other.Scenario==s.Scenario).PublishedEnergy)))
      throw new InvalidOperationException("Ordinary Calculate did not return its independent physical result: "+id+
          " "+string.Join(" | ",live?.Diagnostics.Select(d=>d.Message)??Array.Empty<string>()));
  if(native.States.Any(s=>s.MonthlyResultAdmitted))
  {
      if(!native.AllSixPublished&&(native.RkRequirement is not null||national.SourceSurfaceClosed==true||
         native.States.Any(s=>!s.MonthlyResultAdmitted&&(s.Holds.Count==0||s.SourceClosed||
             native.LocalCarrierResiduals?.ContainsKey(s.Scenario)==true))))
          throw new InvalidOperationException("Partial result supplied a requirement or lost an explicit hold: "+id);
      var directSeries=live.EnergySeries(EawEnergyBasis.Assessment);
      foreach(var state in native.States)
      {
          var vectors=directSeries.Where(r=>r.Scenario==state.Scenario).ToArray();
          if(state.PublishedEnergy is null)
          {
              if(vectors.Length!=0)throw new InvalidOperationException("Held state supplied energy vectors: "+id);
              continue;
          }
          var posted=state.PublishedEnergy.Ledger.Flows;
          if(vectors.Length!=posted.Count||vectors.Where((r,i)=>r.Carrier!=posted[i].Carrier.ToString()||
             r.Service!=posted[i].Use.ToString()||r.IsExport!=posted[i].IsExport||
             !r.MonthsKwh.SequenceEqual(posted[i].EnergyKilowattHours.ToArray())).Any())
              throw new InvalidOperationException("Ordinary component altered the national ledger: "+id);
      }
  }
  // Independent historical oracle, requested only after the actual GH component returned.
  da=new GH_TestDataAccess();
  Replay(physical,da);
  var data=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
  if(data is null || data.WasCacheHit || data.SixStateProduction is not {AllSixPublished:true} receipt)
      throw new InvalidOperationException("Fresh physical Calculate missing or incomplete for "+id);
  if(receipt.LocalCarrierResiduals is not {Count:6} balances||
     receipt.States.Any(s=>!balances.TryGetValue(s.Scenario,out var residual)||!double.IsFinite(residual)||residual>1e-8))
      throw new InvalidOperationException("Missing physical monthly settlement for "+id);
  var energyRows=data.EnergySeries(EawEnergyBasis.Assessment);
  foreach(var state in receipt.States)
  {
      var rows=energyRows.Where(r=>r.Scenario==state.Scenario).ToArray();
      var flows=state.PublishedEnergy!.Ledger.Flows;
      if(rows.Length!=flows.Count||rows.Where((r,i)=>r.Carrier!=flows[i].Carrier.ToString()||
         r.Service!=flows[i].Use.ToString()||r.IsExport!=flows[i].IsExport||
         !r.MonthsKwh.SequenceEqual(flows[i].EnergyKilowattHours.ToArray())).Any())
         throw new InvalidOperationException("Assessment energy series changed "+id);
  }
  // Inspect the network consumed by this cold transaction. No reconstruction.
  if(receipt.NationalAssessment is not null||receipt.InstalledServiceGraph is not {} comparisonGraph||
     ReferenceEquals(comparisonGraph,network)||EawFingerprint.Of(comparisonGraph.Projection.Model)!=EawFingerprint.Of(network.Projection.Model))
      throw new InvalidOperationException("Historical replay did not independently bind the same equipment: "+id);
  var projection=network.Projection;
  var graph=projection.Model;
  var machines=graph.GeneratorUnits.ToDictionary(g=>g.Id,StringComparer.Ordinal);
  var resolvedGraph=EawTechnicalSystemTopologyResolver.Resolve(graph);
  if(!projection.IsValid||!resolvedGraph.IsCalculationReady)
      throw new InvalidOperationException("Incomplete final service topology: "+id+" "+string.Join(", ",resolvedGraph.Findings));
  var bindings=network.Dispatch.ToArray();
  if(bindings.Length==0||bindings.Length!=resolvedGraph.Paths.Count||
     bindings.Where((b,i)=>b.Path.ZoneId!=resolvedGraph.Paths[i].ZoneId||b.Path.Service!=resolvedGraph.Paths[i].Service||
        !b.Path.GeneratorUnitIds.SequenceEqual(resolvedGraph.Paths[i].GeneratorUnitIds)).Any())
      throw new InvalidOperationException("Runtime dispatch and resolved service graph differ: "+id);
  if(physical.InstalledPhysicalSelection?.ClimateAndAssessment.LocalHeatPumpEquipment is {} hp)
  {
      var sources=bindings.Single(b=>b.Path.Service==EawTechnicalService.SpaceHeating).Candidates;
      if(sources.Count!=(hp.BackupBoilerKilowatts>0?2:1)||sources[0].NominalKw!=hp.NominalHeatPumpKilowatts||
         (sources.Count==2&&sources[1].NominalKw!=hp.BackupBoilerKilowatts))
          throw new InvalidOperationException("Live graph heat pump dispatch rating changed: "+id);
  }
  foreach(var machine in machines.Values)
      foreach(var service in new[]{EawTechnicalService.SpaceHeating,EawTechnicalService.DomesticHotWater,
          EawTechnicalService.SpaceCooling,EawTechnicalService.AirCooling})
          if(machine.Services.HasFlag(service)&&!bindings.Any(b=>b.Path.Service==service&&b.Candidates.Any(c=>c.GeneratorId==machine.Id)))
              throw new InvalidOperationException($"Unserved generator capability {machine.Id} / {service}: {id}");
  foreach(var path in resolvedGraph.Paths.Where(p=>p.Service==EawTechnicalService.DomesticHotWater&&p.IsComplete))
  {
      if(path.GeneratorUnitIds.Count==0||path.GeneratorUnitIds.Any(g=>!machines[g].Services.HasFlag(EawTechnicalService.DomesticHotWater)))
          throw new InvalidOperationException("DHW service has invalid generator ownership: "+id);
      var declaration=finalHeating.SingleOrDefault(h=>h.ZoneId==path.ZoneId)?.DhwTopology;
      if(declaration is not null&&
          !path.GeneratorUnitIds.SequenceEqual(new[]{declaration.GeneratorPhysicalId}))
          throw new InvalidOperationException("DHW path changed its declared owner: "+id);
  }
  foreach(var priority in graph.DispatchPolicies.SelectMany(policy=>policy.GeneratorPriorities))
      if(!machines.TryGetValue(priority.GeneratorUnitId,out var unit) ||
          (unit.Services & priority.Services)!=priority.Services)
          throw new InvalidOperationException("Dispatch requests a service outside a machine's capabilities: "+id);
  var solarComparisons=native.States.Select(s=>s.PublishedEnergy?.ReferenceRequirementBoundary?.IndependentPlant?.InstalledSolarComparison)
      .OfType<Lazy<Thermal.H5056CoupledPlant.Inlets>>().Select(l=>l.Value).ToArray();
  var processComparisons=native.States.Select(s=>s.PublishedEnergy?.ReferenceRequirementBoundary?.IndependentPlant?.InstalledProcessComparison)
      .OfType<Lazy<Thermal.H5056CoupledPlant.Inlets>>().Select(l=>l.Value).ToArray();
  foreach(var inlet in receipt.ConnectedInlets.Concat(native.ConnectedInlets).Concat(processComparisons).Concat(national.ConvergedServices.Select(x=>x.Inlets)).Concat(solarComparisons))
  {
      var heatingPath=bindings.Single(b=>b.Path.Service==EawTechnicalService.SpaceHeating);
      var waterPath=bindings.Single(b=>b.Path.Service==EawTechnicalService.DomesticHotWater);
      if(inlet.WaterOwner!=waterPath.RequireSingleGenerator()||
         (heatingPath.Candidates.Count==1?inlet.FixedHeatingOwner!=heatingPath.RequireSingleGenerator():inlet.FixedHeatingOwner is not null)||
         inlet.TankId!=waterPath.Path.StorageUnitIds.SingleOrDefault()||
         inlet.CylinderCount!=(inlet.TankId is null?0:graph.StorageUnits.Single(t=>t.Id==inlet.TankId).EquipmentMultiplicity??1)||
         !double.IsFinite(inlet.UnitWeight)||inlet.UnitWeight<=0||
         inlet.Heating.ToArray().Concat(inlet.Dhw.ToArray()).Any(q=>!double.IsFinite(q)||q<0))
          throw new InvalidOperationException("Generator inlet or storage ownership changed in Calculate: "+id);
  }
  if(native.AllSixPublished && native.ConnectedInlets.Count!=1)
      throw new InvalidOperationException("Published national state set lacks a single actual inlet: "+id);
  // Inspect the actual selected-climate national generator execution,
  // not a topology-only witness or a re-created validation model.
  var independentWater=native.ConnectedInlets.Where(i=>i.IndependentWaterElectricity is not null).ToArray();
  foreach(var inlet in independentWater)
  {
      if(inlet.Conversion is not {} conversion||conversion.Owner!=inlet.WaterOwner||conversion.Tank!=inlet.TankId||
         conversion.Months.Count!=12||conversion.Months.Where((point,m)=>
             point.Electricity!=inlet.IndependentWaterElectricity![m]||Math.Abs(point.Inlet-inlet.Dhw[m])>1e-8).Any()||
         !inlet.IndependentElectricWater||inlet.FixedHeatingOwner is null||inlet.FixedHeatingOwner==inlet.WaterOwner||
         machines[inlet.WaterOwner].TechnologyId!="DIRECT_ELECTRIC_DHW"||
         !machines[inlet.FixedHeatingOwner].Services.HasFlag(EawTechnicalService.SpaceHeating)||
         Enumerable.Range(0,12).Any(m=>!double.IsFinite(inlet.IndependentWaterElectricity![m])||
             Math.Abs(inlet.IndependentWaterElectricity[m]-1.005*inlet.Dhw[m])>1e-8*Math.Max(1,inlet.Dhw[m])))
          throw new InvalidOperationException("National independent direct-water conversion changed physical owner or energy: "+id);
  }
  var waterBalance=national.WaterPreBalance is {IsCalculated:true,Zones.Count:1} calculatedWater
      ?calculatedWater.Zones.Single():null;
  if(waterBalance is not null&&(!bindings.Any(b=>b.Path.ZoneId==waterBalance.ZoneId&&
         b.Path.Service==EawTechnicalService.DomesticHotWater)||
      waterBalance.UsefulDhwHeatDemandKilowattHours.ToArray().Concat(waterBalance.RecoverableDhwLossesKilowattHours.ToArray())
         .Any(q=>!double.IsFinite(q)||q<0)))
      throw new InvalidOperationException("Water demand or recoverable heat lost its physical zone: "+id);
  var localWater=waterBalance?.LocalWater;
  if(localWater is not null)
  {
      if(independentWater.Any(i=>!ReferenceEquals(i.Conversion,localWater)))
          throw new InvalidOperationException("Indoor water conversion was recalculated at final dispatch: "+id);
      var service=bindings.Single(b=>b.Path.Service==EawTechnicalService.DomesticHotWater);
      if(service.RequireSingleGenerator()!=localWater.Owner||service.Path.StorageUnitIds.Single()!=localWater.Tank||
         bindings.Where(b=>b.Path.Service==EawTechnicalService.SpaceHeating).Any(b=>
           b.Path.GeneratorUnitIds.Contains(localWater.Owner)||b.Path.StorageUnitIds.Contains(localWater.Tank))||
         localWater.Months.Count!=12||localWater.Months.Where((point,m)=>
           !double.IsFinite(point.Electricity)||point.Inlet<waterBalance!.UsefulDhwHeatDemandKilowattHours[m]||
           Math.Abs(point.Electricity-1.005*point.Inlet)>1e-8).Any())
          throw new InvalidOperationException("Independent local cylinder dispatch lost ownership or balance: "+id);
  }
  if(Thermal.H5056ActualReferenceMethod.LightInfraredFactor(true,3,20)!=.93 ||
     Thermal.H5056ActualReferenceMethod.LightInfraredFactor(true,3,20.01)!=null ||
     Thermal.H5056ActualReferenceMethod.LightInfraredFactor(false,3,10)!=null ||
     Thermal.H5056ActualReferenceMethod.LightInfraredFactor(true,0,10)!=null ||
     Thermal.H5056ActualReferenceMethod.LightInfraredFactor(true,3,null)!=null)
      throw new InvalidOperationException("Table 38 light construction eligibility changed.");
  var nationalStates=native.States.Select(state=>{
      var result=state.PublishedEnergy;
      var expected=receipt.States.Single(s=>s.Scenario==state.Scenario).PublishedEnergy!;
      double? residual=null;
      if(result is not null)
      {
          if(native.LocalCarrierResiduals is not {} checks||!checks.TryGetValue(state.Scenario,out var value)||
             !double.IsFinite(value)||value<0||value>1e-8||ReferenceEquals(result,expected))
              throw new InvalidOperationException("National carrier ownership or balance failed: "+id);
          residual=value;
      }
      var independent=result?.ReferenceRequirementBoundary?.IndependentPlant;
      // Compare the design denominator before comparing equipment energy. The
      // historical oracle is evaluated only after ordinary Calculate has returned.
      var historicalDenominator=expected.ReferenceRequirementBoundary?.IndependentPlant?.AllowableHeatingDenominatorKwh;
      var nationalDenominator=independent?.AllowableHeatingDenominatorKwh;
      if(state.Scenario==NationalEnergy.H5050ScenarioKind.AllowableReferenceClimate&&
         nationalDenominator is double directTarget&&historicalDenominator is double qualifiedTarget&&
         (!double.IsFinite(directTarget)||!double.IsFinite(qualifiedTarget)||Math.Abs(directTarget-qualifiedTarget)>1e-6))
          throw new InvalidOperationException($"Direct Allowable assessment benchmark differs from qualified design: {id}, {directTarget:R} vs {qualifiedTarget:R} kWh/a.");
      var spaceResult=result?.ReferenceRequirementBoundary?.IndependentSpacePlant;
      var selectedServices=result?.ReferenceRequirementBoundary?.SelectedThermalServices;
      var alternatives=result?.ReferenceRequirementBoundary?.AgeAlternatives;
      if(alternatives is {Count:>0})
      {
          if(selectedServices is not null||state.SourceClosed||alternatives.Count!=2||
             alternatives.Select(a=>a.Age).Distinct().Count()!=2)
              throw new InvalidOperationException("Unresolved auxiliary age was selected or dropped: "+id);
          foreach(var alternative in alternatives.Where(a=>a.Services is not null))
          {
              var plant=alternative.Space;
              var flows=alternative.Services!.Flows;
              if(independent?.OwnedWaterRecovery is not null&&
                 !ReferenceEquals(plant.SelectedWaterRecovery,independent.OwnedWaterRecovery))
                  throw new InvalidOperationException("Alternative space benchmark lost selected water thermal feedback: "+id);
              if(plant.IndependentRecoveryPasses<2||plant.IndependentRecoveryResidualKwh is not (>=0 and <=1e-6)||
                 plant.IndependentHeatingResidualKwh is not (>=0 and <=1e-6))
                  throw new InvalidOperationException("Independent space age study did not converge with the selected water owner: "+id);
              if(plant.ConnectedInlets is not {BoilerMonths:{Count:12},BoilerAuxiliaries:{Count:12}} combined ||
                 combined.FixedHeatingOwner!=combined.WaterOwner||combined.CylinderCount!=1||
                 plant.CombinedRatingKw is not double combinedRating||!double.IsFinite(combinedRating)||combinedRating<=0||
                 Enumerable.Range(0,12).Any(m=>
                    combined.BoilerMonths[m].RequiredHeatingKilowattHours!=combined.Heating[m]||
                    combined.BoilerMonths[m].RequiredDhwKilowattHours!=combined.Dhw[m]||
                    combined.BoilerAuxiliaries[m].HeatingRuntimePowerTotalKilowatts!=combinedRating||
                    combined.BoilerAuxiliaries[m].DhwChargingPowerKilowatts!=combinedRating||
                    combined.BoilerAuxiliaries[m].DhwBoilerAuxiliaryKilowattHours!=0||
                    combined.BoilerAuxiliaries[m].DhwBiomassFeedAuxiliaryKilowattHours!=0))
                  throw new InvalidOperationException("Independent space age study lost combined generator duty or duplicated shared drive: "+id);
              if(plant.IndependentHeatingPosted||plant.ConditionalHeatingLedger is not null||
                 plant.IndependentAuxiliaryAuthority is not null||plant.AuxiliaryAge!=alternative.Age.ToString()||
                 plant.ConnectedInlets?.TankId==independent?.ConnectedInlets?.TankId||flows.Count!=4||
                 !flows[0].EnergyKilowattHours.ToArray().SequenceEqual(plant.FuelHeating!)||
                 !flows[1].EnergyKilowattHours.ToArray().SequenceEqual(independent!.ElectricityDhw!)||
                 !flows[2].EnergyKilowattHours.ToArray().SequenceEqual(plant.AuxiliaryHeating!)||
                 !flows[3].EnergyKilowattHours.ToArray().SequenceEqual(independent.AuxiliaryDhw!))
                  throw new InvalidOperationException("Conditional reference service selection mismatch: "+id);
          }
      }
      if(selectedServices is not null)
      {
          if(spaceResult?.ConnectedInlets is not {} spaceInput||independent?.ConnectedInlets is not {} waterInput||
             spaceInput.FixedHeatingOwner==waterInput.WaterOwner||spaceInput.TankId==waterInput.TankId||
             spaceInput.TankId is null||waterInput.TankId is null||state.SourceClosed||
             selectedServices.Flows.Count!=4||selectedServices.Flows.Any(f=>f.IsExport)||
             selectedServices.Flows[0].SourceId!=spaceInput.FixedHeatingOwner||selectedServices.Flows[1].SourceId!=waterInput.WaterOwner||
             !selectedServices.Flows[0].EnergyKilowattHours.ToArray().SequenceEqual(
                selectedServices.Flows[0].Carrier==NationalEnergy.H5050EnergyCarrier.Electricity?spaceResult.ElectricityHeating!:spaceResult.FuelHeating!)||
             !selectedServices.Flows[1].EnergyKilowattHours.ToArray().SequenceEqual(independent.ElectricityDhw!)||
             !selectedServices.Flows[2].EnergyKilowattHours.ToArray().SequenceEqual(spaceResult.AuxiliaryHeating!)||
             !selectedServices.Flows[3].EnergyKilowattHours.ToArray().SequenceEqual(independent.AuxiliaryDhw!))
              throw new InvalidOperationException("Mixed reference selected a foreign service or duplicated its energy: "+id);
      }
      bool mixedPosted=result?.ReferenceRequirementBoundary?.MixedServicesPosted==true;
      bool stateFirst=independent?.IndependentHeatingPosted==true||mixedPosted;
      if(independent?.InstalledRenewablesExcluded==true&&
         (!stateFirst||mixedPosted||state.SourceClosed||result is null||
          result.PhotovoltaicAllocation is not null||result.Ledger.PhotovoltaicElectricalStoragePresent||
          result.Ledger.Flows.Any(f=>f.IsExport)||expected.Ledger.Flows.Any(f=>f.IsExport)))
          throw new InvalidOperationException("Independent reference inherited installed renewable equipment or changed the qualified boundary: "+id);
      if(independent is {ReferenceTechnology:"AirWaterHeatPump",ConnectedInlets:not null})
      {
          if((independent.HeatPumpCapacityDesign is null)==string.IsNullOrWhiteSpace(independent.HeatPumpCapacityDesignHold))
              throw new InvalidOperationException("Independent HP requires exactly one capacity design outcome: "+id);
          if(independent.HeatPumpCapacityDesign is {} capacity)
          {
              var sizing=capacity.Sizing;
              if(independent.CapacitySizedExecution)
              {
                  if(independent.ActualStorageLitres is not double litres||!double.IsFinite(litres)||litres<=0)
                      throw new InvalidOperationException("Sized reference lost the DHW cylinder: "+id);
                  foreach(var cell in capacity.Intervals.Where(c=>c.Dhw>0))
                  {
                      var occupation=(cell.HeatingHours+cell.DhwHours)/cell.CalendarHours;
                      var factor=Thermal.H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,
                          occupation,litres,sizing.ExecutedNominalKw);
                      if(cell.PhysicalDhwPartLoad is not double actualFactor||!double.IsFinite(actualFactor)||
                         Math.Abs(actualFactor-factor)>1e-12)
                          throw new InvalidOperationException("Reference DHW lost Table 44 storage ownership: "+id);
                  }
              }
              if(sizing.HourlyComparison)
              {
                  var inputs=physical.InstalledPhysicalSelection?.ClimateAndAssessment;
                  var archived=state.Scenario==NationalEnergy.H5050ScenarioKind.AllowableReferenceClimate
                      ?inputs?.ReferenceTemperatureClasses:inputs?.SiteTemperatureClasses;
                  if(archived is not null)
                  {
                      var frequencies=archived.CopyHours();
                      for(int month=1;month<=12;month++)
                      {
                          var observed=capacity.Intervals.Where(c=>c.Month==month).ToDictionary(c=>c.HourlyClass,c=>c.CalendarHours);
                          if(frequencies[month-1].Where((v,k)=>observed.GetValueOrDefault(k-30)!=v).Any()||
                             observed.Values.Sum()!=frequencies[month-1].Sum())
                              throw new InvalidOperationException("Reconstructed monthly heat pump hours differ: "+id+" month "+month);
                      }
                  }
              }
              var inlet=independent.ConnectedInlets;
              if((independent.CapacitySizedExecution?sizing.ExecutedNominalKw:sizing.DesignCandidateKw)!=independent.CombinedRatingKw||
                 sizing.Months.Count!=12||
                 sizing.ExecutedNominalKw<sizing.DesignCandidateKw||sizing.ExecutedNominalKw<=sizing.MinimumRequiredKw||
                 state.SourceClosed||
                 Enumerable.Range(1,12).Any(m=>Math.Abs(capacity.Intervals.Where(c=>c.Month==m).Sum(c=>c.Heat)-inlet.Heating[m-1])>1e-7||
                     Math.Abs(capacity.Intervals.Where(c=>c.Month==m).Sum(c=>c.Dhw)-inlet.Dhw[m-1])>1e-7)||
                 capacity.Intervals.Any(c=>c.HeatingHours+c.DhwHours>c.CalendarHours+1e-8))
                  throw new InvalidOperationException("Independent HP capacity design changed generator inlets or calendar: "+id);
          }
      }
      var rkReference=native.States.Single(s=>s.Scenario==NationalEnergy.H5050ScenarioKind.AllowableReferenceClimate)
          .PublishedEnergy?.ReferenceRequirementBoundary?.IndependentPlant;
      if(state.Scenario is NationalEnergy.H5050ScenarioKind.AllowableReferenceClimate or NationalEnergy.H5050ScenarioKind.AllowableSiteClimate)
      {
          var otherKind=state.Scenario==NationalEnergy.H5050ScenarioKind.AllowableReferenceClimate
              ?NationalEnergy.H5050ScenarioKind.AllowableSiteClimate:NationalEnergy.H5050ScenarioKind.AllowableReferenceClimate;
          var other=native.States.Single(s=>s.Scenario==otherKind).PublishedEnergy?.ReferenceRequirementBoundary;
          VerifyHpPair(independent,other?.IndependentPlant);
          VerifyHpPair(spaceResult,other?.IndependentSpacePlant);
          void VerifyHpPair(NationalEnergy.H5050ReferencePlantReceipt? plant,NationalEnergy.H5050ReferencePlantReceipt? opposite)
          {
              if(plant?.CommonCapacityCheck is not {} check)return;
              if(!plant.CapacitySizedExecution||plant.HeatPumpCapacityDesign is not {} local||
                 plant.CombinedRatingKw!=local.Sizing.ExecutedNominalKw||
                 local.Sizing.DesignCandidateKw!=check.HeatPumpCapacityDesign?.Sizing.DesignCandidateKw||
                 local.Sizing.ExecutedNominalKw<=local.Sizing.MinimumRequiredKw||
                 local.Sizing.ExecutedNominalKw>check.CombinedRatingKw||
                 check.IndependentHeatingPosted||check.PairedHeatPumpCapacityKw is null||
                 opposite?.CommonCapacityCheck is null||
                 ReferenceEquals(plant.ConnectedInlets,opposite.ConnectedInlets)||
                 ReferenceEquals(plant.IndependentDemand,opposite.IndependentDemand)&&plant.IndependentDemand is not null)
                  throw new InvalidOperationException("Independent HP duty or shared sizing verification lost: "+id);
              plant=check;
              opposite=opposite.CommonCapacityCheck;
              if(plant.PairedHeatPumpCapacityKw is not double common)throw new InvalidOperationException("Missing common rating.");
              if(!plant.CapacitySizedExecution||plant.CombinedRatingKw!=common||
                 plant.HeatPumpCapacityDesign?.Sizing.ExecutedNominalKw!=common||
                 plant.PairedHeatPumpCapacityHold is not null||state.SourceClosed||
                 opposite is not null&&(!opposite.CapacitySizedExecution||opposite.PairedHeatPumpCapacityKw!=common||
                     opposite.CombinedRatingKw!=common||
                     plant.HeatPumpCapacityDesign?.Sizing.DesignCandidateKw!=opposite.HeatPumpCapacityDesign?.Sizing.DesignCandidateKw||
                     plant.HeatingRatingKw!=opposite.HeatingRatingKw||plant.DhwRatingKw!=opposite.DhwRatingKw||
                     ReferenceEquals(plant.ConnectedInlets,opposite.ConnectedInlets)||
                     ReferenceEquals(plant.HeatPumpCapacityDesign,opposite.HeatPumpCapacityDesign)))
                  throw new InvalidOperationException("RK/SK paired HP lost common physical design or independent execution: "+id);
          }
      }
      bool pairedConventional=state.Scenario==NationalEnergy.H5050ScenarioKind.AllowableSiteClimate&&stateFirst&&
          rkReference is {IndependentHeatingPosted:true}&&independent!.ReferenceTechnology is ("GasCondensing" or "Pellet" or "DistrictExchanger");
      if(pairedConventional&&independent?.FixedRkDesignRating!=true)
          throw new InvalidOperationException("Paired conventional SK did not use executed RK design: "+id);
      if(independent?.FixedRkDesignRating==true)
      {
          if(state.Scenario!=NationalEnergy.H5050ScenarioKind.AllowableSiteClimate||
             rkReference is not {IndependentHeatingPosted:true}||
             rkReference.ReferenceTechnology!=independent.ReferenceTechnology||
             rkReference.HeatingRatingKw!=independent.HeatingRatingKw||
             rkReference.DhwRatingKw!=independent.DhwRatingKw||
             rkReference.CombinedRatingKw!=independent.CombinedRatingKw||
             (stateFirst&&(ReferenceEquals(rkReference.IndependentDemand,independent.IndependentDemand)||
                 ReferenceEquals(rkReference.ConditionalHeatingLedger,independent.ConditionalHeatingLedger))))
              throw new InvalidOperationException("SK fixed rating changed or reused monthly RK result: "+id);
      }
      var processAudit=independent?.InstalledProcessComparison?.Value;
      if(processAudit is not null&&(!stateFirst||mixedPosted||state.SourceClosed||
          processAudit.SharedSecondaryExchangerOwner is not {} original||
          processAudit.FixedHeatingOwner!=original||processAudit.WaterOwner!=original||
          processAudit.TankId is not null||processAudit.SeparateExchangerHeatCredit is not {} originalCredit||
          originalCredit.ToArray().Any(v=>v!=0)||independent?.ConnectedInlets is not {TankId:not null} replacement||
          replacement.FixedHeatingOwner==original||replacement.WaterOwner==original||
          independent.IndependentCoolingExecuted!=true))
          throw new InvalidOperationException("Installed shared exchanger and independent process store are not isolated: "+id);
      var solarAudit=independent?.InstalledSolarComparison?.Value;
      if(solarAudit is not null&&(!stateFirst||mixedPosted||independent?.InstalledRenewablesExcluded!=true||
          independent.ConnectedInlets is not {SolarServiceMonths:null,SolarAuxiliaryMonths:null,SolarBoilerMonths:null}||
          solarAudit.SolarServiceMonths is not {Count:12}||solarAudit.SolarAuxiliaryMonths is not {Count:12}||
          solarAudit.SolarBoilerMonths is not {Count:12}||result is null||
          result.SystemFlowMetrics.Where(p=>p.Key.EndsWith(".SOLAR_YIELD",StringComparison.Ordinal))
              .Any(p=>p.Value.ToArray().Any(q=>q!=0))))
          throw new InvalidOperationException("Installed solar buffer crossed the independent reference boundary: "+id);
      var iteration=national.ConvergedServices.SingleOrDefault(x=>x.Scenario==state.Scenario);
      if((iteration is not null)!=(result is not null&&!stateFirst))
          throw new InvalidOperationException("Competing, missing or unpublished coupled state: "+id);
      if(iteration is not null)
      {
          var actualInlet=iteration.Inlets;
          if(actualInlet.LocalHeatingDays is {} localDays)
          {
              if(state.SourceClosed || localDays.Count!=12 ||
                 state.Scenario is NationalEnergy.H5050ScenarioKind.AllowableReferenceClimate or NationalEnergy.H5050ScenarioKind.AllowableSiteClimate ||
                 (actualInlet.LocalCylinderBank ? actualInlet.FixedHeatingOwner!=actualInlet.WaterOwner ||
                     actualInlet.IndependentElectricWater : actualInlet.Conversion is null))
                  throw new InvalidOperationException("Local calendar or generator ownership mismatch: "+id);
              var localHeat=result!.SystemFlowMetrics["SYS.HEATING.GENERATOR_FINAL"];
              var localDhw=result.SystemFlowMetrics["SYS.DHW.GENERATOR_FINAL"];
              for(int m=0;m<12;m++)
              {
                  var days=localDays[m];
                  if(days!=0 && days!=DateTime.DaysInMonth(2025,m+1))
                      throw new InvalidOperationException("Invalid local service month: "+id);
                  if(actualInlet.LocalInfraredFactor is double f &&
                     (Math.Abs(localHeat[m]-(f+.005)*actualInlet.BuildingHeating[m])>1e-7 ||
                      Math.Abs(localDhw[m]-1.005*actualInlet.BuildingDhw[m])>1e-7))
                      throw new InvalidOperationException("Infrared correction crossed the DHW boundary: "+id);
                  if(actualInlet.LocalCylinderBank &&
                     (Math.Abs(localHeat[m]-.65*actualInlet.BuildingHeating[m])>1e-7 ||
                      Math.Abs(localDhw[m]-.65*actualInlet.BuildingDhw[m])>1e-7))
                      throw new InvalidOperationException("Absorption generator input or cylinder multiplicity mismatch: "+id);
                  if(physical.InstalledPhysicalSelection?.ClimateAndAssessment.LocalHeatPumpEquipment is {BackupBoilerKilowatts:0} gw &&
                     physical.RltDefinitions.Count==0)
                  {
                      var drive=actualInlet.LocalServiceAuxiliaries![m];
                      if(drive.HeatPumpActualRuntimeHours is not double hours || !double.IsFinite(hours) ||
                         hours!=drive.HydronicDistributionRuntimeHours || drive.HydronicDistributionRuntimeExceedsCalendar ||
                         Math.Abs(drive.HeatingAirDistributionAuxiliaryKilowattHours-gw.FanPowerKilowatts*24*days)>1e-8)
                          throw new InvalidOperationException("Groundwater pump runtime or fan ownership mismatch: "+id);
                      var intervals=actualInlet.GroundwaterIntervals?.Where(x=>x.Month==m+1).ToArray()
                          ?? throw new InvalidOperationException("Missing connected groundwater intervals: "+id);
                      if(Math.Abs(intervals.Sum(x=>x.HeatingHeat)-actualInlet.BuildingHeating[m])>1e-7 ||
                         Math.Abs(intervals.Sum(x=>x.HeatingDrive)-localHeat[m])>1e-7 ||
                         Math.Abs(intervals.Sum(x=>x.HeatingRuntime)-hours)>1e-8 ||
                         intervals.Any(x=>x.DhwHeat!=0 || x.DhwRuntime!=0 || x.HeatingRuntime>x.HeatingHours+1e-8 ||
                            Math.Abs(x.HeatingCapacity*x.HeatingRuntime-x.HeatingHeat)>1e-8 ||
                            Math.Abs(x.HeatingHours*x.CommonLoadFactor-x.HeatingRuntime)>1e-8))
                          throw new InvalidOperationException("Groundwater interval heat, drive or runtime differs from settlement: "+id);
                  }
              }
          }
          if(actualInlet.BoilerMonths is {} cycles)
          {
              if(state.SourceClosed||actualInlet.FixedHeatingOwner!=actualInlet.WaterOwner||
                 cycles.Count!=12||actualInlet.BoilerAuxiliaries is not {Count:12} drives)
                  throw new InvalidOperationException("Shared boiler source or monthly ownership changed: "+id);
              for(int m=0;m<12;m++)
              {
                  var cycle=cycles[m];var drive=drives[m];
                  if(cycle.Month!=m+1||drive.Month!=m+1||!double.IsFinite(cycle.RuntimeHours+cycle.StandbyHours)||
                     Math.Abs(cycle.RequiredCombinedKilowattHours-actualInlet.Heating[m]-actualInlet.Dhw[m])>1e-7||
                     Math.Abs(cycle.RuntimeHours*cycle.NominalPowerPerSystemKilowatts-cycle.RequiredCombinedKilowattHours)>1e-7||
                     Math.Abs(cycle.RuntimeHours+cycle.StandbyHours-cycle.AvailableHours)>1e-7||
                     Math.Abs(cycle.CombinedLossAllocationIdentityDeltaKilowattHours)>1e-7||
                     drive.DhwBoilerAuxiliaryKilowattHours!=0||
                     (actualInlet.TankId is null)!=(cycle.DhwCyclingStorageVolumePerSystemLitres==0))
                      throw new InvalidOperationException("Boiler runtime, charging or shared loss allocation failed: "+id+" month "+(m+1));
              }
          }
          if(actualInlet.Conversion is {} waterRun)
          {
              if(waterRun.Owner!=actualInlet.WaterOwner||waterRun.Tank!=actualInlet.TankId||
                 !actualInlet.IndependentElectricWater||actualInlet.IndependentWaterElectricity is not {} billed||
                 localWater is not null&&!ReferenceEquals(waterRun,localWater)||
                 Enumerable.Range(0,12).Any(m=>waterRun.Months[m].Electricity!=billed[m]||
                     Math.Abs(1.005*actualInlet.Dhw[m]-billed[m])>1e-8))
                  throw new InvalidOperationException("Installed state changed water energy or ownership: "+id);
          }
          else if(actualInlet.IndependentWaterElectricity is not null||localWater is not null)
              throw new InvalidOperationException("Installed state dropped its water conversion: "+id);
          if(iteration.Passes is <2 or >60||iteration.CarrierRows<=0||
             !double.IsFinite(iteration.RecoveryResidualKwh)||iteration.RecoveryResidualKwh is <0 or >1e-6||
             !double.IsFinite(iteration.ServiceResidualKwh)||iteration.ServiceResidualKwh is <0 or >1e-6||
             iteration.ServiceRecovery.Count!=12||iteration.CalculatedRecovery.Count!=12||iteration.BuildingRecovery.Count!=12||
             Enumerable.Range(0,12).Any(m=>!double.IsFinite(iteration.ServiceRecovery[m])||
                 !double.IsFinite(iteration.CalculatedRecovery[m])||
                 Math.Abs(iteration.ServiceRecovery[m]-iteration.CalculatedRecovery[m])>1e-6||
                 iteration.BuildingRecovery[m]!=(iteration.ExcludedByReferenceView?0:iteration.ServiceRecovery[m])))
              throw new InvalidOperationException("Coupled monthly service recovery mismatch: "+id);
      }
      if(stateFirst)
      {
          var sourceLedger=mixedPosted?selectedServices:independent?.ConditionalHeatingLedger;
          var expectedHeb=mixedPosted&&sourceLedger is not null?
              Enumerable.Range(0,12).Select(m=>sourceLedger.Flows.Sum(f=>f.EnergyKilowattHours[m])).ToArray():independent?.Heb;
          if(independent?.IndependentFan is {} fanReceipt)
          {
              var ventilation=result!.Ledger.Flows.Where(f=>f.Use==NationalEnergy.H5050EnergyUse.Ventilation).ToArray();
              if(!independent.IndependentNaturalAirProjected||state.SourceClosed||expectedHeb is null||
                 ventilation.Length!=2||fanReceipt.MonthlyFanReceipts.Count!=12||
                 ventilation.Any(f=>f.IsExport||f.Carrier!=NationalEnergy.H5050EnergyCarrier.Electricity)||
                 !ventilation[0].EnergyKilowattHours.ToArray().SequenceEqual(fanReceipt.FanFinalEnergyHeating.ToArray())||
                 !ventilation[1].EnergyKilowattHours.ToArray().SequenceEqual(fanReceipt.FanFinalEnergyCooling.ToArray())||
                 Enumerable.Range(0,12).Any(m=>Math.Abs(ventilation.Sum(f=>f.EnergyKilowattHours[m])-
                     fanReceipt.MonthlyFanReceipts[m].SupplyEnergy-fanReceipt.MonthlyFanReceipts[m].ExtractEnergy)>1e-8))
                  throw new InvalidOperationException("Independent H5057 fan receipt mismatch: "+id);
              expectedHeb=expectedHeb.Zip(fanReceipt.FanFinalEnergyHeating.ToArray(),(q,h)=>q+h).ToArray();
          }
          if(result is null||independent!.ConnectedInlets is not {} inlet||
             sourceLedger is null||expectedHeb is null||
             state.Scenario is not (NationalEnergy.H5050ScenarioKind.AllowableReferenceClimate or NationalEnergy.H5050ScenarioKind.AllowableSiteClimate)||
             network.Dispatch.SelectMany(d=>d.Candidates).Any(c=>c.GeneratorId==inlet.FixedHeatingOwner||c.GeneratorId==inlet.WaterOwner)||
             !result.HeatingEnergyDemand.ToArray().SequenceEqual(expectedHeb)||
             !result.Ledger.Flows.Where(f=>f.Use is NationalEnergy.H5050EnergyUse.SpaceHeating or
                 NationalEnergy.H5050EnergyUse.DomesticHotWater or NationalEnergy.H5050EnergyUse.HeatingAuxiliary)
                 .Select(f=>(f.Use,f.Carrier,f.SourceId,Months:string.Join("|",f.EnergyKilowattHours.ToArray().Select(v=>v.ToString("R",System.Globalization.CultureInfo.InvariantCulture)))))
                 .SequenceEqual(sourceLedger.Flows.Select(f=>(f.Use,f.Carrier,f.SourceId,Months:string.Join("|",f.EnergyKilowattHours.ToArray().Select(v=>v.ToString("R",System.Globalization.CultureInfo.InvariantCulture)))))))
              throw new InvalidOperationException("State-first reference plant was not the sole heating ledger owner: "+id);
      }
      bool coupledRecovery=stateFirst&&independent!.IndependentRecoveryPasses>=2&&
          independent.IndependentRecoveryResidualKwh is double dr&&double.IsFinite(dr)&&dr>=0&&dr<=1e-6&&
          independent.IndependentHeatingResidualKwh is double hr&&double.IsFinite(hr)&&hr>=0&&hr<=1e-6;
      if(stateFirst)
      {
          if(!coupledRecovery||independent!.IndependentHeatingResult is not {} heatingResult||
              independent.IndependentProject is not {} recoveredProject||
              independent.IndependentDemand is not {} recoveredDemand||
              heatingResult.Zones.Count!=1||recoveredDemand.Zones.Count!=1||
              recoveredProject.ExternalBalanceTransfers.ZoneTransfers.Count!=1||
              independent.RecoverableDhw is not {Length:12} recovered||
              !recovered.SequenceEqual(recoveredProject.ExternalBalanceTransfers.ZoneTransfers.Single().RecoverableDomesticHotWaterLosses.ToArray())||
              Enumerable.Range(0,12).Any(m=>!double.IsFinite(recovered[m])||
                  Math.Abs(recovered[m]-heatingResult.Zones.Single().RecoverableDhwLossesKilowattHours[m])>1e-6)||
              independent.UsefulHeating is null||!independent.UsefulHeating.SequenceEqual(recoveredDemand.HeatingDemand.ToArray()))
              throw new InvalidOperationException("State-first reference recovery was not converged on its own physical thermal state: "+id);
      }
      if(mixedPosted)
      {
          if(independent?.IndependentHeatingPosted==true||spaceResult?.IndependentHeatingPosted==true||
             spaceResult?.ConnectedInlets is not {} mixedInlet||
             result?.ReferenceRequirementBoundary?.MixedCommonRecoveryResidualKwh is not double mixedDelta||
             !double.IsFinite(mixedDelta)||mixedDelta<0||mixedDelta>1e-6||
             network.Dispatch.SelectMany(d=>d.Candidates).Any(c=>c.GeneratorId==mixedInlet.FixedHeatingOwner)||
             (spaceResult.SelectedWaterRecovery is null&&spaceResult.IndependentRecoveryPasses<2)||
             (spaceResult.SelectedWaterRecovery is not null&&!ReferenceEquals(spaceResult.SelectedWaterRecovery,independent?.OwnedWaterRecovery))||
             (spaceResult.SelectedWaterRecovery?.Values.ToArray()??spaceResult.RecoverableDhw) is not {Length:12} spaceRecovery||
             independent?.RecoverableDhw is not {Length:12} waterRecovery||
             spaceResult.IndependentDemand is not {} spaceDemand||independent.IndependentDemand is not {} waterDemand||
             Enumerable.Range(0,12).Any(m=>Math.Abs(spaceRecovery[m]-waterRecovery[m])>1e-6||
                 Math.Abs(spaceDemand.HeatingDemand[m]-waterDemand.HeatingDemand[m])>1e-6||
                 Math.Abs(spaceDemand.CoolingDemand[m]-waterDemand.CoolingDemand[m])>1e-6))
              throw new InvalidOperationException("Mixed reference selected services do not share the verified thermal state: "+id);
      }
      if(stateFirst && !mixedPosted && independent!.ReferenceTechnology is
          (nameof(NationalEnergy.H5050ReferenceGenerator.GasCondensing) or
           nameof(NationalEnergy.H5050ReferenceGenerator.Pellet) or
           nameof(NationalEnergy.H5050ReferenceGenerator.DistrictExchanger)))
      {
          var stored=independent.ConnectedInlets!;
          if(stored.FixedHeatingOwner!=stored.WaterOwner || stored.CylinderCount!=1 || stored.TankId is null ||
             stored.UnitWeight!=1 || stored.BoilerMonths is not {Count:12} cycles ||
             stored.BoilerAuxiliaries is not {Count:12} drives ||
             independent.CombinedRatingKw is not double rating || !double.IsFinite(rating) || rating<=0 ||
             independent.HeatingRatingKw is not double rh || independent.DhwRatingKw is not double tw ||
             Math.Abs(rating-(rh+tw))>1e-8)
              throw new InvalidOperationException("Missing shared stored design, generator or pump owner: "+id);
          for(int m=0;m<12;m++)
          {
              var cycle=cycles[m]; var drive=drives[m];
              var hours=(stored.Heating[m]+stored.Dhw[m])/rating;
              if(cycle.Month!=m+1 || drive.Month!=m+1 ||
                 cycle.RequiredHeatingKilowattHours!=stored.Heating[m] || cycle.RequiredDhwKilowattHours!=stored.Dhw[m] ||
                 drive.HeatingRuntimePowerTotalKilowatts!=rating || drive.DhwChargingPowerKilowatts!=rating ||
                 !double.IsFinite(drive.HydronicDistributionRuntimeHours) ||
                 Math.Abs(drive.HydronicDistributionRuntimeHours-hours)>1e-8 ||
                 drive.DhwHeatExchangerAuxiliaryKilowattHours!=0 || drive.DhwBoilerAuxiliaryKilowattHours!=0 ||
                 drive.DhwBiomassFeedAuxiliaryKilowattHours!=0)
                  throw new InvalidOperationException($"Shared inlet, charging power or drive allocation mismatch: {id}, {state.Scenario}, {m+1}");
          }
          var circulating=independent.IndependentProject!.RegulatoryContext.BuildingCategory !=
              IVANCALC.Eaw.Core.Model.BuildingCategory.SingleFamilyHouse;
          var zoneResult=independent.IndependentHeatingResult!.Zones.Single();
          if(independent.DhwCirculation!=circulating || zoneResult.DhwLosses is not {} pipes ||
             (pipes.CirculationDistributionLengthPerSystemMetres+pipes.CirculationRiserLengthPerSystemMetres>0)!=circulating ||
             zoneResult.AuxiliaryEnergy?.Months is not {Count:12} months ||
             months.Any(m=>!double.IsFinite(m.DhwDistributionAuxiliaryKilowattHours) ||
                 (circulating ? m.DhwDistributionAuxiliaryKilowattHours<=0 : m.DhwDistributionAuxiliaryKilowattHours!=0)))
              throw new InvalidOperationException($"Reference DHW circulation, return pipes or pump inconsistent: {id}, {state.Scenario}");
      }
      var attributeAuthority=stateFirst?independent!.IndependentAuxiliaryAuthority:null;
      if(attributeAuthority is not null&&(!string.Equals(attributeAuthority.ComponentAge.ToString(),independent!.AuxiliaryAge,StringComparison.Ordinal)||
          string.IsNullOrWhiteSpace(attributeAuthority.Source)||attributeAuthority.ActualSourceId==independent.ConnectedInlets!.FixedHeatingOwner))
          throw new InvalidOperationException("Independent auxiliary attribute authority is inconsistent: "+id);
      if(stateFirst&&independent!.IndependentCoolingExecuted)
      {
          var coldRows=result!.Ledger.Flows.Where(f=>f.Use==NationalEnergy.H5050EnergyUse.Cooling).ToArray();
          var fanC=independent.IndependentCoolingResult?.Zones.Single().Eq61To64?.MonthlyAirTransportCoolingElectricity;
          if(fanC is not null&&fanC.AnnualSum>0&&
             (processAudit is null||!result.Ledger.Flows.Any(f=>f.Use==NationalEnergy.H5050EnergyUse.Ventilation&&
               !f.IsExport&&f.Carrier==NationalEnergy.H5050EnergyCarrier.Electricity&&
               f.EnergyKilowattHours.ToArray().SequenceEqual(fanC.ToArray()))))
              throw new InvalidOperationException("Missing cooling fan transfer: "+id);
          if(coldRows.Any(f=>f.IsExport)||Enumerable.Range(0,12).Any(m=>
              !double.IsFinite(result.CoolingEnergyDemand[m])||
              Math.Abs(coldRows.Sum(f=>f.EnergyKilowattHours[m])+(fanC?[m]??0)-result.CoolingEnergyDemand[m])>1e-6))
              throw new InvalidOperationException("Independent cooling carrier attribution failed: "+id);
      }
      var absorption=stateFirst?independent!.IndependentAbsorption:null;
      if(absorption is not null)
      {
          if(!absorption.Applies||absorption.Zones.Count!=1||!independent!.IndependentCoolingExecuted||
             independent.IndependentCoolingResult?.Zones.Single().Eq61To64 is not {} finalCooling)
              throw new InvalidOperationException("Absorption feedback missing its own cooling ledger: "+id);
          var heat=absorption.Zones.Single();
          for(int m=0;m<12;m++)
          {
              var provision=1.05*heat.H5058AbsorptionMachineHeat[m];
              var loss=heat.HeatingGenerationLossWithAbsorptionProvision[m]-heat.BaselineHeatingGenerationLoss[m];
              if(!double.IsFinite(provision+loss)||loss< -1e-8||
                 Math.Abs(provision+Math.Max(0,loss)-finalCooling.MonthlyAbsorptionMachineHeat[m])>1e-8)
                  throw new InvalidOperationException("Incorrect reference absorption heat increment: "+id);
          }
      }
      bool naturalAir=stateFirst&&independent!.IndependentNaturalAirProjected;
      if(naturalAir && (independent!.IndependentProject is not {} airProject ||
          airProject.VentilationDefinitions.Any(v=>v.Mode!=IVANCALC.Eaw.Core.Model.VentilationMode.Natural||
              v.MechanicalVentilatedVolumeFraction!=0||v.MechanicalAirFlowCubicMetresPerHour is not null||
              v.HeatRecoveryTemperatureEfficiency is not null) ||
          independent.IndependentFan is null&&result!.Ledger.Flows.Any(f=>f.Use==NationalEnergy.H5050EnergyUse.Ventilation)))
          throw new InvalidOperationException("Independent natural reference air retained installed fan or heat recovery: "+id);
      // Compare physical flows, not their labels or their order in a legacy
      // receipt. Export polarity stays part of the key; monthly cancellation
      // must not conceal a missing service or carrier.
      var monthlyDeltas=result is null?null:result.Ledger.Flows.Concat(expected.Ledger.Flows)
          .Select(f=>(f.Use,f.Carrier,f.IsExport)).Distinct()
          .OrderBy(k=>k.Use).ThenBy(k=>k.Carrier).ThenBy(k=>k.IsExport)
          .Select(k=>{
              var current=Enumerable.Range(0,12).Select(m=>result.Ledger.Flows
                  .Where(f=>(f.Use,f.Carrier,f.IsExport)==k).Sum(f=>f.EnergyKilowattHours[m])).ToArray();
              var historical=Enumerable.Range(0,12).Select(m=>expected.Ledger.Flows
                  .Where(f=>(f.Use,f.Carrier,f.IsExport)==k).Sum(f=>f.EnergyKilowattHours[m])).ToArray();
              if(current.Concat(historical).Any(v=>!double.IsFinite(v)))
                  throw new InvalidOperationException("Nonfinite monthly service comparison: "+id);
              return new{Use=k.Use.ToString(),Carrier=k.Carrier.ToString(),k.IsExport,
                  Current=current,Baseline=historical,Delta=current.Zip(historical,(a,b)=>a-b).ToArray()};
          }).ToArray();
      // Upstream stage evidence is audit-only. Do not equate an omitted
      // historical component with a zero flow; mark it unavailable.
      var thermalStages=result is null?null:result.SystemFlowMetrics.Keys.Concat(expected.SystemFlowMetrics.Keys)
          .Where(k=>k.StartsWith("SYS.HEATING.",StringComparison.Ordinal)||k.StartsWith("SYS.DHW.",StringComparison.Ordinal)||
              k.StartsWith("SYS.COOLING.",StringComparison.Ordinal)||k.StartsWith("SYS.RLT.",StringComparison.Ordinal))
          .Distinct(StringComparer.Ordinal).OrderBy(k=>k,StringComparer.Ordinal).Select(k=>{
              var current=result.SystemFlowMetrics.TryGetValue(k,out var v)?v.ToArray():null;
              var historical=expected.SystemFlowMetrics.TryGetValue(k,out var h)?h.ToArray():null;
              if(k is "SYS.HEATING.GENERATOR_FINAL" or "SYS.DHW.GENERATOR_FINAL")
              {
                  var use=k=="SYS.HEATING.GENERATOR_FINAL"?NationalEnergy.H5050EnergyUse.SpaceHeating:NationalEnergy.H5050EnergyUse.DomesticHotWater;
                  var settled=NationalEnergy.H5050EnergyFlowFactory.GeneratorServiceEnergy(result.Ledger,use).ToArray();
                  if(current is null||Enumerable.Range(0,12).Any(m=>Math.Abs(current[m]-settled[m])>1e-8))
                      throw new InvalidOperationException("Native generator chart diverges from carrier settlement "+id+"/"+k);
                  // The old component chart omitted district and other fallback
                  // imports. Compare the same physical service boundary on the
                  // frozen historical ledger without changing its receipts.
                  historical=NationalEnergy.H5050EnergyFlowFactory.GeneratorServiceEnergy(expected.Ledger,use).ToArray();
              }
              if((current?.Any(x=>!double.IsFinite(x))??false)||(historical?.Any(x=>!double.IsFinite(x))??false))
                  throw new InvalidOperationException("Nonfinite thermal stage evidence "+id+"/"+k);
              return new{Stage=k,Current=current,Baseline=historical,
                  Delta=current is not null&&historical is not null?current.Zip(historical,(a,b)=>a-b).ToArray():null};
          }).ToArray();
      if(iteration is not null)
      {
          var inlet=iteration.Inlets;
          if(inlet.SharedSecondaryExchangerOwner is {} sharedOwner&&
              (inlet.FixedHeatingOwner!=sharedOwner||inlet.WaterOwner!=sharedOwner||inlet.TankId is not null||
               inlet.SeparateExchangerHeatCredit is not {} credit||credit.ToArray().Any(v=>v!=0)||state.SourceClosed))
              throw new InvalidOperationException("Shared secondary-exchanger credit or owner not preserved in Calculate: "+id);
          if(!double.IsFinite(inlet.UnitWeight)||inlet.UnitWeight<=0||
             Enumerable.Range(0,12).Any(m=>
                 Math.Abs(inlet.BuildingHeating[m]-inlet.Heating[m]*inlet.UnitWeight)>1e-8||
                 Math.Abs(inlet.BuildingDhw[m]-inlet.Dhw[m]*inlet.UnitWeight)>1e-8))
              throw new InvalidOperationException("Inconsistent physical generator energy basis "+id);
      }
      var thermalOwner=iteration?.Inlets??independent?.ConnectedInlets;
      // Re-evaluate the measured service boundary. The alternate recovery is
      // audit-only. H 5056-1:2025-10 p.33 Eq.26 excludes p.74 Eq.184.
      var calendarProbe=thermalOwner is {ServiceLedger:{} ledgerTrace,ServiceMonths:{} serviceMonths,
          HeatingRecovery:{} recoveredHeat,TransferLoss:{} transferLoss} && ledgerTrace.AirHeatingIndirectSupply.AnnualSum>0
          ? serviceMonths.Select((month,index)=>{
              double Inlet(double fraction,double extraRecovery)
              {
                  var heat=new Thermal.H5056PhysicalThermalOperation.HeatingInput(
                      Math.Max(0,month.SignedHeatTransfer*fraction),Math.Max(0,month.BaseGains*fraction),
                      Math.Max(1e-12,month.NumericalParameter),ledgerTrace.HeatingEmissionLosses[index],
                      ledgerTrace.HeatingDistributionLosses[index],ledgerTrace.HeatingStorageLosses[index],
                      recoveredHeat[index],month.FinalDhwRecovery,AirRecovery:ledgerTrace.AirHeatingRecoverableLosses[index]+extraRecovery,
                      AirLoss:ledgerTrace.AirHeatingLosses[index],DirectAirSupply:month.DirectAirHeatingSupply);
                  return Thermal.H5056PhysicalThermalOperation.ResolveHeatingService(heat).RequiredHeat;
              }
              var days=month.HeatingDays/DateTime.DaysInMonth(2025,index+1);
              var actual=Inlet(month.HeatingFraction,0);
              if(!double.IsFinite(actual)||Math.Abs(actual-month.RequiredHeating)>1e-6)
                  throw new InvalidOperationException("Indirect heating inlet reconstruction failed "+id);
              return new {actual,CalendarOnly=Inlet(days,0),TransferOnly=Inlet(month.HeatingFraction,transferLoss[index]),
                  Both=Inlet(days,transferLoss[index])};
          }).ToArray():null;
      return new {state.Scenario,ServiceHolds=result is null?state.Holds:null,Published=result is not null,state.SourceClosed,Residual=residual,StateFirstHeating=stateFirst,
          ThermalStageDeltas=thermalStages,
          HeatingBoundary=thermalOwner?.ServiceLedger is {} serviceLedger ? new {
              thermalOwner.ProcessRecoveryCalendar,thermalOwner.ServiceMonths,thermalOwner.ServiceFractions,
              thermalOwner.HeatingRecovery,thermalOwner.TransferLoss,
              CalendarProbe=calendarProbe,
              Direct=serviceLedger.AirHeatingDirectSupply.ToArray(),Indirect=serviceLedger.AirHeatingIndirectSupply.ToArray(),
              Loss=serviceLedger.AirHeatingLosses.ToArray(),Recovery=serviceLedger.AirHeatingRecoverableLosses.ToArray(),
              Fan=serviceLedger.VentilationFanAuxiliaryElectricity.ToArray()
          }:null,
          // Export the final independent production zone receipts, not a second
          // synthetic heat-pump calculation. Missing receipts remain null.
          IndependentHeatPumpIntervalTrace=independent?.IndependentHeatingResult?.Zones.Select(z=>new {
              Intervals=z.ReferenceHeatPumpIntervals,
              CrossClassCells=z.ReferenceHeatPumpCrossClassCells
          }).ToArray(),
          IndependentDhwPhysicalOperands=(independent?.IndependentHeatingResult?.Zones.Select(z=>z.DhwLosses) ?? new[]{independent?.ConditionalDhwLossEvidence}).Select(loss=>loss is {} d?new {
              d.Source,d.SourceClosed,d.SystemUnitCount,d.StorageUnitCount,
              d.GrossFloorAreaPerSystemSquareMetres,d.ReferenceFloorAreaPerSystemSquareMetres,
              d.TotalReferenceFloorAreaSquareMetres,d.DistributionLengthPerSystemMetres,
              d.RiserLengthPerSystemMetres,d.CirculationDistributionLengthPerSystemMetres,
              d.CirculationRiserLengthPerSystemMetres,d.BranchLengthPerSystemMetres,
              d.StorageVolumePerSystemLitres,d.StorageDailyStandbyLossPerSystemKilowattHours,
              d.StorageConnectionLossPerSystemWattsPerKelvin,d.StorageMeanTemperatureCelsius,
              MeanPipeTemperature=d.MeanPipeTemperatureCelsius.ToArray(),
              Emission=d.EmissionLosses.ToArray(),
              Distribution=d.DistributionLosses.ToArray(),
              ConditionedDistribution=d.ConditionedDistributionLosses.ToArray(),
              UnconditionedDistribution=d.UnconditionedDistributionLosses.ToArray(),
              Branch=d.BranchTemperatureChangeLosses.ToArray(),
              Storage=d.StorageLosses.ToArray(),
              ConditionedStorage=d.ConditionedStorageLosses.ToArray(),
              UnconditionedStorage=d.UnconditionedStorageLosses.ToArray(),
              Recovery=d.RecoverableLosses.ToArray()
          }:null).ToArray(),
          MonthlyServiceDeltas=monthlyDeltas,
          PhysicalNwgReferenceHeating=result?.CompletenessNote.Contains("NWG_PHYSICAL_HEATING_BASIS:",StringComparison.Ordinal)==true,
          ResidentialFanCalendar=result?.CompletenessNote.Contains("Residential fan calendar uses reference ventilation",StringComparison.Ordinal)==true,
          PhysicalNwgReferenceCooling=result?.CompletenessNote.Contains("NWG_PHYSICAL_COOLING_BASIS:",StringComparison.Ordinal)==true,
          ConditionalCoolingCalendar=result?.CompletenessNote.Contains("H5058_CONDITIONAL_CALENDAR:",StringComparison.Ordinal)==true,
          InstalledProcessComparisonOwner=processAudit?.SharedSecondaryExchangerOwner,
          InstalledSolarComparison=solarAudit is null?null:new {
              SolarAllocation=solarAudit.SolarServiceMonths,
              SolarAuxiliary=solarAudit.SolarAuxiliaryMonths,
              SolarBackup=solarAudit.SolarBoilerMonths?.Select(m=>new {m.Month,m.RequiredHeatingKilowattHours,
                  m.RequiredDhwKilowattHours,m.RuntimeHours,m.StandbyHours,m.AvailableHours,
                  m.BoilerOrHeatExchangerLossKilowattHours,m.CombinedCyclingLossKilowattHours,m.DhwCyclingStorageVolumePerSystemLitres,m.DhwStorageBridgeMinutes,m.DisplacedHotReadinessKwh,m.DisplacedCalendarCyclingKwh,m.DeliveredSolarKwh,m.Branch}).ToArray(),
          },
          InstalledNetwork=iteration is null?null:new {iteration.Passes,iteration.CarrierRows,network.UsesLocalBranches,
              iteration.ServiceResidualKwh,iteration.RecoveryResidualKwh,iteration.ServiceRecovery,
              iteration.BuildingRecovery,iteration.CalculatedRecovery,iteration.ExcludedByReferenceView,
              iteration.Inlets.FixedHeatingOwner,iteration.Inlets.WaterOwner,iteration.Inlets.TankId,
              iteration.Inlets.SharedSecondaryExchangerOwner,
              iteration.Inlets.GroundwaterIntervals,iteration.Inlets.LocalHeatingDays,iteration.Inlets.LocalInfraredFactor,iteration.Inlets.LocalCylinderBank,
              LocalAuxiliaries=iteration.Inlets.LocalServiceAuxiliaries?.Select(m=>new {m.Month,
                  m.HeatPumpActualRuntimeHours,m.HydronicDistributionRuntimeHours,
                  m.HeatingAirDistributionAuxiliaryKilowattHours,m.TotalSection13AuxiliaryKilowattHours}),
              SeparateExchangerHeatCredit=iteration.Inlets.SeparateExchangerHeatCredit?.ToArray(),
              SolarAllocation=iteration.Inlets.SolarServiceMonths,
              SolarAuxiliary=iteration.Inlets.SolarAuxiliaryMonths,
              SolarBackup=iteration.Inlets.SolarBoilerMonths?.Select(m=>new {m.Month,m.RequiredHeatingKilowattHours,
                  m.RequiredDhwKilowattHours,m.RuntimeHours,m.StandbyHours,m.AvailableHours,
                  m.BoilerOrHeatExchangerLossKilowattHours,m.CombinedCyclingLossKilowattHours,m.DhwCyclingStorageVolumePerSystemLitres,m.DhwStorageBridgeMinutes,m.DisplacedHotReadinessKwh,m.DisplacedCalendarCyclingKwh,m.DeliveredSolarKwh,m.Branch}).ToArray(),
              BoilerCycles=iteration.Inlets.BoilerMonths?.Select(m=>new {m.Month,m.NominalPowerPerSystemKilowatts,
                  m.DhwCyclingFactor,m.DhwStorageBridgeMinutes,m.DhwTemperatureBasisCelsius,m.RuntimeHours,
                  m.StandbyHours,m.AvailableHours,m.CombinedCyclingLossKilowattHours,m.BoilerOrHeatExchangerLossKilowattHours}).ToArray(),
              BoilerAuxiliaries=iteration.Inlets.BoilerAuxiliaries?.Select(m=>new {m.Month,m.HydronicDistributionRuntimeHours,
                  m.HeatingBoilerAuxiliaryKilowattHours,m.DhwStorageAuxiliaryKilowattHours,m.TotalSection13AuxiliaryKilowattHours}).ToArray(),
              WaterElectricity=iteration.Inlets.IndependentWaterElectricity?.ToArray(),
              iteration.Inlets.UnitWeight,
              MeanUnitHeating=iteration.Inlets.Heating.ToArray(),MeanUnitDhw=iteration.Inlets.Dhw.ToArray(),
              Heating=iteration.Inlets.BuildingHeating.ToArray(),Dhw=iteration.Inlets.BuildingDhw.ToArray(),
              BuildingWaterElectricity=iteration.Inlets.BuildingWaterElectricity?.ToArray()},
          AbsorptionProvision=absorption?.TotalAdditionalHeatProvision.ToArray(),
          AbsorptionIncrement=absorption?.TotalIncrementalGenerationLoss.ToArray(),
          IndependentCoolingKwh=stateFirst&&independent!.IndependentCoolingExecuted?result!.CoolingEnergyDemand.ToArray():null,
          StateFirstNaturalAir=naturalAir,
          StateFirstPhysicalAuxiliaryAuthority=attributeAuthority is not null,
          AuxiliaryAttributeSource=attributeAuthority?.Source,
          StateFirstCoupledRecovery=coupledRecovery,RecoveryPasses=independent?.IndependentRecoveryPasses,
          RecoveryResidualKwh=independent?.IndependentRecoveryResidualKwh,HeatingResidualKwh=independent?.IndependentHeatingResidualKwh,
          StateFirstCooling=stateFirst&&independent!.IndependentCoolingExecuted,
          StateFirstPv=stateFirst&&independent!.IndependentPvExecuted,
          InstalledRenewablesExcluded=independent?.InstalledRenewablesExcluded==true,
          MixedServicesPosted=mixedPosted,
          MixedCommonRecoveryResidualKwh=result?.ReferenceRequirementBoundary?.MixedCommonRecoveryResidualKwh,
          MixedWaterRecoveryOwner=independent?.OwnedWaterRecovery?.Owner,
          MixedSpaceSelectedRecoveryOwner=spaceResult?.SelectedWaterRecovery?.Owner,
          MixedAgeRecoveryHandoffs=alternatives?.Count(x=>x.Space.SelectedWaterRecovery is not null)??0,
          MixedRecoveryHold=result?.ReferenceRequirementBoundary?.MixedRecoveryHold,
          Note=result?.CompletenessNote,Reference=result?.ReferenceRequirementBoundary?.IndependentPlant?.Status,
          ReferenceDetail=result?.ReferenceRequirementBoundary?.IndependentPlant?.Detail,
          FixedRkDesignRating=independent?.FixedRkDesignRating==true,
          ReferenceHpCapacity=independent?.HeatPumpCapacityDesign is {} hpCapacity?new {
              hpCapacity.Sizing.DesignCandidateKw,hpCapacity.Sizing.MinimumRequiredKw,hpCapacity.Sizing.ExecutedNominalKw,
              hpCapacity.Sizing.UsesCapacityExtension,hpCapacity.Sizing.Months,
              Heating=Enumerable.Range(1,12).Select(m=>hpCapacity.Intervals.Where(c=>c.Month==m).Sum(c=>c.Heat)).ToArray(),
              Dhw=Enumerable.Range(1,12).Select(m=>hpCapacity.Intervals.Where(c=>c.Month==m).Sum(c=>c.Dhw)).ToArray(),
              HeatingDrive=Enumerable.Range(1,12).Select(m=>hpCapacity.Intervals.Where(c=>c.Month==m).Sum(c=>c.HeatingDrive)).ToArray(),
              DhwDrive=Enumerable.Range(1,12).Select(m=>hpCapacity.Intervals.Where(c=>c.Month==m).Sum(c=>c.DhwDrive)).ToArray(),
              IntervalCount=hpCapacity.Intervals.Count}:null,
          ReferenceHpCapacityHold=independent?.HeatPumpCapacityDesignHold,
          ReferenceHpCapacityExecuted=independent?.CapacitySizedExecution==true,
          ReferenceHpCapacityExecutionHold=independent?.CapacitySizedExecutionHold,
          CommonSizeDhw=independent?.CommonCapacityCheck?.ConditionalHeatingLedger is {} commonLedger
              ? NationalEnergy.H5050EnergyFlowFactory.GeneratorServiceEnergy(commonLedger,NationalEnergy.H5050EnergyUse.DomesticHotWater).ToArray():null,
          ReferenceHpPairedCapacityKw=independent?.CommonCapacityCheck?.PairedHeatPumpCapacityKw,
          ReferenceHpPairHold=independent?.PairedHeatPumpCapacityHold,
          MixedSpaceHpPairedCapacityKw=spaceResult?.CommonCapacityCheck?.PairedHeatPumpCapacityKw,
          MixedSpaceHpPairHold=spaceResult?.PairedHeatPumpCapacityHold,
          ReferenceRating=independent?.CombinedRatingKw,
          StoredReference=independent?.ConnectedInlets is {BoilerAuxiliaries:{} driveMonths} combinedPlant ?
              new {combinedPlant.FixedHeatingOwner,combinedPlant.WaterOwner,combinedPlant.TankId,
                  Heating=combinedPlant.Heating.ToArray(),Dhw=combinedPlant.Dhw.ToArray(),
                  Drives=driveMonths.Select(m=>new {m.Month,m.HydronicDistributionRuntimeHours,
                      m.DhwChargingPowerKilowatts,m.DhwStorageAuxiliaryKilowattHours,m.TotalSection13AuxiliaryKilowattHours})}:null,
          AllowableDesignDenominatorKwh=nationalDenominator,
          HistoricalAllowableDesignDenominatorKwh=historicalDenominator,
          ReferenceLedgerHold=independent?.ConditionalHeatingLedgerHold,
          ReferenceHeatingLedgerAvailable=independent?.ConditionalHeatingLedger is not null,
          ReferenceHeatingOwner=result?.ReferenceRequirementBoundary?.IndependentPlant?.ConnectedInlets?.FixedHeatingOwner,
          ReferenceWaterOwner=result?.ReferenceRequirementBoundary?.IndependentPlant?.ConnectedInlets?.WaterOwner,
          MixedSpaceOwner=spaceResult?.ConnectedInlets?.FixedHeatingOwner,
          MixedSpaceTank=spaceResult?.ConnectedInlets?.TankId,MixedWaterTank=independent?.ConnectedInlets?.TankId,
          MixedStatus=spaceResult?.Status,MixedDetail=spaceResult?.Detail,
          AgeAlternatives=alternatives?.Select(a=>new {Age=a.Age.ToString(),a.Space.Status,a.Space.Detail,
              HeatingOwner=a.Space.ConnectedInlets?.FixedHeatingOwner,HeatingTank=a.Space.ConnectedInlets?.TankId,
              a.Space.ActualHeatingBufferLitres,a.Space.ActualStorageLitres,a.Space.FixedRkDesignRating,
              a.Space.HeatingRatingKw,a.Space.DhwRatingKw,a.Space.CombinedRatingKw,Rows=a.Services?.Flows.Select(f=>new{f.SourceId,Use=f.Use.ToString(),
                  Carrier=f.Carrier.ToString(),Energy=f.EnergyKilowattHours.ToArray()}).ToArray()}).ToArray(),
          SelectedServices=selectedServices?.Flows.Select(f=>new{f.SourceId,Use=f.Use.ToString(),Carrier=f.Carrier.ToString(),Energy=f.EnergyKilowattHours.ToArray()}).ToArray(),
          SeparateHeating=result?.ReferenceRequirementBoundary?.IndependentConventionalPlant?.Status,
          SeparateHeatingDetail=result?.ReferenceRequirementBoundary?.IndependentConventionalPlant?.Detail,
          Annual=result is null?null:new[]{result.HeatingDemandKilowattHoursPerSquareMetreYear,result.FinalEnergyKilowattHoursPerSquareMetreYear,
              result.PrimaryEnergyKilowattHoursPerSquareMetreYear,result.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear,
              result.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear,result.CarbonDioxideEquivalentKilogramsPerSquareMetreYear},
          Baseline=new[]{expected.HeatingDemandKilowattHoursPerSquareMetreYear,expected.FinalEnergyKilowattHoursPerSquareMetreYear,
              expected.PrimaryEnergyKilowattHoursPerSquareMetreYear,expected.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear,
              expected.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear,expected.CarbonDioxideEquivalentKilogramsPerSquareMetreYear}};
  }).ToArray();
  var root=Path.Combine(output,"physical");
  Directory.CreateDirectory(root);
  Check(da,id,root);
  var opts=new JsonSerializerOptions{NumberHandling=System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals};
  File.WriteAllText(Path.Combine(root,id+".receipt.json"),JsonSerializer.Serialize(new{
      National=new {native.Route,national.Stage,national.Failure,national.Errors,FromCalculate=true,OrdinaryInlets=native.ConnectedInlets.Count,
          LocalWater=localWater,
          WaterDemand=waterBalance?.UsefulDhwHeatDemandKilowattHours.ToArray(),
          WaterRecovery=waterBalance?.RecoverableDhwLossesKilowattHours.ToArray(),
          States=nationalStates,native.AllSixPublished,native.AllSixSourceClosed,
          national.SourceSurfaceClosed,IndependentWaterDispatchCount=independentWater.Length,
          IndependentWaterDispatch=independentWater.Select(i=>new{i.FixedHeatingOwner,i.WaterOwner,i.TankId,
              HeatingTechnology=machines[i.FixedHeatingOwner!].TechnologyId,
              Inlet=i.Dhw.ToArray(),Electricity=i.IndependentWaterElectricity!.ToArray()}).ToArray()},
      Receipt=receipt,EnergySeriesCount=energyRows.Count,CarrierResiduals=balances,data.WasCacheHit,CatalogueInput=physical.InstalledCatalogInputs is not null,
      UnmodifiedModelInput=ReferenceEquals(physical,model),
      FinalServiceGraph=new {
          NationalInlets=native.ConnectedInlets.Select(v=>new{v.FixedHeatingOwner,v.WaterOwner,v.TankId,v.CylinderCount,
              v.UnitWeight,Heating=v.Heating.ToArray(),Dhw=v.Dhw.ToArray()}).ToArray(),
          ConnectedInlets=receipt.ConnectedInlets.Select(v=>new{v.FixedHeatingOwner,v.WaterOwner,v.TankId,v.CylinderCount,
              v.UnitWeight,Heating=v.Heating.ToArray(),Dhw=v.Dhw.ToArray()}).ToArray(),
          Source="Calculate",projection.IsValid,DispatchPathCount=bindings.Length,Findings=projection.Findings.Select(f=>f.Code).Distinct().ToArray(),
          Generators=machines.Values.Select(g=>new{g.Id,g.TechnologyId,g.EquipmentMultiplicity,Services=g.Services.ToString(),
              ConnectedOutputs=g.Ports.Count(p=>graph.Connections.Any(c=>c.FromPortId==p.Id))}).ToArray(),
          StorageGroups=graph.StorageUnits.Where(s=>s.EquipmentMultiplicity.HasValue).Select(s=>new{s.Id,s.EquipmentMultiplicity,s.VolumeLitres}).ToArray(),
          Storage=graph.StorageUnits.Select(s=>s.Id).ToArray(),
          CircuitCount=graph.Circuits.Count,ConnectionCount=graph.Connections.Count,
          Dispatch=bindings.Select(b=>new{Zone=b.Path.ZoneId.Value,Service=b.Path.Service.ToString(),
              Mode=b.Mode.ToString(),b.Candidates}).ToArray(),
          ServicePaths=resolvedGraph.Paths.Select(p=>new{Zone=p.ZoneId.Value,Service=p.Service.ToString(),
              p.IsComplete,p.GeneratorUnitIds,p.StorageUnitIds,p.CircuitIds}).ToArray(),
          SharedHeatingDhw=resolvedGraph.Paths.Any(w=>w.IsComplete&&w.Service==EawTechnicalService.DomesticHotWater&&
              resolvedGraph.Paths.Any(h=>h.IsComplete&&h.ZoneId==w.ZoneId&&h.Service==EawTechnicalService.SpaceHeating&&
                  h.GeneratorUnitIds.Intersect(w.GeneratorUnitIds).Any())),
          CompleteDhwPaths=resolvedGraph.Paths.Count(p=>p.Service==EawTechnicalService.DomesticHotWater&&p.IsComplete)},
      CanonicalAdapterPresent=physical.CanonicalH505xNumericalAdapter is not null,
      GraphHeatingRows=physical.CanonicalH505xNumericalAdapter?.HeatingDhwDefinitions.Count,
      GraphAirRows=physical.CanonicalH505xNumericalAdapter?.RltDefinitions.Count,
      GraphCoolingRows=physical.CanonicalH505xNumericalAdapter?.CoolingDefinitions.Count,
      GraphBindingStatus=physical.CanonicalH505xNumericalAdapter?.NumericalBindingStatus,
      FinalAdapterHeatingRows=finalHeating.Count,
      FinalAdapterHeatingParity=EawFingerprint.Of(finalHeating)==EawFingerprint.Of(physical.HeatingDhwDefinitions),
      HeatingRows=physical.HeatingDhwDefinitions.Count,AirRows=physical.RltDefinitions.Count,
      CoolingRows=physical.CoolingDefinitions.Count,PhysicalSelection=physical.InstalledPhysicalSelection is not null,
      FuelCell=physical.InstalledT59ApSelection is not null},opts));
 }
 public static void Check(GH_TestDataAccess calculate,string id,string output){
  var result=calculate.Data.GetValueOrDefault(0) as EawResultGoo ?? throw new Exception("Missing Calculate result "+id);
  var data=result.Value.Data??throw new Exception("Missing result data");
  var six=data.SixStateProduction??throw new Exception("Missing receipt");
  void Assert(bool b,string msg){if(!b)throw new Exception(id+": "+msg);}
  Assert(six.AllSixPublished && six.States.Count==6,"six-state publication");
  var da=new GH_TestDataAccess().WithInput(0,result);new H5050ProductionReportComponent().TestSolve(da);
  var report=da.Data.GetValueOrDefault(0) as H5050ProductionReporting.Report??throw new Exception("Missing H5050 Results report "+id);
  Assert(report.States.Count==6 && report.RkRequirement==six.RkRequirement && report.RkRequirement!=null,"report states/requirement");
  foreach(var st in six.States){
   var row=report.States.Single(r=>r.State==H5050ProductionReporting.Label(st.Scenario));var e=st.PublishedEnergy!;
   bool Near(double? a,double b)=>a.HasValue&&double.IsFinite(a.Value)&&Math.Abs(a.Value-b)<=1e-8*Math.Max(1,Math.Abs(b));
   Assert(row.MethodologyAdmission==st.MethodologyAdmission&&row.SourceClosed==st.SourceClosed&&!row.AutomaticCompliance,"admission flags "+row.State);
   Assert(Near(row.Eeb,e.FinalEnergyKilowattHoursPerSquareMetreYear)&&Near(row.Peb,e.PrimaryEnergyKilowattHoursPerSquareMetreYear)&&Near(row.Heb,e.HeatingDemandKilowattHoursPerSquareMetreYear)&&Near(row.Pebnr,e.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear)&&Near(row.Pebr,e.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear)&&Near(row.Co2eq,e.CarbonDioxideEquivalentKilogramsPerSquareMetreYear),"energy projection "+row.State);
  }
  var states=da.Data.GetValueOrDefault(1) as string;var requirements=da.Data.GetValueOrDefault(2) as string;
  Assert(states==H5050ProductionReporting.StateCsv(report)&&requirements==H5050ProductionReporting.RequirementCsv(report),"CSV outputs");
  Assert(states!.Contains("methodology_admission")&&requirements!.Contains("engineering_eeb_kwh_m2a"),"scope columns");
  var dir=Path.Combine(output,"reports");Directory.CreateDirectory(dir);
  File.WriteAllText(Path.Combine(dir,id+".json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
  File.WriteAllText(Path.Combine(dir,id+"-states.csv"),states);File.WriteAllText(Path.Combine(dir,id+"-requirements.csv"),requirements);
  Console.WriteLine("RESULTS PASS "+id);
 }
}
