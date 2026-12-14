using IVANCALC.Eaw.Normative.At2025.H5050_1;
namespace IVANCALC.Eaw.Orchestration;
/// <summary>Explicit independent comparison input, not a normative default or AP witness.</summary>
public sealed record H5050T59ReferenceMonthlyCarrierSelection(string SourceId,string DistributionOwnerId,double DistributionPumpKilowatts)
{
    internal void Validate(H5050T59ReferencePlantCandidate plant)
    {
        if(string.IsNullOrWhiteSpace(SourceId)||string.IsNullOrWhiteSpace(DistributionOwnerId)||!double.IsFinite(DistributionPumpKilowatts)||DistributionPumpKilowatts<0||plant.StateAuthority is not ("Ref" or "Zul")||plant.PhysicalGeneration is not {ChpCarrier:H5050EnergyCarrier.Hydrogen} g||plant.ReferenceClasses is null||plant.SiteClasses is null||plant.DhwChargingRatingKw is null||new[]{plant.SourceId,g.SourceId,g.ControllerSourceId}.Contains(SourceId)||new[]{plant.HeatingOwnerId,plant.DhwOwnerId,g.Backup?.OwnerId}.Contains(DistributionOwnerId))
            throw new InvalidOperationException("REF12H39: explicit independent monthly reference carrier inputs required; no inferred AP fuel or auxiliaries.");
    }
}
