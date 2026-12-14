using System.Text.Json;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using D=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ChpCombinedDiagnostic;
// Diagnostic tests of original H5056 Eq. 309/310, 330–333 and H5050 Eq. 78/81.
// All synthetic heat, fuel and electricity inputs are independent of validation targets.
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
void Near(double a,double b,string name)=>Check(Math.Abs(a-b)<1e-8*Math.Max(1,Math.Abs(b)),name+": "+a+" != "+b);
MonthlyValues<EnergyKWh> V(IEnumerable<double> x)=>new(x);
var zero=MonthlyValues<EnergyKWh>.Zero;
const double G=.364, P=1.2, ratio=G/(1-G);
var full=D.Table68(D.Technology.FuelCell,false,P);
Near(full.Full.ElectricalEfficiency/full.Full.ThermalEfficiency,ratio,"Eq330/332 ratio");
Check(full.Half is null,"no normative half-load default");
var rows=new List<object>();
foreach(int days in new[]{28,29,30,31})foreach(double etaHalf in new[]{.60,.70,.80,.90})foreach(double f in new[]{0,.25,.499999,.5,.500001,.60,2.0/3,.75,.90,1.0}){
    // Synthetic total half-load efficiencies only; fixed Table 68 G determines both component ratios.
    var equipment=full with {Modulating=true,Half=new H5056ChpEfficiencyPoint(etaHalf,etaHalf*G,etaHalf*(1-G)),Evidence="synthetic efficiency; not T58"};
    int year=days==29?2024:2025,month=days<30?2:days==30?4:1;double cap=P*(24d*days),q=cap*f;
    var x=D.Calculate(new("synthetic",year,month,q,0,days,days,45,55,20,1.18,0,false,"Hydrogen"),equipment);
    Check(x.LiteralElectricRawKWh.HasValue,$"{days} {etaHalf} {f}: {x.Finding}");
    double raw=f<.5?q*ratio:cap*(3*f-2)*ratio;
    Near(x.LiteralElectricRawKWh!.Value,raw,"printed Eq309/310");Near(x.LiteralElectricNonnegativeKWh!.Value,Math.Max(0,raw),"nonnegative diagnostic");
    Near(x.PhysicalElectricityKWh!.Value,q*ratio,"physical endpoint ratio");Check(x.PhysicalElectricityKWh<=cap*ratio+1e-9,"nameplate bound");
    Check(!x.StatutoryAdmitted,"no admission");rows.Add(new{days,etaHalf,f,raw,literal=x.LiteralElectricNonnegativeKWh,physical=x.PhysicalElectricityKWh});
}
var reporting=new List<object>();
foreach(var kind in new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate})foreach(double chp in new[]{0d,10,35,100}){
    // Heat and household service ledger is frozen; CHP is a separate co-product.
    var gas=V(Enumerable.Repeat(50d,12));var hh=V(Enumerable.Repeat(30d,12));var aux=V(Enumerable.Repeat(5d,12));var gen=V(Enumerable.Repeat(chp,12));
    var flows=new List<H5050MonthlyEnergyFlow>{new(H5050EnergyUse.SharedHeatingDhwPlant,H5050EnergyCarrier.GaseousFossil,gas,"synthetic gas"),new(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,hh,"synthetic household"),new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,aux,"synthetic auxiliary"),new(H5050EnergyUse.OnSiteGeneration,H5050EnergyCarrier.Electricity,gen,"synthetic CHP",true)};
    var r=new H5050ScenarioCalculator().Calculate(new(kind,new H5050EnergyCarrierLedger(flows),zero,zero,zero,hh,192,false,"synthetic gross/net discriminator"));
    double gross=12*85d/192, expectedCurrent=12*(50+Math.Max(0,35-chp))/192,export=12*Math.Max(0,chp-35);
    Near(r.FinalEnergyKilowattHoursPerSquareMetreYear,expectedCurrent,"existing CHP netting behavior");
    Near(Enumerable.Range(0,12).Sum(i=>r.TechnicalOnSiteElectricityExport[i]),export,"§16 technical surplus");
    Near(gross-r.FinalEnergyKilowattHoursPerSquareMetreYear,12*Math.Min(chp,35)/192,"gross Eq78/81 vs existing output at fixed HEB");
    reporting.Add(new{kind=kind.ToString(),chp,grossEq78or81=gross,currentEeb=r.FinalEnergyKilowattHoursPerSquareMetreYear,export});
}
File.WriteAllText(args[0],JsonSerializer.Serialize(new{checks,rows,reporting,statutoryAdmission=false},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"PASS {checks} assertions; {rows.Count} monthly source algebra states; {reporting.Count} reporting discriminators; HOLD");
