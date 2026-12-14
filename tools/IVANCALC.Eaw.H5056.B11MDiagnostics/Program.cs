using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
if(args.Length!=2)throw new ArgumentException("Usage: B11M <B11L evidence> <output>");
var prior=args[0];var output=args[1];Directory.CreateDirectory(output);
var json=new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
using var mixed=JsonDocument.Parse(File.ReadAllText(Path.Combine(prior,"freq-0/service-balance-trace.json")));
using var site=JsonDocument.Parse(File.ReadAllText(Path.Combine(prior,"freq-1/service-balance-trace.json")));
using var dispatch=new StreamWriter(Path.Combine(output,"B11M_DISPATCH.jsonl"));using var boiler=new StreamWriter(Path.Combine(output,"B11M_BOILER.jsonl"));using var rejected=new StreamWriter(Path.Combine(output,"B11M_REJECTED.jsonl"));using var rejectedDispatch=new StreamWriter(Path.Combine(output,"B11M_DISPATCH_REJECTED.jsonl"));
int checks=0,dispatchMonths=0,boilerMonths=0,annualCases=0,rejections=0,baselineChecks=0,boilerCases=0,dispatchRejected=0;double maxError=0;
void Check(double a,double b,bool baseline=false){var e=Math.Abs(a-b);if(!double.IsFinite(e)||e>1e-7)throw new InvalidOperationException($"B11M mismatch {a:R} {b:R}");checks++;maxError=Math.Max(maxError,e);if(baseline)baselineChecks++;}
foreach(var t in mixed.RootElement.EnumerateArray()){
    var id=t.GetProperty("id").GetString()!;var p=t.GetProperty("data");var s=site.RootElement.EnumerateArray().Single(x=>x.GetProperty("id").GetString()==id).GetProperty("data");
    var cl=id.EndsWith("REAL_REFERENCE")?"reference":"site";var z=p.GetProperty("zone");var zs=s.GetProperty("zone");
    if(p.GetProperty("statutoryAdmission").GetBoolean()||s.GetProperty("statutoryAdmission").GetBoolean())throw new InvalidOperationException("B11M: admitted state not permitted");
    var states=z.GetProperty("finalBalance").GetProperty("serviceBalanceMonths").EnumerateArray().ToArray();var statesS=zs.GetProperty("finalBalance").GetProperty("serviceBalanceMonths").EnumerateArray().ToArray();
    var dist=z.GetProperty("heatingDistribution").GetProperty("months").EnumerateArray().ToArray();var aux=z.GetProperty("auxiliaryEnergy").GetProperty("months").EnumerateArray().ToArray();
    var freq=F(p);var freqS=F(s);var eq=new H5056BivalentDispatchEquipment(8,8,null,-2,D(z.GetProperty("heatingStorage"),"volumeLitres"),D(z.GetProperty("dhwLosses"),"storageVolumePerSystemLitres"),D(z.GetProperty("dhwLosses"),"totalReferenceFloorAreaSquareMetres"),20,D(z.GetProperty("dhwLosses"),"storageMeanTemperatureCelsius"),D(aux[0],"dhwChargingPowerKilowatts"));
    Check(eq.HeatingBufferLitres,200);Check(eq.DhwStorageLitres,384);Check(eq.ReferenceFloorArea,153.6);Check(eq.DhwSinkCelsius,45);
    for(int i=0;i<12;i++){foreach(var k in new[]{"requiredHeating","requiredDhw","heatingDays"})Check(D(states[i],k),D(statesS[i],k));if(cl=="site"&&(!freq[i].Daily.SequenceEqual(freqS[i].Daily)||!freq[i].Hourly.SequenceEqual(freqS[i].Hourly)))throw new InvalidOperationException("B11M: SK frequency mismatch");}
    var domains=cl=="reference"?new[]{("mixed","mixed"),("site","mixed"),("mixed","site"),("site","site")}:new[]{("site","site")};
    foreach(var (hc,wc) in domains)foreach(var weight in Enum.GetValues<HeatWeight>())foreach(var owner in Enum.GetValues<H5056BivalenceClassOwner>())foreach(var wp in Enum.GetValues<H5056DhwDispatchPolicy>()){
        annualCases++;var key=new {climate=cl,heatingClimate=hc,dhwClimate=wc,weight=weight.ToString(),owner=owner.ToString(),dhwPolicy=wp.ToString()};
        var mm=new List<DispatchResult>();var pending=new List<string>();const double f0=.30;
        try{
        for(int i=0;i<12;i++){
            var qh=D(states[i],"requiredHeating");var qw=D(states[i],"requiredDhw");var days=D(states[i],"heatingDays");var flow=dist[i].GetProperty("flowTemperatureCelsius").ValueKind==JsonValueKind.Null?40:D(dist[i],"flowTemperatureCelsius");
            var r=ServiceDomainDispatch.Calculate(i+1,(hc=="site"?freqS:freq)[i],(wc=="site"?freqS:freq)[i],days,qh,qw,flow,D(dist[i],"meanHeatingCircuitTemperatureCelsius"),eq,f0,weight,owner,wp);mm.Add(r);var c=r.Month.Cells;
            var hh=c.Sum(x=>x.HpHeating);var hw=c.Sum(x=>x.HpDhw);var bh=c.Sum(x=>x.BoilerHeating);var bw=c.Sum(x=>x.BoilerDhw);var eh=c.Sum(x=>x.ElectricityHeating);var ew=c.Sum(x=>x.ElectricityDhw);
            Check(hh+bh,qh);Check(hw+bw,qw);foreach(var x in c){Check(x.HpHeating+x.BoilerHeating,x.HeatingRequired);Check(x.HpDhw+x.BoilerDhw,x.DhwRequired);if(x.HpHeatingRuntime+x.HpDhwRuntime>x.Hours+1e-8||x.BoilerRuntime>x.Hours+1e-8)throw new InvalidOperationException("B11M: invalid runtime");checks++;}
            if(hc==wc&&weight==HeatWeight.RoundedClassNormalized&&owner==H5056BivalenceClassOwner.HeatPump&&wp==H5056DhwDispatchPolicy.HeatPumpOnly){var baseline=(hc=="site"?zs:z).GetProperty("bivalentJointCells").EnumerateArray().Where(x=>x.GetProperty("month").GetInt32()==i+1).ToArray();foreach(var (actual,prop) in new[]{(hh,"heatingHeat"),(hw,"dhwHeat"),(eh,"heatingElectricity"),(ew,"dhwElectricity"),(c.Sum(x=>x.HpHeatingRuntime),"heatingRuntime"),(c.Sum(x=>x.HpDhwRuntime),"dhwRuntime")})Check(actual,baseline.Sum(x=>D(x,prop)),true);}
            pending.Add(JsonSerializer.Serialize(new{key,month=i+1,requiredH=qh,requiredW=qw,heatingDays=days,flow,f0,meanH=r.Month.MeanHeatingTemperature,commonCalendar=r.CommonCalendar,pairedSyntheticCounterfactual=!r.CommonCalendar,weights=r.Weights,hpHeating=hh,hpDhw=hw,boilerHeating=bh,boilerDhw=bw,electricityH=eh,electricityW=ew,hpHeatingRuntime=c.Sum(x=>x.HpHeatingRuntime),hpDhwRuntime=c.Sum(x=>x.HpDhwRuntime),boilerRuntime=c.Sum(x=>x.BoilerRuntime),coldHours=c.Where(x=>x.BoilerEligible).Sum(x=>x.Hours),calendarHours=c.Sum(x=>x.Hours),peakHpDuty=r.MaxHpDuty,peakBoilerDuty=r.MaxBoilerDuty,peakPlantDuty=r.MaxPlantDuty,minimumModulation=c.Where(x=>x.HpHeating+x.HpDhw>0).Select(x=>x.Modulation).DefaultIfEmpty(1).Min(),maximumModulation=c.Where(x=>x.HpHeating+x.HpDhw>0).Select(x=>x.Modulation).DefaultIfEmpty(1).Max(),sourceClosed=false},json));
        }
        }catch(InvalidOperationException ex) when(ex.Message.StartsWith("B11M: nonpositive temperature lift",StringComparison.Ordinal)){rejectedDispatch.WriteLine(JsonSerializer.Serialize(new{key,reason=ex.Message},json));dispatchRejected++;continue;}
        foreach(var line in pending){dispatch.WriteLine(line);dispatchMonths++;}
        // Do not infer joint boiler readiness from two different climate series.
        if(mm.Any(x=>!x.CommonCalendar))continue;
        foreach(var policy in new[]{H5056BoilerReadinessPolicy.PlantCalendar,H5056BoilerReadinessPolicy.DeliveredActiveMonthServiceCycling,H5056BoilerReadinessPolicy.DeliveredColdClassesServiceCycling}){
            boilerCases++;IReadOnlyList<H5056DispatchBoilerReceipt> b;try{b=H5056BivalentServiceDispatchDiagnostic.Boiler(mm.Select(x=>x.Month).ToArray(),eq,policy,false,false);}catch(InvalidOperationException ex){rejected.WriteLine(JsonSerializer.Serialize(new{key,policy=policy.ToString(),reason=ex.Message},json));rejections++;continue;}
            for(int i=0;i<12;i++){var r=b[i];var c=mm[i].Month.Cells;var h=c.Sum(x=>x.BoilerHeating);var w=c.Sum(x=>x.BoilerDhw);Check(h+w+r.StandbyLoss+r.OperatingLoss+r.CombinedCycling,r.WoodHeating+r.WoodDhw);Check(r.RuntimeHours+r.StandbyHours,r.AvailableHours);Check(r.HeatingLoss+r.DhwLoss,r.StandbyLoss+r.OperatingLoss+r.CombinedCycling);
                var ah=D(aux[i],"heatingTotalAuxiliaryKilowattHours");var aw=D(aux[i],"dhwTotalAuxiliaryKilowattHours");boiler.WriteLine(JsonSerializer.Serialize(new{key,policy=policy.ToString(),month=i+1,boiler=r,heatingAuxFrozen=ah,dhwAuxFrozen=aw,heb=c.Sum(x=>x.ElectricityHeating+x.ElectricityDhw)+r.WoodHeating+r.WoodDhw+ah+aw,sourceClosed=false},json));boilerMonths++;}
        }
    }
}
Console.WriteLine(JsonSerializer.Serialize(new{annualCases,dispatchRejected,dispatchMonths,boilerCases,rejections,boilerMonths,checks,baselineChecks,maxError,statutoryAdmission="HOLD"},json));
static double D(JsonElement x,string k)=>x.GetProperty(k).GetDouble();
static ClimateMonth[] F(JsonElement p)=>p.GetProperty("b11lFrequency").GetProperty("months").EnumerateArray().Select(x=>new ClimateMonth(x.GetProperty("daily").EnumerateArray().Select(t=>t.GetDouble()).ToArray(),x.GetProperty("hourly").EnumerateArray().Select(t=>t.GetDouble()).ToArray())).ToArray();
