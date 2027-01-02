using System;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;
/// <summary>Resolve only in Zone Manager; never supply physical defaults from Calculate.
/// Shared volume and identity come from the physical declaration. Dynamic properties remain hourly.</summary>
public static class HourlyStorageResolver
{
    public static EawResolvedHourlyStorage? Resolve(EawPhysicalServiceCustomization c,EawHeatingSystemData system)
    {
        ArgumentNullException.ThrowIfNull(c);
        if(string.IsNullOrWhiteSpace(c.HourlyStorageMode))
        {
            // Explicit OFF makes persisted editor values inert. No hourly model is synthesized.
            return null;
        }
        if(c.HourlyStorageMode!=EawResolvedHourlyStorage.IdealDirectSeries &&
           c.HourlyStorageMode!=EawResolvedHourlyStorage.IndirectChargeDirectDischarge &&
           c.HourlyStorageMode!=EawResolvedHourlyStorage.TankInTankDirect &&
           c.HourlyStorageMode!=EawResolvedHourlyStorage.TankInTankIndirect)
            throw new InvalidOperationException("REPAIR93-ZM-002: unresolved storage topology.");
        if((c.HourlyStorageMode==EawResolvedHourlyStorage.IdealDirectSeries ||
            c.HourlyStorageMode==EawResolvedHourlyStorage.TankInTankDirect) &&
           (c.HourlyStorageExchangerUaWattsPerKelvin.HasValue ||
            c.HourlyStorageExchangerHotCapacityRateKilowattsPerKelvin.HasValue ||
            c.HourlyStorageExchangerColdCapacityRateKilowattsPerKelvin.HasValue))
            throw new InvalidOperationException("REPAIR93-ZM-003: HX parameters authored for direct mode; choose indirect or clear all HX values.");
        ArgumentNullException.ThrowIfNull(system);
        // Explicitly require an authored source storage. Never fabricate a tank from the normative monthly default.
        var declaration=system.Storage?.CoreDefinition;
        var v=CanonicalEquipment.ResolvePhysicalValue("tank volume L",c.HeatingStorageLitres,declaration?.ExplicitVolumeLitres);
        var id=string.IsNullOrWhiteSpace(c.HourlyPhysicalStorageId)?declaration?.PhysicalStorageId:c.HourlyPhysicalStorageId;
        if(!string.IsNullOrWhiteSpace(declaration?.PhysicalStorageId)&&id!=declaration.PhysicalStorageId)
            throw new InvalidOperationException("Conflicting physical storage identity.");
        if(v is null || system.Storage is null)
            throw new InvalidOperationException("REPAIR92-ZM-003: select a heating storage-equipped template AND declare its volume in Zone Manager.");
        double Need(double? x,string name) => x ?? throw new InvalidOperationException("REPAIR92-ZM-004: missing hourly storage parameter: "+name);
        var d=new PhysicalStorageRuntime.Definition(v.Value,
            Need(c.HourlyStorageDensityKgPerL,"density [kg/L]"),
            Need(c.HourlyStorageHeatCapacityKwhPerKgKelvin,"cp [kWh/kg/K]"),
            Need(c.HourlyStorageStandbyUaWattsPerKelvin,"UA [W/K]"),
            Need(c.HourlyStorageAmbientTemperatureCelsius,"ambient [C]"),
            Need(c.HourlyStorageMinimumTemperatureCelsius,"Tmin [C]"),
            Need(c.HourlyStorageMaximumTemperatureCelsius,"Tmax [C]"),
            Need(c.HourlyStorageMaximumChargePowerKilowatts,"Pcharge [kW]"),
            Need(c.HourlyStorageMaximumDischargePowerKilowatts,"Pdischarge [kW]"),
            "ZONE_MANAGER:"+c.Source+"; PHYSICAL_RESEARCH_NOT_NORMATIVE");
        EawHourlyDhwDemand? demand=null;
        if(c.HourlyStorageMode is EawResolvedHourlyStorage.TankInTankDirect or EawResolvedHourlyStorage.TankInTankIndirect)
        {
            var cold=Need(c.HourlyDhwColdInletCelsius,"potable cold inlet [C]");
            var service=Need(c.HourlyDhwRequiredOutletCelsius,"potable service outlet [C]");
            double[]? authored=null;
            if(!string.IsNullOrWhiteSpace(c.HourlyDhwAuthored24hDrawLitres))
            {
                var parts=c.HourlyDhwAuthored24hDrawLitres.Split(',',StringSplitOptions.TrimEntries);
                if(parts.Length!=24 || parts.Any(x=>!double.TryParse(x,System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,out _)))
                    throw new InvalidOperationException("REPAIR95-ZM-001: authored DHW profile requires exactly 24 invariant-culture litre numbers.");
                authored=parts.Select(x=>double.Parse(x,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            }
            demand=new EawHourlyDhwDemand(cold,service,authored,"ZONE_MANAGER:"+c.Source);
            demand.Validate();
        }
        var result=new EawResolvedHourlyStorage(d,
            Need(c.HourlyStorageInitialTemperatureCelsius,"Tinitial [C]"),
            Need(c.HourlyStorageChargeTargetTemperatureCelsius,"Ttarget [C]"),
            Need(c.HourlyStorageChargeSourceTemperatureCelsius,"Tsource [C]"),
            c.HourlyStorageMode,c.Source)
        {
            PhysicalStorageId=id ?? string.Empty,
            DhwDemand=demand,
            TankInTank=c.HourlyStorageMode is EawResolvedHourlyStorage.TankInTankDirect or EawResolvedHourlyStorage.TankInTankIndirect
                ? new TankInTankRuntime.InnerTank(
                    Need(c.HourlyDhwInnerTankLitres,"potable inner volume [L]"),
                    Need(c.HourlyDhwInnerDensityKgPerL,"potable density [kg/L]"),
                    Need(c.HourlyDhwInnerHeatCapacityKwhPerKgKelvin,"potable cp [kWh/kg/K]"),
                    Need(c.HourlyDhwTankWallUaWattsPerKelvin,"inner wall UA [W/K]"),
                    Need(c.HourlyDhwInnerInitialTemperatureCelsius,"initial DHW temperature [C]"),
                    "ZONE_MANAGER:"+c.Source) : null,
            ChargeExchanger=c.HourlyStorageMode==EawResolvedHourlyStorage.IndirectChargeDirectDischarge ||
                            c.HourlyStorageMode==EawResolvedHourlyStorage.TankInTankIndirect
                ? new FiniteHeatExchangerRuntime.Definition(
                    Need(c.HourlyStorageExchangerUaWattsPerKelvin,"HX UA [W/K]"),
                    Need(c.HourlyStorageExchangerHotCapacityRateKilowattsPerKelvin,"HX hot capacity rate [kW/K]"),
                    Need(c.HourlyStorageExchangerColdCapacityRateKilowattsPerKelvin,"HX cold capacity rate [kW/K]"),
                    "ZONE_MANAGER:"+c.Source)
                : null
        };
        result.Validate();
        return result;
    }
}
