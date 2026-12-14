using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

// Diagnostic-only replay of live B11G receipts. No oracle is loaded here.
// A separate verifier reads the published H5050 service indicators after calculation.
if(args.Length!=3) throw new ArgumentException("Usage: B11HDiagnostics <hp-buffer trace> <boiler-buffer trace> <output JSON>");
var output=new List<object>();
foreach(var (file,mode) in new[]{(args[0],"hp-buffer"),(args[1],"boiler-buffer")})
{
    using var doc=JsonDocument.Parse(File.ReadAllText(file));
    foreach(var trace in doc.RootElement.EnumerateArray())
    {
        var id=trace.GetProperty("id").GetString(); var p=trace.GetProperty("data"); var z=p.GetProperty("zone");
        if(p.GetProperty("statutoryAdmission").GetBoolean()||z.GetProperty("completeHeatingEnergyDemandCalculated").GetBoolean()||z.GetProperty("validationCaseNumericallyAccepted").GetBoolean()||p.GetProperty("mode").GetString()!=mode||z.GetProperty("preset").GetInt32()!=(int)H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler) throw new InvalidOperationException("B11H requires isolated T48 validation-only receipt.");
        var states=z.GetProperty("finalBalance").GetProperty("serviceBalanceMonths").EnumerateArray().ToArray();
        var distribution=z.GetProperty("heatingDistribution").GetProperty("months").EnumerateArray().ToArray();
        var aux=z.GetProperty("auxiliaryEnergy").GetProperty("months").EnumerateArray().ToArray();
        var cells=z.GetProperty("bivalentJointCells").EnumerateArray().GroupBy(c=>c.GetProperty("month").GetInt32()).ToDictionary(g=>g.Key,g=>g.ToArray());
        var buffer=D(z.GetProperty("heatingStorage"),"volumeLitres"); var area=D(p,"area"); var bf=D(z.GetProperty("dhwLosses"),"totalReferenceFloorAreaSquareMetres");
        const double nominal=8, indoor=20, dhwSink=45, f0=.30, bivalence=-2;
        if(buffer!=200||Math.Abs(bf-153.6)>1e-8||area!=192||D(z.GetProperty("dhwLosses"),"storageMeanTemperatureCelsius")!=dhwSink) throw new InvalidOperationException("B11H requires original dual-storage equipment.");
        foreach(var owner in Enum.GetValues<H5056BivalenceClassOwner>())
        {
            var inputs=new List<H5056BivalentBoilerMonthInput>(); var hpMonths=new List<H5056BivalentJointCell[]>();
            for(int i=0;i<12;i++)
            {
                var s=states[i];var dist=distribution[i];var h=D(s,"requiredHeating");var tw=D(s,"requiredDhw");var days=D(s,"heatingDays");
                var calendar=cells[i+1].ToDictionary(c=>(c.GetProperty("dailyClass").GetInt32(),c.GetProperty("hourlyClass").GetInt32()),c=>c.GetProperty("calendarHours").GetInt32());
                var total=calendar.Values.Sum();var daily=calendar.GroupBy(c=>c.Key.Item1).ToDictionary(g=>g.Key,g=>g.Sum(c=>c.Value)*days/total);
                var hourly=calendar.GroupBy(c=>c.Key.Item2).ToDictionary(g=>g.Key,g=>(double)g.Sum(c=>c.Value));
                var sink=dist.GetProperty("flowTemperatureCelsius").ValueKind==JsonValueKind.Null?40:D(dist,"flowTemperatureCelsius");
                var hp=H5056BivalentJointDiagnostic.CalculateWithBoundary(i+1,calendar,daily,hourly,h,tw,sink,dhwSink,indoor,f0,nominal,buffer,bivalence,days,24,owner).ToArray();
                var coldHours=days==0?0:calendar.Where(c=>c.Key.Item1<bivalence||c.Key.Item1==bivalence&&owner==H5056BivalenceClassOwner.AdditionalGenerator).Sum(c=>c.Value);
                var backup=Math.Max(0,h-hp.Sum(c=>c.HeatingHeat));
                inputs.Add(new(i+1,total,days*24,coldHours,h,tw,backup,D(dist,"meanHeatingCircuitTemperatureCelsius")));hpMonths.Add(hp);
            }
            foreach(var ownership in Enum.GetValues<H5056BivalentBoilerOwnershipHypothesis>())
            {
                // The separate-boiler hypotheses are evaluated both without a buffer connection and with the stated 200 L connection.
                foreach(var connected in ownership is H5056BivalentBoilerOwnershipHypothesis.HeatingSeasonOnly or H5056BivalentBoilerOwnershipHypothesis.AlternativeClassOnly?new[]{0d,buffer}:new[]{0d})
                {
                    var receipts=H5056BivalentBoilerOwnershipDiagnostic.Calculate(inputs,ownership,nominal,bf,indoor,dhwSink,connected);
                    for(int i=0;i<12;i++)
                    {
                        var hp=hpMonths[i]; var b=receipts[i];var a=aux[i];var m=inputs[i];
                        var hRuntime=hp.Sum(c=>c.HeatingRuntime);var wRuntime=hp.Sum(c=>c.DhwRuntime);
                        var heatChargeHours=hRuntime+b.RuntimeHours;var hydronicPower=D(a,"heatingPumpPowerKilowatts");var chargePower=H5056NormativeEquationKernel.Eq245HeatingStoragePumpAuxiliary(bf,1);
                        var legacyH=D(a,"heatingTotalAuxiliaryKilowattHours");var legacyW=D(a,"dhwTotalAuxiliaryKilowattHours");
                        var legacyHyd=D(a,"heatingHydronicDistributionAuxiliaryKilowattHours");var legacyStore=D(a,"heatingStorageAuxiliaryKilowattHours");
                        var legacyDhwCharge=D(a,"dhwStorageAuxiliaryKilowattHours");var legacyHydHours=D(a,"heatingRuntimeHours");var legacyDhwChargeHours=legacyDhwCharge/chargePower;
                        if(heatChargeHours>m.HeatingHours+1e-8||wRuntime>m.CalendarHours+1e-8)throw new InvalidOperationException("B11H pump resource overrun.");
                        var eh=hp.Sum(c=>c.HeatingElectricity);var ew=hp.Sum(c=>c.DhwElectricity);
                        foreach(var pumpPolicy in new[]{"LegacyEquivalentRuntime","ActualGeneratorRuntime","HeatingSeasonHydronicActualCharging","DesignHydronicActualCharging","DeclaredNominalEquivalentRuntime","DeclaredDhwRatingEq228"})
                        {
                            var hydHours=pumpPolicy switch{"ActualGeneratorRuntime"=>heatChargeHours,"HeatingSeasonHydronicActualCharging"=>m.HeatingHours,"DeclaredNominalEquivalentRuntime"=>m.RequiredHeatingHeat/nominal,_=>legacyHydHours};
                            var storeHours=pumpPolicy switch{"LegacyEquivalentRuntime" or "DeclaredDhwRatingEq228"=>legacyStore/chargePower,"DeclaredNominalEquivalentRuntime"=>m.RequiredHeatingHeat/nominal,_=>heatChargeHours};
                            var dhwHours=pumpPolicy switch{"LegacyEquivalentRuntime"=>legacyDhwChargeHours,"DeclaredNominalEquivalentRuntime"=>D(states[i],"usefulDhw")/nominal,"DeclaredDhwRatingEq228"=>H5056NormativeEquationKernel.Eq228Or230DhwDailyChargingRuntime(D(states[i],"usefulDhw"),m.CalendarHours/24,nominal)*m.CalendarHours/24,_=>wRuntime};
                            var ah=legacyH-legacyHyd-legacyStore+H5056NormativeEquationKernel.Eq243HydronicHeatingPumpAuxiliary(hydronicPower,hydHours)+H5056NormativeEquationKernel.Eq245HeatingStoragePumpAuxiliary(bf,storeHours);
                            var aw=legacyW-legacyDhwCharge+chargePower*dhwHours;
                            output.Add(new{mode,id,owner=owner.ToString(),ownership=ownership.ToString(),connectedBufferLitres=connected,pumpPolicy,month=i+1,area,bf,m.CalendarHours,m.HeatingHours,m.AlternativeClassHours,m.RequiredHeatingHeat,m.RequiredDhwHeat,m.BoilerUsefulHeatingHeat,m.MeanHeatingCircuitTemperature,hpHeating=hp.Sum(c=>c.HeatingHeat),hpDhw=hp.Sum(c=>c.DhwHeat),hpElectricHeating=eh,hpElectricDhw=ew,hpHeatingRuntime=hRuntime,hpDhwRuntime=wRuntime,peakDuty=hp.Max(c=>c.LoadFactor),boiler=b,hydronicPower,chargePower,legacyHydHours,legacyStoreHours=legacyStore/chargePower,legacyDhwChargeHours,legacyHeatingAux=legacyH,legacyDhwAux=legacyW,hydHours,storeHours,dhwHours,heatingAux=ah,dhwAux=aw,heb=eh+ew+b.WoodHeating+b.WoodDhw+ah+aw,sourceClosed=false});
                        }
                    }
                }
            }
        }
    }
}
File.WriteAllText(args[2],JsonSerializer.Serialize(output,new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),WriteIndented=true}));
Console.WriteLine($"B11H diagnostic: {output.Count} monthly counterfactual receipts; no statutory admission.");
static double D(JsonElement e,string k)=>e.GetProperty(k).GetDouble();
