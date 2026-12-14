using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 7.2R1 migration boundary: one PHYSICAL service ledger, one effective
/// normative operation per flow. EN 15316 is the general physical basis;
/// Austrian H 505x rules supplement the SAME operation when source-resolved.
/// Native H5056/H5058/H5050 values are linked as NON-ADDITIVE indicators,
/// never summed with an EN receipt or re-posted to a carrier ledger.
/// This class does not pretend that unverified national formulas are equivalent.
/// </summary>
public static class UnifiedComplementaryCalculation
{
    public enum Reconciliation { Aligned, DifferentBoundaryOrRule, NoNativeSource }
    public enum NormativeRole { PhysicalFoundation, NationalIndicator, NationalAggregation }

    public sealed record EffectiveRule(
        string OperationId, string PhysicalMethod, string? NationalSupplement,
        NormativeRole Role, bool IsNumericalReplacementVerified, string Provenance);

    // This is an operation map, NOT a claim that all national equations are
    // mathematically equal to general EN equations. No arbitrary coefficients.
    public static IReadOnlyList<EffectiveRule> RuleMap { get; } = Array.AsReadOnly(new[]
    {
        new EffectiveRule("HEATING_DISTRIBUTION", "EN15316-3:2017/6", "H5056-1:2025",
            NormativeRole.PhysicalFoundation,false,"EN3 physical pipe and pump; H5056 national system boundary"),
        new EffectiveRule("COOLING_DISTRIBUTION", "EN15316-3:2017/6", "H5058-1:2025",
            NormativeRole.PhysicalFoundation,false,"EN3 physical cooling pipe/pump; H5058 national indicator"),
        new EffectiveRule("DHW_DISTRIBUTION", "EN15316-3:2017/6", "H5056-1:2025",
            NormativeRole.PhysicalFoundation,false,"EN3 physical circulation; H5056 national DHW demand"),
        new EffectiveRule("SHARED_THERMAL_STORAGE", "EN15316-5:2017", "H5056-1:2025",
            NormativeRole.PhysicalFoundation,false,"One tank state, one generator carrier owner; no synthetic service fuel split"),
        new EffectiveRule("NATIONAL_FINAL_PRIMARY_CO2", "EN15316-1:2017", "H5050-1:2025",
            NormativeRole.NationalAggregation,false,"One native H5050 output, not a second physical generator")
    });

    /// <summary>Single source-owned physical monthly amount plus optional
    /// national INDICATOR of the same service. The latter is metadata, not a
    /// second posting. Exact comparisons only when circuit/zone/month identity
    /// and useful-energy boundaries are demonstrably the same.</summary>
    public sealed record ServiceMonth(
        ClimateBasis Climate, int Year, int MonthIndex, P.Service Service,
        string ZoneId, double PhysicalUsefulKwh, double? NationalUsefulKwh,
        string PhysicalSource, string? NationalSource, Reconciliation Status)
    {
        public double LedgerUsefulKwh => PhysicalUsefulKwh; // counted exactly once
    }

    public sealed record Result(
        IReadOnlyList<ServiceMonth> Months,
        IReadOnlyList<EffectiveRule> Rules,
        bool SinglePhysicalLedger, bool NationalUsefulBoundariesAligned,
        bool NativeH5050Present, bool NormativeFormulaPriorityFullyAdjudicated,
        IReadOnlyList<string> Blockers)
    {
        public double AnnualPhysicalUsefulKwh(P.Service service, ClimateBasis climate) =>
            Months.Where(x=>x.Service==service&&x.Climate==climate).Sum(x=>x.LedgerUsefulKwh);
    }

    private static bool Near(double a,double b) => double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static Reconciliation CompareUseful(double physicalKwh, double? nativeUsefulKwh)
    {
        if(!double.IsFinite(physicalKwh)||physicalKwh<0||
           (nativeUsefulKwh.HasValue&&(!double.IsFinite(nativeUsefulKwh.Value)||nativeUsefulKwh.Value<0)))
            throw new InvalidOperationException("EN15316-STAGE72R1-NONFINITE_OR_NEGATIVE");
        if(nativeUsefulKwh is null)return Reconciliation.NoNativeSource;
        return Near(physicalKwh,nativeUsefulKwh.Value) ? Reconciliation.Aligned :
            Reconciliation.DifferentBoundaryOrRule;
    }

    /// <summary>
    /// Physical plans were ALREADY executed by Stage7IntegratedPhysicalClosureAudit.
    /// Never rerun Stage72.Audit or any generator to obtain a second energy amount.
    /// Native outputs are the ALREADY executed results of H5056/H5058/H5050.
    /// This is the single post-computation reconciliation on those same receipts.
    /// </summary>
    public static Result Bind(
        IntegratedPhysicalAuditResult physicalAudit,
        IReadOnlyDictionary<ClimateBasis,P.Plan> plans,
        H5056HeatingDhwResult? nativeHeatingDhw,
        H5058CoolingResult? nativeCooling,
        H5050Result? nativeAggregation,
        ClimateBasis nativeClimate)
    {
        ArgumentNullException.ThrowIfNull(physicalAudit);
        ArgumentNullException.ThrowIfNull(plans);
        if(nativeClimate is not (ClimateBasis.Site or ClimateBasis.Reference))
            throw new InvalidOperationException("EN15316-STAGE72R1-NATIVE_CLIMATE");
        if(plans.Count!=2 || !plans.ContainsKey(ClimateBasis.Site)||
            !plans.ContainsKey(ClimateBasis.Reference)||
            physicalAudit.ThermalScenarios.Count!=2)
            throw new InvalidOperationException("EN15316-STAGE72R1-PHYSICAL_AUDIT_REQUIRED");

        // No national energy is written into this map. It contains ONLY
        // already calculated useful-energy indicators from native engines.
        var native=new Dictionary<(P.Service,string,int), (double Energy,string Source)>();
        if(nativeHeatingDhw is not null)
        {
            foreach(var z in nativeHeatingDhw.Zones)
            {
                var id=z.ZoneId.ToString();
                for(int m=0;m<12;m++)
                {
                    AddNative((P.Service.Heating,id,m), z.UsefulSpaceHeatingDemandKilowattHours[m],
                        "H5056:NATIVE_USEFUL_HEATING:"+id);
                    AddNative((P.Service.Dhw,id,m),z.UsefulDhwHeatDemandKilowattHours[m],
                        "H5056:NATIVE_USEFUL_DHW:"+id);
                }
            }
        }
        if(nativeCooling is not null)
        {
            foreach(var z in nativeCooling.Zones)
            {
                var id=z.ZoneId.ToString();
                for(int m=0;m<12;m++)
                    AddNative((P.Service.Cooling,id,m),z.UsefulCoolingDemand[m],
                        "H5058:NATIVE_USEFUL_COOLING:"+id);
            }
        }
        void AddNative((P.Service,string,int) key, double energy, string source)
        {
            if(!double.IsFinite(energy)||energy<0||!native.TryAdd(key,(energy,source)))
                throw new InvalidOperationException("EN15316-STAGE72R1-NATIVE_INDICATOR_DUPLICATE_OR_INVALID");
        }

        var outputs=new List<ServiceMonth>();
        var blockers=new HashSet<string>(StringComparer.Ordinal);
        foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
        {
            var plan=plans[climate];
            var physical=physicalAudit.ThermalScenarios[climate];
            if(physical.Year!=plan.Year||physical.Climate!=climate||
                physical.FrozenTopologyEvidence!=plan.FrozenTopologyEvidence)
                throw new InvalidOperationException("EN15316-STAGE72R1-PHYSICAL_IDENTITY_MISMATCH");
            var groups=plan.Circuits.GroupBy(x=>(x.Service,x.TerminalZoneId,
                Month:new DateTime(plan.Year,1,1).AddHours(x.HourIndex).Month-1));
            foreach(var group in groups)
            {
                var q=group.Sum(x=>x.TerminalUsefulKwh);
                // Native H505x outputs belong to the CURRENT calculation climate.
                // Never reuse SITE national kWh as REFERENCE source evidence.
                var matched=native.TryGetValue((group.Key.Service,group.Key.TerminalZoneId,group.Key.Month),out var n);
                var hasNative=climate==nativeClimate && matched;
                var value=hasNative?(double?)n.Energy:null;
                var status=CompareUseful(q,value);
                if(status==Reconciliation.NoNativeSource)blockers.Add("UNMAPPED_NATIVE_USEFUL_BOUNDARY");
                if(status==Reconciliation.DifferentBoundaryOrRule)blockers.Add("EN_H505X_NUMERICAL_BOUNDARY_DIFFERENCE_UNADJUDICATED");
                outputs.Add(new(climate,plan.Year,group.Key.Month,group.Key.Service,
                    group.Key.TerminalZoneId,q,value,"EN15316:PHYSICAL_HOURLY_SERVICE",
                    hasNative?n.Source:null,status));
            }
        }
        // Both climates share a frozen physical configuration, but their
        // national SITE/REFERENCE energy needs need not be numerically equal.
        if(nativeAggregation is null || !nativeAggregation.IsCalculated ||
            nativeAggregation.RealSiteClimate is null || nativeAggregation.RealReferenceClimate is null)
            blockers.Add("NATIVE_H5050_NOT_VERIFIED_FOR_SITE_REFERENCE");
        if(!physicalAudit.SharedServiceIsoFeedbackIndependentlyVerified)
            blockers.Add("ISO52016_INDEPENDENT_FEEDBACK_UNVERIFIED");
        // Source-specific formula/coefficients and mixed service carrier splits
        // remain blockers until original clause-level normative mapping exists.
        blockers.Add("NATIONAL_FORMULA_PRIORITY_NOT_FULLY_ADJUDICATED");
        if(physicalAudit.OutstandingSourceBlockers.Contains("SHARED_HEATING_DHW_CARRIER_ALLOCATION_UNPROVEN"))
            blockers.Add("SHARED_HEATING_DHW_CARRIER_ALLOCATION_UNPROVEN");
        return new(outputs.AsReadOnly(),RuleMap,true,
            outputs.Count>0&&outputs.All(x=>x.Status==Reconciliation.Aligned),
            nativeAggregation is not null&&nativeAggregation.IsCalculated,
            false,blockers.OrderBy(x=>x,StringComparer.Ordinal).ToArray());
    }
}
