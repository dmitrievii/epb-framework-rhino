using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Diagnostics;
namespace IVANCALC.Eaw.Normative.At2025.H5058_1;
public sealed record H5058SharedCoolingBranch(ZoneId ZoneId,H5058Eq1To18MonthlyLedger Ledger);
/// <summary>Nonposting allocation, common generation and optional common auxiliary calculation; no carrier closure.</summary>
public sealed record H5058SharedCoolingReceipt(string GeneratorId,IReadOnlyList<H5058SharedCoolingBranch> Branches,
    H5058Eq19To25GenerationLedger Generation,IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool SourceInputsClosed=>false;
    public string Admission=>IndependentFinal is not null?"INDEPENDENT_EQ1_64_NONPOSTING_HOLD":IndependentPumpSettlement is not null?"INDEPENDENT_EQ32_60_NONPOSTING_HOLD":Auxiliary is null?"SHARED_EQ1_25_NONPOSTING_HOLD":"SHARED_EQ1_64_NONPOSTING_HOLD";
    public IReadOnlyList<H5058SharedPeriodCheck> PeriodChecks {get;init;}=Array.Empty<H5058SharedPeriodCheck>();
    public IReadOnlyList<H5058SharedCapacityCheck> CapacityChecks {get;init;}=Array.Empty<H5058SharedCapacityCheck>();
    public H5058SharedAuxiliaryReceipt? Auxiliary {get;init;}
    public string? AuxiliaryHold {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5058IndependentPumpReceipt? IndependentPumpSettlement {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5058Eq61To64FinalLedger? IndependentFinal {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5058Eq26To31AuxiliaryLedger? IndependentHeatRejectionAndRoomFans {get;init;}
}

public sealed record H5058SharedPeriodCheck(ZoneId ZoneId,int Month,double CoolingDays,double CorrectedDemandKwh,double RltCharacteristicKwh,double UnallocatedKwh)
{
    public bool PositiveLoadWithoutPeriod=>CoolingDays<=1e-12&&(CorrectedDemandKwh>1e-8||RltCharacteristicKwh>1e-8);
}
public sealed record H5058SharedCapacityCheck(int Month,double RequiredKwh,double FullCalendarMaximumKwh)
{
    public double MinimumShortfallKwh=>Math.Max(0,RequiredKwh-FullCalendarMaximumKwh);
}
public sealed record H5058SharedRoomFan(ZoneId ZoneId,double DailyHours,MonthlyValues<DaysPerMonth> UsageDays,MonthlyValues<EnergyKWh> Electricity);
public sealed record H5058SharedAuxiliaryReceipt(H5058Eq26To31AuxiliaryLedger HeatRejectionAndRoomFans,H5058Eq32To60PumpLedger Pumps,H5058Eq61To64FinalLedger Final,IReadOnlyList<H5058SharedRoomFan> RoomFans)
{
    public bool SourceInputsClosed=>false;
}

/// <summary>Null ZoneId denotes the one common RLT water circuit. Static circuits belong to individual zones.</summary>
public sealed record H5058IndependentPumpDefinition(string Id,ZoneId? ZoneId,H5058PumpCircuitDefinition Circuit);
public sealed record H5058IndependentPumpLedger(string Id,ZoneId? ZoneId,H5058PumpCircuitLedger Ledger);
public sealed record H5058IndependentPumpReceipt(IReadOnlyList<H5058IndependentPumpLedger> Circuits,MonthlyValues<EnergyKWh> StaticElectricity,MonthlyValues<EnergyKWh> RltElectricity)
{
    public bool SourceInputsClosed=>false;
}
