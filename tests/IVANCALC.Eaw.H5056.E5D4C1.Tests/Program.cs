using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using static IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatPumpIntervalEquations;
using System.Text.Json;

int count=0;
var failures=new List<string>();
var receipts=new List<object>();
void Check(bool ok,string id){count++; if(!ok) failures.Add(id);}
void Near(double actual,double expected,string id,double tol=1e-10)=>Check(double.IsFinite(actual)&&Math.Abs(actual-expected)<=tol,id+ $" actual={actual:R} expected={expected:R}");
void Reject(Action a,string id){try{a();Check(false,id);}catch(ArgumentException){Check(true,id);}catch(InvalidOperationException){Check(true,id);}}
var families=new[]{H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,H5056HeatPumpSourceSinkFamily.GroundBrineToWater,H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater,H5056HeatPumpSourceSinkFamily.WastewaterWaterOrBrineToWater,H5056HeatPumpSourceSinkFamily.GroundDirectExchangeToWater};
foreach(var family in families)
foreach(var sink in new[]{30.0,35,45,55,75})
foreach(var source in new[]{-10.0,0,2,7,10,20})
{
    var p=Table43CapacityKilowatts(family,10,sink,source);
    Check(p>0,"capacity positive");
    receipts.Add(new{kind="capacity",family=family.ToString(),sink,source,nominal=10,actual=p});
    if(family is H5056HeatPumpSourceSinkFamily.OutdoorAirToWater or H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater)
        Near(H5056HeatPumpTable43.ThermalCapacityKilowatts(family,10,sink,source),p,"production delegates");
}
Near(Table43CapacityKilowatts(families[0],10,35,7),10,"A7/W35");
Near(Table43CapacityKilowatts(families[1],10,35,0),10,"B0/W35");
Near(Table43CapacityKilowatts(families[2],10,35,10),10,"W10/W35");
Near(Table43CapacityKilowatts(families[4],10,35,4),10,"E4/W35");
Near(Table43CapacityKilowatts(families[0],10,35,-35),0.214,"positive below legacy 5% floor");
Reject(()=>Table43CapacityKilowatts(families[0],10,35,-40),"negative capacity rejected");
Reject(()=>Table43CapacityKilowatts(families[0],10,double.NaN,7),"NaN capacity");
Reject(()=>H5056HeatPumpTable43.ThermalCapacityKilowatts(families[1],10,35,0),"brine full route remains blocked");
foreach(var large in new[]{false,true})
foreach(var volume in new[]{0.0,1,100,250,299.9,300,500})
foreach(var fc in new[]{0.0,0.1,0.499999,0.5,0.500001,0.75,1.0})
{
    var value=Table44PartLoadFactor(large,fc,volume,10);
    Check(value>0 && value<=1,"part load domain");
    receipts.Add(new{kind="partload",large,volume,fc,nominal=10,actual=value});
}
Near(Table44PartLoadFactor(false,.5,0,10),.588,"small no storage boundary");
Near(Table44PartLoadFactor(false,.5,250,10),.838,"small intermediate boundary");
Near(Table44PartLoadFactor(false,1,250,10),.999,"small intermediate full load");
Near(Table44PartLoadFactor(true,.5,0,10),.974,"large area boundary");
Near(Table44PartLoadFactor(true,1,0,10),.999,"large area full load");
Reject(()=>Table44PartLoadFactor(false,1.01,0,10),"overload factor");
Reject(()=>Table44PartLoadFactor(false,double.NaN,0,10),"nonfinite factor");
Reject(()=>Table44PartLoadFactor(false,.5,-1,10),"negative storage");
foreach(var kind in Enum.GetValues<SourceTemperatureKind>())
foreach(var temp in new[]{-10.0,0,10,20})
{
    double? eta=kind==SourceTemperatureKind.ExtractAirWithRecovery?.73:null;
    var value=Table45SourceTemperatureCelsius(kind,temp,eta);
    Check(double.IsFinite(value),"source temperature finite");
    receipts.Add(new{kind="source",sourceKind=kind.ToString(),temp,eta,actual=value});
}
Near(Table45SourceTemperatureCelsius(SourceTemperatureKind.ExtractAirWithRecovery,-10,.73),-1.9,"extract recovery");
Reject(()=>Table45SourceTemperatureCelsius(SourceTemperatureKind.ExtractAirWithRecovery,0),"missing recovery");
Reject(()=>Table45SourceTemperatureCelsius(SourceTemperatureKind.ExtractAirWithRecovery,0,1.1),"invalid recovery");
foreach(var sink in new[]{35.0,45,55,75})
foreach(var source in new[]{-7.0,0,7,10})
foreach(var large in new[]{false,true})
{
    var pl=Table44PartLoadFactor(large,.75,300,10);
    var e=CalculateEnergy(120,.42,sink,source,pl,1);
    Near(e.DriveEnergyKilowattHours+e.EnvironmentalHeatKilowattHours,120,"HP first law");
    Check(e.PartLoadCop>=1,"COP domain");
    receipts.Add(new{kind="energy",sink,source,pl,quality=.42,heat=120,modulation=1,actual=e});
}
Reject(()=>CalculateEnergy(100,.2,75,-30,.588,1),"sub-unity COP rejected");
Reject(()=>CalculateEnergy(100,.4,35,35,.588,1),"zero lift rejected");
var policy=H5056HeatPumpRuntimePolicy.SourceExactNonModulating;
Reject(()=>H5056HeatPumpRuntimeCalculator.Resolve(double.NaN,10,10,policy),"NaN runtime demand");
Reject(()=>H5056HeatPumpRuntimeCalculator.Resolve(-1,10,10,policy),"negative runtime demand");
var joint=H5056HeatPumpRuntimeCalculator.ResolveJoint(40,10,8,20,5,10,policy);
Near(joint.TotalRuntimeHours,8,"shared compressor runtime");
Near(joint.CommonLoadFactor,.8,"shared compressor load");
Reject(()=>H5056HeatPumpRuntimeCalculator.ResolveJoint(70,10,8,20,5,10,policy),"joint compressor overload");
// Two sinks on one declared outdoor-air compressor. Export the intermediate
// results for the independent source-equation comparison in CI.
foreach (double load in new[]{0.0, 0.25, 0.75, 1.0})
{
    double hPower = Table43CapacityKilowatts(families[0], 10, 35, 7);
    double wPower = Table43CapacityKilowatts(families[0], 10, 55, 7);
    double hHeat = 40 * load, wHeat = 56.184 * load;
    var duty = H5056HeatPumpRuntimeCalculator.ResolveJoint(hHeat,hPower,10,wHeat,wPower,10,policy);
    var hFactor = Table44PartLoadFactor(true,duty.CommonLoadFactor,0,10);
    var wFactor = Table44PartLoadFactor(false,duty.CommonLoadFactor,150,10);
    var heat = CalculateEnergy(hHeat,.42,35,7,hFactor,1);
    var water = CalculateEnergy(wHeat,.42,55,7,wFactor,1);
    receipts.Add(new {kind="jointEnergy",load,hPower,wPower,duty.TotalRuntimeHours,duty.CommonLoadFactor,
        hFactor,wFactor,heat,water});
}
var bins=new Dictionary<int,double>{{-5,2},{-2,1},{0,3},{5,4}};
var alt=H5056BivalentAlternativeHeatAllocationCalculator.Calculate(bins,20,-2);
var par=H5056BivalentParallelHeatAllocationCalculator.Calculate(1920,bins,20,-2);
Near(alt.HeatPumpShare+alt.AdditionalGeneratorShare,1,"alt closure");
Near(par.HeatPumpRequiredHeatKilowattHours+par.AdditionalGeneratorRequiredHeatKilowattHours,1920,"parallel closure");
Reject(()=>H5056BivalentParallelHeatAllocationCalculator.Calculate(10,new Dictionary<int,double>(),20,-2),"positive heat no HGT");
Reject(()=>H5056BivalentAlternativeHeatAllocationCalculator.Calculate(new Dictionary<int,double>{{0,-1}},20,-2),"negative days");
Reject(()=>H5056BivalentParallelHeatAllocationCalculator.Calculate(10,bins,20,21),"invalid bivalence");
foreach(var demand in new[]{0.0,20,100,160,200})
foreach(var chp in new[]{0.0,1e-13,80,150})
foreach(var pv in new[]{0.0,1e-13,70,150})
{
    var a=H5050OnSiteElectricitySemantics.AllocateMonth(demand,chp,pv);
    Near(a.DirectUseKilowattHours+a.ExportKilowattHours,chp+pv,"electricity balance");
    Check(a.DirectUseKilowattHours<=demand+1e-10,"direct use bound");
    var closed=a.ExportKilowattHours==0 || demand==0 || chp==0 || pv==0;
    Check(a.ComponentExportAttributionSourceClosed==closed,"export attribution boundary");
    if(closed)Near(a.ChpExportKilowattHours!.Value+a.PhotovoltaicExportKilowattHours!.Value,a.ExportKilowattHours,"component closure");
    else Check(a.ChpExportKilowattHours is null&&a.PhotovoltaicExportKilowattHours is null,"no guessed split");
    receipts.Add(new{kind="export",demand,chp,pv,actual=a});
}
Reject(()=>H5050OnSiteElectricitySemantics.AllocateMonth(10,double.MaxValue,double.MaxValue),"overflow generation");
foreach(var p in new[]{1.2,5,20})
{
    var point=H5056ChpSourceSemantics.Table68FuelCellFullLoad(p);
    var result=H5056ChpSourceSemantics.CalculateNonModulatingCombinedMonth(10*p,p,30,point,1.1,0.001);
    Near(result.CarrierConservationResidualKilowattHours,0,"CHP carrier closure");
    receipts.Add(new{kind="chp",nominal=p,heat=10*p,days=30,ratio=1.1,standby=.001,actual=result});
}
Reject(()=>H5056ChpSourceSemantics.CalculateModulatingCombinedMonthBlocked(),"fuel cell source blocker");
Near(H5056SolarThermalSourceSemantics.ProportionalHeatingPeriodCapScale(1000,400),.5,"solar cap named reconciliation");
Reject(()=>H5056AnnexBAbsorptionFeedbackCalculator.ThermalProvision(-1),"negative machine heat");
Reject(()=>H5056AnnexBAbsorptionFeedbackCalculator.ThermalProvision(double.MaxValue),"provision overflow");
foreach(var incremental in new[]{0.0,2.1,7.5})
{
    var balance=H5056AnnexBAbsorptionFeedbackCalculator.ComputeMonthlyFeedback(100,30,30+incremental);
    Near(balance.AdjustedAbsorptionHeatKilowattHours,105+incremental,"Annex B purchased heat");
}
var file=Environment.GetEnvironmentVariable("E5D4C1_RECEIPTS");
if(!string.IsNullOrEmpty(file))File.WriteAllText(file,JsonSerializer.Serialize(new{checks=count,failures,receipts},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"E5D4C1 checks={count} passed={count-failures.Count} failed={failures.Count} receipts={receipts.Count}");
foreach(var failure in failures)Console.Error.WriteLine(failure);
return failures.Count==0?0:1;
