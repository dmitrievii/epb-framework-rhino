using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using R6=IVANCALC.Eaw.Orchestration.NativePumpSourceClosure;
using R7=IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicAdapter;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// R8: native deterministic one-hour hydraulic operating-point solver for an
/// EXPLICIT frozen equivalent-resistance network and a controlled constant
/// design delta-T. This is a constrained physical model, not proof of an
/// arbitrary real pipe network, not a reconstruction of H505x monthly totals,
/// and not another electricity ledger. All operating points pass unchanged
/// through the single R7/R3 operator and R6/R4/R5 audits.
/// </summary>
public static class NativeHourlyHydraulicSolver
{
    /// <summary>One circuit's independently authored water properties and DESIGN
    /// temperature difference. At a one-hour thermal duty E [kWh] with a fully
    /// active hour, Vdot=E*3.6e6/(rho*cp*dT*3600). Network has verified equivalent
    /// quadratic resistance Δp=DesignPressure*(Vdot_total/DesignFlow)^2.
    /// This model is admissible only for an explicitly authored variable-speed
    /// pump operating at full hours when thermal delivery is requested.
    /// </summary>
    public sealed record CircuitControl(string PumpId,string CircuitId,
        double DesignDeltaTemperatureK,double DensityKgM3,double SpecificHeatJkgK,
        string CircuitPhysicsEvidence);
    public sealed record PumpControl(string PumpId,double ResolvedExpenditureFactor,
        string NormativeCoefficientEvidence,string NetworkCurveEvidence,
        string MotorLossDestination,string ControlEvidence,string FrozenTopologyEvidence);
    public sealed record Output(IReadOnlyList<R7.NativeOperatingPoint> Points,
        IReadOnlyList<string> Blockers)
    {
        public bool Complete=>Blockers.Count==0&&Points.Count>0;
    }
    private static void Check(bool condition,string code)
    {
        if(!condition)throw new InvalidOperationException("EN15316-STAGE72R8-"+code);
    }
    private static bool Near(double a,double b) => double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static void Validate(IReadOnlyList<R6.FrozenPump> pumps,
        IReadOnlyList<PumpControl> controls,IReadOnlyList<CircuitControl> circuits)
    {
        R6.ValidateFrozenRoster(pumps);
        ArgumentNullException.ThrowIfNull(controls);
        ArgumentNullException.ThrowIfNull(circuits);
        Check(controls.All(x=>x is not null)&&circuits.All(x=>x is not null),"NULL_CONTROL");
        Check(controls.Select(x=>x.PumpId).Distinct(StringComparer.Ordinal).Count()==controls.Count,
            "DUPLICATE_PUMP_CONTROL");
        Check(circuits.Select(x=>x.CircuitId).Distinct(StringComparer.Ordinal).Count()==circuits.Count,
            "DUPLICATE_CIRCUIT_CONTROL");
        Check(controls.Select(x=>x.PumpId).ToHashSet(StringComparer.Ordinal)
            .SetEquals(pumps.Select(x=>x.PumpId)),"PUMP_CONTROL_TOPOLOGY_INCOMPLETE");
        Check(circuits.Select(x=>x.CircuitId).ToHashSet(StringComparer.Ordinal)
            .SetEquals(pumps.SelectMany(x=>x.CircuitIds)),"CIRCUIT_CONTROL_TOPOLOGY_INCOMPLETE");
        foreach(var p in pumps)
        {
            var c=controls.Single(x=>x.PumpId==p.PumpId);
            Check(c.FrozenTopologyEvidence==p.FrozenTopologyEvidence,
                "CONTROL_TOPOLOGY_MISMATCH");
            Check(double.IsFinite(c.ResolvedExpenditureFactor)&&c.ResolvedExpenditureFactor>=1,
                "PUMP_EXPENDITURE_FACTOR_INVALID");
            Check(!string.IsNullOrWhiteSpace(c.NormativeCoefficientEvidence)&&
                (c.NormativeCoefficientEvidence.StartsWith("H5056:",StringComparison.Ordinal)||
                 c.NormativeCoefficientEvidence.StartsWith("H5058:",StringComparison.Ordinal)||
                 c.NormativeCoefficientEvidence.StartsWith("EN15316:",StringComparison.Ordinal)),
                "NORMATIVE_FACTOR_SOURCE_UNVERIFIED");
            Check(!string.IsNullOrWhiteSpace(c.NetworkCurveEvidence)&&
                c.NetworkCurveEvidence.StartsWith("HYDRAULIC_NETWORK:",StringComparison.Ordinal),
                "NETWORK_RESISTANCE_SOURCE_MISSING");
            Check(c.ControlEvidence=="VARIABLE_SPEED_QUADRATIC_FULL_HOUR_WHEN_DEMANDED",
                "UNSUPPORTED_CONTROL_LAW");
            Check(c.MotorLossDestination is "FLUID" or "ZONE" or "AMBIENT",
                "MOTOR_LOSS_DESTINATION_UNKNOWN");
            // R6's FLUID location means ALL heat to fluid, not just shaft work.
            // A motor with losses outside fluid must use its explicit split.
            Check(p.MotorHeatLocation=="SOURCE_EXPLICIT" ||
                (p.MotorHeatLocation=="FLUID" && c.MotorLossDestination=="FLUID"),
                "MOTOR_LOSS_LOCATION_INCONSISTENT");
            foreach(var id in p.CircuitIds)
            {
                var flow=circuits.Single(x=>x.CircuitId==id);
                Check(flow.PumpId==p.PumpId,"CIRCUIT_PUMP_LINK_MISMATCH");
                Check(double.IsFinite(flow.DesignDeltaTemperatureK)&&flow.DesignDeltaTemperatureK>0 &&
                    double.IsFinite(flow.DensityKgM3)&&flow.DensityKgM3>0 &&
                    double.IsFinite(flow.SpecificHeatJkgK)&&flow.SpecificHeatJkgK>0 &&
                    !string.IsNullOrWhiteSpace(flow.CircuitPhysicsEvidence)&&
                    flow.CircuitPhysicsEvidence.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal),
                    "CIRCUIT_THERMOPHYSICAL_SOURCE_INVALID");
            }
        }
    }

    /// <summary>Produces complete year from independently calculated source
    /// circuit thermal delivery. It does not generate missing circuit loads,
    /// temperature differences, pipe network parameters or H5050 components.
    /// If a plan has nonzero circuit pump heat, the exact independent heat
    /// partitions must match the solved pump (R6 enforces this afterwards).
    /// </summary>
    public static Output Solve(IReadOnlyList<R6.FrozenPump> pumps,
        IReadOnlyList<PumpControl> controls,IReadOnlyList<CircuitControl> circuits,
        IReadOnlyDictionary<ClimateBasis,P.Plan> plans)
    {
        R6.ValidateFrozenRoster(pumps);
        ArgumentNullException.ThrowIfNull(controls);
        ArgumentNullException.ThrowIfNull(circuits);
        ArgumentNullException.ThrowIfNull(plans);
        var blockers=new List<string>();
        if(pumps.Count==0)blockers.Add("FROZEN_PUMPS_MISSING");
        if(controls.Count==0)blockers.Add("FROZEN_HYDRAULIC_NETWORK_CONTROLS_MISSING");
        if(circuits.Count==0)blockers.Add("FROZEN_CIRCUIT_THERMOPHYSICAL_INPUTS_MISSING");
        if(plans.Count!=2||!plans.ContainsKey(ClimateBasis.Site)||
            !plans.ContainsKey(ClimateBasis.Reference))
            blockers.Add("NATIVE_TWO_CLIMATE_HOURLY_THERMAL_CIRCUITS_MISSING");
        if(blockers.Count>0)return new(Array.Empty<R7.NativeOperatingPoint>(),blockers);
        Validate(pumps,controls,circuits);
        var controlsByPump=controls.ToDictionary(x=>x.PumpId,StringComparer.Ordinal);
        var physics=circuits.ToDictionary(x=>x.CircuitId,StringComparer.Ordinal);
        var points=new List<R7.NativeOperatingPoint>();
        foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
        {
            var plan=plans[climate];
            ArgumentNullException.ThrowIfNull(plan);
            Check(plan.Climate==climate&&plan.Year>=1900&&plan.Year<=2200,
                "SOURCE_PLAN_CLIMATE_INVALID");
            var count=DateTime.IsLeapYear(plan.Year)?8784:8760;
            Check(plan.PhysicalPumpHours is null,"EXISTING_PUMP_OWNER_CANNOT_BE_OVERWRITTEN");
            var expectedCount=(long)count*circuits.Count;
            Check(plan.Circuits.Count==expectedCount,"NATIVE_CIRCUIT_YEAR_INCOMPLETE");
            var map=new Dictionary<(int,string),P.Hour>();
            foreach(var h in plan.Circuits)
            {
                ArgumentNullException.ThrowIfNull(h);
                Check(h.HourIndex>=0&&h.HourIndex<count&&
                    physics.TryGetValue(h.CircuitId,out var ph)&&ph.PumpId==h.PumpId,
                    "UNKNOWN_HOURLY_CIRCUIT");
                Check(h.PumpElectricKwh==0,"CIRCUIT_PUMP_ELECTRICITY_ALREADY_POSTED");
                Check(pumps.Single(x=>x.PumpId==h.PumpId).Services.Contains(
                    (R6.Service)(int)h.Service),"CIRCUIT_SERVICE_LINK_MISMATCH");
                Check(double.IsFinite(h.TerminalUsefulKwh)&&h.TerminalUsefulKwh>=0 &&
                    double.IsFinite(h.DistributionExchangeKwh)&&h.DistributionExchangeKwh>=0 &&
                    double.IsFinite(h.SourceThermalKwh)&&h.SourceThermalKwh>=0,
                    "NONFINITE_THERMAL_DELIVERY");
                Check(double.IsFinite(h.PumpHeatToFluidKwh)&&h.PumpHeatToFluidKwh>=0 &&
                    double.IsFinite(h.PumpHeatToZoneKwh)&&h.PumpHeatToZoneKwh>=0,
                    "INVALID_THERMAL_PUMP_FEEDBACK");
                var lhs=h.Service==P.Service.Cooling?h.SourceThermalKwh:
                    h.SourceThermalKwh+h.PumpHeatToFluidKwh;
                var rhs=h.TerminalUsefulKwh+h.DistributionExchangeKwh+
                    (h.Service==P.Service.Cooling?h.PumpHeatToFluidKwh:0);
                Check(Near(lhs,rhs),"SOURCE_THERMAL_FIRST_LAW_NOT_CLOSED");
                Check(map.TryAdd((h.HourIndex,h.CircuitId),h),"DUPLICATE_HOURLY_CIRCUIT");
            }
            foreach(var p in pumps)
            {
                Check(plan.FrozenTopologyEvidence==p.FrozenTopologyEvidence,
                    "FROZEN_SOURCE_TOPOLOGY_MISMATCH");
                var ctrl=controlsByPump[p.PumpId];
                for(var hour=0;hour<count;hour++)
                {
                    double flow=0;
                    foreach(var circuitId in p.CircuitIds)
                    {
                        if(!map.TryGetValue((hour,circuitId),out var circuit))
                            throw new InvalidOperationException("EN15316-STAGE72R8-MISSING_CIRCUIT_HOUR");
                        var spec=physics[circuitId];
                        // Delivery is a REAL thermal circuit result: useful
                        // terminal heat + thermal pipe exchange. Do not infer
                        // distribution losses or demand from monthly totals.
                        var duty=circuit.TerminalUsefulKwh+circuit.DistributionExchangeKwh;
                        var computed=duty*1000/(spec.DensityKgM3*spec.SpecificHeatJkgK*
                            spec.DesignDeltaTemperatureK); // kWh -> m³/s (3600 cancels)
                        Check(double.IsFinite(computed)&&computed>=0,
                            "INVALID_COMPUTED_FLOW");
                        flow+=computed;
                    }
                    Check(double.IsFinite(flow)&&flow<=p.DesignVolumeFlowM3s*(1+1e-8),
                        "DESIGN_FLOW_EXCEEDED");
                    // Explicit quadratic network curve, NO static elevation head
                    // added for a closed hydronic circuit.
                    var pressure=flow==0?0:p.DesignPressurePa*
                        Math.Pow(flow/p.DesignVolumeFlowM3s,2);
                    var duration=flow==0?0:1;
                    var hydraulicKw=pressure*flow/1000;
                    var electricKwh=hydraulicKw*ctrl.ResolvedExpenditureFactor*duration;
                    Check(electricKwh<=p.RatedElectricalKw*duration+1e-8,
                        "PUMP_RATING_EXCEEDED");
                    var motorLoss=electricKwh-hydraulicKw*duration;
                    Check(motorLoss>=-1e-9,"NEGATIVE_MOTOR_LOSS");
                    var fluid=hydraulicKw*duration+(ctrl.MotorLossDestination=="FLUID"?motorLoss:0);
                    var zone=ctrl.MotorLossDestination=="ZONE"?motorLoss:0;
                    var ambient=ctrl.MotorLossDestination=="AMBIENT"?motorLoss:0;
                    // No silent rewrite of ISO52016 / distribution heat traces.
                    // Reject any missing thermodynamic feedback at the source.
                    var sourceRows=p.CircuitIds.Select(id=>map[(hour,id)]).ToArray();
                    Check(Near(sourceRows.Sum(x=>x.PumpHeatToFluidKwh),fluid)&&
                        Near(sourceRows.Sum(x=>x.PumpHeatToZoneKwh),zone),
                        "NATIVE_THERMAL_PUMP_FEEDBACK_NOT_CLOSED");
                    points.Add(new R7.NativeOperatingPoint(climate,plan.Year,hour,p.PumpId,
                        pressure,flow,duration,ctrl.ResolvedExpenditureFactor,fluid,zone,ambient,
                        ctrl.NormativeCoefficientEvidence,
                        "NATIVE_HOURLY:STAGE72R8:"+climate+":"+p.PumpId+":"+plan.Year));
                }
            }
        }
        return new(points.AsReadOnly(),Array.Empty<string>());
    }
}
