namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;

public enum GeneratorSupplyMethod { Fixed, WeatherCompensated, DemandOptimised }

/// <summary>Explicit circuit/terminal request, authored by Distribution from emission
/// requirements. Generator never invents these values from rated power. For cooling,
/// RequiredSupplyCelsius is the WARMEST water temperature that can meet the load.
/// DewPointMinimumCelsius is a lower bound for the chilled-water supply, and must
/// come from verified room humidity and the selected condensation margin.</summary>
public sealed record GeneratorCircuitSupplyRequirement(
    string CircuitId,GeneratorService Service,double RequiredSupplyCelsius,
    double? DewPointMinimumCelsius=null,double? HeatExchangerApproachKelvin=null);

public sealed record GeneratorSupplyTemperatureResult(
    GeneratorService Service,double HeaderSetpointCelsius,
    IReadOnlyList<string> CircuitIds,string ControlMethod,
    bool Feasible,string SourceAndLimits);

public static class GeneratorSupplyTemperatureCoordinator
{
    /// <summary>Calculate a header setpoint for one temperature direction and
    /// optionally mixed circuits. No automatic claim that the current hydraulic
    /// graph contains the mixing devices needed to achieve different branch temps.</summary>
    public static GeneratorSupplyTemperatureResult Resolve(
        GeneratorService service,IReadOnlyList<GeneratorCircuitSupplyRequirement> branches,
        GeneratorSupplyMethod method,double? fixedOrWeatherSupplyCelsius=null,
        double? generatorMinimumCelsius=null,double? generatorMaximumCelsius=null)
    {
        GenerationPlantValidator.Require(service is GeneratorService.Heating or GeneratorService.Cooling or GeneratorService.Dhw,
            "R7C-S01","Single service requested");
        GenerationPlantValidator.Require(branches is {Count:>0} && branches.All(x=>x.Service==service &&
            !string.IsNullOrWhiteSpace(x.CircuitId)&&double.IsFinite(x.RequiredSupplyCelsius) &&
            (x.DewPointMinimumCelsius is null || x.DewPointMinimumCelsius is { } dp && double.IsFinite(dp)) &&
            (x.HeatExchangerApproachKelvin is null || x.HeatExchangerApproachKelvin is { } dt &&
                double.IsFinite(dt)&&dt>=0)),"R7C-S02","Invalid circuit thermal requirement");
        GenerationPlantValidator.Require(branches.Select(x=>x.CircuitId).Distinct(StringComparer.Ordinal).Count()==branches.Count,
            "R7C-S03","Repeated circuit IDs");
        var cooling=service==GeneratorService.Cooling;
        // DHW/space heating shared headers need the highest required thermal level.
        // For cooling, use the warmest achievable common setpoint satisfying the
        // most demanding terminal (minimum allowed upper temperature).
        var demandSetpoint=cooling
            ? branches.Min(x=>x.RequiredSupplyCelsius-(x.HeatExchangerApproachKelvin??0))
            : branches.Max(x=>x.RequiredSupplyCelsius+(x.HeatExchangerApproachKelvin??0));
        var desired=method==GeneratorSupplyMethod.DemandOptimised?demandSetpoint:
            fixedOrWeatherSupplyCelsius??throw new InvalidOperationException("R7C-S04: fixed/weather compensation setpoint missing from Distribution");
        GenerationPlantValidator.Require(double.IsFinite(desired),"R7C-S05","Non-finite supply temperature");
        if(generatorMinimumCelsius is { } min)
            GenerationPlantValidator.Require(double.IsFinite(min),"R7C-S06","Generator minimum invalid");
        if(generatorMaximumCelsius is { } max)
            GenerationPlantValidator.Require(double.IsFinite(max),"R7C-S07","Generator maximum invalid");
        var dewPointBound=cooling?branches.Where(x=>x.DewPointMinimumCelsius.HasValue)
            .Select(x=>x.DewPointMinimumCelsius!.Value).DefaultIfEmpty(double.NegativeInfinity).Max()
            :double.NegativeInfinity;
        var feasible=(!cooling?desired+1e-9>=demandSetpoint:desired-1e-9<=demandSetpoint) &&
            (!cooling||desired+1e-9>=dewPointBound) &&
            (generatorMinimumCelsius is null||desired+1e-9>=generatorMinimumCelsius) &&
            (generatorMaximumCelsius is null||desired-1e-9<=generatorMaximumCelsius);
        return new(service,desired,branches.Select(x=>x.CircuitId).ToArray(),method.ToString(),feasible,
            feasible?"Feasible explicit terminal requests; hydraulic mixing and plant controls still require same-hour qualification":
                "HOLD: terminal capacity, dew-point floor or generator temperature envelope conflicts; DO NOT clamp and pretend demand met");
    }
}
