using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Epb.Iso52016;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
using S=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ChpSourceSemantics;
// Only configuration and fresh EPB building trace are read; AP expected results are compared externally.
using var cfg=JsonDocument.Parse(File.ReadAllText(args[0]));
using var trace=JsonDocument.Parse(File.ReadAllText(args[1]));
var rows=new List<object>();
foreach(var x in cfg.RootElement.EnumerateArray()) {
 double v(string k)=>x.GetProperty(k).GetDouble();
 string id=x.GetProperty("case").GetString()!, project=x.GetProperty("project").GetString()!;
 var months=trace.RootElement.EnumerateArray().Single(t=>t.GetProperty("id").GetString()==id).GetProperty("data").GetProperty("months").EnumerateArray().ToArray();
 var first=months[0].GetProperty("period");
 double L=first.GetProperty("heatTransferHeatingKilowattHours").GetDouble()*1000/(first.GetProperty("calendarDays").GetDouble()*24*(20-first.GetProperty("monthlyMeanOutdoorTemperatureCelsius").GetDouble()));
 var full=S.Table68FuelCellFullLoad(v("chpBasePower")*v("chpShare"));
 var boiler=K.Eq325To327BoilerDefaults(v("backupPower"),89,1,84,1,1.8,0);
 var mainPump=K.Table56HydronicPumpPowerKilowatts(v("bf"),70,55,false);
 var backupPump=K.Table56HydronicPumpPowerKilowatts(v("backupBf"),70,55,false);
 var backupFan=K.Table57HeatingBurnerFanPowerKilowatts(v("backupPower"),false,false,true);
 var em=H5056HeatingEmissionCatalog.Resolve(H5056HeatingDhwPreset.EfhHydrogenFuelCell);
 double emitSpecific=K.Eq65SpecificHeatingEmissionLoss(H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(em.RoomControlType),H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(em.EmitterType),H5056ExactDefaultCatalog.HeatingCostAccountingLossWattsPerSquareMetre(em.HeatingCostAccountingType));
 double qro=H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.None,v("branchDiameter"));
 double fero=H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Branch,H5056PipeInsulationRatio.None,false);
 foreach(var m in months) {
  var p=m.GetProperty("period"); var circuit=m.GetProperty("circuit");
  double w(string k)=>p.GetProperty(k).GetDouble();
  int month=m.GetProperty("month").GetInt32(); double days=w("calendarDays"), ql=w("heatTransferHeatingKilowattHours"), qg=w("baseHeatGainsHeatingKilowattHours"), aa=w("numericalParameterHeating"), tau=w("timeConstantHeatingHours"), outdoor=w("monthlyMeanOutdoorTemperatureCelsius"), nat=circuit.GetProperty("normalOutdoorTemperatureCelsius").GetDouble();
  double useful=K.Eq8MonthlyUsefulDhw(21,v("bgf"),days);
  double emTW=K.Eq28MonthlyDhwEmissionLoss(H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(H5056DhwFittingType.TwoHandle),0,v("bf"),days,24);
  double distTW=K.Eq34MonthlyDhwBranchTemperatureChangeLoss(v("branch"),H5056DhwLossCatalog.BranchTemperatureChangeLossWattsPerMetre(H5056DhwBranchMaterial.SteelOrUnknown),days,24);
  double storeTW=K.Eq35MonthlyDhwStorageLoss(H5056DhwLossCatalog.StorageDailyStandbyLossKilowattHours(H5056DhwStorageType.DirectElectricPost1994,v("volume"),v("bf")),.48+.06,K.Eq36DhwStorageTemperatureDifference(v("storeTemp"),20),days);
  double recTW=K.Eq21RecoverableDhwLosses(emTW,distTW,storeTW,0);
  double dhw=K.Eq38RequiredDhwEnergy(useful,emTW,distTW,storeTW,0,0);
  double dhwFinal=K.Eq16MonthlyDhwHeatingEnergyDemand(useful,emTW+distTW+storeTW+K.Eq54DirectElectricDhwGenerationLoss(dhw),0,0,0,0);
  double hwb=ql>0 ? Math.Max(0,Iso52016MonthlyBalanceKernel.CalculateHeating(ql,qg+recTW,(qg+recTW)/ql,aa).NeedKilowattHours):0;
  // AP candidate binary calendar for heating thermal operator; independent equipment-free building calendar used separately as auxiliary hypothesis.
  double baseHwb=ql>0 ? Math.Max(0,Iso52016MonthlyBalanceKernel.CalculateHeating(ql,qg,qg/ql,aa).NeedKilowattHours):0;
  double activeDays=hwb>0?days:0, hours=activeDays*24, baseCalendarHours=baseHwb>0?days*24:0;
  double limit=K.Eq6HeatingLimitTemperature(20,tau,qg,recTW,L,days);
  double load=K.Eq5HeatingCircuitLoad(limit,outdoor,nat);
  double mean=K.Eq2MeanHeatingCircuitTemperature(K.Eq3Or4SlidingCircuitTemperature(load,1.3,70,20,20),K.Eq3Or4SlidingCircuitTemperature(load,1.3,55,20,20));
  double emH=K.Eq64MonthlyHeatingEmissionLoss(emitSpecific,activeDays,24,v("bf"));
  double pipe=K.Eq67ConditionedHeatingPipeEquivalentPower(K.Eq69HeatingTemperatureDifferenceConditioned(mean,20),0,0,0,0,0,0,v("heatingBranch"),qro,fero);
  double distH=K.Eq66MonthlyHeatingDistributionLoss(pipe,0,activeDays,24);
  double recH=K.Eq20RecoverableHeatingLosses(emH,distH,0);
  double eta=hours>0?K.Eq17To18UtilizationFactor(K.Eq19HeatingGainLossRatio(ql,qg,recH,recTW,0,0),aa):0;
  double heat=hours>0?K.Eq74RequiredHeatingEnergy(ql,emH,distH,0,0,0,eta,qg,recH,recTW):0;
  // AP historical slot hypothesis: NOT a physically admitted CHP heat allocation.
  double slot=Math.Min(heat,S.Eq285CombinedLossNonModulating(v("chpBasePower")*v("chpShare"),hours,hours,v("hohu"),full.OverallEfficiency,0));
  double back=heat-slot, rt=K.Eq79HeatingBoilerRuntimeHours(back,v("backupPower"));
  double loss=hours>0?K.Eq87Or88ModulatingBoilerLoss(v("backupPower"),hours,K.Eq91Or117LoadFactor(back,hours,v("backupPower")),v("backupHohU"),boiler.Eta100,boiler.Eta30,K.Eq82Or83StandbyLossFraction(boiler.QbbPb,40,20)):0;
  double backAux=K.Eq243HydronicHeatingPumpAuxiliary(backupPump,rt)+K.Eq248Or249HeatingBoilerAuxiliary(backupFan,rt,true);
  double heatFinal=heat+slot+loss;
  // AP auxiliary structure inferred in preceding step, no stored AP monthly energy read.
  // A: no output-derived power, Table56 for both calendar and backup runtime terms.
  double candidateAux=K.Eq243HydronicHeatingPumpAuxiliary(mainPump,baseCalendarHours)+K.Eq243HydronicHeatingPumpAuxiliary(mainPump,rt);
  // B: witness only. Constant 46.592 W derived from AP output residual; source not independently established.
  double witnessAux=K.Eq243HydronicHeatingPumpAuxiliary(.046592,baseCalendarHours)+K.Eq243HydronicHeatingPumpAuxiliary(mainPump,rt);
  rows.Add(new {project,@case=id,month,days,ql,qg,aa,tau,L,nat,limit,mean,recTW,useful,emTW,distTW,storeTW,dhw,dhwFinal,hwb,baseHwb,activeDays,baseCalendarHours,emitSpecific,qro,fero,emH,distH,eta,heat,slot,back,rt,loss,backAux,mainPump,backupPump,backupFan,boiler.Eta100,boiler.Eta30,boiler.QbbPb,heatFinal,candidateAux,witnessAux,candidateHEB=K.Eq14MonthlyHeatingEnergyDemand(heatFinal,dhwFinal,candidateAux),witnessHEB=K.Eq14MonthlyHeatingEnergyDemand(heatFinal,dhwFinal,witnessAux),statutoryAdmitted=false});
 }
}
File.WriteAllText(args[2],JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"Evaluated {rows.Count} months, no AP reference JSON consumed. Witness uses one residual-derived constant, independent candidate uses Table56. No statutory admission.");
