using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 7.2R6: production ingress contract, NOT an independent EN 15316/H505x engine.
/// Physical pump nodes are authored and frozen upstream. Pump hourly electricity
/// comes ONLY from an actual hourly hydraulic solver or independently supplied
/// interval meter series. The adapter never interpolates monthly H505x kWh,
/// invents missing operating hours, or writes another H5050 ledger entry.
/// </summary>
public static class NativePumpSourceClosure
{
    public enum Service { Heating, Cooling, Dhw }
    public enum SourceKind { IntervalMeter, NativeHourlyHydraulics }

    /// <summary>Project-stable equipment node, never derived from a H505x category.
    /// CircuitIds and Services specify actual links; all associated evidence is
    /// frozen before Calculate. Multiple services may share one PumpId.</summary>
    public sealed record FrozenPump(string PumpId, string EquipmentNodeId,
        string SystemSetId, IReadOnlyList<string> CircuitIds,
        IReadOnlyList<Service> Services, string InstallationZoneId,
        double DesignVolumeFlowM3s, double DesignPressurePa,
        double RatedElectricalKw, string MotorHeatLocation,
        string NativeComponentPath, string DeviceIdentityEvidence,
        string FrozenTopologyEvidence, string Origin);

    /// <summary>Source-specific one-hour receipt. For NativeHourlyHydraulics,
    /// ExpenditureFactor is resolved in the existing national/native pump method,
    /// not chosen here. Heat components are explicit kWh (no arbitrary shares).
    /// AmbientHeatKwh makes the first-law boundary explicit even for pumps outside
    /// conditioned rooms. SourceRunEvidence identifies the actual simulation/meter.
    /// OperatingHours is the interval active time, not an annual hours estimate.</summary>
    public sealed record HourlySource(ClimateBasis Climate,int Year,int HourIndex,
        string PumpId,SourceKind Source,double ElectricKwh,
        double HeatToFluidKwh,double HeatToZoneKwh,double AmbientHeatKwh,
        double PressurePa,double VolumeFlowM3s,double OperatingHours,
        double ExpenditureFactor,string SourceRunEvidence);

    public sealed record Result(bool SourceHourlyClosure,bool NativeH5050PumpClosure,
        IReadOnlyDictionary<ClimateBasis,P.Plan> SourceDrivenPlans,
        IReadOnlyList<PumpOwnershipClosure.FrozenNativeBinding> NativeBindings,
        IReadOnlyList<string> Blockers)
    {
        // Full H5050 electricity closure includes EVERY non-pump native device and
        // requires a separate successful Stage72R5 complete-device audit.
        // A pump-only result is NEVER independently a full H5050 approval.
        public bool ProductionH5050Closed => false;
        public bool PumpSourceAndNativeMatched => SourceHourlyClosure &&
            NativeH5050PumpClosure && Blockers.Count==0;
    }

    private static void Require(bool ok,string code)
    {
        if(!ok)throw new InvalidOperationException("EN15316-STAGE72R6-"+code);
    }
    private static bool Near(double a,double b) => double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static void ValidateFrozenRoster(IReadOnlyList<FrozenPump> pumps)
    {
        ArgumentNullException.ThrowIfNull(pumps);
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var nodes=new HashSet<string>(StringComparer.Ordinal);
        var circuitOwners=new Dictionary<string,string>(StringComparer.Ordinal);
        var nativePaths=new HashSet<string>(StringComparer.Ordinal);
        foreach(var p in pumps)
        {
            if(p is null)throw new InvalidOperationException("EN15316-STAGE72R6-INVALID_FROZEN_PUMP");
            Require(!string.IsNullOrWhiteSpace(p.PumpId) &&
                !string.IsNullOrWhiteSpace(p.EquipmentNodeId) &&
                p.EquipmentNodeId.StartsWith("HYDRAULIC_PUMP:",StringComparison.Ordinal) &&
                !string.IsNullOrWhiteSpace(p.SystemSetId) &&
                p.CircuitIds is {Count:>0} && p.CircuitIds.All(x=>!string.IsNullOrWhiteSpace(x)) &&
                p.Services is {Count:>0} && p.Services.All(Enum.IsDefined) &&
                p.Services.Distinct().Count()==p.Services.Count &&
                !string.IsNullOrWhiteSpace(p.InstallationZoneId) &&
                double.IsFinite(p.DesignVolumeFlowM3s) && p.DesignVolumeFlowM3s>0 &&
                double.IsFinite(p.DesignPressurePa) && p.DesignPressurePa>0 &&
                double.IsFinite(p.RatedElectricalKw) && p.RatedElectricalKw>0 &&
                p.MotorHeatLocation is "FLUID" or "ZONE" or "AMBIENT" or "SOURCE_EXPLICIT" &&
                !string.IsNullOrWhiteSpace(p.NativeComponentPath) &&
                !string.IsNullOrWhiteSpace(p.DeviceIdentityEvidence) &&
                p.DeviceIdentityEvidence.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal) &&
                !string.IsNullOrWhiteSpace(p.FrozenTopologyEvidence) &&
                !string.IsNullOrWhiteSpace(p.Origin) &&
                p.Origin.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal),
                "INVALID_FROZEN_PUMP");
            Require(ids.Add(p.PumpId)&&nodes.Add(p.EquipmentNodeId)&&
                nativePaths.Add(p.NativeComponentPath),"DUPLICATE_PHYSICAL_PUMP_OR_NATIVE_PATH");
            Require(p.EquipmentNodeId=="HYDRAULIC_PUMP:"+p.PumpId,
                "PUMP_NODE_IDENTITY_MISMATCH");
            Require(!p.Services.Contains(Service.Cooling)||p.Services.Count==1,
                "HOT_COLD_SHARED_PUMP_TOPOLOGY");
            foreach(var circuit in p.CircuitIds)
                Require(circuitOwners.TryAdd(circuit,p.PumpId),"CIRCUIT_ASSIGNED_TO_MULTIPLE_PUMPS");
        }
    }

    private static double ElectricEnergy(HourlySource h,FrozenPump p)
    {
        Require(h.Source is SourceKind.IntervalMeter or SourceKind.NativeHourlyHydraulics &&
            double.IsFinite(h.ElectricKwh)&&h.ElectricKwh>=0 &&
            double.IsFinite(h.HeatToFluidKwh)&&h.HeatToFluidKwh>=0 &&
            double.IsFinite(h.HeatToZoneKwh)&&h.HeatToZoneKwh>=0 &&
            double.IsFinite(h.AmbientHeatKwh)&&h.AmbientHeatKwh>=0 &&
            double.IsFinite(h.PressurePa)&&h.PressurePa>=0 &&
            double.IsFinite(h.VolumeFlowM3s)&&h.VolumeFlowM3s>=0 &&
            double.IsFinite(h.OperatingHours)&&h.OperatingHours>=0&&h.OperatingHours<=1 &&
            double.IsFinite(h.ExpenditureFactor)&&h.ExpenditureFactor>=0 &&
            !string.IsNullOrWhiteSpace(h.SourceRunEvidence),"INVALID_HOURLY_SOURCE");
        Require(h.Source==SourceKind.IntervalMeter
            ? h.SourceRunEvidence.StartsWith("METER:",StringComparison.Ordinal)
            : h.SourceRunEvidence.StartsWith("NATIVE_HOURLY:",StringComparison.Ordinal),
            "SOURCE_PROVENANCE_NOT_DECLARED");
        Require(h.ElectricKwh<=p.RatedElectricalKw*h.OperatingHours+1e-8,
            "ELECTRICITY_EXCEEDS_FROZEN_RATING");
        Require(h.OperatingHours>0 || (h.VolumeFlowM3s==0&&h.PressurePa==0),
            "INACTIVE_PUMP_WITH_NONZERO_HYDRAULICS");
        Require(h.VolumeFlowM3s<=p.DesignVolumeFlowM3s*(1+1e-8),
            "FLOW_EXCEEDS_FROZEN_DESIGN");
        Require(Near(h.ElectricKwh,h.HeatToFluidKwh+h.HeatToZoneKwh+h.AmbientHeatKwh),
            "PUMP_FIRST_LAW_NOT_CLOSED");
        switch(p.MotorHeatLocation)
        {
            case "FLUID": Require(h.HeatToZoneKwh==0&&h.AmbientHeatKwh==0,"MOTOR_HEAT_LOCATION_MISMATCH");break;
            case "ZONE": Require(h.HeatToFluidKwh==0&&h.AmbientHeatKwh==0,"MOTOR_HEAT_LOCATION_MISMATCH");break;
            case "AMBIENT":Require(h.HeatToFluidKwh==0&&h.HeatToZoneKwh==0,"MOTOR_HEAT_LOCATION_MISMATCH");break;
        }
        var hydraulic = EffectiveEpbDistributionPumpEquations.HydraulicPowerKwFromPaM3s(
            h.PressurePa,h.VolumeFlowM3s)*h.OperatingHours;
        Require(h.ElectricKwh+1e-8>=hydraulic,"HYDRAULIC_WORK_EXCEEDS_ELECTRICITY");
        if(h.Source==SourceKind.NativeHourlyHydraulics)
        {
            Require(h.ExpenditureFactor>=1,"NATIVE_EXPENDITURE_FACTOR_INVALID");
            var computed=EffectiveEpbDistributionPumpEquations.PumpElectricityKwh(
                hydraulic,h.ExpenditureFactor);
            Require(Near(h.ElectricKwh,computed),"NATIVE_PUMP_OPERATOR_MISMATCH");
        }
        return h.ElectricKwh;
    }

    /// <summary>
    /// Bind ONLY complete source hours to already computed 8760/8784 source circuits.
    /// No remapping or H5050 posting. The H5050 proof is conditional on native
    /// components with independently established single-device identity.
    /// </summary>
    public static Result Bind(IReadOnlyList<FrozenPump> roster,
        IReadOnlyList<HourlySource> sourceHours,
        IReadOnlyDictionary<ClimateBasis,P.Plan> existingPlans,H5050Result? native)
    {
        ValidateFrozenRoster(roster);
        ArgumentNullException.ThrowIfNull(sourceHours);
        ArgumentNullException.ThrowIfNull(existingPlans);
        var blockers=new HashSet<string>(StringComparer.Ordinal);
        var plans=new Dictionary<ClimateBasis,P.Plan>();
        var bindings=new List<PumpOwnershipClosure.FrozenNativeBinding>();
        if(roster.Count==0)
            return new(false,false,plans,bindings,new[]{"NO_ZONE_MANAGER_PHYSICAL_PUMPS"});
        if(existingPlans.Count!=2||!existingPlans.ContainsKey(ClimateBasis.Site)||
           !existingPlans.ContainsKey(ClimateBasis.Reference))
            blockers.Add("SOURCE_NATIVE_TWO_CLIMATE_THERMAL_PLANS_MISSING");
        if(sourceHours.Count==0)blockers.Add("SOURCE_HOURLY_PUMP_OUTPUTS_MISSING");
        if(blockers.Count>0)
            return new(false,false,plans,bindings,blockers.OrderBy(x=>x).ToArray());
        Require(sourceHours.All(x=>x is not null),"NULL_HOURLY_SOURCE");
        Require(sourceHours.All(x=>x.Climate is ClimateBasis.Site or ClimateBasis.Reference),
            "INVALID_SOURCE_CLIMATE");
        var snapshots=sourceHours.GroupBy(x=>x.Climate).ToDictionary(x=>x.Key,x=>x.ToArray());
        var sourceRunPair=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
        {
            var plan=existingPlans[climate];
            Require(plan.Climate==climate && plan.PhysicalPumpHours is null,
                "PHYSICAL_PLAN_ALREADY_OWNED");
            var nh=DateTime.IsLeapYear(plan.Year)?8784:8760;
            var hours=snapshots.GetValueOrDefault(climate) ?? Array.Empty<HourlySource>();
            Require(hours.Length==roster.Count*nh,"HOURLY_DEVICE_SERIES_INCOMPLETE");
            var byPump=hours.GroupBy(x=>x.PumpId).ToDictionary(x=>x.Key,x=>x.ToArray(),StringComparer.Ordinal);
            Require(byPump.Keys.ToHashSet(StringComparer.Ordinal)
                .SetEquals(roster.Select(x=>x.PumpId)),"SOURCE_PUMP_ROSTER_DIFFERENT");
            var referenced=plan.Circuits.GroupBy(x=>x.PumpId)
                .ToDictionary(x=>x.Key,x=>x.ToArray(),StringComparer.Ordinal);
            Require(referenced.Keys.ToHashSet(StringComparer.Ordinal)
                .SetEquals(roster.Select(x=>x.PumpId)),"PHYSICAL_CIRCUIT_ROSTER_DIFFERENT");
            var physical=new List<P.PhysicalPumpHour>(roster.Count*nh);
            foreach(var pump in roster)
            {
                Require(pump.FrozenTopologyEvidence==plan.FrozenTopologyEvidence,
                    "FROZEN_TOPOLOGY_MISMATCH");
                var circuits=referenced[pump.PumpId];
                Require(circuits.Select(x=>x.CircuitId).Distinct(StringComparer.Ordinal)
                    .ToHashSet(StringComparer.Ordinal).SetEquals(pump.CircuitIds),
                    "CIRCUIT_LINKS_DIFFER_FROM_ZONE_MANAGER");
                Require(circuits.Select(x=>(Service)(int)x.Service).Distinct().ToHashSet()
                    .SetEquals(pump.Services),"SERVICE_LINKS_DIFFER_FROM_ZONE_MANAGER");
                Require(circuits.All(x=>x.PumpElectricKwh==0),"DOUBLE_CIRCUIT_PUMP_ELECTRICITY");
                var series=byPump[pump.PumpId];
                Require(series.All(x=>x.Climate==climate&&x.Year==plan.Year &&
                    x.HourIndex>=0&&x.HourIndex<nh),"SOURCE_HOUR_CALENDAR_MISMATCH");
                Require(series.Select(x=>x.HourIndex).Distinct().Count()==nh,
                    "SOURCE_HOURLY_DUPLICATE_OR_GAP");
                Require(series.Select(x=>x.SourceRunEvidence).Distinct(StringComparer.Ordinal).Count()==1,
                    "SOURCE_RUN_EVIDENCE_CHANGED");
                Require(series.Select(x=>x.Source).Distinct().Count()==1,
                    "SOURCE_METHOD_CHANGED_IN_YEAR");
                var run=series[0].SourceRunEvidence;
                if(sourceRunPair.TryGetValue(pump.PumpId,out var otherRun))
                    Require(otherRun!=run,"SITE_REFERENCE_SOURCE_RUN_NOT_INDEPENDENT");
                else sourceRunPair.Add(pump.PumpId,run);
                foreach(var h in series.OrderBy(x=>x.HourIndex))
                {
                    var energy=ElectricEnergy(h,pump);
                    physical.Add(new(h.HourIndex,h.PumpId,energy,
                        h.HeatToFluidKwh,h.HeatToZoneKwh,pump.DeviceIdentityEvidence));
                }
            }
            // Source-fed heat-to-fluid/room must equal explicitly reported
            // circuit thermal traces. Do not infer a fractional service split.
            var byKey=plan.Circuits.GroupBy(x=>(x.HourIndex,x.PumpId))
                .ToDictionary(x=>x.Key,x=>(Fluid:x.Sum(y=>y.PumpHeatToFluidKwh),
                    Zone:x.Sum(y=>y.PumpHeatToZoneKwh)));
            foreach(var h in physical)
            {
                Require(byKey.TryGetValue((h.HourIndex,h.PumpId),out var thermal) &&
                    Near(h.HeatToFluidKwh,thermal.Fluid)&&Near(h.HeatToZoneKwh,thermal.Zone),
                    "SOURCE_PHYSICAL_THERMAL_PARTITION_MISMATCH");
            }
            plans.Add(climate,plan with {PhysicalPumpHours=physical.AsReadOnly()});
        }
        // A user-authored binding is not adequate for national admission.
        // The source-native components must independently carry the very SAME
        // pump ID and separate frozen device provenance. Missing components are
        // blockers, never manufactured from the 8760 source kWh.
        if(native is null || !native.IsCalculated || native.RealSiteClimate is null ||
            native.RealReferenceClimate is null)
            blockers.Add("NATIVE_REAL_H5050_CLIMATE_PAIR_MISSING");
        else
            foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
            {
                var scenario=climate==ClimateBasis.Site?native.RealSiteClimate:native.RealReferenceClimate;
                foreach(var pump in roster)
                {
                    var found=scenario!.Ledger.Flows.Where(x=>!x.IsExport &&
                        x.Carrier==H5050EnergyCarrier.Electricity)
                        .SelectMany(x=>x.NativeAuxiliaryComponents)
                        .Where(x=>x.SourceComponentPath==pump.NativeComponentPath).ToArray();
                    if(found.Length!=1 || !found[0].IsSingleDeviceVerified ||
                       found[0].PhysicalDeviceId!=pump.PumpId ||
                       found[0].FrozenDeviceEvidence!=pump.DeviceIdentityEvidence)
                    {
                        blockers.Add(climate+":NATIVE_DEVICE_SOURCE_IDENTITY_MISSING_OR_AMBIGUOUS");
                        continue;
                    }
                    // Do not confuse a matching label with a matching energy
                    // flow. The native component is already posted to H5050.
                    var component=found[0];
                    var sourcePlan=plans[climate];
                    for(int month=0;month<12;month++)
                    {
                        var physicalKwh=sourcePlan.PhysicalPumpHours!
                            .Where(x=>x.PumpId==pump.PumpId &&
                                new DateTime(sourcePlan.Year,1,1).AddHours(x.HourIndex).Month==month+1)
                            .Sum(x=>x.ElectricKwh);
                        Require(Near(physicalKwh,component.MonthlyKilowattHours[month]),
                            "NATIVE_PUMP_KWH_DIFFERENCE");
                    }
                    bindings.Add(new(climate,pump.PumpId,pump.NativeComponentPath,
                        pump.FrozenTopologyEvidence,pump.DeviceIdentityEvidence));
                }
            }
        return new(true,blockers.Count==0,plans,bindings.AsReadOnly(),
            blockers.OrderBy(x=>x,StringComparer.Ordinal).ToArray());
    }
}
