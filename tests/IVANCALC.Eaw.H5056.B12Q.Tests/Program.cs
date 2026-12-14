using System.Text.Json;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using D=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ChpCombinedDiagnostic;
// Synthetic diagnostic, NOT the T58 plant. No reference target is read.
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
void Near(double a,double b,string name)=>Check(Math.Abs(a-b)<1e-8*Math.Max(1,Math.Abs(b)),name+": "+a+" != "+b);
MonthlyValues<EnergyKWh> V(IEnumerable<double> x)=>new(x);
var zero=MonthlyValues<EnergyKWh>.Zero;
var rows=new List<object>(); var cases=new List<object>();
foreach(int year in new[]{2024,2025})foreach(bool mod in new[]{false,true})foreach(bool pv in new[]{false,true}) {
    var rating=D.Table68(D.Technology.FuelCell,false,1.2);
    if(mod)rating=rating with{Modulating=true,Half=new H5056ChpEfficiencyPoint(.78,.28,.50),Evidence="SYNTHETIC explicit half-load rating; not T58"};
    var held=D.Table68(D.Technology.FuelCell,true,1.2);
    double[] hydrogen=new double[12], gas=new double[12], aux=new double[12], electricity=new double[12], household=new double[12], solar=new double[12];
    double[] thermalH=new double[12],thermalW=new double[12],import=new double[12],export=new double[12];
    for(int m=1;m<=12;m++){
        int i=m-1,days=DateTime.DaysInMonth(year,m);double hours=24*days;
        // Independent, arbitrary generator-boundary service requests and capacity-priority policy.
        double h=hours*new[]{2.1,1.6,.9,.4,.1,0,0,0,.2,.6,1.4,2.4}[i],w=days*2.0;
        double cap=1.2*hours,q=h+w,fc=Math.Min(q,cap),backup=q-fc;
        double fw=Math.Min(w,fc),fh=fc-fw; // explicit synthetic DHW-first priority
        var r=new D.Request("synthetic-fc",year,m,fh,fw,days,days,45,55,20,1.18,.025,false,"Hydrogen");
        var x=D.Calculate(r,rating); var blocked=D.Calculate(r,held);
        Check(!blocked.StatutoryAdmitted&&blocked.PhysicalFuelHhvKWh is null,"missing rating blocks");
        Check(!x.StatutoryAdmitted&&x.PhysicalFuelHhvKWh.HasValue,"candidate only");
        // Independent two-endpoint energy decomposition (standby disabled by fixture).
        double a=fc,b=0,rt=fc/1.2;
        if(mod){if(fc<.5*cap){a=0;b=fc;rt=fc/.6;}else{a=2*fc-cap;b=cap-fc;rt=hours;}}
        double f=1.18*(a/rating.Full.ThermalEfficiency+(mod?b/.50:0));
        double e=a*rating.Full.ElectricalEfficiency/rating.Full.ThermalEfficiency+(mod?b*.28/.50:0);
        Near(x.PhysicalFuelHhvKWh!.Value,f,"independent hydrogen"); Near(x.PhysicalElectricityKWh!.Value,e,"independent gross electric"); Near(x.RuntimeHours!.Value,rt,"independent runtime");
        Near(x.PhysicalLossHhvKWh!.Value,f-fc-e,"fuel conservation");
        Near(f,x.ServiceAllocation!.HeatingFuelKWh+x.ServiceAllocation.DhwFuelKWh,"shared fuel once");
        Near(e,x.ServiceAllocation.HeatingElectricityKWh+x.ServiceAllocation.DhwElectricityKWh,"shared electric once");
        double g=backup/.90,ga=backup/24*.06; // synthetic gas efficiency/aux, not normative boiler
        Check(backup<=24*hours,"backup capacity"); Near(fh+fw+backup,q,"heat dispatch"); Near(g,backup+(g-backup),"gas conservation");
        hydrogen[i]=f;gas[i]=g;aux[i]=x.ExternalAuxiliaryKWh!.Value+ga;electricity[i]=e;household[i]=days*7;solar[i]=pv?days*5:0;
        thermalH[i]=h;thermalW[i]=w;
        double demand=household[i]+aux[i],gen=e+solar[i];
        import[i]=Math.Max(0,demand-gen); export[i]=Math.Max(0,gen-demand);
        var bus=H5050OnSiteElectricitySemantics.AllocateMonth(demand,e,solar[i]);
        Near(bus.DirectUseKilowattHours,Math.Min(gen,demand),"direct use");Near(bus.ExportKilowattHours,export[i],"export");Near(gen+import[i],demand+export[i],"bus closure");
        Check(bus.ComponentExportAttributionSourceClosed==(!pv||export[i]==0),"mixed attribution stays open");
        rows.Add(new{year,mod,pv,month=m,h,w,fc,backup,hydrogen=f,gas=g,aux=aux[i],grossChp=e,grossPv=solar[i],gridImport=import[i],gridExport=export[i],runtime=rt});
    }
    var flows=new List<H5050MonthlyEnergyFlow>{new(H5050EnergyUse.SharedHeatingDhwPlant,H5050EnergyCarrier.Hydrogen,V(hydrogen),"synthetic H2"),new(H5050EnergyUse.SharedHeatingDhwPlant,H5050EnergyCarrier.GaseousFossil,V(gas),"synthetic gas"),new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,V(aux),"synthetic separate aux"),new(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,V(household),"synthetic household"),new(H5050EnergyUse.OnSiteGeneration,H5050EnergyCarrier.Electricity,V(electricity),"synthetic CHP",true)};
    if(pv)flows.Add(new(H5050EnergyUse.PhotovoltaicTechnicalGeneration,H5050EnergyCarrier.Electricity,V(solar),"synthetic technical PV",true));
    var scenario=new H5050ScenarioCalculator().Calculate(new(H5050ScenarioKind.RealReferenceClimate,new H5050EnergyCarrierLedger(flows),zero,zero,zero,V(household),192,false,"synthetic only"));
    for(int i=0;i<12;i++){Near(scenario.TechnicalOnSiteElectricityExport[i],export[i],"compiled monthly export");Near(scenario.OnSiteElectricityAllocation!.GrossProduced[i],electricity[i]+solar[i],"gross once");}
    double grossEeb=(hydrogen.Sum()+gas.Sum()+aux.Sum()+household.Sum())/192;
    double netChpEeb=(hydrogen.Sum()+gas.Sum()+Enumerable.Range(0,12).Sum(i=>Math.Max(0,aux[i]+household[i]-electricity[i])))/192;
    Near(scenario.FinalEnergyKilowattHoursPerSquareMetreYear,netChpEeb,"current CHP normative offset");
    double residualElectric=Enumerable.Range(0,12).Sum(i=>Math.Max(0,aux[i]+household[i]-electricity[i]));
    Near(scenario.PrimaryEnergyKilowattHoursPerSquareMetreYear,(hydrogen.Sum()+1.10*gas.Sum()+1.43*residualElectric)/192,"PEB total carrier factors");
    Near(scenario.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear,(1.10*gas.Sum()+.43*residualElectric)/192,"PEB nonrenewable carrier factors");
    Near(scenario.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear,(hydrogen.Sum()+residualElectric)/192,"PEB renewable carrier factors");
    Near(scenario.CarbonDioxideEquivalentKilogramsPerSquareMetreYear,(.201*gas.Sum()+.074*residualElectric)/192,"CO2 carrier factors");
    cases.Add(new{year,mod,pv,grossEeb,netChpEeb,gridImport=import.Sum(),gridExport=export.Sum(),hydrogen=hydrogen.Sum(),gas=gas.Sum(),aux=aux.Sum(),chp=electricity.Sum(),pvGeneration=solar.Sum()});
}
Check(!H5056ChpSourceSemantics.ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset.EfhHydrogenFuelCell),"T58 production held");
File.WriteAllText(args[0],JsonSerializer.Serialize(new{checks,rows,cases,statutoryAdmission=false},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"PASS {checks} assertions, {rows.Count} monthly synthetic scenarios; T58 HOLD");
