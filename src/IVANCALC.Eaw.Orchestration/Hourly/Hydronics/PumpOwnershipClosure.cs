using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 7.2R4: source-exact NON-POSTING link from one physical device-hour
/// electricity receipt to one already posted H5050 electricity component.
/// Neither H5056 nor H5058 aggregates are assumed to identify devices.
/// The native carrier ledger is immutable: a mismatch fails instead of creating
/// a second kWh entry or applying a demand-proportional allocation coefficient.
/// </summary>
public static class PumpOwnershipClosure
{
    public sealed record FrozenNativeBinding(ClimateBasis Climate,string PumpId,
        string NativeSourceComponentPath,string FrozenTopologyEvidence,
        string IndependentDeviceIdentityEvidence);

    public sealed record ReconciledPumpMonth(ClimateBasis Climate,string PumpId,
        int MonthIndex,double PhysicalElectricKwh,double NativePostedKwh,
        string NativeComponentPath,bool SharedAcrossServices);

    public sealed record Result(bool FullyReconciled,
        IReadOnlyList<ReconciledPumpMonth> VerifiedMonths,
        IReadOnlyList<string> Blockers)
    {
        public bool PhysicalPumpsMatchedToNativeComponents =>
            VerifiedMonths.Count>0 && Blockers.All(x=>
                x=="OTHER_NATIVE_AUXILIARY_DEVICE_DISJOINTNESS_NOT_ESTABLISHED");
        public double SiteAnnualReconciledElectricKwh => VerifiedMonths
            .Where(x=>x.Climate==ClimateBasis.Site).Sum(x=>x.PhysicalElectricKwh);
    }

    private static void Require(bool test,string code)
    {
        if(!test)throw new InvalidOperationException("EN15316-STAGE72R4-"+code);
    }
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static Result Audit(IntegratedPhysicalAuditResult physical,
        H5050Result? native, IReadOnlyList<FrozenNativeBinding> bindings)
    {
        ArgumentNullException.ThrowIfNull(physical);
        ArgumentNullException.ThrowIfNull(bindings);
        var blockers=new List<string>();
        if(physical.ThermalScenarios.Count!=2 ||
            !physical.ThermalScenarios.ContainsKey(ClimateBasis.Site) ||
            !physical.ThermalScenarios.ContainsKey(ClimateBasis.Reference))
            return new(false,Array.Empty<ReconciledPumpMonth>(),
                new[]{"PUMP_TWO_CLIMATE_PHYSICAL_AUDIT_MISSING"});
        var scenarios=physical.ThermalScenarios;
        if(scenarios.Values.Any(x=>!x.IndependentlyReceiptedPhysicalPumps))
            return new(false,Array.Empty<ReconciledPumpMonth>(),
                new[]{"CANONICAL_PHYSICAL_PUMP_HOURLY_RECEIPTS_MISSING"});
        if(native is null || !native.IsCalculated || native.RealSiteClimate is null ||
            native.RealReferenceClimate is null)
            return new(false,Array.Empty<ReconciledPumpMonth>(),
                new[]{"NATIVE_H5050_SITE_REFERENCE_MISSING"});
        var verified=new List<ReconciledPumpMonth>();
        var byIdentity=new HashSet<(ClimateBasis,string)>();
        var byNative=new HashSet<(ClimateBasis,string)>();
        foreach(var b in bindings)
        {
            if(b is null)throw new InvalidOperationException("EN15316-STAGE72R4-INVALID_FROZEN_BINDING");
            Require(b.Climate is ClimateBasis.Site or ClimateBasis.Reference &&
                !string.IsNullOrWhiteSpace(b.PumpId)&&
                !string.IsNullOrWhiteSpace(b.NativeSourceComponentPath)&&
                !string.IsNullOrWhiteSpace(b.FrozenTopologyEvidence)&&
                !string.IsNullOrWhiteSpace(b.IndependentDeviceIdentityEvidence),"INVALID_FROZEN_BINDING");
            Require(byIdentity.Add((b.Climate,b.PumpId)) &&
                byNative.Add((b.Climate,b.NativeSourceComponentPath)),"DUPLICATE_NATIVE_PUMP_OWNER");
            var pump=scenarios[b.Climate];
            Require(pump.FrozenTopologyEvidence==b.FrozenTopologyEvidence,
                "BINDING_TOPOLOGY_MISMATCH");
            var physicalMonths=pump.PhysicalPumpMonths.Where(x=>x.PumpId==b.PumpId)
                .OrderBy(x=>x.MonthIndex).ToArray();
            Require(physicalMonths.Length==12 && physicalMonths.Select(x=>x.MonthIndex)
                .SequenceEqual(Enumerable.Range(0,12)),"UNKNOWN_PHYSICAL_PUMP");
            var scenario=b.Climate==ClimateBasis.Site?native.RealSiteClimate:native.RealReferenceClimate;
            var candidates=scenario!.Ledger.Flows.Where(f=>
                !f.IsExport && f.Carrier==H5050EnergyCarrier.Electricity)
                .SelectMany(f=>f.NativeAuxiliaryComponents
                    .Where(c=>c.SourceComponentPath==b.NativeSourceComponentPath)
                    .Select(c=>(Flow:f,Component:c))).ToArray();
            Require(candidates.Length==1,"NATIVE_PUMP_COMPONENT_NOT_UNIQUE");
            var origin=candidates[0];
            H5050NativeAuxiliaryProvenance.Validate(origin.Flow.EnergyKilowattHours,
                origin.Flow.NativeAuxiliaryComponents);
            Require(origin.Component.IsSingleDeviceVerified &&
                !string.IsNullOrWhiteSpace(origin.Component.NormativeSource),
                "NATIVE_DEVICE_IDENTITY_UNVERIFIED");
            // Non-additive source component must already be inside the parent
            // electrical flow. We do NOT add the physical pump to H5050.
            for(int m=0;m<12;m++)
            {
                var q=physicalMonths[m];
                var e=origin.Component.MonthlyKilowattHours[m];
                Require(double.IsFinite(e)&&e>=0&&Near(q.ElectricKwh,e),
                    "NATIVE_PUMP_KWH_DIFFERENCE");
                Require(origin.Flow.EnergyKilowattHours[m]+1e-9>=e,
                    "NATIVE_PUMP_COMPONENT_EXCEEDS_PARENT");
                verified.Add(new(b.Climate,b.PumpId,m,q.ElectricKwh,e,
                    b.NativeSourceComponentPath,q.SharedAcrossServices));
            }
        }
        // Physical identity is frozen: the native source path for the same
        // device must not change between SITE and REFERENCE climates.
        foreach(var a in bindings.Where(x=>x.Climate==ClimateBasis.Site))
        {
            var match=bindings.Where(x=>x.Climate==ClimateBasis.Reference && x.PumpId==a.PumpId).ToArray();
            if(match.Length==1)
                Require(match[0].NativeSourceComponentPath==a.NativeSourceComponentPath &&
                    match[0].IndependentDeviceIdentityEvidence==a.IndependentDeviceIdentityEvidence,
                    "NATIVE_PUMP_FROZEN_PAIR");
        }
        foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
        {
            var ids=scenarios[climate].PhysicalPumpMonths.Select(x=>x.PumpId)
                .Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
            var mapped=byIdentity.Where(x=>x.Item1==climate).Select(x=>x.Item2)
                .ToHashSet(StringComparer.Ordinal);
            if(!ids.SetEquals(mapped))blockers.Add(climate+":UNMAPPED_PHYSICAL_PUMPS");
        }
        // Native components without frozen device identities cannot be assumed
        // exclusive of any physical pump merely because their names differ.
        // Whole-H5050 double-count closure needs complete source-device lineage.
        if(blockers.Count==0)
            blockers.Add("OTHER_NATIVE_AUXILIARY_DEVICE_DISJOINTNESS_NOT_ESTABLISHED");
        return new(false,verified.AsReadOnly(),blockers.AsReadOnly());
    }
}
