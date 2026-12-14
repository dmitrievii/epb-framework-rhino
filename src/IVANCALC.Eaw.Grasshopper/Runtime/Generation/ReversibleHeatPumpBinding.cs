using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Explicit two-pipe changeover. One physical machine; no simultaneous service or DHW.</summary>
public static class ReversibleHeatPumpBinding
{
    static InvalidOperationException Hold(string message)=>new("REF15B4-HF1B-HOLD: "+message);
    public static bool CoolingMode(double outdoor,double changeover)
    {
        if(!double.IsFinite(outdoor)||!double.IsFinite(changeover))throw Hold("invalid changeover boundary");
        return outdoor>=changeover;
    }
    public static void Validate(EawBuildingSystems systems,IReadOnlyDictionary<string,DirectCooling.Unit> units)
    {
        foreach(var c in units.Values.Where(x=>x.ReversibleHeatingGeneratorId is not null))
        {
            var id=c.ReversibleHeatingGeneratorId;
            if(string.IsNullOrWhiteSpace(id)||id!=c.ReceiptId||units.Count!=1||systems.Heating.Count!=1||systems.Dhw.Any(x=>!x.IsPlaceholder&&x.Data is not null))throw Hold("one explicitly shared identity, one zone and no active DHW required");
            var h=systems.Heating.Single().Data;
            if(h?.ResolvedGenerationPlant is not {} p||h.ResolvedHourlyHeatingCircuit is not {} circuit||h.ZoneIds.Count!=1||h.ZoneIds[0].Value!=c.ZoneId||h.Storage is not null||h.ResolvedHourlyStorage is not null||h.Dhw is not null||p.Generators.Count!=1||p.Control.Mode!="Single"||p.Control.PrimaryGeneratorId!=id)throw Hold("one heating plant with matching zone and no storage required");
            var g=p.Generators.Single();
            if(g.Id!=id||g.Kind!=H5056GeneratorKind.HeatPump||g.Carrier!=H5056EnergyCarrier.Electricity||!g.ServesHeating||g.ServesDhw||g.RatedThermalPowerKilowatts is not >0||g.En15316Part42HeatPump is not null||g.MinimumModulationFraction is not null||!double.IsFinite(circuit.HeatingLimitOutdoorTemperatureCelsius))throw Hold("explicit single electric heating heat pump required");
            if(g.HeatPumpFamily!=H5056HeatPumpSourceSinkFamily.OutdoorAirToWater)throw Hold("only air/water reversible operation admitted");
        }
    }
    public static double CombinePurchase(EawHourlyGeneratorEnergy heating,DirectCooling.Hour cooling)
    {
        if(heating.GeneratorId!=cooling.ReceiptId||heating.Carrier!=H5056EnergyCarrier.Electricity||heating.DhwHeatKilowattHours!=0||!double.IsFinite(heating.CarrierInputKilowattHours)||!double.IsFinite(cooling.ElectricityKwh)||heating.CarrierInputKilowattHours<0||cooling.ElectricityKwh<0||heating.HeatingHeatKilowattHours>1e-8&&cooling.RoomCoolingKwh>1e-8||heating.CarrierInputKilowattHours>1e-8&&cooling.ElectricityKwh>1e-8)throw Hold("conflicting reversible service or purchased energy");
        return heating.CarrierInputKilowattHours+cooling.ElectricityKwh;
    }
}
