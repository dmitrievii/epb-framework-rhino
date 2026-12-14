using System.Text.Json;
using D=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056AnnexDSeasonalDiagnostic;
using G=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056GeneratorBoundaryDiagnostic;
if(args.Length!=1)throw new ArgumentException("evidence root required");
var checks=0;
void Check(bool b,string name){checks++;if(!b)throw new InvalidOperationException(name);}
void Near(double a,double b,string name)=>Check(double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<1e-8*Math.Max(1,Math.Abs(b)),name);
void Reject(Action a){try{a();}catch(ArgumentException){checks++;return;}throw new Exception("invalid input accepted");}
var modes=new[]{"default","b5-local-heating","b5-local-dhw","b5-local-both","b4-hp-double-both","calendar-fw-both-pipes-full-fraction"};
var opt=new JsonSerializerOptions{PropertyNameCaseInsensitive=true};
T Read<T>(JsonElement e)=>e.Deserialize<T>(opt)!;
foreach(var mode in modes){
 using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0],"final-"+mode,"b5-boundary-trace.json")));
 var rows=doc.RootElement.EnumerateArray().ToArray();Check(rows.Length==10,"boundary branches");
 foreach(var row in rows){var table=row.GetProperty("table").GetInt32();var data=row.GetProperty("data");
  if(table is 29 or 35){var r=Read<D.MeanUnitReceipt>(data);Near(r.DwellingCount,36,"dwelling count");Check(r.EquipmentCount==36&&!r.Admitted,"equipment count; guard");Near(r.UnitBgf*r.DwellingCount,r.WholeBgf,"BGF extent");Near(r.UnitBf*r.DwellingCount,r.WholeBf,"BF extent");Near(r.HeatingDistributionLength,7.5+.048*r.UnitBf,"Table26 distribution");Near(r.HeatingRiserLength,.10*r.UnitBf,"Table26 riser");Near(r.HeatingBranchLength,.70*r.UnitBf,"Table26 branch");Near(r.DhwDistributionLength,7+.013*r.UnitBf,"Table7 distribution");Near(r.DhwRiserLength,.05*r.UnitBf,"Table7 riser");Near(r.DhwBranchLength,.2*r.UnitBf,"Table7 branch");}
  else if(table is 43 or 44){var d=Read<D.DesignReceipt>(data.GetProperty("design"));Near(d.GrossHygienicVentilationWK,.34*d.EffectiveVolumeM3*d.HygienicRatePerHour,"gross hygienic LV");Near(d.GrossHygienicPowerKW,(d.TransmissionWK+d.GrossHygienicVentilationWK)*(d.IndoorC-d.DesignOutdoorC)/1000,"Eq76 gross");Check(!d.Admitted,"design guard");var months=data.GetProperty("months").EnumerateArray().ToArray();Check(months.Length==12,"district coverage");foreach(var month in months){var x=Read<G.DistrictDhwMonth>(month.GetProperty("input"));foreach(var rec in month.GetProperty("receipts").EnumerateObject()){var r=Read<G.DistrictDhwReceipt>(rec.Value);Check(!r.Admitted,"district guard");Near(r.ExchangerRuntimeHours,2.5*x.UsefulDhwKWh/r.ExchangerPowerKW,"Eq230 total runtime");Near(r.ExchangerAuxKWh,.005*(44+.076*x.ReferenceAreaM2)*r.ExchangerRuntimeHours,"Eq229");Near(r.AuxiliaryHeatCreditKWh,.5*(r.CirculationAuxKWh+r.ExchangerAuxKWh),"credit once");if(rec.Name=="Eq44_DHW")Near(r.HebKWh,month.GetProperty("baseline").GetDouble(),"inherited baseline");}}}
  else if(table==46){var months=data.GetProperty("months").EnumerateArray().ToArray();Check(months.Length==12,"HP coverage");foreach(var month in months){var r=Read<D.SeasonalReceipt>(month.GetProperty("receipt"));Near(r.HeatingClosureKWh,0,"HP heating closure");Near(r.DhwClosureKWh,0,"DHW closure");Near(r.HebClosureKWh,0,"HEB closure");Check(!r.Admitted,"HP guard");if(r.HeatingDays==0){Near(r.RequiredHeatingKWh,0,"inactive heating");Near(r.ElectricityHeatingKWh,0,"inactive compressor");Near(r.EnvironmentHeatingKWh,0,"inactive environmental heat");}}}
  else throw new Exception("unexpected table");
 }
}
// Distinguish equipment multiplicity from actual or virtual mean-unit count.
var v=D.MeanUnit(2944.5858,2355.66864,2944.5858/125,36);Near(v.UnitBgf,125,"virtual unit area");Check(v.EquipmentCount==36&&v.DwellingCount!=36,"independent counts");
Reject(()=>D.MeanUnit(100,80,0,36));Reject(()=>D.MeanUnit(100,120,1,1));Reject(()=>D.Design(1,2,0,1,20,-13));Reject(()=>D.Design(1,2,1,1,20,20));Reject(()=>D.Seasonal(1,1,0,1,1,0,0,0,32,2));
Console.WriteLine($"E5D5B5: {checks} compiled assertions PASS");
