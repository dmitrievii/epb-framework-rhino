using System.Globalization;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;

/// <summary>Strict compact numeric CSV, one test point per record. Heating and cooling
/// CSV files are distinct because their water-side and outdoor-air boundaries differ.
/// This parser never invents missing manufacturer points or the rating standard.</summary>
public static class GeneratorManufacturerPointCsv
{
    public const string Header="SourceCelsius,SinkCelsius,AvailableCapacityKw,CopOrEer,RatingLabel";
    public static IReadOnlyList<GeneratorMapPoint> Parse(string csv)
    {
        GenerationPlantValidator.Require(!string.IsNullOrWhiteSpace(csv),"R7C-CSV01","CSV is empty");
        var lines=csv.Replace("\r",string.Empty).Split('\n')
            .Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
        GenerationPlantValidator.Require(lines.Length>=5 && lines[0]==Header,"R7C-CSV02",
            "Expected exact five-column header and at least four operating points");
        var result=new List<GeneratorMapPoint>();
        for(var i=1;i<lines.Length;i++)
        {
            var fields=lines[i].Split(',').Select(x=>x.Trim()).ToArray();
            GenerationPlantValidator.Require(fields.Length==5 && fields[4].Length>0,"R7C-CSV03",
                $"Line {i+1}: malformed operating point or missing rating label");
            double Read(int col)
            {
                GenerationPlantValidator.Require(double.TryParse(fields[col],NumberStyles.Float,
                    CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n),"R7C-CSV04",
                    $"Line {i+1}: invalid numeric value in column {col+1}");
                return double.Parse(fields[col],NumberStyles.Float,CultureInfo.InvariantCulture);
            }
            result.Add(new(Read(0),Read(1),Read(2),Read(3),fields[4]));
        }
        return result;
    }
}

public sealed record GeneratorCoordinatedResearchRequest(
    GeneratorHourRequest Demand,
    IReadOnlyList<GeneratorCircuitSupplyRequirement> HeatingCircuits,
    IReadOnlyList<GeneratorCircuitSupplyRequirement> CoolingCircuits,
    IReadOnlyList<GeneratorCircuitSupplyRequirement> DhwCircuits,
    GeneratorSupplyMethod HeatingControl,
    GeneratorSupplyMethod CoolingControl,
    GeneratorSupplyMethod DhwControl)
{
    // All fixed/weather setpoints must come from Distribution or DHW Storage.
    public double? HeatingFixedOrWeatherCelsius {get;init;}
    public double? CoolingFixedOrWeatherCelsius {get;init;}
    public double? DhwFixedOrWeatherCelsius {get;init;}
}

public sealed record GeneratorCoordinatedResearchResult(
    GeneratorHourResult Generation,
    GeneratorSupplyTemperatureResult? HeatingSupply,
    GeneratorSupplyTemperatureResult? CoolingSupply,
    GeneratorSupplyTemperatureResult? DhwSupply,
    string Admission);

/// <summary>Opt-in R7C laboratory coupling: terminal requests -> Distribution header
/// -> generator capacity, energy and internal transfer closure. NOT accepted WP-21
/// physics and NOT authoritative for building energy demand or national reporting.</summary>
public static class CoordinatedGeneratorResearchHour
{
    public static GeneratorCoordinatedResearchResult Step(PhysicalGenerationPlant plant,GeneratorCoordinatedResearchRequest input)
    {
        GenerationPlantValidator.Validate(plant);
        GeneratorTemplates.RequireQualified(plant);
        ArgumentNullException.ThrowIfNull(input);
        GeneratorSupplyTemperatureResult? Resolve(GeneratorService service,double demand,
            IReadOnlyList<GeneratorCircuitSupplyRequirement> circuits,GeneratorSupplyMethod method,double? setpoint)
        {
            if(demand<=0)return null;
            GenerationPlantValidator.Require(circuits is {Count:>0},"R7C-J02",
                $"{service}: positive load requires source-derived terminal temperature requirements");
            var result=GeneratorSupplyTemperatureCoordinator.Resolve(service,circuits,method,setpoint);
            GenerationPlantValidator.Require(result.Feasible,"R7C-J03",
                $"{service}: required outlet and condensation / circuit bounds conflict");
            return result;
        }
        var h=Resolve(GeneratorService.Heating,input.Demand.HeatingDemandKw,input.HeatingCircuits,
            input.HeatingControl,input.HeatingFixedOrWeatherCelsius);
        var c=Resolve(GeneratorService.Cooling,input.Demand.CoolingDemandKw,input.CoolingCircuits,
            input.CoolingControl,input.CoolingFixedOrWeatherCelsius);
        var d=Resolve(GeneratorService.Dhw,input.Demand.DhwDemandKw,input.DhwCircuits,
            input.DhwControl,input.DhwFixedOrWeatherCelsius);
        var request=input.Demand with
        {
            HeatingSinkCelsius=h?.HeaderSetpointCelsius??input.Demand.HeatingSinkCelsius,
            CoolingSinkCelsius=c?.HeaderSetpointCelsius??input.Demand.CoolingSinkCelsius,
            DhwSinkCelsius=d?.HeaderSetpointCelsius??input.Demand.DhwSinkCelsius
        };
        var generation=GeneratorHourlyDispatcher.Step(plant,request);
        GeneratorHourlyDispatcher.CheckClosure(generation);
        return new(generation,h,c,d,
            "R7C RESEARCH only: terminal-to-generation temperatures and generator energy closed; " +
            "NO direct coupling to ISO 52016, accepted EN 15316 hydraulic network, storage or hourly ledger");
    }
}
