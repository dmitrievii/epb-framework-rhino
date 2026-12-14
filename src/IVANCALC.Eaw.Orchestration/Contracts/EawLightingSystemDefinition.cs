using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Epb.Core.Occupancy;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Internal EAW lighting-system definition. H 5059 determines BelEB; the B 8110 room-load factor μL
/// is kept beside it because μL belongs to B 8110-6-1 Table 11 rather than H 5059.
/// </summary>
public sealed record EawLightingSystemDefinition(
    H5059LightingDefinition H5059,
    double B8110RoomLoadFactor,
    string RoomLoadSelection)
{
    public bool DimmingAvailable { get; init; }
    public EpbLightingDaylightDeskModel? DaylightDeskModel { get; init; }
    public double? RatedArtificialIlluminanceLux { get; init; }
    public IReadOnlyList<EpbLightingDimmingPoint>? DimmingCurve { get; init; }
    public IReadOnlyList<EpbLightingSwitchGroup>? SwitchingGroups { get; init; }
    public EawLightingSystemDefinition Validate()
    {
        if (!double.IsFinite(B8110RoomLoadFactor) || B8110RoomLoadFactor <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(B8110RoomLoadFactor), "B 8110 room-load factor μL must be finite and > 0.");
        if(DaylightDeskModel is not null)
        {
            DaylightDeskModel.Validate();
            if(RatedArtificialIlluminanceLux is not >0d || !double.IsFinite(RatedArtificialIlluminanceLux.Value))
                throw new InvalidOperationException("WP014-R1: full-output desk lux missing.");
            var control=new EpbLightingRuntimeControl(EpbLightingRuntimeControlKind.IlluminanceClosedLoop, 500,0,"MODEL:LIGHTING_QUALIFICATION",
                new IVANCALC.Epb.Core.Provenance.EpbSourceReference("MODEL:LIGHTING","R1"))
            { DeskIlluminanceModel=DaylightDeskModel,RatedArtificialIlluminanceLux=RatedArtificialIlluminanceLux,
              DimmingCurve=DimmingCurve,SwitchingGroups=SwitchingGroups };
            control.Validate();
        }
        if(DimmingAvailable && DaylightDeskModel is not null && DimmingCurve is null)
            throw new InvalidOperationException("WP014-R1: dimming YES requires source-backed power curve.");
        if(!DimmingAvailable && DimmingCurve is not null)
            throw new InvalidOperationException("WP014-R1: non-dimmable equipment cannot take a dimming curve.");
        return this;
    }
}
