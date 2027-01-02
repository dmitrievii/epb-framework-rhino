using IVANCALC.Eaw.Core.TechnicalSystems;
namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Non-posting validation-only trace of the exact climate bins and service conversion
/// consumed by the existing joint bivalent calculation. HGT in K*d, duration in h, heat/fuel in kWh.
/// The historical heating-day scaling and exact-class ownership remain source-open.</summary>
public sealed record H5056BivalentMonthlyDispatchReceipt(
    int Month, string BuildingClimateBasis, string FrequencyProfile, string FrequencyRegion,
    double BuildingMonthlyMeanCelsius, double FrequencyMonthlyMeanCelsius,
    double DailyAmplitudeKelvin, double MonthlyAmplitudeKelvin, bool MeanCenteredDiagnostic,
    double HeatingDays, double CalendarHours,
    IReadOnlyDictionary<int,double> HeatingDaysByClass, IReadOnlyDictionary<int,double> CalendarHoursByClass,
    double TotalDegreeDays, double HeatPumpDegreeDays, double BoilerDegreeDays, double ExactBivalenceDegreeDays,
    double RequiredHeatingKwh, double RequiredDhwKwh, double HeatPumpHeatingKwh, double BoilerHeatingKwh,
    double HeatPumpDhwKwh, double HeatPumpHeatingRuntimeHours, double HeatPumpDhwRuntimeHours,
    double HeatPumpHeatingElectricityKwh, double HeatPumpDhwElectricityKwh,
    double HeatPumpHeatingEnvironmentalKwh, double HeatPumpDhwEnvironmentalKwh,
    double LegacyBoilerHeatingFuelKwh, double LegacyBoilerDhwFuelKwh, bool StatutoryAdmission);

/// <summary>One declared coincident interval. DHW has first call on the compressor.
/// H 5056-1 Eq.145 uses the sum of operating hours even when the two sink
/// temperatures give different thermal ratings. Never infer overlap from monthly totals.</summary>
public static class H5056BivalentInterval
{
    public sealed record Settlement(double WaterKwh,double CompressorHeatKwh,double BoilerHeatKwh,
        double CompressorHours,double BoilerHours,double CompressorLoad,double UnservedWaterKwh,double UnservedHeatingKwh);

    public static Settlement WaterFirst(EawTechnicalSystemTopologyResolution topology,
        double temperature,bool secondaryAtEquality,double hours,double waterKwh,double heatingKwh,
        double compressorWaterKw,double compressorHeatingKw,double boilerKw)
    {
        if(!double.IsFinite(temperature)||new[]{hours,compressorWaterKw,compressorHeatingKw,boilerKw}.Any(x=>!double.IsFinite(x)||x<=0))
            throw new ArgumentException("Require joint interval hours and sink-specific available powers.");
        var h=EawCanonicalGeneratorDispatch.Bind(topology,topology.Paths.Single(p=>p.Service==EawTechnicalService.SpaceHeating));
        var w=EawCanonicalGeneratorDispatch.Bind(topology,topology.Paths.Single(p=>p.Service==EawTechnicalService.DomesticHotWater));
        var hp=w.RequireSingleGenerator();
        if(h.Mode is not (EawDispatchMode.BivalentAlternative or EawDispatchMode.BivalentParallel) ||
           h.Candidates.Count!=2||h.Candidates[0].GeneratorId!=hp||w.Path.StorageUnitIds.Count!=1||
           h.Path.ZoneId!=w.Path.ZoneId)
            throw new InvalidOperationException("Expected one shared primary compressor, DHW cylinder and ordered backup.");
        var boiler=h.Candidates[1].GeneratorId;
        var water=EawCanonicalGeneratorDispatch.AllocatePriorityInterval(topology,
            [new("water",w.Path,waterKwh)],[new(hp,hours*compressorWaterKw)]).Services.Single().Allocation;
        var delivered=water.Deliveries.Sum(d=>d.Energy);
        var used=delivered/compressorWaterKw;
        var heat=EawCanonicalGeneratorDispatch.AllocatePriorityInterval(topology,
            [new("space",h.Path,heatingKwh,temperature,secondaryAtEquality)],
            [new(hp,Math.Max(0,hours-used)*compressorHeatingKw),new(boiler,hours*boilerKw)]).Services.Single().Allocation;
        double Output(string id)=>heat.Deliveries.Where(x=>x.GeneratorId==id).Sum(x=>x.Energy);
        var runtime=used+Output(hp)/compressorHeatingKw;
        return new(delivered,Output(hp),Output(boiler),runtime,Output(boiler)/boilerKw,runtime/hours,
            water.UnservedEnergy,heat.UnservedEnergy);
    }
}
