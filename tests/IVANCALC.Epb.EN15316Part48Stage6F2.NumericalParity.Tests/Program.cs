using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using IVANCALC.Epb.Core.TechnicalSystems;

internal static class Program
{
    static int Main()
    {
        var options = new JsonSerializerOptions {PropertyNamingPolicy=JsonNamingPolicy.SnakeCaseLower,PropertyNameCaseInsensitive=true};
        string file = Path.Combine(AppContext.BaseDirectory,"data","python_v11_independent_parity.json");
        using var doc=JsonDocument.Parse(File.ReadAllText(file));
        int passed=0, failed=0;
        foreach(var item in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var method=item.GetProperty("method").GetString()!;
            var name=item.GetProperty("id").GetString()!;
            try
            {
                object result=method switch
                {
                    "onoff" => En15316Part48NumericalHeatingPhysics.CalculateOnOff(
                        item.GetProperty("input").Deserialize<En48OnOffInput>(options)!),
                    "modulating" => En15316Part48NumericalHeatingPhysics.CalculateModulating(
                        item.GetProperty("input").Deserialize<En48ModulatingInput>(options)!),
                    "water" => En15316Part48NumericalHeatingPhysics.CalculateWaterStove(
                        item.GetProperty("input").Deserialize<En48WaterStoveInput>(options)!),
                    _ => throw new Exception("Unknown method")
                };
                if(item.TryGetProperty("expected_error",out _)) throw new Exception("Accepted invalid Python input");
                // Independent physical/dimensional invariants: no energy creation by capacity clipping,
                // and hydronic output of §8.3 is not confused with room heat.
                switch(result)
                {
                    case En48OnOffResult v when v.ActualHeatOutputKwh < 0 ||
                          v.ActualHeatOutputKwh > v.MaximumHeatOutputKwh + 1e-9 ||
                          v.GenerationInputKwh < 0 || v.AuxiliaryEnergyKwh < 0:
                        throw new Exception("On/off nonphysical magnitude / capacity");
                    case En48ModulatingResult v when v.ActualHeatOutputKwh < 0 ||
                          v.ActualHeatOutputKwh > v.MaximumHeatOutputKwh + 1e-9 ||
                          v.GenerationInputKwh < 0 || v.AuxiliaryEnergyKwh < 0:
                        throw new Exception("Modulating nonphysical magnitude / capacity");
                    case En48WaterStoveResult v when v.ActualAirHeatOutputKwh < 0 ||
                          v.ActualAirHeatOutputKwh > v.MaximumAirHeatOutputKwh + 1e-9 ||
                          v.GenerationInputKwh < 0 || v.AuxiliaryEnergyKwh < 0:
                        throw new Exception("Stove nonphysical magnitude / capacity");
                    case En48WaterStoveResult v:
                        var d=item.GetProperty("input").Deserialize<En48WaterStoveInput>(options)!;
                        var ratio=d.RatedWaterOutputKw / d.RatedAirOutputKw;
                        if(Math.Abs(v.ActualWaterHeatOutputKwh - v.ActualAirHeatOutputKwh*ratio)>1e-9)
                            throw new Exception("Water-heat/room-heat ownership ratio does not close");
                        break;
                }
                using var actual=JsonDocument.Parse(JsonSerializer.Serialize(result,options));
                foreach(var p in item.GetProperty("expected").EnumerateObject())
                {
                    if(!actual.RootElement.TryGetProperty(p.Name,out var c))throw new Exception($"missing {p.Name}");
                    if(p.Value.ValueKind==JsonValueKind.Number)
                    {
                        double expected=p.Value.GetDouble(),value=c.GetDouble();
                        // Relative/absolute tolerance only for Python-to-C# roundoff, NOT source validation acceptance.
                        if(!double.IsFinite(value) || Math.Abs(value-expected)>1e-8*Math.Max(1,Math.Abs(expected)))
                            throw new Exception($"{p.Name} Python={expected:R} C#={value:R}");
                    }
                    else if(p.Value.ToString()!=c.ToString())throw new Exception($"{p.Name} Python={p.Value} C#={c}");
                }
                passed++;
            }
            catch(Exception ex)
            {
                if(item.TryGetProperty("expected_error",out _) &&
                    (ex is InvalidOperationException || ex is ArgumentException)) passed++;
                else {failed++;Console.Error.WriteLine("FAIL "+name+": "+ex.GetType().Name+": "+ex.Message);}
            }
        }
        int parityCount=passed+failed;
        void Verify(bool ok,string name)
        {
            if(ok) passed++; else {failed++;Console.Error.WriteLine("FAIL BOUND "+name);}
        }
        void Reject(Action action,string name)
        {
            try {action();failed++;Console.Error.WriteLine("FAIL ACCEPTED "+name);}
            catch(InvalidOperationException) {passed++;}
        }
        var examples=doc.RootElement.GetProperty("cases").EnumerateArray().ToList();
        var onInput=examples.Single(x=>x.GetProperty("id").GetString()=="onoff_canonical")
            .GetProperty("input").Deserialize<En48OnOffInput>(options)!;
        var modInput=examples.Single(x=>x.GetProperty("id").GetString()=="modulating_canonical")
            .GetProperty("input").Deserialize<En48ModulatingInput>(options)!;
        var wetInput=examples.Single(x=>x.GetProperty("id").GetString()=="water_canonical")
            .GetProperty("input").Deserialize<En48WaterStoveInput>(options)!;
        var product=new En15316Part48ProductRating(10,9,90,null,10,11,
            "MANUFACTURER:TEST", "FUEL:TEST");
        var authoring=new En15316Part48HeaterAuthoring("SYSTEM_SET","HEATER_1","ROOM_1","GAS_1",
            En15316Part48HeaterFamily.AirHeating,En15316Part48PowerControl.OnOff,
            En15316Part48EvidenceBasis.ManufacturerDeclared,En15316Part48FuelHeatingValueBasis.Net,
            En15316Part48AirMoverOwner.LocalGenerator,null,"ZONE_MANAGER:TEST","NATIONAL:TEST",
            product,Array.Empty<En15316Part48StaticParameter>(),
            Array.Empty<En15316Part48DedicatedRoomTransfer>(),
            new[]{new En15316Part48AuxiliaryDevice("HEATER_FAN",En15316Part48AuxiliaryOwner.Generator,"TEST:OWNER")},null);
        var frozen=En15316Part48FrozenValidator.Freeze(authoring);
        var demand=new En15316Part48RoomDemandReceipt("HEATER_1","ROOM_1","SCENARIO_A",
            En15316Part48Interval.Hourly,1,5,"ISO52016:ROOM","CONTROL:ON");
        Verify(En15316Part48NumericalHeatingPhysics.CalculateForFrozen(frozen,demand,onInput)
            .GenerationInputKwh>0,"frozen on/off success");
        Reject(()=>En15316Part48NumericalHeatingPhysics.CalculateForFrozen(frozen,demand,onInput with{FullLoadThermalInputKw=12}),
            "declared input not changed after freeze");
        Reject(()=>En15316Part48NumericalHeatingPhysics.CalculateForFrozen(frozen,demand,onInput with{RequiredHeatOutputKwh=6}),
            "demand cannot be overwritten");
        Reject(()=>En15316Part48NumericalHeatingPhysics.CalculateForFrozen(frozen,demand with{ClimateScenarioId=""},onInput),
            "no climate scenario bypass");
        var withParam=En15316Part48FrozenValidator.Freeze(authoring with{
            StaticParameters=new[]{new En15316Part48StaticParameter(En15316Part48ParameterCode.ChimneyLossOnPercent,11,"TEST:SOURCE")}});
        Reject(()=>En15316Part48NumericalHeatingPhysics.CalculateForFrozen(withParam,demand,onInput),
            "static loss changed after freeze");
        var shared=En15316Part48FrozenValidator.Freeze(authoring with{
            AirMoverOwner=En15316Part48AirMoverOwner.SharedVentilation,LinkedVentilationSystemId="AHU_1",
            AuxiliaryDevices=new[]{new En15316Part48AuxiliaryDevice("AHU_FAN",En15316Part48AuxiliaryOwner.Ventilation,"AHU:OWNER")}});
        Reject(()=>En15316Part48NumericalHeatingPhysics.CalculateForFrozen(shared,demand,onInput with{BlowerAuxPowerKw=.05}),
            "AHU blower must not also belong to heating");
        Verify(En15316Part48NumericalHeatingPhysics.CalculateForFrozen(shared,demand,onInput).GenerationInputKwh>0,
            "shared AHU without duplicate blower energy");
        var second=En15316Part48FrozenValidator.Freeze(authoring with{HeaterId="HEATER_2",
            Product=product with{RatedDirectRoomOutputKilowatts=6,RatedNetThermalInputKilowatts=7}});
        var split=En15316Part48NumericalHeatingPhysics.AllocateRoomDemand(new[]{frozen,second},"ROOM_1",12);
        Verify(split.Count==2 && Math.Abs(split[0].AllocatedHeatKwh-7.2)<1e-10 &&
            Math.Abs(split[1].AllocatedHeatKwh-4.8)<1e-10,"§5.3 proportional room demand and closure");
        Reject(()=>En15316Part48NumericalHeatingPhysics.AllocateRoomDemand(new[]{frozen,frozen},"ROOM_1",12),
            "duplicate heater cannot have double share");
        Reject(()=>En15316Part48NumericalHeatingPhysics.AllocateRoomDemand(new[]{frozen,second},"ROOM_2",12),
            "cross-room heat without transfer is rejected");
        Reject(()=>En15316Part48NumericalHeatingPhysics.AllocateRoomDemand(new[]{frozen,second},"ROOM_1",-1),
            "negative room load rejected");
        var mod=En15316Part48FrozenValidator.Freeze(authoring with{
            PowerControl=En15316Part48PowerControl.Modulating,
            Product=product with{RatedDirectRoomOutputKilowatts=8}});
        var modDemand=demand with{RequestedRoomHeatKilowattHours=7};
        Verify(En15316Part48NumericalHeatingPhysics.CalculateForFrozen(mod,modDemand,modInput)
            .OperatingMode=="continuous_intermediate_power","frozen modulating route");
        Reject(()=>En15316Part48NumericalHeatingPhysics.CalculateForFrozen(mod,modDemand,
            modInput with{ControlType="high_low"}),"modulating route not changed in Calculate");
        Reject(()=>En15316Part48NumericalHeatingPhysics.CalculateForFrozen(frozen,modDemand,modInput),
            "onoff cannot execute modulating route");
        var water=new En15316Part48WaterConnection("WATER_CIRCUIT","WATER_OWNER",4,true,"MANUFACTURER:WATER");
        var wet=En15316Part48FrozenValidator.Freeze(authoring with{
            Family=En15316Part48HeaterFamily.LocalStove,AirMoverOwner=En15316Part48AirMoverOwner.NotApplicable,
            AuxiliaryDevices=Array.Empty<En15316Part48AuxiliaryDevice>(),
            Product=product with{RatedNetThermalInputKilowatts=12.5,RatedDirectRoomOutputKilowatts=6},
            WaterConnection=water});
        var wetDemand=demand with{RequestedRoomHeatKilowattHours=3};
        var wetResult=En15316Part48NumericalHeatingPhysics.CalculateForFrozen(wet,wetDemand,wetInput);
        Verify(Math.Abs(wetResult.ActualWaterHeatOutputKwh-2)<1e-10,"wet stove separate hydronic output");
        Reject(()=>En15316Part48NumericalHeatingPhysics.CalculateForFrozen(wet,wetDemand,
            wetInput with{RatedWaterOutputKw=6}),"cannot change hydronic heat split");
        Reject(()=>En15316Part48NumericalHeatingPhysics.CalculateForFrozen(wet,wetDemand,
            wetInput with{AutomaticFeedControl=false}),"cannot change feed controller");
        Verify(Math.Abs(En15316Part48NumericalHeatingPhysics.DryStoveRatedFuelInputKw(8,80)-10)<1e-12,
            "§8.2 Eq 74 direct power");
        Verify(En15316Part48NumericalHeatingPhysics.DryStoveChimneyLossPct(85)==15,
            "§8.2 Eq 75 flue loss");
        Verify(En15316Part48NumericalHeatingPhysics.DryStoveChimneyLossPct(104)==0,
            "§8.2 Eq 76 condensing clamp");
        Reject(()=>En15316Part48NumericalHeatingPhysics.DryStoveRatedFuelInputKw(8,0),
            "dry stove zero efficiency rejected");
        Console.WriteLine($"Stage 6F.2 independent Python v1.1: {parityCount} parity cases; plus {passed+failed-parityCount} frozen/owner/§5.3 tests; total {passed} PASS, {failed} FAIL");
        return failed==0?0:1;
    }
}
