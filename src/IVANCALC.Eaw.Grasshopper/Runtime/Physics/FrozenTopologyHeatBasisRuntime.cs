using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stage 5E deliberately separates physical hardware identity from the H505x
/// method component. No device is created from an aggregated normative energy value.
/// The editor freezes these declarations before Calculate; a physical device must also
/// occur independently in the hourly device ledger to become a verified match.</summary>
public static class FrozenTopologyHeatBasisRuntime
{
    public const string AuditOnly="AUDIT_ONLY";
    public const string RebaseVerified="REBASE_VERIFIED";
    public const string Boundary="H505X_BRIDGE_NON_CERTIFYING; STATIC_TOPOLOGY_ONLY; PHYSICAL_ISO_BASIS_REBASE_REQUIRES_ZERO_UNMET; NO_ADDITIVE_POSTING";

    public sealed record ZoneBasis(string ZoneId,IReadOnlyList<double> BaselineHeatingKwh,
        IReadOnlyList<double> PhysicalHeatingKwh,IReadOnlyList<double> BaselineCoolingKwh,
        IReadOnlyList<double> PhysicalCoolingKwh)
    {
        public double HeatingDeltaKwh=>PhysicalHeatingKwh.Sum()-BaselineHeatingKwh.Sum();
        public double CoolingDeltaKwh=>PhysicalCoolingKwh.Sum()-BaselineCoolingKwh.Sum();
    }
    public sealed record Result(string Status,string Policy,bool AppliedToH505x,
        string TopologyStatus,IReadOnlyList<string> AuthoredDeviceIds,
        IReadOnlyList<string> MissingPhysicalDeviceIds,IReadOnlyList<ZoneBasis> Zones,
        EpbThermalBalanceResult SelectedThermalBasis,string Boundary);

    private static void Require(bool ok,string code,string reason)
    {
        if(!ok)throw new InvalidOperationException($"EN3-5E-{code}: {reason}");
    }
    /// <summary>R6: parse individually authored physical pumps, not H505x
    /// pump categories. Each row has 12 fields:
    /// PumpId|HYDRAULIC_PUMP:PumpId|CircuitIds|Services|InstallationZoneId|
    /// DesignVolumeFlowM3s|DesignPressurePa|RatedElectricalKw|MotorHeatLocation|
    /// NativeComponentPath|ZoneManagerDeviceEvidence|FrozenTopologyEvidence.
    /// Services use Heating/Cooling/Dhw. No kWh is inferred from static data.</summary>
    public static IReadOnlyList<IVANCALC.Eaw.Orchestration.NativePumpSourceClosure.FrozenPump>
        ParseZoneManagerPumps(string? text,string systemSetId)
    {
        return ParseR6PumpsInternal(text,systemSetId);
    }
    private static IReadOnlyList<IVANCALC.Eaw.Orchestration.NativePumpSourceClosure.FrozenPump>
        ParseR6PumpsInternal(string? text,string systemSetId)
    {
        if(string.IsNullOrWhiteSpace(text))
            return Array.Empty<IVANCALC.Eaw.Orchestration.NativePumpSourceClosure.FrozenPump>();
        Require(!string.IsNullOrWhiteSpace(systemSetId),"R6P-101","system set ID required");
        var pumps=new List<IVANCALC.Eaw.Orchestration.NativePumpSourceClosure.FrozenPump>();
        foreach(var raw in text.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            var part=raw.Split('|',StringSplitOptions.TrimEntries);
            Require(part.Length==12,"R6P-102","pump entry requires 12 fields");
            var services=new List<IVANCALC.Eaw.Orchestration.NativePumpSourceClosure.Service>();
            foreach(var token in part[3].Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
            {
                Require(Enum.TryParse<IVANCALC.Eaw.Orchestration.NativePumpSourceClosure.Service>(token,false,out var service),
                    "R6P-103","pump service must be Heating/Cooling/Dhw");
                services.Add(service);
            }
            double flow=0, pressure=0, rated=0;
            Require(double.TryParse(part[5],System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,out flow) &&
                double.TryParse(part[6],System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,out pressure) &&
                double.TryParse(part[7],System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,out rated),
                "R6P-104","pump numerical inputs must use invariant decimal separator");
            pumps.Add(new(part[0],part[1],systemSetId,
                part[2].Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries),
                services,part[4],flow,pressure,rated,part[8],part[9],part[10],part[11],
                "ZONE_MANAGER:SYSTEMS:PUMPS"));
        }
        IVANCALC.Eaw.Orchestration.NativePumpSourceClosure.ValidateFrozenRoster(pumps);
        return pumps.AsReadOnly();
    }

    /// <summary>R8 typed controls from the SAME frozen Zone Manager system set.
    /// PUMP|Id|factor|normativeEvidence|networkEvidence|motorLoss|controlLaw|topology
    /// CIRCUIT|PumpId|CircuitId|deltaT_K|density_kgm3|cp_JkgK|physicsEvidence
    /// No default hydraulic coefficient or national factor is introduced.</summary>
    public static (IReadOnlyList<IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.PumpControl> Pumps,
        IReadOnlyList<IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.CircuitControl> Circuits)
        ParseZoneManagerR8Hydraulics(string? text,
            IReadOnlyList<IVANCALC.Eaw.Orchestration.NativePumpSourceClosure.FrozenPump> roster)
    {

        if(string.IsNullOrWhiteSpace(text))return (Array.Empty<IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.PumpControl>(),Array.Empty<IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.CircuitControl>());
        var pumps=new List<IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.PumpControl>();
        var circuits=new List<IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.CircuitControl>();
        double Number(string s,string label)
        {
            Require(double.TryParse(s,System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,out var value)&&double.IsFinite(value),
                "R8H-102",label+" requires finite invariant numeric value");
            return value;
        }
        foreach(var line in text.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            var x=line.Split('|',StringSplitOptions.TrimEntries);
            if(x[0]=="PUMP")
            {
                Require(x.Length==8,"R8H-103","PUMP row requires eight fields");
                pumps.Add(new IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.PumpControl(x[1],Number(x[2],"factor"),x[3],x[4],x[5],x[6],x[7]));
            }
            else if(x[0]=="CIRCUIT")
            {
                Require(x.Length==7,"R8H-104","CIRCUIT row requires seven fields");
                circuits.Add(new IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.CircuitControl(x[1],x[2],Number(x[3],"dT"),
                    Number(x[4],"density"),Number(x[5],"cp"),x[6]));
            }
            else Require(false,"R8H-105","unknown hydraulic control row");
        }
        IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.Validate(roster,pumps,circuits);
        return (pumps.AsReadOnly(),circuits.AsReadOnly());
    }

    /// <summary>R9 frozen routing evidence: PumpId|HYDRAULIC_NETWORK:...|MotorZoneCircuitId; ...
    /// Shared pump headers require independently verified mixing. This configuration
    /// contains NO hourly demand and cannot substitute for the native thermal solver.
    /// </summary>
    public static IReadOnlyList<IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator.PumpRouting>
        ParseZoneManagerR9PumpRouting(string? text,
        IReadOnlyList<IVANCALC.Eaw.Orchestration.NativePumpSourceClosure.FrozenPump> roster)
    {
        if(string.IsNullOrWhiteSpace(text))return Array.Empty<IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator.PumpRouting>();
        var result=new List<IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator.PumpRouting>();
        foreach(var line in text.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            var parts=line.Split('|',StringSplitOptions.TrimEntries);
            Require(parts.Length==3,"R9R-101","pump routing requires PumpId|MixingEvidence|ZoneCircuitId (empty permitted)");
            var pump=roster.SingleOrDefault(x=>x.PumpId==parts[0]);
            Require(pump is not null,"R9R-102","routing must bind a frozen physical pump");
            Require(parts[1].StartsWith("HYDRAULIC_NETWORK:",StringComparison.Ordinal),
                "R9R-103","routing mixing evidence must originate in hydraulic network");
            if(pump!.CircuitIds.Count>1)
                Require(parts[1].StartsWith("HYDRAULIC_NETWORK:VERIFIED_FULLY_MIXED_HEADER:",StringComparison.Ordinal),
                    "R9R-104","shared pump requires independent common-header mixing evidence");
            var zoneCircuit=string.IsNullOrWhiteSpace(parts[2])?null:parts[2];
            Require(zoneCircuit is null || pump.CircuitIds.Contains(zoneCircuit,StringComparer.Ordinal),
                "R9R-105","motor zone heat route is not one of pump circuits");
            result.Add(new(parts[0],parts[1],zoneCircuit));
        }
        Require(result.Select(x=>x.PumpId).Distinct(StringComparer.Ordinal).Count()==result.Count &&
            roster.Select(x=>x.PumpId).ToHashSet(StringComparer.Ordinal)
                .SetEquals(result.Select(x=>x.PumpId)),
            "R9R-106","routing must cover each physical pump exactly once");
        return result.AsReadOnly();
    }

    public static IReadOnlyList<EawERealDevice> ParseZoneManagerInventory(string? text,string systemSetId)
    {
        if(string.IsNullOrWhiteSpace(text))return Array.Empty<EawERealDevice>();
        Require(!string.IsNullOrWhiteSpace(systemSetId),"101","stable source System Set ID required");
        // Each row: DeviceId|Owner|EquipmentNodeId|ZoneId,ZoneId|UnitCount|ScenarioId|NormativeComponentPath
        // Last two fields can be empty only together. Never infer an identity from a system preset.
        var result=new List<EawERealDevice>();
        foreach(var raw in text.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            var parts=raw.Split('|',StringSplitOptions.TrimEntries);
            Require(parts.Length==7,"102","expected seven fields DeviceId|Owner|Node|Zones|Count|Scenario|Component");
            Require(int.TryParse(parts[4],out var units),"103","device count must be integer");
            var zones=parts[3].Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            var device=new EawERealDevice(parts[0],parts[1],parts[2],systemSetId,zones,units,
                parts[5],parts[6],"ZONE_MANAGER:SYSTEMS:DEVICES");
            device.Validate();result.Add(device);
        }
        ValidateTopology(result);
        return result.AsReadOnly();
    }
    public static void ValidateTopology(IReadOnlyList<EawERealDevice> devices)
    {
        ArgumentNullException.ThrowIfNull(devices);
        foreach(var d in devices){ArgumentNullException.ThrowIfNull(d);d.Validate();}
        Require(devices.Select(d=>d.DeviceId).Distinct(StringComparer.Ordinal).Count()==devices.Count,
            "105","duplicate physical DeviceId in frozen topology");
        Require(devices.Select(d=>d.EquipmentNodeId).Distinct(StringComparer.Ordinal).Count()==devices.Count,
            "106","equipment node reused by multiple canonical devices");
        Require(devices.Where(d=>d.HasNativeBinding).Select(d=>(d.ScenarioId,d.NormativeComponentPath))
            .Distinct().Count()==devices.Count(d=>d.HasNativeBinding),"107",
            "two real devices claim same native H505x component; aggregate split is not evidence");
    }
    public static IReadOnlyList<EawDNativeDeviceBinding> NativeBindings(
        IReadOnlyList<EawERealDevice> devices)
    {
        ValidateTopology(devices);
        return devices.Where(d=>d.HasNativeBinding).Select(d=>
        {
            Require(d.UnitCount==1,"108","multiple physical units cannot claim an exclusive normative component");
            return new EawDNativeDeviceBinding(d.ScenarioId,d.NormativeComponentPath,
                d.DeviceId,d.Owner,$"ZONE_MANAGER:EXCLUSIVE_DEVICE:STAGE5E:{d.SystemSetId}:{d.EquipmentNodeId}");
        }).ToArray();
    }
    private static IReadOnlyList<double> MonthSeries(EpbThermalBalanceZoneResult z,bool heat)
    {
        var values=z.Months.OrderBy(m=>m.Month).ToArray();
        Require(values.Length==12 && values.Select(x=>x.Month).SequenceEqual(Enumerable.Range(1,12)),
            "109","expected complete canonical monthly thermal calendar");
        var samples=values.Select(m=>heat?m.HeatingNeedKilowattHours:m.CoolingNeedKilowattHours).ToArray();
        Require(samples.All(x=>double.IsFinite(x)&&x>=-1e-7),"110","invalid useful thermal need");
        return samples;
    }
    public static Result Reconcile(EawIso52016HourlyMaterialization materialization,
        EpbThermalBalanceResult baseline,
        En15316Part2PhysicalCalculateRuntime.Projection? physical,
        EawBuildingSystems? systems)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(baseline);
        baseline.Validate();
        physical?.PhysicalThermalBalance.Validate();
        var policy=systems?.PhysicalHeatBasisPolicy ?? AuditOnly;
        Require(policy is AuditOnly or RebaseVerified,"111","unsupported frozen heat-basis policy");
        var declared=systems?.PhysicalDeviceNodes ?? Array.Empty<EawERealDevice>();
        ValidateTopology(declared);
        var allowed=materialization.InputsByZoneId.Keys.ToHashSet(StringComparer.Ordinal);
        foreach(var device in declared)
            Require(device.ZoneIds.All(allowed.Contains),"112","device serves zone outside source model");
        var physicalIds=physical?.Building.Devices.Select(d=>d.DeviceId).ToArray() ?? Array.Empty<string>();
        var physicalDevices=physical?.Building.Devices.ToDictionary(d=>d.DeviceId,StringComparer.Ordinal);
        foreach(var device in declared)
            if(physicalDevices is not null && physicalDevices.TryGetValue(device.DeviceId,out var actual))
                Require(actual.Owner==device.Owner,"113","physical ledger owner differs from frozen topology");
        var missing=physicalIds.Except(declared.Select(d=>d.DeviceId),StringComparer.Ordinal).ToArray();
        var phantom=declared.Where(d=>physicalDevices is not null&&!physicalDevices.ContainsKey(d.DeviceId))
            .Select(d=>d.DeviceId).ToArray();
        if(declared.Count>0&&physical is null)
            Require(policy==AuditOnly,"114","rebase requires physical hourly device ledger");
        var topology=physical is null?"NO_PHYSICAL_DEVICE_LEDGER":
            missing.Length==0&&phantom.Length==0&&declared.All(d=>d.UnitCount==1)?"ALL_PHYSICAL_DEVICES_ACCOUNTED":
            "PARTIAL_OR_UNMATCHED_DEVICE_TOPOLOGY";
        var rows=new List<ZoneBasis>();
        if(physical is not null)
        {
            var baseZones=baseline.Zones.ToDictionary(z=>z.ZoneId,StringComparer.Ordinal);
            var physZones=physical.PhysicalThermalBalance.Zones.ToDictionary(z=>z.ZoneId,StringComparer.Ordinal);
            Require(baseZones.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(physZones.Keys),
                "115","baseline and source-coupled ISO52016 use different zone sets");
            Require(baseZones.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(allowed),
                "116","thermal-zone coverage differs from input zone set");
            foreach(var id in baseZones.Keys.OrderBy(x=>x,StringComparer.Ordinal))
                rows.Add(new ZoneBasis(id,MonthSeries(baseZones[id],true),MonthSeries(physZones[id],true),
                    MonthSeries(baseZones[id],false),MonthSeries(physZones[id],false)));
        }
        var apply=policy==RebaseVerified;
        if(apply)
        {
            if(physical is null)throw new InvalidOperationException("EN3-5E-117: physical coupled ISO52016 solution required for rebase");
            Require(topology=="ALL_PHYSICAL_DEVICES_ACCOUNTED","118",
                "real device topology must account for all physical devices before rebase");
            Require(physical.Building.HeatingUnmetKwh.Concat(physical.Building.CoolingUnmetKwh)
                .All(v=>double.IsFinite(v)&&Math.Abs(v)<=1e-7),"119",
                "unmet zone load makes delivered heat an invalid substitute for useful heat need");
            Require(physical.Zones.All(z=>z.Hours.All(h=>
                Math.Abs(h.RequiredHeatingKwh-h.DeliveredHeatingKwh)<=1e-7 &&
                Math.Abs(h.RequiredCoolingKwh-h.DeliveredCoolingKwh)<=1e-7)),"120",
                "hourly demand and delivery disagree; H505x heat-basis rebase prohibited");
            Require(rows.Count==allowed.Count,"121","not all zones have matched physical monthly thermal needs");
            var annualHours=materialization.InputsByZoneId.Values.First().AnnualHours;
            Require(physical.Building.StepCount==annualHours &&
                physical.Building.HeatingUnmetKwh.Count==annualHours &&
                physical.Building.CoolingUnmetKwh.Count==annualHours &&
                physical.Zones.All(z=>z.Hours.Count==annualHours),"123",
                "missing or truncated hourly physical energy/comfort trace");
        }
        return new Result(physical is null?"BASELINE_ONLY_PHYSICAL_NOT_AVAILABLE":
            apply?"PHYSICAL_ISO_HEAT_BASIS_SELECTED_NON_CERTIFYING":
            "BASELINE_H505X_WITH_PHYSICAL_DELTA_AUDIT",policy,apply,topology,
            declared.Select(d=>d.DeviceId).ToArray(),missing,rows.AsReadOnly(),
            apply?physical!.PhysicalThermalBalance:baseline,Boundary);
    }
}
