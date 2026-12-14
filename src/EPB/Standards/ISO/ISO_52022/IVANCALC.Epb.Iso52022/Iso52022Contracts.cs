using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Iso52022;

public enum Iso52022GapVentilationKind { Unventilated, NaturalToExterior, NaturalToInterior, MechanicalToExterior, MechanicalToInterior }
public enum Iso52022BoundaryConditionKind { Reference, Summer, Custom }
public enum Iso52022OpticalBand { Solar, Visible }

public sealed record Iso52022OpticalLayer(
    string Id,
    EpbBidirectionalOpticalProperties Solar,
    EpbBidirectionalOpticalProperties Visible,
    double ThermalInfraredTransmittance,
    double FrontThermalEmissivity,
    double BackThermalEmissivity,
    EpbSourceReference Source)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Layer id required.");
        Solar.Validate($"{Id}.Solar"); Visible.Validate($"{Id}.Visible");
        Iso52022Math.Fraction(ThermalInfraredTransmittance,nameof(ThermalInfraredTransmittance));
        Iso52022Math.Fraction(FrontThermalEmissivity,nameof(FrontThermalEmissivity));
        Iso52022Math.Fraction(BackThermalEmissivity,nameof(BackThermalEmissivity));
        if (ThermalInfraredTransmittance+FrontThermalEmissivity>1+1e-12 || ThermalInfraredTransmittance+BackThermalEmissivity>1+1e-12)
            throw new ArgumentException("Thermal IR tau + emissivity must not exceed 1.");
    }
}

public sealed record Iso52022VentilationOpenings(
    double BottomAreaSquareMetres,
    double TopAreaSquareMetres,
    double LeftAreaSquareMetres,
    double RightAreaSquareMetres,
    double HoleAreaSquareMetres)
{
    public void Validate()
    {
        foreach(var (v,n) in new[]{(BottomAreaSquareMetres,nameof(BottomAreaSquareMetres)),(TopAreaSquareMetres,nameof(TopAreaSquareMetres)),(LeftAreaSquareMetres,nameof(LeftAreaSquareMetres)),(RightAreaSquareMetres,nameof(RightAreaSquareMetres)),(HoleAreaSquareMetres,nameof(HoleAreaSquareMetres))}) Iso52022Math.NonNegative(v,n);
    }
}

public sealed record Iso52022GasGap(
    string Id,
    double WidthMetres,
    double HeightMetres,
    double ElementWidthMetres,
    string GasName,
    Iso52022GapVentilationKind Ventilation,
    Iso52022VentilationOpenings? Openings = null,
    double? PrescribedMeanVelocityMetresPerSecond = null)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Gap id required.");
        Iso52022Math.Positive(WidthMetres,nameof(WidthMetres)); Iso52022Math.Positive(HeightMetres,nameof(HeightMetres)); Iso52022Math.Positive(ElementWidthMetres,nameof(ElementWidthMetres));
        if(string.IsNullOrWhiteSpace(GasName)) throw new ArgumentException("Gas name required.");
        if(Ventilation is Iso52022GapVentilationKind.NaturalToExterior or Iso52022GapVentilationKind.NaturalToInterior) (Openings ?? throw new InvalidOperationException("Natural ventilation requires explicit Annex-E opening geometry.")).Validate();
        if(Ventilation is Iso52022GapVentilationKind.MechanicalToExterior or Iso52022GapVentilationKind.MechanicalToInterior) Iso52022Math.Positive(PrescribedMeanVelocityMetresPerSecond ?? throw new InvalidOperationException("Mechanical ventilation requires prescribed mean velocity."),nameof(PrescribedMeanVelocityMetresPerSecond));
    }
}

public sealed record Iso52022SystemDefinition(
    string Id,
    IReadOnlyList<Iso52022OpticalLayer> LayersOutsideToInside,
    IReadOnlyList<Iso52022GasGap> GapsOutsideToInside,
    double InclinationFromVerticalDegrees = 0.0)
{
    public void ValidateDetailed()
    {
        if(string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("System id required.");
        if(LayersOutsideToInside.Count==0) throw new ArgumentException("At least one solid layer is required.");
        if(GapsOutsideToInside.Count!=LayersOutsideToInside.Count-1) throw new ArgumentException("Detailed system requires exactly one gap between adjacent solid layers.");
        foreach(var l in LayersOutsideToInside) l.Validate(); foreach(var g in GapsOutsideToInside) g.Validate();
        if(!double.IsFinite(InclinationFromVerticalDegrees) || Math.Abs(InclinationFromVerticalDegrees)>15.0+1e-12) throw new Iso52022ApplicabilityException("ISO 52022-3 detailed route is limited to vertical installations within ±15°. Route wider inclinations to the applicable detailed method (e.g. ISO 15099).");
    }
}

public sealed record Iso52022BoundaryConditions(
    Iso52022BoundaryConditionKind Kind,
    double ExteriorAirTemperatureKelvin,
    double ExteriorRadiantTemperatureKelvin,
    double ExteriorConvectiveCoefficientWattsPerSquareMetreKelvin,
    double InteriorAirTemperatureKelvin,
    double InteriorRadiantTemperatureKelvin,
    double InteriorConvectiveCoefficientWattsPerSquareMetreKelvin,
    double SolarIrradianceWattsPerSquareMetre)
{
    public static Iso52022BoundaryConditions Reference { get; } = new(Iso52022BoundaryConditionKind.Reference,278,278,18,293,293,3.6,300);
    public static Iso52022BoundaryConditions Summer { get; } = new(Iso52022BoundaryConditionKind.Summer,298,298,8,298,298,2.5,500);
    public void Validate()
    {
        foreach(var (v,n) in new[]{(ExteriorAirTemperatureKelvin,nameof(ExteriorAirTemperatureKelvin)),(ExteriorRadiantTemperatureKelvin,nameof(ExteriorRadiantTemperatureKelvin)),(InteriorAirTemperatureKelvin,nameof(InteriorAirTemperatureKelvin)),(InteriorRadiantTemperatureKelvin,nameof(InteriorRadiantTemperatureKelvin)),(ExteriorConvectiveCoefficientWattsPerSquareMetreKelvin,nameof(ExteriorConvectiveCoefficientWattsPerSquareMetreKelvin)),(InteriorConvectiveCoefficientWattsPerSquareMetreKelvin,nameof(InteriorConvectiveCoefficientWattsPerSquareMetreKelvin))}) Iso52022Math.Positive(v,n);
        Iso52022Math.NonNegative(SolarIrradianceWattsPerSquareMetre,nameof(SolarIrradianceWattsPerSquareMetre));
    }
}

public sealed record Iso52022OpticalSolution(
    IReadOnlyList<double> ForwardFluxes,
    IReadOnlyList<double> BackwardFluxes,
    IReadOnlyList<double> LayerAbsorptances,
    double SystemTransmittance,
    double SystemFrontReflectance,
    double SystemBackReflectance);

public sealed record Iso52022ThermalState(
    IReadOnlyList<double> LayerTemperaturesKelvin,
    double InwardThermalRadiationWattsPerSquareMetre,
    double LiteralEquation13InteriorConvectiveFluxWattsPerSquareMetre,
    double InwardConvectionWattsPerSquareMetre,
    double InwardVentilationWattsPerSquareMetre,
    int Iterations,
    double MaxLayerBalanceResidualWattsPerSquareMetre,
    IReadOnlyList<double> VentilatedGapVelocitiesMetresPerSecond);

public sealed record Iso52022DetailedResult(
    EpbSolarDaylightPerformance Performance,
    Iso52022OpticalSolution SolarOptics,
    Iso52022OpticalSolution VisibleOptics,
    Iso52022ThermalState SolarOn,
    Iso52022ThermalState SolarOff,
    Iso52022BoundaryConditions BoundaryConditions);

public sealed record Iso52022SpectralPoint(double WavelengthMicrometres, double Weight, EpbBidirectionalOpticalProperties Properties);

public sealed class Iso52022ApplicabilityException : InvalidOperationException { public Iso52022ApplicabilityException(string message):base(message){} }
public sealed class Iso52022ConvergenceException : InvalidOperationException { public Iso52022ConvergenceException(string message):base(message){} }

internal static class Iso52022Math
{
    public static double Finite(double v,string n){ if(!double.IsFinite(v)) throw new ArgumentOutOfRangeException(n); return v; }
    public static double Positive(double v,string n){ Finite(v,n); if(!(v>0)) throw new ArgumentOutOfRangeException(n); return v; }
    public static double NonNegative(double v,string n){ Finite(v,n); if(v<0) throw new ArgumentOutOfRangeException(n); return v; }
    public static double Fraction(double v,string n){ Finite(v,n); if(v<0||v>1) throw new ArgumentOutOfRangeException(n); return v; }
}
