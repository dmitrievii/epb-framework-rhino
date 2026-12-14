using System;
using System.Collections.Generic;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Compatibility API: calculations are executed only by Hydronics.FixedSpeedParallelHydronicNetworkSolver. Retain nested DTO types and public signatures.</summary>
public static class En15316SharedHydraulicsRuntime
{
    public const string Boundary="RESEARCH_FIXED_SPEED_QUADRATIC_PUMP_PARALLEL_NETWORK; " +
        "ELECTRICITY_DISTRIBUTION_ONLY; PUMP_HEAT_NOT_COUPLED_TO_WATER; NO_H505X_POSTING";

    public sealed record Hour(int Index,double TotalFlowM3h,double CommonHeadLossKpa,
        double PumpHeadKpa,double ParallelHeadKpa,double HydraulicPowerW,
        double ElectricalPowerW,double DutyFraction,double ElectricalKwh,
        IReadOnlyDictionary<string,double> BranchFlowM3h,
        double PressureResidualKpa,double MassResidualM3h);

    public static Hour Solve(EawHydraulicNetwork network,
        IReadOnlyDictionary<string,double> zoneRequestKwh,
        IReadOnlyDictionary<string,EawHourlyC4HydronicBoundary> emitters,
        int i,int n,double hours=1d)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Hydronics.FixedSpeedParallelHydronicNetworkSolver.Solve(network,zoneRequestKwh,emitters,i,n,hours);
}
