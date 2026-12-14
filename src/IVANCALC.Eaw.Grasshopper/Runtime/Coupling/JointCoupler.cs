using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using Heating = IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler;
using Cooling = IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoolingCoupler;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Single research plant hour. Thermal boundary preparation is side-effect free;
/// only one dispatch takes place, including optional explicit DHW charging demand.</summary>
public static class JointCoupler
{
    public sealed record Hour(BuildingHour Generation,IReadOnlyList<Heating.CircuitHour> HeatingCircuits,
        IReadOnlyList<Heating.CircuitHour> CoolingCircuits,IReadOnlyList<Cooling.Control> CoolingControls);
    public static Hour Step(EquipmentAdmission.Snapshot snapshot,double duration,double outdoor,
        IReadOnlyList<Heating.Circuit> heating,IReadOnlyList<Cooling.Circuit> cooling,IReadOnlyList<CircuitDemand>? dhw=null,IReadOnlyList<CircuitDemand>? coils=null)
    {
        if(dhw is not null&&dhw.Any(d=>d.Service!=GeneratorService.Dhw))throw new InvalidOperationException("R7H4C: expected DHW charging requests");
        var h=Heating.Prepare(snapshot,duration,outdoor,heating,GeneratorService.Heating);
        var c=Cooling.Prepare(snapshot,duration,outdoor,cooling);
        var requests=h.Demands.Concat(c.Thermal.Demands).Concat(dhw??[]).Concat(coils??[]).ToArray();
        VentilationWaterSide.ValidateSharedOutlets(snapshot,requests,coils??[]);
        var generation=EquipmentAdmission.DispatchDraft(snapshot,duration,outdoor,requests);
        return new(generation,h.Finish(generation).Circuits,c.Thermal.Finish(generation).Circuits,c.Controls);
    }
}
