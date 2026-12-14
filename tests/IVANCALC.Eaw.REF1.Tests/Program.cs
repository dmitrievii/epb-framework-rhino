using System.Globalization;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
// Test-only adapter: vendor values are explicit inputs, never a production resolver or oracle lookup.
if(args.Length!=3)throw new ArgumentException("Usage: FACTORS.csv PV_INPUTS.csv OUTPUT.csv");
var culture=CultureInfo.InvariantCulture;
double N(string x)=>double.Parse(x,culture);
string F(double x)=>x.ToString("R",culture);
var checks=0;
void Check(bool ok,string label){if(!ok)throw new InvalidOperationException(label);checks++;}
void Near(double a,double b,string label)=>Check(Math.Abs(a-b)<=1e-8+1e-11*Math.Max(Math.Abs(a),Math.Abs(b)),label);
void Reject(Action a){try{a();}catch(InvalidOperationException){checks++;return;}catch(ArgumentException){checks++;return;}throw new Exception("Expected rejection");}
var factorLines=File.ReadAllLines(args[0]);
Check(factorLines[0].TrimEnd('\r')=="month,total,nonrenewable,renewable,co2_g_per_kwh","Factor header");
var factorData=factorLines.Skip(1).Select(l=>l.Split(',')).ToArray();
Check(factorData.Length==12,"Twelve rows");
var source="ArchiPHYSIK 26.0 supplied AUT_EA_2025/STROM_mon; validation-only; statutory provenance open";
var rows=factorData.Select((r,i)=>{Check(r.Length==5&&int.Parse(r[0],culture)==i+1,"Month identity");return new H5050ConversionFactors(N(r[1]),N(r[2]),N(r[3]),N(r[4]),source);}).ToArray();
var profile=new H5050ConversionFactorProfile(H5050EnergyCarrier.Electricity,rows,source);
var resolver=H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{profile});
Reject(()=>resolver(H5050EnergyCarrier.GaseousFossil));
Reject(()=>H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{profile,profile}));
Reject(()=>H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{profile with {MonthlyFactors=rows.Take(11).ToArray()}}));
Reject(()=>H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{profile with {MonthlyFactors=rows.Select(x=>x with {PrimaryTotal=99}).ToArray()}}));
Check(!H5050MonthlyConversionFactorCatalog.SourceInputsClosed,"Do not promote vendor source");
var c=H5050EnergyCarrier.Electricity;
var annual=H5050ConversionFactorCatalog.Resolve(c);
var outRows=new List<string>{"case_id,table,climate,month,policy,demand_before_pv,gross_pv,net_pv,export,eeb,peb,pebnren,pebren,co2_kg"};
var input=File.ReadAllLines(args[1]);
Check(input[0].TrimEnd('\r')=="case_id,table,climate,month,area,heating,dhw,heating_aux,dhw_aux,household,pv_compensation,pv_solargebot,cap","PV input identity");
var cases=input.Skip(1).Select(x=>x.Split(',')).GroupBy(x=>x[0]).ToArray();Check(cases.Length==8,"Eight conditional PV vectors");
foreach(var group in cases){
 var g=group.OrderBy(r=>int.Parse(r[3],culture)).ToArray();Check(g.Length==12,"Twelve PV months");
 for(int i=0;i<12;i++){Check(int.Parse(g[i][3],culture)==i+1,"No duplicate months");Check(g[i][1]==g[0][1]&&g[i][2]==g[0][2]&&g[i][4]==g[0][4]&&g[i][12]==g[0][12],"Scenario identity");}
 MonthlyValues<EnergyKWh> V(int col)=>new(g.Select(x=>N(x[col])));
 var flows=new[]{new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,c,V(5),"RH"),new H5050MonthlyEnergyFlow(H5050EnergyUse.DomesticHotWater,c,V(6),"DHW"),new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,c,new MonthlyValues<EnergyKWh>(g.Select(x=>N(x[7])+N(x[8]))),"aux"),new H5050MonthlyEnergyFlow(H5050EnergyUse.HouseholdElectricity,c,V(9),"HHSB"),new H5050MonthlyEnergyFlow(H5050EnergyUse.PhotovoltaicCompensationGeneration,c,V(10),"PV-Komp",true),new H5050MonthlyEnergyFlow(H5050EnergyUse.PhotovoltaicSolargebotGeneration,c,V(11),"PV-SolG",true)};
 var ledger=new H5050EnergyCarrierLedger(flows){PhotovoltaicMaximumCoverageFraction=N(g[0][12]),PhotovoltaicElectricalStoragePresent=g[0][1]!="54",PhotovoltaicAllocationSourceClosed=false,PhotovoltaicAllocationSourceNote="REF1 conditional B12P partition"};
 var zero=MonthlyValues<EnergyKWh>.Zero;
 var scenario=new H5050ScenarioInput(g[0][2]=="RK"?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate,ledger,new MonthlyValues<EnergyKWh>(g.Select(x=>N(x[5])+N(x[6])+N(x[7])+N(x[8]))),zero,zero,V(9),N(g[0][4]),false,"REF1 diagnostic; no source admission");
 foreach(var policy in new[]{"annual","vendor_monthly"}){
  var result=new H5050ScenarioCalculator().Calculate(scenario,policy=="annual"?null:resolver);
  for(int m=0;m<12;m++){
   var r=g[m]; var d=Enumerable.Range(5,5).Sum(k=>N(r[k]));var gross=N(r[10])+N(r[11]);var net=Math.Min(gross,N(r[12])*d);var exp=.8*(gross-net);var e=d-net;var f=policy=="annual"?annual:rows[m];
   Near(result.FinalEnergyDemand[m],e,"EEB");Near(result.PrimaryEnergyDemand[m],e*f.PrimaryTotal,"PEB");Near(result.PrimaryEnergyNonRenewable[m],e*f.PrimaryNonRenewable,"PEBnr");Near(result.PrimaryEnergyRenewable[m],e*f.PrimaryRenewable,"PEBr");Near(result.CarbonDioxideEquivalentKilograms[m],e*f.CarbonDioxideEquivalentGramsPerKilowattHour/1000,"CO2");Near(result.PhotovoltaicExport[m],exp,"PV export");Near(result.PrimaryEnergyDemand[m],result.PrimaryEnergyNonRenewable[m]+result.PrimaryEnergyRenewable[m],"PEB conservation");
   outRows.Add(string.Join(",",new[]{r[0],r[1],r[2],r[3],policy,F(d),F(gross),F(net),F(exp),F(result.FinalEnergyDemand[m]),F(result.PrimaryEnergyDemand[m]),F(result.PrimaryEnergyNonRenewable[m]),F(result.PrimaryEnergyRenewable[m]),F(result.CarbonDioxideEquivalentKilograms[m])}));
  }
 }
}
File.WriteAllLines(args[2],outRows);Console.WriteLine($"REF1 PASS: {checks} compiled assertions; 192 scenario-policy monthly states; vendor factor authority HOLD");
