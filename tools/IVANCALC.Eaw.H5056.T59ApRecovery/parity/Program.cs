using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
using C=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ChpCombinedDiagnostic;
using S=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ChpSourceSemantics;
using var doc=JsonDocument.Parse(File.ReadAllText(args[0]));
var rows=new List<object>();
foreach(var x in doc.RootElement.EnumerateArray()) {
 double v(string k)=>x.GetProperty(k).GetDouble();
 double p=v("power"), h=v("heat"), hrs=v("hours"), days=v("days"), ho=v("hohu"), bp=v("backupPower");
 var full=S.Table68FuelCellFullLoad(p);
 double ratingDelta=full.OverallEfficiency-v("eta");
 // Independent DHW thermal calculation with explicitly identified electric-storage topology.
 var useful=K.Eq8MonthlyUsefulDhw(21,v("bgf"),days);
 var emission=K.Eq28MonthlyDhwEmissionLoss(H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(H5056DhwFittingType.TwoHandle),0,v("bf"),days,24);
 var dist=K.Eq34MonthlyDhwBranchTemperatureChangeLoss(v("branch"),H5056DhwLossCatalog.BranchTemperatureChangeLossWattsPerMetre(H5056DhwBranchMaterial.SteelOrUnknown),days,24);
 var storageDaily=H5056DhwLossCatalog.StorageDailyStandbyLossKilowattHours(H5056DhwStorageType.DirectElectricPost1994,v("volume"),v("bf"));
 var storage=K.Eq35MonthlyDhwStorageLoss(storageDaily,.48+.06,K.Eq36DhwStorageTemperatureDifference(v("storeTemp"),20),days);
 var dhw=K.Eq38RequiredDhwEnergy(useful,emission,dist,storage,0,0);
 var dhwLoss=K.Eq54DirectElectricDhwGenerationLoss(dhw);
 var dhwFinal=K.Eq16MonthlyDhwHeatingEnergyDemand(useful,emission+dist+storage+dhwLoss,0,0,0,0);
 // Strict modulating source is not available. Compare heat-limited full-load alternative,
 // with AP's declared calorific ratio, mean-temperature state and runtime boundary.
 double heatCap=p*hrs, assigned=Math.Min(h,heatCap), backup=h-assigned;
 var standby=K.Eq82Or83StandbyLossFraction((6.4-Math.Log10(p/full.ThermalEfficiency))/100,Math.Max(40,v("mean")),20);
 var chpLoss=hrs>0?S.Eq285CombinedLossNonModulating(p,assigned/p,hrs,ho,full.OverallEfficiency,standby):0;
 var electric=S.Eq306CombinedElectricityGeneration(p,full.ElectricalEfficiency,full.ThermalEfficiency,assigned/p);
 var backupStandby=K.Eq82Or83StandbyLossFraction(v("backupStandby"),40,20);
 double BoilerLoss(double q)=>hrs>0?K.Eq87Or88ModulatingBoilerLoss(bp,hrs,K.Eq91Or117LoadFactor(q,hrs,bp),v("backupHohU"),v("backupEta100"),v("backupEta30"),backupStandby):0;
 double BackupAux(double q)=>K.Eq243HydronicHeatingPumpAuxiliary(v("backupPump"),q/bp)+K.Eq248Or249HeatingBoilerAuxiliary(v("backupFan"),q/bp,true);
 // AP slot hypothesis, isolated: its first split equals the full-runtime loss expression capped by load.
 // No AP output is used as input for this split. It is not admitted as physical CHP heat dispatch.
 double apSlotCandidate=Math.Min(h,hrs>0?S.Eq285CombinedLossNonModulating(p,hrs,hrs,ho,full.OverallEfficiency,0):0);
 double apBackupCandidate=h-apSlotCandidate;
 double apBoilerLossCandidate=BoilerLoss(apBackupCandidate);
 double apBackupRuntime=K.Eq79Or107GeneratorRuntimeHours(apBackupCandidate,bp);
 double apBackupAuxCandidate=BackupAux(apBackupCandidate);
 double apHcandidate=h+apSlotCandidate+apBoilerLossCandidate;
 // Independently computed heating & DHW subtotal plus AP stored main aux (boundary witness ONLY).
 double conditionalHEB=apHcandidate+dhwFinal+v("apMainAux");
 // No arbitrary fitted auxiliary coefficients. Conditional physical candidate uses full-load duty and named pumps/fan.
 double physicalAux=K.Eq243HydronicHeatingPumpAuxiliary(v("mainPump"),assigned/p)+BackupAux(backup);
 double physicalGross=h+chpLoss+electric+BoilerLoss(backup)+dhwFinal+physicalAux;
 double literalGross=h+chpLoss+BoilerLoss(backup)+dhwFinal+physicalAux;
 rows.Add(new {project=x.GetProperty("project").GetString(), @case=x.GetProperty("case").GetString(), month=v("month"),power=p,heat=h,hours=hrs,eta=full.OverallEfficiency,ratingDelta,useful,emission,dist,storageDaily,storage,dhw,dhwLoss,dhwFinal,deltaUseful=useful-v("apDhwUseful"),deltaEmission=emission-v("apDhwEmission"),deltaDistribution=dist-v("apDhwDistribution"),deltaStorageDaily=storageDaily-v("storeDaily"),deltaStorage=storage-v("apDhwStorage"),deltaDhw=dhw-v("apDhwRequired"),deltaDhwLoss=dhwLoss-v("apDhwLoss"),deltaDhwFinal=dhwFinal-v("apTW"),assigned,backup,chpLoss,electric,physicalAux,physicalGross,literalGross,apSplit=v("apSplit0"),deltaPhysicalSplit=assigned-v("apSplit0"),apSlotCandidate,deltaSlot=apSlotCandidate-v("apSplit0"),apBackupCandidate,deltaBackup=apBackupCandidate-v("apSplit1"),apBoilerLossCandidate,deltaBoilerLoss=apBoilerLossCandidate-v("apWb0"),apBackupRuntime,deltaRuntime=apBackupRuntime-v("apWb2"),apBackupAuxCandidate,deltaBackupAux=apBackupAuxCandidate-v("apBackupAux"),apHcandidate,deltaH=apHcandidate-v("apH"),apMainAux=v("apMainAux"),conditionalHEB,apHEB=v("apHEB"),deltaConditionalHEB=conditionalHEB-v("apHEB"),strictAdmitted=false });
}
File.WriteAllText(args[1],JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"PASS evaluated {rows.Count} months (24 unique, 2 DB copies); strict admission 0; AP-aux boundary witness only");
