using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>EN 15316-2:2017 Clause 6.4.4, Equations (13)-(14), or
/// Annex B.14 sourced decentralized-equipment fan/running auxiliaries.
/// Independently reported research electricity ONLY. NEVER an H5050/H5056 final-energy summand.
/// Static authoring and provenance freeze in Zone Manager; no implicit schedules.
/// Annex B.12 control-actuator power is reference-only, not invented energy.</summary>
public static class En15316Part2AuxiliaryRuntime
{

    public sealed record FrozenAuxiliary(string DeviceId,string Basis,string Category,double UnitPowerW,
        int UnitCount,IReadOnlyList<double> MonthlyOperationHours,string PowerSource,string HoursSource,
        string? ActuatorCategory,double? ActuatorReferencePowerW,string? ActuatorPowerSource);

    public sealed record AuxiliaryMonth(int Month,double Hours,double EnergyKwh,string Source);

    public sealed record AuxiliarySystemResult(string DeviceId,string Category,string Source,
        IReadOnlyList<AuxiliaryMonth> Months,double AnnualEnergyKwh);

    public static IReadOnlyDictionary<string,string> Parse(string text)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316EmissionAuxiliaryEnergyModel.Parse(text);

    public static FrozenAuxiliary Freeze(string deviceId,string config,string applicability,string dataBasis,string authority)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316EmissionAuxiliaryEnergyModel.Freeze(deviceId,config,applicability,dataBasis,authority);

    public static AuxiliarySystemResult Compute(FrozenAuxiliary frozen)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316EmissionAuxiliaryEnergyModel.Compute(frozen);
}
