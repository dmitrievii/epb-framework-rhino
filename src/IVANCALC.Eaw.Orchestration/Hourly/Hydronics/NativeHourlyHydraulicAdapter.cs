using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.TechnicalSystems;
using R6 = IVANCALC.Eaw.Orchestration.NativePumpSourceClosure;
using Thermal = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 7.2R7: non-posting producer of physical one-pump/hour evidence from
/// ACTUAL native hydraulic operating points. Electricity uses the R3 effective
/// EN 15316 / H505x pump operator. This is not an hourly reconstruction of
/// monthly H5056/H5058 values, a hydraulic solver, or a second H5050 ledger.
/// The calling native solver supplies the resolved effort factor and the three
/// explicit energy destinations; no national coefficients are guessed here.
/// </summary>
public static class NativeHourlyHydraulicAdapter
{
    /// <summary>One observed/solved physical pump operating interval (one hour).
    /// OperatingHours in [0,1] is the ACTUAL active duration, NOT the national
    /// monthly annualized operating hours. Thermal transfers are independently
    /// resolved at the physical pump boundary, not assigned to services pro rata.
    /// NativeCoefficientEvidence points to the source of the resolved coefficient.
    /// </summary>
    public sealed record NativeOperatingPoint(
        ClimateBasis Climate,int Year,int HourIndex,string PumpId,
        double PressurePa,double VolumeFlowM3s,double OperatingHours,
        double ResolvedExpenditureFactor,
        double HeatToFluidKwh,double HeatToZoneKwh,double AmbientHeatKwh,
        string NativeCoefficientEvidence,string SourceRunEvidence);

    public sealed record Output(IReadOnlyList<R6.HourlySource> Sources,
        IReadOnlyList<string> SourceLineage,IReadOnlyList<string> Blockers)
    {
        public bool Complete => Sources.Count>0 && Blockers.Count==0;
    }

    private static void Require(bool condition,string code)
    {
        if(!condition)throw new InvalidOperationException("EN15316-STAGE72R7-"+code);
    }
    private static bool Near(double a,double b) => double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    /// <summary>Only processes a COMPLETE native-year source for each climate.
    /// It is impossible to manufacture a valid year from H505x monthly totals.
    /// If source data is missing, return HOLD, not 8760 artificial operating points.
    /// Existing circuit plans must come from an independent physical solver.
    /// </summary>
    public static Output Produce(IReadOnlyList<R6.FrozenPump> pumps,
        IReadOnlyList<NativeOperatingPoint> raw,
        IReadOnlyDictionary<ClimateBasis,Thermal.Plan> thermalPlans)
    {
        R6.ValidateFrozenRoster(pumps);
        ArgumentNullException.ThrowIfNull(raw);
        ArgumentNullException.ThrowIfNull(thermalPlans);
        var blockers=new List<string>();
        if(pumps.Count==0)blockers.Add("FROZEN_PHYSICAL_PUMPS_MISSING");
        if(raw.Count==0)blockers.Add("NATIVE_HOURLY_HYDRAULIC_OPERATION_MISSING");
        if(thermalPlans.Count!=2 || !thermalPlans.ContainsKey(ClimateBasis.Site) ||
            !thermalPlans.ContainsKey(ClimateBasis.Reference))
            blockers.Add("NATIVE_SOURCE_TWO_CLIMATE_CIRCUIT_PLANS_MISSING");
        if(blockers.Count>0)
            return new(Array.Empty<R6.HourlySource>(),Array.Empty<string>(),blockers.AsReadOnly());
        var deviceSet=pumps.Select(x=>x.PumpId).ToHashSet(StringComparer.Ordinal);
        var totalHours=thermalPlans.Values.Sum(x=>DateTime.IsLeapYear(x.Year)?8784:8760);
        Require(raw.Count==pumps.Count*totalHours,"RAW_YEAR_COUNT_MISMATCH");
        Require(raw.All(x=>x is not null),"NULL_SOURCE_POINT");
        Require(raw.All(x=>deviceSet.Contains(x.PumpId)),"UNAUTHORED_PUMP_SOURCE");
        var converted=new List<R6.HourlySource>(raw.Count);
        var lineage=new List<string>();
        foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
        {
            var plan=thermalPlans[climate];
            Require(plan is not null && plan.Climate==climate &&
                plan.Year>=1900&&plan.Year<=2200 &&
                !string.IsNullOrWhiteSpace(plan.FrozenTopologyEvidence),"INVALID_SOURCE_PLAN");
            var nh=DateTime.IsLeapYear(plan!.Year)?8784:8760;
            var scenario=raw.Where(x=>x.Climate==climate).ToArray();
            Require(scenario.Length==nh*pumps.Count,"CLIMATE_RAW_YEAR_INCOMPLETE");
            foreach(var pump in pumps)
            {
                Require(pump.FrozenTopologyEvidence==plan.FrozenTopologyEvidence,
                    "SOURCE_TOPOLOGY_MISMATCH");
                var hours=scenario.Where(x=>x.PumpId==pump.PumpId).ToArray();
                Require(hours.Length==nh,"DEVICE_RAW_YEAR_INCOMPLETE");
                Require(hours.All(x=>x.Year==plan.Year&&x.HourIndex>=0&&x.HourIndex<nh),
                    "NATIVE_SOURCE_CALENDAR_MISMATCH");
                Require(hours.Select(x=>x.HourIndex).Distinct().Count()==nh,
                    "NATIVE_SOURCE_DUPLICATE_OR_MISSING_HOUR");
                Require(hours.Select(x=>x.SourceRunEvidence).Distinct(StringComparer.Ordinal).Count()==1 &&
                    hours.All(x=>!string.IsNullOrWhiteSpace(x.SourceRunEvidence) &&
                    x.SourceRunEvidence.StartsWith("NATIVE_HOURLY:",StringComparison.Ordinal)),
                    "NATIVE_SOURCE_RUN_CHANGED_OR_UNIDENTIFIED");
                Require(hours.Select(x=>x.NativeCoefficientEvidence)
                    .Distinct(StringComparer.Ordinal).Count()==1 &&
                    hours.All(x=>!string.IsNullOrWhiteSpace(x.NativeCoefficientEvidence) &&
                       (x.NativeCoefficientEvidence.StartsWith("H5056:",StringComparison.Ordinal)||
                        x.NativeCoefficientEvidence.StartsWith("H5058:",StringComparison.Ordinal)||
                        x.NativeCoefficientEvidence.StartsWith("EN15316:",StringComparison.Ordinal))),
                    "NATIVE_COEFFICIENT_SOURCE_NOT_TRACED");
                var run=hours[0].SourceRunEvidence;
                // Distinct source run IDs for SITE and REFERENCE verified downstream
                // by R6; no reuse of SITE climate data permitted.
                lineage.Add(climate+":"+pump.PumpId+":"+run+":"+
                    hours[0].NativeCoefficientEvidence);
                foreach(var hour in hours.OrderBy(x=>x.HourIndex))
                {
                    Require(new[]{hour.PressurePa,hour.VolumeFlowM3s,
                        hour.OperatingHours,hour.ResolvedExpenditureFactor,
                        hour.HeatToFluidKwh,hour.HeatToZoneKwh,hour.AmbientHeatKwh}
                        .All(double.IsFinite),"NONFINITE_HYDRAULIC_SOURCE");
                    Require(hour.PressurePa>=0&&hour.VolumeFlowM3s>=0&&
                        hour.OperatingHours>=0&&hour.OperatingHours<=1 &&
                        hour.ResolvedExpenditureFactor>=1 &&
                        hour.HeatToFluidKwh>=0&&hour.HeatToZoneKwh>=0&&
                        hour.AmbientHeatKwh>=0,"INVALID_HYDRAULIC_SOURCE");
                    Require(hour.VolumeFlowM3s<=pump.DesignVolumeFlowM3s*(1+1e-8) &&
                        hour.PressurePa<=pump.DesignPressurePa*(1+1e-8),
                        "DESIGN_HYDRAULIC_LIMIT_EXCEEDED");
                    if(hour.OperatingHours==0)
                        Require(hour.PressurePa==0&&hour.VolumeFlowM3s==0,
                            "OFF_PUMP_HAS_HYDRAULIC_WORK");
                    // The existing single R3 operator computes hydraulic work and
                    // electricity, including the 1000 W/kW unit conversion.
                    var hydraulic=EffectiveEpbDistributionPumpEquations.HydraulicPowerKwFromPaM3s(
                        hour.PressurePa,hour.VolumeFlowM3s)*hour.OperatingHours;
                    var electric=EffectiveEpbDistributionPumpEquations.PumpElectricityKwh(
                        hydraulic,hour.ResolvedExpenditureFactor);
                    Require(electric<=pump.RatedElectricalKw*hour.OperatingHours+1e-8,
                        "RATED_PUMP_POWER_EXCEEDED");
                    // Mechanical energy delivered to the fluid cannot be released
                    // wholly into the motor zone or outdoors. Explicit motor/drive
                    // losses may be split only if the native solver resolves them.
                    Require(hour.HeatToFluidKwh+1e-8>=hydraulic,
                        "HYDRAULIC_WORK_MISSING_FROM_FLUID");
                    Require(Near(electric,hour.HeatToFluidKwh+
                        hour.HeatToZoneKwh+hour.AmbientHeatKwh),
                        "ELECTRIC_PUMP_FIRST_LAW_NOT_CLOSED");
                    if(electric==0)
                        Require(hour.HeatToFluidKwh==0&&hour.HeatToZoneKwh==0&&
                            hour.AmbientHeatKwh==0,"INACTIVE_PUMP_HAS_HEAT");
                    converted.Add(new R6.HourlySource(climate,plan.Year,hour.HourIndex,
                        hour.PumpId,R6.SourceKind.NativeHourlyHydraulics,electric,
                        hour.HeatToFluidKwh,hour.HeatToZoneKwh,hour.AmbientHeatKwh,
                        hour.PressurePa,hour.VolumeFlowM3s,hour.OperatingHours,
                        hour.ResolvedExpenditureFactor,run));
                }
            }
        }
        return new(converted.AsReadOnly(),lineage.AsReadOnly(),Array.Empty<string>());
    }
}
