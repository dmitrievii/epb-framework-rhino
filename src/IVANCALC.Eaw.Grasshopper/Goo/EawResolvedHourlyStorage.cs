using System;
using IVANCALC.Eaw.Grasshopper.Runtime;
namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>Immutable, explicitly enabled single-tank, direct-in/direct-out research topology.
/// This does NOT represent a real heat exchanger, stratified tank or hydraulic bypass.
/// Design data owned only by Zone Manager; never assigned by Calculate.</summary>
public sealed record EawResolvedHourlyStorage(
    PhysicalStorageRuntime.Definition Physical,
    double InitialTemperatureCelsius,
    double ChargeTargetTemperatureCelsius,
    double ChargeSourceTemperatureCelsius,
    string Topology,
    string Provenance)
{
    public const string IdealDirectSeries="IDEAL_DIRECT_SERIES";
    public const string IndirectChargeDirectDischarge="INDIRECT_CHARGE_DIRECT_DISCHARGE_HX";
    public const string TankInTankDirect="TANK_IN_TANK_DIRECT_CHARGE";
    public const string TankInTankIndirect="TANK_IN_TANK_INDIRECT_HX_CHARGE";
    /// <summary>Potable DHW mass, physically isolated from the heating buffer.</summary>
    public string PhysicalStorageId { get; init; } = string.Empty;
    public TankInTankRuntime.InnerTank? TankInTank { get; init; }
    public EawHourlyDhwDemand? DhwDemand { get; init; }
    /// <summary>Separate, explicitly authored source loop / tank loop HX; absent for direct topology.</summary>
    public FiniteHeatExchangerRuntime.Definition? ChargeExchanger { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DhwHeatRecovery.Boundary? ZoneHeatRecovery {get;init;}
    public void Validate()
    {
        if(Topology!=IdealDirectSeries && Topology!=IndirectChargeDirectDischarge &&
           Topology!=TankInTankDirect && Topology!=TankInTankIndirect)
            throw new ArgumentException("REPAIR93-STO-001: unsupported storage topology.");
        if((Topology==IdealDirectSeries || Topology==TankInTankDirect) && ChargeExchanger is not null)
            throw new ArgumentException("REPAIR93-STO-002: direct connection cannot silently include an exchanger.");
        if(Topology==IndirectChargeDirectDischarge || Topology==TankInTankIndirect)
        {
            if(ChargeExchanger is null)
                throw new ArgumentException("REPAIR93-STO-003: indirect charge requires finite exchanger authoring.");
            ChargeExchanger.Validate();
        }
        if(Topology==TankInTankDirect || Topology==TankInTankIndirect)
        {
            if(TankInTank is null)
                throw new ArgumentException("REPAIR94-STO-001: combined topology requires potable tank data.");
            TankInTank.Validate();
            DhwDemand?.Validate();
        }
        else if(DhwDemand is not null)
            throw new ArgumentException("REPAIR95-DHW-003: DHW draw contract requires tank-in-tank mode.");
        else if(TankInTank is not null)
            throw new ArgumentException("REPAIR94-STO-002: legacy tank topology cannot acquire implicit potable inventory.");
        if(!string.IsNullOrEmpty(PhysicalStorageId))
            StorageIdentity.Validate(PhysicalStorageId);
        Physical.Validate();
        if(ZoneHeatRecovery is {} recovery)
        {
            DhwHeatRecovery.Validate(recovery);
            if(TankInTank is null)throw new ArgumentException("HF5 storage recovery requires tank-in-tank");
        }
        if(!double.IsFinite(InitialTemperatureCelsius)||!double.IsFinite(ChargeTargetTemperatureCelsius)||
           !double.IsFinite(ChargeSourceTemperatureCelsius)||
           InitialTemperatureCelsius<Physical.MinimumTemperatureCelsius||InitialTemperatureCelsius>Physical.MaximumTemperatureCelsius||
           ChargeTargetTemperatureCelsius<Physical.MinimumTemperatureCelsius||ChargeTargetTemperatureCelsius>Physical.MaximumTemperatureCelsius||
           ChargeSourceTemperatureCelsius<ChargeTargetTemperatureCelsius||
           string.IsNullOrWhiteSpace(Provenance))
            throw new ArgumentException("REPAIR92-STO-002: invalid temperatures or provenance.");
    }
}
