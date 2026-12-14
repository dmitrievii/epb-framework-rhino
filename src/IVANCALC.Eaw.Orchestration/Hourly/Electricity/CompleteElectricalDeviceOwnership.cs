using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 7.2R5: fail-closed source/device lineage gate over the REAL SITE and
/// REFERENCE H5050 IMPORTED-ELECTRICITY rows. No new kWh, no reassignment of
/// a national component and no pump split by service thermal load. A successful
/// gate is a narrow ELECTRICAL device-ownership statement, not complete EPB
/// normative acceptance or an automatic Zone Manager source adapter.
/// </summary>
public static class CompleteElectricalDeviceOwnership
{
    public enum ElectricalDeviceKind { Pump, Fan, GeneratorAuxiliary, OtherElectricalDevice }

    /// <summary>Independent frozen physical equipment mapping. Identical device/path/
    /// evidence must be present independently in the national native component.
    /// This record alone cannot upgrade an aggregate category to physical identity.</summary>
    public sealed record FrozenDeviceBinding(
        ClimateBasis Climate, string DeviceId, ElectricalDeviceKind Kind,
        string NativeComponentPath, string FrozenTopologyEvidence,
        string IndependentDeviceEvidence);

    public sealed record VerifiedDeviceMonth(ClimateBasis Climate, string DeviceId,
        ElectricalDeviceKind Kind, string NativeComponentPath, int MonthIndex,
        double NativePostedElectricityKwh);

    public sealed record Result(bool AllImportedElectricityDeviceOwned,
        IReadOnlyList<VerifiedDeviceMonth> VerifiedDeviceMonths,
        IReadOnlyList<string> Blockers)
    {
        public double SiteAnnualVerifiedElectricityKwh => VerifiedDeviceMonths
            .Where(x => x.Climate == ClimateBasis.Site).Sum(x => x.NativePostedElectricityKwh);
    }

    private static void Require(bool valid, string code)
    {
        if (!valid) throw new InvalidOperationException("EN15316-STAGE72R5-" + code);
    }
    private static bool Near(double a, double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b) <= 1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static Result Audit(IntegratedPhysicalAuditResult physical,
        PumpOwnershipClosure.Result? pumpAudit, H5050Result? native,
        IReadOnlyList<FrozenDeviceBinding> frozenDevices)
    {
        ArgumentNullException.ThrowIfNull(physical);
        ArgumentNullException.ThrowIfNull(frozenDevices);
        var blockers = new HashSet<string>(StringComparer.Ordinal);
        var verified = new List<VerifiedDeviceMonth>();
        if (pumpAudit is null || !pumpAudit.PhysicalPumpsMatchedToNativeComponents)
            blockers.Add("R4_CANONICAL_PUMP_TO_NATIVE_MATCH_MISSING");
        if (physical.ThermalScenarios.Count!=2 ||
            !physical.ThermalScenarios.ContainsKey(ClimateBasis.Site) ||
            !physical.ThermalScenarios.ContainsKey(ClimateBasis.Reference) ||
            physical.ThermalScenarios.Values.Any(x=>!x.IndependentlyReceiptedPhysicalPumps))
            blockers.Add("INDEPENDENT_PHYSICAL_PUMP_CLIMATE_PAIR_MISSING");
        if (native is null || !native.IsCalculated || native.RealSiteClimate is null ||
            native.RealReferenceClimate is null)
            blockers.Add("NATIVE_REAL_CLIMATE_PAIR_MISSING");
        if (blockers.Count>0)
            return new(false,verified.AsReadOnly(),blockers.OrderBy(x=>x).ToArray());

        Require(frozenDevices.All(x=>x is not null &&
            x.Climate is ClimateBasis.Site or ClimateBasis.Reference &&
            Enum.IsDefined(x.Kind) &&
            !string.IsNullOrWhiteSpace(x.DeviceId) &&
            !string.IsNullOrWhiteSpace(x.NativeComponentPath) &&
            !string.IsNullOrWhiteSpace(x.FrozenTopologyEvidence) &&
            !string.IsNullOrWhiteSpace(x.IndependentDeviceEvidence)),
            "INVALID_FROZEN_DEVICE_BINDING");
        var byClimate = frozenDevices.GroupBy(x=>x.Climate)
            .ToDictionary(x=>x.Key,x=>x.ToArray());
        var pair = new Dictionary<ClimateBasis,Dictionary<string,FrozenDeviceBinding>>();
        foreach(var (climate, scenario) in new[] {
            (ClimateBasis.Site, native!.RealSiteClimate!),
            (ClimateBasis.Reference,native.RealReferenceClimate!) })
        {
            var expectedTopology=physical.ThermalScenarios[climate].FrozenTopologyEvidence;
            var bindings=byClimate.GetValueOrDefault(climate) ?? Array.Empty<FrozenDeviceBinding>();
            var byId=new Dictionary<string,FrozenDeviceBinding>(StringComparer.Ordinal);
            var byPath=new Dictionary<string,FrozenDeviceBinding>(StringComparer.Ordinal);
            foreach(var binding in bindings)
            {
                Require(binding.FrozenTopologyEvidence==expectedTopology,
                    "FROZEN_TOPOLOGY_MISMATCH");
                Require(byId.TryAdd(binding.DeviceId,binding) &&
                    byPath.TryAdd(binding.NativeComponentPath,binding),
                    "DUPLICATE_DEVICE_OR_SOURCE_OWNER");
            }
            pair[climate]=byId;
            var paths = new HashSet<string>(StringComparer.Ordinal);
            // Entire imported-electricity scope: a H5056/H5058 auxiliary
            // decomposition alone is NOT a proof against overlaps with e.g.
            // ventilation, generator auxiliaries or operational electricity.
            var electricity = scenario.Ledger.Flows.Where(f=>
                !f.IsExport && f.Carrier==H5050EnergyCarrier.Electricity &&
                f.EnergyKilowattHours.AnnualSum>1e-12).ToArray();
            if (electricity.Length==0)blockers.Add(climate+":IMPORTED_ELECTRICITY_SOURCE_ROWS_MISSING");
            foreach(var flow in electricity)
            {
                if(flow.NativeAuxiliaryComponents.Count==0)
                {
                    blockers.Add(climate+":UNDECOMPOSED_ELECTRICAL_FLOW");
                    continue;
                }
                // Source-native decomposition must equal the immutable national
                // parent flow in EACH month, including zeros and leap years.
                H5050NativeAuxiliaryProvenance.Validate(flow.EnergyKilowattHours,
                    flow.NativeAuxiliaryComponents);
                foreach(var component in flow.NativeAuxiliaryComponents)
                {
                    Require(paths.Add(component.SourceComponentPath),
                        "NATIVE_PATH_POSTED_IN_MULTIPLE_FLOWS");
                    if (!byPath.TryGetValue(component.SourceComponentPath,out var owner))
                    {
                        blockers.Add(climate+":UNMAPPED_NATIVE_ELECTRICAL_COMPONENT");
                        continue;
                    }
                    if (!component.IsSingleDeviceVerified ||
                        component.PhysicalDeviceId!=owner.DeviceId ||
                        component.FrozenDeviceEvidence!=owner.IndependentDeviceEvidence)
                    {
                        blockers.Add(climate+":INDEPENDENT_NATIVE_DEVICE_IDENTITY_NOT_PROVEN");
                        continue;
                    }
                    if (owner.Kind==ElectricalDeviceKind.Pump)
                    {
                        var months=pumpAudit!.VerifiedMonths.Where(x=>x.Climate==climate &&
                            x.PumpId==owner.DeviceId &&
                            x.NativeComponentPath==component.SourceComponentPath).ToArray();
                        if (months.Length!=12 || months.Any(x=>!Near(
                            x.NativePostedKwh,component.MonthlyKilowattHours[x.MonthIndex])) ||
                            !physical.ThermalScenarios[climate].PhysicalPumpMonths
                                .Any(x=>x.PumpId==owner.DeviceId))
                        {
                            blockers.Add(climate+":PUMP_R4_PHYSICAL_OWNERSHIP_MISMATCH");
                            continue;
                        }
                    }
                    else if(physical.ThermalScenarios[climate].PhysicalPumpMonths
                        .Any(x=>x.PumpId==owner.DeviceId))
                    {
                        blockers.Add(climate+":PUMP_RELABELED_AS_OTHER_DEVICE");
                        continue;
                    }
                    for(int m=0;m<12;m++)verified.Add(new(climate,owner.DeviceId,
                        owner.Kind,component.SourceComponentPath,m,component.MonthlyKilowattHours[m]));
                }
            }
            if (!paths.SetEquals(byPath.Keys))
                blockers.Add(climate+":DEVICE_ROSTER_NOT_EXACTLY_SOURCE_COVERED");
            var physicalPumpIds=physical.ThermalScenarios[climate].PhysicalPumpMonths
                .Select(x=>x.PumpId).ToHashSet(StringComparer.Ordinal);
            var rosterPumps=byId.Values.Where(x=>x.Kind==ElectricalDeviceKind.Pump)
                .Select(x=>x.DeviceId).ToHashSet(StringComparer.Ordinal);
            if (!rosterPumps.SetEquals(physicalPumpIds))
                blockers.Add(climate+":PHYSICAL_PUMP_ROSTER_NOT_EXACTLY_COVERED");
            if (flowAnnual(verified,climate) > electricity.Sum(f=>f.EnergyKilowattHours.AnnualSum)+1e-7)
                blockers.Add(climate+":DEVICE_SUM_EXCEEDS_IMPORT");
            if (!Near(flowAnnual(verified,climate),
                electricity.Sum(f=>f.EnergyKilowattHours.AnnualSum)))
                blockers.Add(climate+":NATIVE_ELECTRICITY_NOT_ALL_DEVICE_OWNED");
        }
        if (!pair[ClimateBasis.Site].Keys.ToHashSet(StringComparer.Ordinal)
            .SetEquals(pair[ClimateBasis.Reference].Keys))
            blockers.Add("SITE_REFERENCE_DEVICE_ROSTER_DIFFERENT");
        foreach(var (id, site) in pair[ClimateBasis.Site])
            if(pair[ClimateBasis.Reference].TryGetValue(id,out var reference) &&
                (site.Kind!=reference.Kind ||
                 site.NativeComponentPath!=reference.NativeComponentPath ||
                 site.IndependentDeviceEvidence!=reference.IndependentDeviceEvidence))
                blockers.Add("SITE_REFERENCE_FROZEN_DEVICE_IDENTITY_DIFFERENT");
        var list=blockers.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        return new(list.Length==0,verified.AsReadOnly(),list);
    }
    private static double flowAnnual(IEnumerable<VerifiedDeviceMonth> list,ClimateBasis climate) =>
        list.Where(x=>x.Climate==climate).Sum(x=>x.NativePostedElectricityKwh);
}
