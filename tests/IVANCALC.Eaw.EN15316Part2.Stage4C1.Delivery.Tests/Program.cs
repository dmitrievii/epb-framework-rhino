using System;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Runtime;
using R = IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2HourlyDeliveryRuntime;
int passed = 0;
void Check(bool ok) {if (!ok) throw new Exception("assertion failed"); passed++;}
void Reject(Action a) {try {a(); throw new Exception("expected rejection");} catch (InvalidOperationException) {passed++;}}
var h = new[] {2.0, 0.0, 3.0}; var c = new[] {0.0, 4.0, 0.0};
var ah = new[] {1.5, 0.0, 5.0}; var ac = new[] {0.0, 2.0, 0.0};
var aux = new[] {new R.Auxiliary("fan-terminal", "EMISSION", "PRODUCT:catalog", new[] {100.0,100.0,100.0}, new[] {1.0,0.5,0.0}),
                new R.Auxiliary("fan-central", "VENTILATION", "MEASURED:meter", new[] {200.0,200.0,200.0}, new[] {1.0,1.0,1.0})};
var r=R.Reconcile("z1",h,c,ah,ac,"MODEL:capacity",aux);
Check(Math.Abs(r.DeliveredHeatingKwh-4.5)<1e-12);
Check(Math.Abs(r.UnmetHeatingKwh-0.5)<1e-12);
Check(Math.Abs(r.DeliveredCoolingKwh-2.0)<1e-12);
Check(Math.Abs(r.UnmetCoolingKwh-2.0)<1e-12);
Check(Math.Abs(r.EmissionOwnedAuxiliaryKwh-0.15)<1e-12);
Check(Math.Abs(r.AuxiliaryByDevice.Single(x=>x.Owner=="VENTILATION").AnnualKwh-0.6)<1e-12);
Check(r.Hours.All(x=>Math.Abs(x.RequiredHeatingKwh-x.DeliveredHeatingKwh-x.UnmetHeatingKwh)<1e-12));
Reject(()=>R.Reconcile("z1",h,c,ah,ac,"",aux));
Reject(()=>R.Reconcile("z1",h,c,ah,ac,"MODEL:x",aux.Concat(aux.Take(1)).ToArray()));
Reject(()=>R.Reconcile("z1",new[]{1.0},new[]{1.0},new[]{1.0},new[]{1.0},"MODEL:x",Array.Empty<R.Auxiliary>()));
Reject(()=>R.Reconcile("z1",h,c,ah,ac,"MODEL:x",new[]{aux[0] with {Owner="UNDECLARED"}}));
Reject(()=>R.Reconcile("z1",h,c,ah,ac,"MODEL:x",new[]{aux[0] with {OperatingFraction=new[]{1.1,0.5,0.0}}}));
Console.WriteLine($"Stage4C.1 physical delivery/ownership: {passed}/{passed} PASS");
var l = En15316Part2BuildingLedger.Reconcile(new[]{r},aux);
Check(l.StepCount == 3 && l.Devices.Count == 2);
Check(Math.Abs(l.Owners.Single(x=>x.Owner=="EMISSION").TotalKwh-0.15)<1e-12);
Check(Math.Abs(l.Owners.Single(x=>x.Owner=="VENTILATION").TotalKwh-0.6)<1e-12);
Check(Math.Abs(l.HeatingDeliveredKwh.Sum()-4.5)<1e-12);
Check(Math.Abs(l.HeatingUnmetKwh.Sum()-0.5)<1e-12);
Check(Math.Abs(En15316Part2BuildingLedger.Reconcile(new[]{r},aux,0.5).Owners.Single(x=>x.Owner=="EMISSION").TotalKwh-0.075)<1e-12);
Reject(()=>En15316Part2BuildingLedger.Reconcile(new[]{r},aux.Concat(aux.Take(1)).ToArray()));
Reject(()=>En15316Part2BuildingLedger.Reconcile(new[]{r,r},aux));
Reject(()=>En15316Part2BuildingLedger.Reconcile(new[]{r},aux,0));
Reject(()=>En15316Part2BuildingLedger.Reconcile(new[]{r},new[]{aux[0] with {PowerW=new[]{double.NaN,100.0,100.0}}}));
Console.WriteLine($"Stage4C.1 building ledger: {passed}/{passed} cumulative PASS");
