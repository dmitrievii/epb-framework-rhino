using System.Reflection;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
var production = H5056ExecutionContext.Production;
int passed=0;
void Check(bool ok,string name) { if(!ok) throw new Exception(name); Console.WriteLine($"PASS,{name}");passed++; }
Check(production.Validate()==production,"canonical production");
Check((production with {SourceNote="project provenance"}).Validate().SourceNote=="project provenance","provenance does not select operator");
Check(H5056ExecutionContext.PublishedQhStarValidation("validation").Validate().ValidationOnlyContext,"explicit validation context");
foreach(var p in typeof(H5056ExecutionContext).GetProperties(BindingFlags.Instance|BindingFlags.Public)) {
    if(p.Name is "SourceNote" or "ValidationOnlyContext") continue;
    var defaultValue=p.GetValue(production);
    object?[] values=p.PropertyType==typeof(bool)?new object?[]{true}:(Nullable.GetUnderlyingType(p.PropertyType)??p.PropertyType).IsEnum?Enum.GetValues(Nullable.GetUnderlyingType(p.PropertyType)??p.PropertyType).Cast<object?>().Append(Enum.ToObject(Nullable.GetUnderlyingType(p.PropertyType)??p.PropertyType,999)).ToArray():p.PropertyType==typeof(string)?new object?[]{"replay"}:p.PropertyType==typeof(double?)?new object?[]{0.93}:p.PropertyType==typeof(double[])?new object?[]{new double[12]}:p.PropertyType==typeof(double[][])?new object?[]{new double[12][]}:p.PropertyType==typeof(H5056LocalHeatPumpEquipment)?new object?[]{new H5056LocalHeatPumpEquipment("test",12,0,0,0,.05)}:p.PropertyType==typeof(H5056ComparisonClimateClasses)?new object?[]{new H5056ComparisonClimateClasses("invalid",new double[12][])}:throw new Exception("Unreviewed context property: "+p.Name);
    foreach(var value in values.Where(v=>!Equals(v,defaultValue))) {
        var c=production with {}; p.SetValue(c,value);
        bool blocked=false; try{c.Validate();}catch(InvalidOperationException){blocked=true;}
        Check(blocked,$"reject {p.Name}={value}");
    }
}
var validation=H5056ExecutionContext.PublishedQhStarValidation("audit") with {BuildingDemandBoundaryMode=(H5056BuildingDemandBoundaryMode)999};
bool rejected=false;try{validation.Validate();}catch(InvalidOperationException){rejected=true;}
Check(rejected,"unknown validation boundary");
var h=H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.SpaceHeating,600,180,30);
var w=H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.DomesticHotWater,100,40,5);
Check(Math.Abs(h.ExpenditureRatio-.35)<1e-14 && h.AllowableElectricityKwh==210,"space heating allowance");
Check(Math.Abs(w.ExpenditureRatio-.45)<1e-14 && w.AllowableElectricityKwh==45,"DHW allowance");
Check(!h.StatutoryAdmission && !w.StatutoryAdmission,"component receipt not statutory admission");
Check(H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.SpaceHeating,100,0,0).AllowableElectricityKwh==0,"zero electricity positive demand");
void RejectAllowance(Action a,string name) {bool blocked=false;try{a();}catch(ArgumentOutOfRangeException){blocked=true;}catch(ArithmeticException){blocked=true;}Check(blocked,name);}
foreach(var d in new[]{0.0,-1.0,double.NaN,double.PositiveInfinity}) RejectAllowance(()=>H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.SpaceHeating,d,1,1),$"reject denominator {d}");
foreach(var d in new[]{-1.0,double.NaN,double.PositiveInfinity}) {
    RejectAllowance(()=>H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.SpaceHeating,1,d,1),$"reject final energy {d}");
    RejectAllowance(()=>H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.SpaceHeating,1,1,d),$"reject auxiliary {d}");
}
RejectAllowance(()=>H5050ReferenceElectricityExpenditure.Calculate((H5050ReferenceElectricService)999,1,1,1),"reject unknown service");
RejectAllowance(()=>H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.SpaceHeating,1,double.MaxValue,double.MaxValue),"reject overflow");
var joint=production with {ValidationOnlyContext=true,DiagnosticJointTimebase=true};
var stored=production with {ValidationOnlyContext=true,DiagnosticStoredReference=true};
Check(joint.Validate()==joint,"isolated joint context");
Check(stored.Validate()==stored,"isolated stored context");
Check((joint with {DiagnosticAirSourceOwnership=true}).Validate().DiagnosticAirSourceOwnership,"air owner witness requires joint");
void RejectJoint(Action a,string name) {bool blocked=false;try{a();}catch(InvalidOperationException){blocked=true;}catch(ArgumentException){blocked=true;}Check(blocked,name);}
RejectJoint(()=> (stored with {DiagnosticAirSourceOwnership=true}).Validate(),"reject air owner without joint");
RejectJoint(()=> (joint with {DiagnosticStoredReference=true}).Validate(),"reject mixed REF6D contexts");
RejectJoint(()=> (joint with {DiagnosticAirWaterCrossClassTimebase=true}).Validate(),"reject old cross-class overlay");
var calendar=new Dictionary<(int Daily,int Hourly),int>{{(0,-1),16},{(0,1),8},{(2,1),16},{(2,3),8}};
var hr=new Dictionary<int,double>{{0,48},{2,12}};
var wr=new Dictionary<int,double>{{-1,8},{1,24},{3,8}};
var schedule=H5056JointTimebaseDiagnostic.Allocate(calendar,hr,wr,4);
Check(Math.Abs(schedule.Cells.Sum(c=>c.CalendarHours)-48)<1e-10,"joint calendar hours");
foreach(var k in hr.Keys) Check(Math.Abs(schedule.Cells.Where(c=>c.DailyClass==k).Sum(c=>c.HeatingHours)-hr[k]/4)<1e-10,$"row marginal {k}");
foreach(var k in wr.Keys) Check(Math.Abs(schedule.Cells.Where(c=>c.HourlyClass==k).Sum(c=>c.DhwHours)-wr[k]/4)<1e-10,$"column marginal {k}");
Check(schedule.Cells.All(c=>c.HeatingHours>=0&&c.DhwHours>=0&&c.HeatingHours+c.DhwHours<=c.CalendarHours+1e-10),"cell feasibility");
Check(Math.Abs(schedule.MinimumRatingForUniformPolicy-2.5)<1e-10,"uniform rating threshold");
RejectJoint(()=>H5056JointTimebaseDiagnostic.Allocate(calendar,hr,wr,2.4),"reject undersizing");
RejectJoint(()=>H5056JointTimebaseDiagnostic.Allocate(calendar,hr,wr,2.5),"reject zero margin");
Check(H5056JointTimebaseDiagnostic.Allocate(calendar,hr,wr,5).MaximumCellOccupancy<schedule.MaximumCellOccupancy,"occupancy monotonic");
RejectJoint(()=>H5056JointTimebaseDiagnostic.Allocate(calendar,new Dictionary<int,double>{{999,1}},wr,4),"reject absent row");
RejectJoint(()=>H5056JointTimebaseDiagnostic.Allocate(calendar,hr,new Dictionary<int,double>{{999,1}},4),"reject absent column");
var ownership=stored with {DiagnosticReferenceOwnership=true};
Check(ownership.Validate()==ownership,"REF6E ownership isolated");
Check((ownership with {DiagnosticHistoricalEq236=true}).Validate().DiagnosticHistoricalEq236,"REF6E historical witness isolated");
RejectJoint(()=> (joint with {DiagnosticReferenceOwnership=true}).Validate(),"REF6E rejects mixed HP context");
RejectJoint(()=> (stored with {DiagnosticHistoricalEq236=true}).Validate(),"REF6E rejects Eq236 without explicit ownership");
RejectJoint(()=> (ownership with {DiagnosticMaximumReferenceCombinedRuntime=true}).Validate(),"REF6E rejects legacy auxiliary overlay");
foreach(var p in Enum.GetValues<H5056HeatingDhwPreset>().Where(H5056ReferenceAuxiliaryOwnership.Supports))
{
    var a=H5056ReferenceAuxiliaryOwnership.Resolve(p,true,H5056AuxiliaryComponentAge.From2004);
    Check(a.SystemUnitCount==1 && a.HasHydronicHeatingDistributionPump && a.HasDhwStorageChargingPump && a.HasDhwCirculationPump && !a.HasDhwHeatExchangerChargingPump && !a.SourceTranscribed,$"central reference device count {p}");
    Check(a.HasHeatingStorageChargingPump==H5056ReferenceAuxiliaryOwnership.IsPellet(p) && (a.BiomassFeedType==H5056AuxiliaryBiomassFeedType.Blower)==H5056ReferenceAuxiliaryOwnership.IsPellet(p),$"buffer and feed owner {p}");
    Check(!a.HasOilPump && (a.BurnerFanType==H5056AuxiliaryBurnerFanType.None)==H5056ReferenceAuxiliaryOwnership.IsDistrict(p),$"burner owner {p}");
    Check(!H5056ReferenceAuxiliaryOwnership.Resolve(p,false,H5056AuxiliaryComponentAge.Before2004).HasDhwCirculationPump,$"no phantom circulation {p}");
}
RejectJoint(()=>H5056ReferenceAuxiliaryOwnership.Resolve(H5056HeatingDhwPreset.EfhGroundwaterHeatPump,true,H5056AuxiliaryComponentAge.From2004),"reject source-family inheritance");
RejectJoint(()=>H5056ReferenceAuxiliaryOwnership.Resolve(H5056HeatingDhwPreset.EfhGasCombination70_55,true,H5056AuxiliaryComponentAge.From2004,true),"reject historical Eq236 for gas");
Check(Math.Abs(H5056NormativeEquationKernel.Eq236DhwBiomassBlowerAuxiliary(10,30)-3.456)<1e-12,"historical Eq236 arithmetic");
Check(Math.Abs(H5056NormativeEquationKernel.Eq253HeatingBiomassBlowerAuxiliary(1.2,12,30,true)-3.456)<1e-12,"combined blower calendar max not sum");
Check(H5056ReferenceAuxiliaryOwnership.CanMaterializeFrom(H5056HeatingDhwPreset.MfhGasCombinationPost1994,H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999),"36 local gas devices can project to central reference");
Check(H5056ReferenceAuxiliaryOwnership.CanMaterializeFrom(H5056HeatingDhwPreset.MfhDistrictHeatingTertiary,H5056HeatingDhwPreset.MfhDistrictHeating),"local exchanger devices can project to central reference");
Check(!H5056ReferenceAuxiliaryOwnership.CanMaterializeFrom(H5056HeatingDhwPreset.MfhPelletCondensing70_55,H5056HeatingDhwPreset.MfhDistrictHeating),"reject unrelated actual attributes");
Check((ownership with {DiagnosticDistrictDesignRuntime=true}).Validate().DiagnosticDistrictDesignRuntime,"district runtime witness guarded");
Check((ownership with {DiagnosticDistrictSeparateExchangerPump=true}).Validate().DiagnosticDistrictSeparateExchangerPump,"district separate pump witness guarded");
RejectJoint(()=> (ownership with {DiagnosticDistrictDesignRuntime=true,DiagnosticDistrictSeparateExchangerPump=true}).Validate(),"district witnesses must be isolated");
RejectJoint(()=>H5056ReferenceAuxiliaryOwnership.Resolve(H5056HeatingDhwPreset.EfhGasCombination70_55,true,H5056AuxiliaryComponentAge.From2004,districtDesignRuntime:true),"reject district runtime for gas");
Check(H5056ReferenceAuxiliaryOwnership.Resolve(H5056HeatingDhwPreset.NwgDistrictHeating60_35,true,H5056AuxiliaryComponentAge.Before2004,districtSeparateExchangerPump:true).HasDhwHeatExchangerChargingPump,"explicit separate pump witness");
var runtime=H5056DistrictReferenceHydraulics.Evaluate(120,12,.1,24);
Check(runtime.RuntimeHours==10 && runtime.ElectricityKilowattHours==1 && runtime.Basis==H5056HydronicRuntimeBasis.ExchangerEq80IndependentRatingConditional,"REF6F Eq80 and Eq243 independent heating rating");
Check(H5056DistrictReferenceHydraulics.Evaluate(0,12,.1,24).ElectricityKilowattHours==0,"REF6F zero heating demand");
Check(H5056DistrictReferenceHydraulics.Evaluate(288,12,.1,24).RuntimeHours==24,"REF6F calendar equality");
foreach(var invalid in new[]{0d,-1d,double.NaN,double.PositiveInfinity}) RejectJoint(()=>H5056DistrictReferenceHydraulics.Evaluate(120,invalid,.1,24),$"REF6F invalid PH,WT {invalid}");
RejectJoint(()=>H5056DistrictReferenceHydraulics.Evaluate(289,12,.1,24),"REF6F no calendar clipping");
RejectJoint(()=>H5056DistrictReferenceHydraulics.Evaluate(-1,12,.1,24),"REF6F negative heat rejected");
RejectJoint(()=>H5056DistrictReferenceHydraulics.Evaluate(120,12,-.1,24),"REF6F negative pump power rejected");
RejectJoint(()=>H5056DistrictReferenceHydraulics.Evaluate(120,12,.1,double.NaN),"REF6F invalid calendar rejected");
foreach(var top in Enum.GetValues<H5056DistrictDhwPumpTopology>().Where(t=>t!=H5056DistrictDhwPumpTopology.None))
{
    Check((ownership with {DiagnosticDistrictTopology=top}).Validate().DiagnosticDistrictTopology==top,$"REF6F isolated topology {top}");
    var a=H5056ReferenceAuxiliaryOwnership.Resolve(H5056HeatingDhwPreset.MfhDistrictHeating,true,H5056AuxiliaryComponentAge.From2004,referenceTopology:top,referenceHeatingRatingKw:12);
    Check(a.HasDhwStorageChargingPump==(top!=H5056DistrictDhwPumpTopology.ExchangerOnly) && a.HasDhwHeatExchangerChargingPump==(top!=H5056DistrictDhwPumpTopology.StorageOnly) && a.HasDhwCirculationPump,$"REF6F declared pump ownership {top}");
    RejectJoint(()=>H5056ReferenceAuxiliaryOwnership.Resolve(H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,true,H5056AuxiliaryComponentAge.From2004,referenceTopology:top,referenceHeatingRatingKw:12),$"REF6F incompatible boiler topology {top}");
    RejectJoint(()=>H5056ReferenceAuxiliaryOwnership.Resolve(H5056HeatingDhwPreset.MfhDistrictHeating,true,H5056AuxiliaryComponentAge.From2004,referenceTopology:top),$"REF6F rating required {top}");
    RejectJoint(()=> (ownership with {DiagnosticDistrictTopology=top,DiagnosticDistrictDesignRuntime=true}).Validate(),$"REF6F reject combined old runtime overlay {top}");
}
RejectJoint(()=>H5056DistrictReferenceHydraulics.ResolveChargingTopology(H5056DistrictDhwPumpTopology.None),"REF6F no implicit charging topology");
Check((joint with {DiagnosticMfhHeatPump=true}).Validate().DiagnosticMfhHeatPump,"REF6F MFH isolated context");
RejectJoint(()=> (stored with {DiagnosticMfhHeatPump=true}).Validate(),"REF6F MFH requires joint witness");
RejectJoint(()=> (joint with {DiagnosticMfhHeatPump=true,DiagnosticAirWaterCrossClassTimebase=true}).Validate(),"REF6F MFH rejects coupled legacy overlay");
var gasRef=production with {ValidationOnlyContext=true,DiagnosticGasReference=true};
Check(gasRef.Validate()==gasRef,"REF6G isolated gas context");
Check((gasRef with {DiagnosticGasAbsorptionDirectInput=true}).Validate().DiagnosticGasAbsorptionDirectInput,"REF6G direct gas witness");
Check((gasRef with {DiagnosticGasAbsorptionNetExpenditure=true}).Validate().DiagnosticGasAbsorptionNetExpenditure,"REF6G net gas witness");
RejectJoint(()=> (gasRef with {DiagnosticGasAbsorptionDirectInput=true,DiagnosticGasAbsorptionNetExpenditure=true}).Validate(),"REF6G competing gas witnesses");
RejectJoint(()=> (gasRef with {DiagnosticJointTimebase=true}).Validate(),"REF6G gas rejects joint overlay");
foreach(var age in Enum.GetValues<H5056AuxiliaryComponentAge>()) {
 Check((ownership with {DiagnosticMixedPelletAge=age}).Validate().DiagnosticMixedPelletAge==age,$"REF6G explicit biomass age {age}");
 RejectJoint(()=> (stored with {DiagnosticMixedPelletAge=age}).Validate(),$"REF6G age requires ownership {age}");
}
RejectJoint(()=> (ownership with {DiagnosticMixedPelletAge=(H5056AuxiliaryComponentAge)999}).Validate(),"REF6G rejects undefined age");
var ch=Enumerable.Range(1,12).Select(m=>Enumerable.Range(0,66).Select(i=>i==30?24d*DateTime.DaysInMonth(2025,m):0d).ToArray()).ToArray();
var climateClasses=new H5056ComparisonClimateClasses("synthetic test classes",ch,IVANCALC.Eaw.Core.Model.ClimateBasis.Reference);
Check(climateClasses.CopyHours().Sum(x=>x.Sum())==8760,"REF7C valid common year");
var copy=climateClasses.CopyHours();copy[0][30]=0;Check(climateClasses.CopyHours()[0][30]==744,"REF7C defensive class copy");
RejectJoint(()=>climateClasses.RequireBasis(IVANCALC.Eaw.Core.Model.ClimateBasis.Site),"REF7C reject mismatched climate basis");
RejectJoint(()=> (climateClasses with {SourceId=""}).CopyHours(),"REF7C reject absent source");
RejectJoint(()=> (climateClasses with {Hours=ch.Take(11).ToArray()}).CopyHours(),"REF7C reject missing month");
foreach(var invalid in new[]{double.NaN,double.NegativeInfinity,-1d,1d}) {var b=climateClasses.CopyHours();b[0][0]=invalid;RejectJoint(()=> (climateClasses with {Hours=b}).CopyHours(),"REF7C reject invalid hours "+invalid);}
RejectJoint(()=> (production with {ReferenceComparisonClasses=climateClasses}).Validate(),"REF7C no production class override");
RejectJoint(()=> (production with {ValidationOnlyContext=true,ReferenceComparisonClasses=climateClasses}).Validate(),"REF7C reject classes outside HP reference context");
var refCtx=production with {ValidationOnlyContext=true,DiagnosticMaximumReferenceEquipment=true,DiagnosticAirWaterReferenceHeatPump=true,DiagnosticAirWaterCrossClassTimebase=true,ReferenceComparisonClasses=climateClasses};
Check(refCtx.Validate()==refCtx,"REF7C explicit reference HP classes accepted in isolated comparison");
RejectJoint(()=> (refCtx with {DiagnosticReferenceHeatPumpSiteFrequency=true}).Validate(),"REF7C reject competing reference climate selection");
var gwRating=new H5056LocalHeatPumpEquipment("synthetic rated groundwater",16,0,0,0,.06);
Check(gwRating.Validate(true)==gwRating,"REF7D declared groundwater rating");
var airRating=new H5056LocalHeatPumpEquipment("synthetic rated bivalent",10,250,450,12,.06);
Check(airRating.Validate(false)==airRating,"REF7D declared bivalent ratings");
foreach(var v in new[]{double.NaN,double.PositiveInfinity,-1d,0d}) RejectJoint(()=> (gwRating with {NominalHeatPumpKilowatts=v}).Validate(true),"REF7D rejects nominal rating "+v);
RejectJoint(()=> (gwRating with {BackupBoilerKilowatts=1}).Validate(true),"REF7D groundwater no backup");
RejectJoint(()=> (airRating with {DhwStorageLitres=0}).Validate(false),"REF7D missing DHW store");
RejectJoint(()=> (airRating with {HeatingBufferLitres=0}).Validate(false),"REF7D missing heat buffer");
RejectJoint(()=> (airRating with {FanPowerKilowatts=-1}).Validate(false),"REF7D invalid fan rating");
RejectJoint(()=> (airRating with {SourceId=""}).Validate(false),"REF7D missing rating source");
var full=H5056ChpSourceSemantics.Table68FuelCellFullLoad(1.2);
var chp=new H5056ChpPhysicalDispatch.Equipment("CHP-1","synthetic equipment schedule; not Table58 authority",1.2,full,null,1.18,.03,.046);
foreach(var chpRuntimeHours in new[]{0d,1d,100d,300d,744d}) {
  var q=1.2*chpRuntimeHours;var r=H5056ChpPhysicalDispatch.Calculate(chp,new(744,chpRuntimeHours,0,0,.7*q,.3*q,0));
  Check(Math.Abs(r.BalanceResidual)<1e-9 && Math.Abs(r.FuelHhvKilowattHours-q*1.18/full.ThermalEfficiency)<1e-9 && Math.Abs(r.GrossElectricityKilowattHours-q*full.ElectricalEfficiency/full.ThermalEfficiency)<1e-9 && !r.StatutoryAdmission,"REF7D CHP full load "+chpRuntimeHours);
}
var idle=H5056ChpPhysicalDispatch.Calculate(chp,new(744,0,0,100,0,0,0));
Check(idle.FuelHhvKilowattHours==3&&idle.ConversionAndStandbyLossKilowattHours==3&&idle.GrossElectricityKilowattHours==0,"REF7D CHP standby ledger");
var half=new H5056ChpEfficiencyPoint(.76,.27,.49);
var mod=H5056ChpPhysicalDispatch.Calculate(chp with {Half=half},new(744,100,100,50,100,60,20));
Check(Math.Abs(mod.BalanceResidual)<1e-9 && Math.Abs(mod.GrossElectricityKilowattHours-(120*full.ElectricalEfficiency/full.ThermalEfficiency+60*.27/.49))<1e-9,"REF7D CHP rated mixed schedule");
RejectJoint(()=> H5056ChpPhysicalDispatch.Calculate(chp,new(744,0,100,0,60,0,0)),"REF7D CHP half load missing rating");
RejectJoint(()=> H5056ChpPhysicalDispatch.Calculate(chp,new(744,745,0,0,894,0,0)),"REF7D CHP runtime exceeds calendar");
RejectJoint(()=> H5056ChpPhysicalDispatch.Calculate(chp,new(744,100,0,0,100,0,0)),"REF7D CHP heat rejection unaccounted");
Check(!H5056ChpSourceSemantics.ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset.EfhHydrogenFuelCell),"REF7D official Table58 unresolved");
Console.WriteLine($"TOTAL,{passed}");

// REF8A — separately sourced equation components. The old counter remains unchanged.
int annexChecks=0;
void A(bool ok,string label){if(!ok)throw new Exception("REF8A "+label);annexChecks++;}
void N(double a,double b,string label)=>A(Math.Abs(a-b)<1e-10,label);
void AR(Action f,string label){bool reject=false;try{f();}catch(ArgumentException){reject=true;}catch(InvalidOperationException){reject=true;}catch(ArithmeticException){reject=true;}A(reject,label);}
foreach(var ret in new[]{20d,30d,45d,55d,65d})
foreach(var hDemand in new[]{0d,100d,300d})
foreach(var wDemand in new[]{0d,100d,200d})
{
    var t=H5056TwoPipeEquationAuthority.AnnexCMeanTemperature(hDemand,wDemand,ret);
    if(hDemand+wDemand==0)A(t is null,"zero-demand temperature not identified");
    else {N(t!.Value,(hDemand*ret+wDemand*60)/(hDemand+wDemand),"Annex C arithmetic");A(t>=Math.Min(ret,60)&&t<=Math.Max(ret,60),"Annex C bounds");}
    N(H5056TwoPipeEquationAuthority.Part2Temperature(60,ret),Math.Max(60,ret),"Part 2 maximum");
}
foreach(var hours in new[]{672d,720d,744d})
foreach(var hDemand in new[]{0d,100d,300d})
foreach(var wDemand in new[]{0d,50d,100d})
foreach(var fullLoss in new[]{0d,100d,250d})
{
    var r=H5056TwoPipeEquationAuthority.Part2Runtime(hDemand,wDemand,fullLoss,2,hours);
    A(r.CalendarAdmissible,"physical calendar");N(r.Fraction,(hDemand+wDemand)/(2*hours-fullLoss),"Eq3 closed form");N(r.RuntimeHours*2,hDemand+r.DhwIncludingSharedLossKWh,"Eq3 original identity");N(r.WeightedSharedLossKWh,fullLoss*r.Fraction,"shared losses");N(r.EquationResidualKWh,0,"residual");
    A(H5056TwoPipeEquationAuthority.RequirePhysicalCalendar(r)==r,"validated calendar receipt");
}
var oversize=H5056TwoPipeEquationAuthority.Part2Runtime(800,100,100,1,744);
A(!oversize.CalendarAdmissible&&oversize.Fraction>1,"overrun exposed without clipping");
AR(()=>H5056TwoPipeEquationAuthority.RequirePhysicalCalendar(oversize),"overrun rejected");
AR(()=>H5056TwoPipeEquationAuthority.Part2Runtime(100,50,744,1,744),"zero denominator");
AR(()=>H5056TwoPipeEquationAuthority.Part2Runtime(100,50,800,1,744),"negative denominator");
AR(()=>H5056TwoPipeEquationAuthority.AnnexCMeanTemperature(-1,1,55),"negative demand");
AR(()=>H5056TwoPipeEquationAuthority.AnnexCMeanTemperature(1,1,double.NaN),"nonfinite return");
AR(()=>H5056TwoPipeEquationAuthority.Part2Temperature(60,double.NaN),"nonfinite circuit temperature");
AR(()=>H5056TwoPipeEquationAuthority.Part2Runtime(1,1,0,0,744),"zero capacity");
A(!H5056ConventionalGeneratorSourceSemantics.ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe),"no production promotion");
Console.WriteLine($"REF8A source-equation component checks {annexChecks}/{annexChecks}");

// REF8B — gross/net and recovery are distinct physical boundaries, never oracle-selected.
int boundaryChecks=0;
void B(bool ok,string label){if(!ok)throw new Exception("REF8B "+label);boundaryChecks++;}
void BN(double a,double b,string label)=>B(Math.Abs(a-b)<1e-9,label);
void BR(Action f,string label){bool rejected=false;try{f();}catch(ArgumentException){rejected=true;}catch(InvalidOperationException){rejected=true;}catch(ArithmeticException){rejected=true;}B(rejected,label);}
foreach(var hDemand in new[]{0d,100d,300d})
foreach(var wDemand in new[]{0d,50d,100d})
foreach(var cLoss in new[]{0d,50d,100d})
foreach(var uLoss in new[]{0d,75d})
{
    var r=H5056TwoPipeEquationAuthority.Part2GrossServiceBalance(hDemand,wDemand,10,20,30,12,cLoss,uLoss,4,6,2,744);
    var gross=wDemand+60;var f=(hDemand+gross)/(1488-cLoss-uLoss);
    BN(r.Runtime.Fraction,f,"printed gross fraction");BN(r.Runtime.RuntimeHours*2,hDemand+gross+f*(cLoss+uLoss),"original Eq3");
    BN(r.RecoverableDhwKWh,10+20+12+cLoss*f,"Eq21 thermal only");BN(r.DhwAfterAuxiliaryCreditKWh,gross+f*(cLoss+uLoss)-5,"Eq38 separate net");
    var noAux=H5056TwoPipeEquationAuthority.Part2GrossServiceBalance(hDemand,wDemand,10,20,30,12,cLoss,uLoss,0,0,2,744);
    BN(r.Runtime.Fraction,noAux.Runtime.Fraction,"aux cannot change printed gross runtime");BN(r.RecoverableDhwKWh,noAux.RecoverableDhwKWh,"aux excluded Eq19/21");
    BN(noAux.DhwAfterAuxiliaryCreditKWh-r.DhwAfterAuxiliaryCreditKWh,5,"credit exactly once");B(!r.StatutoryAdmission,"component not admitted");
    var aggregate=r.Scale(36);BN(aggregate.Runtime.Fraction,r.Runtime.Fraction,"Annex D runtime invariant");
    BN(aggregate.CombinedPowerKw,36*r.CombinedPowerKw,"Annex D power");BN(aggregate.RecoverableDhwKWh,36*r.RecoverableDhwKWh,"Annex D recovery");
    BN(aggregate.DhwAfterAuxiliaryCreditKWh,36*r.DhwAfterAuxiliaryCreditKWh,"Annex D net");
}
BR(()=>H5056TwoPipeEquationAuthority.Part2GrossServiceBalance(0,0,0,0,1,2,0,0,0,0,1,744),"storage ownership");
BR(()=>H5056TwoPipeEquationAuthority.Part2GrossServiceBalance(1000,0,0,0,0,0,0,0,0,0,1,744),"calendar no clip");
BR(()=>H5056TwoPipeEquationAuthority.Part2GrossServiceBalance(1,1,0,0,0,0,500,500,0,0,1,744),"denominator");
BR(()=>H5056TwoPipeEquationAuthority.Part2GrossServiceBalance(1,1,0,0,0,0,0,0,-1,0,1,744),"negative auxiliary");
B(!H5056ConventionalGeneratorSourceSemantics.ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe),"production gate retained");
var edge=H5056TwoPipeEquationAuthority.Part2GrossServiceBalance(744,0,0,0,0,0,0,0,0,0,1,744);
B(edge.Scale(36).Runtime.Fraction==1 && edge.Scale(36).Runtime.CalendarAdmissible,"exact calendar preserved under aggregation");
BR(()=>edge.Scale(0),"invalid scale");BR(()=>edge.Scale(double.MaxValue),"overflow scale");
Console.WriteLine($"REF8B gross/net/recovery checks {boundaryChecks}/{boundaryChecks}");

// REF8C: project Annex C distribution only. Explicit synthetic project, not a Part 2 fixture.
int projectChecks=0;
void C(bool ok,string name){if(!ok)throw new Exception("REF8C "+name);projectChecks++;}
void CN(double a,double b,string name)=>C(Math.Abs(a-b)<1e-8,name);
void CR(Action action,string name){bool rejected=false;try{action();}catch(ArgumentException){rejected=true;}catch(InvalidOperationException){rejected=true;}C(rejected,name);}
var projectRow=new H5056DhwLossInput(H5056DhwFittingType.SingleLever,H5056DhwAccountingType.Individual,
    H5056PipeLocation.Unconditioned,H5056PipeInsulationRatio.ThreeThirds,true,
    H5056PipeLocation.Conditioned,H5056PipeInsulationRatio.ThreeThirds,true,
    true,H5056DhwBranchMaterial.Plastic,H5056DhwUsageCategory.ResidentialHospitalityHospitalCare,
    H5056DhwStorageType.IndirectPost1994,false,false,true,H5056PipeLocation.Conditioned,1,null,false,false,
    "REF8C synthetic independent project geometry") { ProjectDeclaredAndValidated=true, DistributionLengthMetres=40,
    RiserLengthMetres=30,CirculationDistributionLengthMetres=38,CirculationRiserLengthMetres=28,BranchLengthMetres=80,StorageVolumeLitres=500 };
var projectDhw=new H5056DhwPhysicalTopology(projectRow,H5056DhwGeneratorConnection.SharedHeatingGenerator,"EXCH-PROJECT","REF8C project P&ID fixture");
var projectHeat=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,BranchLengthMetres:90,
    SharedTwoPipeDistribution:true,SourceId:"REF8C project heating drawing fixture",DesignFlowTemperatureCelsius:70,DesignReturnTemperatureCelsius:55);
var projectHours=new[]{744d,672,744,720,744,720,744,744,720,744,720,744};
var projectH=new[]{8000d,6500,4500,2000,500,0,0,0,500,2500,5000,7000};
var projectW=Enumerable.Repeat(1400d,12).ToArray();
var projectReturn=new[]{50d,48,44,37,29,20,20,20,29,38,46,49};
var projectOutdoor=new[]{-2d,0,5,10,15,19,22,21,16,10,4,0};
H5056DhwLossDiagnostics Project(H5056DhwPhysicalTopology? tw=null,H5056HeatingDistributionAuthoringDefinition? heat=null,
    double[]? h=null,double[]? w=null,double[]? ret=null,double[]? hrs=null,string evidence="REF8C synthetic 24/7 calendar") =>
    H5056DhwLossCalculator.CalculateAnnexCProject(tw??projectDhw,heat??projectHeat,1200,960,h??projectH,w??projectW,ret??projectReturn,projectOutdoor,20,hrs??projectHours,evidence);
foreach(var swapped in new[]{false,true})
{
    var row=swapped?projectRow with {DistributionLocation=H5056PipeLocation.Conditioned,RiserLocation=H5056PipeLocation.Unconditioned,StorageLocation=H5056PipeLocation.Unconditioned}:projectRow;
    var r=Project(projectDhw with {LossInput=row});
    C(r.SourceClosed && r.TwoPipe is null && r.Source.Contains("COMPONENT_ONLY"),"project component source, not historical route");
    C(r.SystemUnitCount==1&&r.StorageUnitCount==1,"one network and store");
    for(int m=0;m<12;m++)
    {
        var theta=(projectH[m]*projectReturn[m]+projectW[m]*60)/(projectH[m]+projectW[m]);
        var distUA=(40+38)*0.20*1.50;var riserUA=(30+28)*0.20*1.25;
        var c=(swapped?distUA:riserUA)*(theta-20)*projectHours[m]/1000;
        var u=(swapped?riserUA:distUA)*(theta-(20+projectOutdoor[m])/2)*projectHours[m]/1000;
        var branch=80*projectHours[m]/1000;
        var emission=r.EmissionLosses[m];var store=r.StorageLosses[m];var storeC=swapped?0:store;
        CN(r.MeanPipeTemperatureCelsius[m],theta,"weighted return");CN(r.ConditionedDistributionLosses[m],c,"conditioned pipe");CN(r.UnconditionedDistributionLosses[m],u,"unconditioned pipe");
        CN(r.BranchTemperatureChangeLosses[m],branch,"Eq34 branch");CN(r.DistributionLosses[m],c+u+branch,"Eq29 no double count");
        CN(r.RecoverableLosses[m],emission+c+branch+storeC,"Eq21 location");
        CN(r.ConditionedStorageLosses[m],storeC,"storage ownership");
        CN(r.PipeLedger![m].ConditionedKWh,c,"segment ledger conditioned");CN(r.PipeLedger![m].UnconditionedKWh,u,"segment ledger unconditioned");
        CN(r.PipeLedger![m].UsageHours,projectHours[m],"continuous calendar");CN(r.PipeLedger![m].RuntimeFraction,1,"no Eq3 runtime");
        Console.WriteLine(FormattableString.Invariant($"REF8C_MONTH,{(swapped?"B":"A")},{m+1},{projectH[m]},{projectW[m]},{projectReturn[m]},{projectOutdoor[m]},{projectHours[m]},{theta:R},{c:R},{u:R},{branch:R},{emission:R},{store:R},{storeC:R},{r.DistributionLosses[m]:R},{r.RecoverableLosses[m]:R}"));
    }
}
CR(()=>Project(projectDhw with {LossInput=projectRow with {DistributionLengthMetres=null}}),"no inferred actual length");
CR(()=>Project(projectDhw with {LossInput=projectRow with {SourceTranscribed=true}}),"no legacy fixture source");
CR(()=>Project(projectDhw with {LossInput=projectRow with {SystemUnitCount=36}}),"no mean apartment scaling");
CR(()=>Project(projectDhw with {LossInput=projectRow with {HasCirculation=false}}),"no uninstalled circulation");
CR(()=>Project(projectDhw with {LossInput=projectRow with {StorageHasSolarRegister=true}}),"no competing solar owner");
CR(()=>Project(heat:projectHeat with {DistributionLengthMetres=1}),"reject duplicate heating ownership");
CR(()=>Project(heat:projectHeat with {BranchLengthMetres=null}),"explicit local branches");
CR(()=>Project(hrs:projectHours.Select(x=>x/2).ToArray()),"no inferred part-time operation");
CR(()=>Project(hrs:projectHours.Select((x,i)=>i==1?696:x).ToArray()),"no mixed leap calendar");
CR(()=>Project(evidence:""),"operation evidence required");
CR(()=>Project(w:new double[12]),"zero DHW outside scope");
CR(()=>Project(h:projectH.Select(x=>-x).ToArray()),"negative useful heating");
CR(()=>Project(ret:Enumerable.Repeat(60d,12).ToArray()),"return exceeds design");
CR(()=>Project(ret:Enumerable.Repeat(double.NaN,12).ToArray()),"nonfinite return");
C(!H5056ConventionalGeneratorSourceSemantics.ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe),"historical preset remains blocked");
Console.WriteLine($"REF8C Annex C project component checks {projectChecks}/{projectChecks}");
