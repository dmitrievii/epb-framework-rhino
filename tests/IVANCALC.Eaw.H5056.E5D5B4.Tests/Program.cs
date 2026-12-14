using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using D=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056GeneratorBoundaryDiagnostic;

// Inputs are frozen computed receipts. Published values are compared independently in Python.
if(args.Length!=3)throw new ArgumentException("usage: service-trace gas-trace output-json");
using var service=JsonDocument.Parse(File.ReadAllText(args[0]));
using var gas=JsonDocument.Parse(File.ReadAllText(args[1]));
var checks=0; var district=new List<object>();var boiler=new List<object>();
void Check(bool b,string name){checks++;if(!b)throw new InvalidOperationException(name);}
void Near(double a,double b,string name)=>Check(double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<1e-8*Math.Max(1,Math.Abs(a)),name);
static double N(JsonElement x,string key)=>x.GetProperty(key).GetDouble();
static string S(JsonElement x,string key)=>x.GetProperty(key).GetString()!;
foreach(var row in service.RootElement.EnumerateArray().Where(x=>N(x,"table") is 43 or 44 && S(x,"semanticCase")!="MAX_REFERENCE"))
{
    var id=S(row,"id");var data=row.GetProperty("data");var pre=data.GetProperty("preBalance");var bf=N(pre,"referenceFloorAreaSquareMetres");var bgf=N(pre,"grossFloorAreaSquareMetres");
    var months=data.GetProperty("months").EnumerateArray().ToArray();var jan=months[0];
    var ph=H5056NormativeEquationKernel.Eq76DefaultHeatingBoilerNominalPowerKilowatts(N(jan,"transmissionConductance"),N(jan,"ventilationConductance"),20,N(jan.GetProperty("circuit"),"normalOutdoorTemperatureCelsius"));
    var ptw=H5056NormativeEquationKernel.Eq44DhwNominalPowerWithoutStorage(bf,9);
    var powers=new Dictionary<string,double>{{"Eq44_DHW",ptw},{"Eq76_heating_January",ph},{"Eq103_combined_sum",ph+ptw},{"max_heating_DHW",Math.Max(ph,ptw)},{"BGF_instead_of_BF_negative_control",H5056NormativeEquationKernel.Eq44DhwNominalPowerWithoutStorage(bgf,9)}};
    Check(months.Length==12,"district 12 months");
    foreach(var m in months){var b=m.GetProperty("balance");var p=m.GetProperty("period");var generation=m.GetProperty("generation");var q=N(b,"usefulDhw");
        var usage=q/(bgf*9/1000);Near(usage,Math.Round(usage),"usage days integer");
        var input=new D.DistrictDhwMonth(bf,N(p,"calendarDays"),Math.Round(usage),q,N(m,"dhwEmission"),N(m,"dhwDistribution"),N(m,"dhwStorage"),N(m,"heatingComponent"),N(m,"auxHeating"));
        Near(ptw,N(generation,"dhwNominalPowerPerSystemKilowatts"),"Eq44 existing power");
        foreach(var (mode,power) in powers){var r=D.DistrictDhw(input,power);
            Check(!r.Admitted,"nonposting");Near(r.AuxiliaryHeatCreditKWh,.5*(r.CirculationAuxKWh+r.ExchangerAuxKWh),"credit once");Near(r.GenerationLossKWh,.02*r.RequiredDhwKWh,"secondary loss");
            if(mode=="Eq44_DHW"){Near(r.HebKWh,N(m,"heb"),"district baseline");Near(r.ExchangerAuxKWh,N(m,"dhwExchangerAux"),"exchanger baseline");Near(r.CirculationAuxKWh,N(m,"dhwDistributionAux"),"circulation baseline");}
            district.Add(new{id,month=N(p,"monthNumber"),mode,input,receipt=r,baseline=N(m,"heb"),heatingDesignPowerKW=ph,dhwPowerKW=ptw});
        }
    }
}
foreach(var row in gas.RootElement.EnumerateArray()){
    var id=S(row,"id");var data=row.GetProperty("data");int units=(int)N(data,"systemUnitCount");var months=data.GetProperty("months").EnumerateArray().ToArray();Check(months.Length==12,"gas 12 months");
    foreach(var m in months){var g=m.GetProperty("generation");var nominal=N(g,"nominalPowerPerSystemKilowatts");var eff=H5056NormativeEquationKernel.Eq325To327BoilerDefaults(nominal,89,1,84,1,1.8,0);var loss=N(g,"combinedGenerationLossBeforeAllocationKilowattHours");
        var input=new D.BoilerMonth(units,nominal,N(g,"requiredHeatingKilowattHours"),N(g,"requiredDhwKilowattHours"),N(g,"availableHours"),N(g,"meanHeatingCircuitTemperatureCelsius"),N(g,"generatorRoomTemperatureCelsius"),eff.Eta100,eff.Eta30,eff.QbbPb,H5056NormativeDefaults.HigherToLowerHeatingValueFactor(H5056EnergyCarrier.NaturalGas),N(g,"combinedCyclingLossKilowattHours"),N(m,"heb")-loss);
        var original=N(g,"dhwTemperatureBasisCelsius");var runtime=N(g,"runtimeHours");
        foreach(var (mode,temp,hours,cycle) in new[]{("inherited_Eq48_analogy",original,input.AvailableHours,true),("40C_sensitivity",40d,input.AvailableHours,true),("55C_storage_analogy",55d,input.AvailableHours,true),("60C_storage_analogy",60d,input.AvailableHours,true),("runtime_only_no_standby",original,runtime,true),("no_cycling_negative_control",original,input.AvailableHours,false)}){
            var r=D.Boiler(input,temp,hours,cycle); Check(!r.Admitted,"boiler nonposting");Near(r.HeatingLossKWh+r.DhwLossKWh,r.PrincipalLossKWh+r.CyclingKWh,"allocation identity");
            if(mode=="inherited_Eq48_analogy"){Near(r.HebKWh,N(m,"heb"),"gas baseline");Near(r.BoilerTemperatureC,N(g,"combinedBoilerMeanTemperatureCelsius"),"Eq114 baseline");Near(r.RuntimeHours,runtime,"Eq107 baseline");Near(r.StandbyHours,N(g,"standbyHours"),"Eq109 baseline");}
            boiler.Add(new{id,month=N(m,"month"),mode,input,receipt=r,baseline=N(m,"heb"),zeroGenerationLowerBound=input.FixedNonGenerationHebKWh});
        }
    }
}
// Verify declared equipment only. No Table 68 half-load coefficients are invented.
var periods=new[]{H5056HeatPumpConstructionPeriod.From2005To2016,H5056HeatPumpConstructionPeriod.From2017To2022,H5056HeatPumpConstructionPeriod.From2023To2024,H5056HeatPumpConstructionPeriod.From2025};
var hp=new[]{(H5056HeatingDhwPreset.EfhGroundwaterHeatPump,45,12d,0d),(H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,47,8d,8d)}.Select(x=>new {preset=x.Item1.ToString(),table=x.Item2,heatPumpKW=x.Item3,backupBoilerKW=x.Item4,bivalenceC=-2,constructionYearFrom=2005,family=H5056HeatPumpTable41.FamilyForPreset(x.Item1).ToString(),quality=periods.Select(p=>new{period=p.ToString(),factor=H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(H5056HeatPumpTable41.FamilyForPreset(x.Item1),p)}).ToArray(),productionAllowed=H5056HeatPumpSourceSemantics.ProductionExecutionAllowedForPreset(x.Item1),openFindings=H5056HeatPumpSourceSemantics.OpenFindingIdsForPreset(x.Item1),admitted=false}).ToArray();
var full=H5056ChpSourceSemantics.Table68FuelCellFullLoad(1.2);Near(full.OverallEfficiency,full.ElectricalEfficiency+full.ThermalEfficiency,"CHP full-load identity");
Check(!H5056ChpSourceSemantics.ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset.EfhHydrogenFuelCell),"CHP source gate");
Check(!H5056HeatPumpSourceSemantics.ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler),"HP source gate");
Check(district.Count==240&&boiler.Count==576,"coverage");
try{D.DistrictDhw(new D.DistrictDhwMonth(1,31,31,1,0,0,0,0,0),0);throw new Exception("zero rating admitted");}catch(ArgumentException){checks++;}
File.WriteAllText(args[2],JsonSerializer.Serialize(new{checks,district,boiler,hp,chp=new{table=58,fuelCellKW=1.2,backupGasBoilerKW=24,fullLoad=full,modulating=true,halfLoad=null as double?,admitted=false,openFindings=H5056ChpSourceSemantics.OpenFindingIdsForPreset(H5056HeatingDhwPreset.EfhHydrogenFuelCell)}},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"E5D5B4: {checks} compiled assertions PASS, {district.Count} district and {boiler.Count} boiler receipts");
