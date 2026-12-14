namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

// Observational ledger only: no values are posted to the heat balance by this receipt.
// Equivalent-length factors include fittings; do not post their losses a second time.
public sealed record H5056DhwPipeSegmentReceipt(string Role, H5056PipeLocation Location,
    double LengthPerSystemMetres, double LinearHeatEmissionWPerMK, double EquivalentLengthFactor,
    double TemperatureDifferenceK, double FullTimeKWh, double PostedKWh);

public sealed record H5056DhwPipeMonthReceipt(int Month, double UsageHours, double RuntimeFraction,
    double EffectiveMultiplicity, IReadOnlyList<H5056DhwPipeSegmentReceipt> Segments)
{
    public double ConditionedKWh => Segments.Where(s => s.Location == H5056PipeLocation.Conditioned).Sum(s => s.PostedKWh);
    public double UnconditionedKWh => Segments.Where(s => s.Location == H5056PipeLocation.Unconditioned).Sum(s => s.PostedKWh);
    public H5056DhwPipeMonthReceipt Scale(double n) => this with { EffectiveMultiplicity=EffectiveMultiplicity*n,
        Segments=Segments.Select(s=>s with {FullTimeKWh=s.FullTimeKWh*n, PostedKWh=s.PostedKWh*n}).ToArray() };
    public static H5056DhwPipeMonthReceipt Create(int month, double units, double hours, double fraction,
        double deltaConditioned, double deltaUnconditioned, H5056PipeLocation distributionLocation, H5056PipeLocation riserLocation,
        double distributionLength, double riserLength, double circulationDistributionLength, double circulationRiserLength,
        double qDistribution, double qRiser, double qCirculationDistribution, double qCirculationRiser, double fDistribution, double fRiser)
    {
        H5056DhwPipeSegmentReceipt Segment(string role,H5056PipeLocation location,double length,double q,double f)
        {
            var delta=location==H5056PipeLocation.Conditioned?deltaConditioned:location==H5056PipeLocation.Unconditioned?deltaUnconditioned:0;
            var full=length*q*f*delta*units*hours/1000;
            return new(role,location,length,q,f,delta,full,full*fraction);
        }
        return new(month,hours,fraction,units,new[]{
            Segment("distribution",distributionLocation,distributionLength,qDistribution,fDistribution),
            Segment("riser",riserLocation,riserLength,qRiser,fRiser),
            Segment("circulation-distribution",distributionLocation,circulationDistributionLength,qCirculationDistribution,fDistribution),
            Segment("circulation-riser",riserLocation,circulationRiserLength,qCirculationRiser,fRiser)});
    }
}

/// <summary>Eq.(32)-(33): common per-system power by thermal ownership.
/// Does not select insulation, infer location or qualify shared runtime.</summary>
public static class H5056DhwPipeOwnership
{
    public readonly record struct Power(double ConditionedWatts, double UnconditionedWatts);
    public static Power Calculate(double deltaConditioned, double deltaUnconditioned,
        H5056PipeLocation distributionLocation, H5056PipeLocation riserLocation,
        double distributionLength, double riserLength, double circulationDistributionLength, double circulationRiserLength,
        double qDistribution, double qRiser, double qCirculationDistribution, double qCirculationRiser,
        double fDistribution, double fRiser)
    {
        double Length(H5056PipeLocation actual, H5056PipeLocation target, double length) => actual == target ? length : 0.0;
        double At(H5056PipeLocation target, double delta) => H5056NormativeEquationKernel.Eq32ConditionedDhwPipeEquivalentPower(
            delta, Length(distributionLocation,target,distributionLength),qDistribution,
            Length(distributionLocation,target,circulationDistributionLength),qCirculationDistribution,fDistribution,
            Length(riserLocation,target,riserLength),qRiser,
            Length(riserLocation,target,circulationRiserLength),qCirculationRiser,fRiser);
        return new(At(H5056PipeLocation.Conditioned,deltaConditioned),At(H5056PipeLocation.Unconditioned,deltaUnconditioned));
    }
}
