namespace IVANCALC.Eaw.Orchestration;
/// <summary>Selected service components, not the energy of either complete candidate plant. No statutory posting.</summary>
public sealed record H5050MixedServiceComparison(H5050MaximumReferenceDiagnostic.Receipt DhwBenchmark, MixedReference.Receipt ClimateIntervals, double[] HeatingComponent, double[] DhwComponent)
{
    public double[] HeatingEnergyDemand => HeatingComponent.Zip(DhwComponent,(h,w)=>h+w).ToArray();
    public bool StatutoryAdmission => false;
}
