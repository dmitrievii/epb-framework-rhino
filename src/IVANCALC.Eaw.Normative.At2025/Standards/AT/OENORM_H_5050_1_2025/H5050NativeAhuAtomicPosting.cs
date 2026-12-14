using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>
/// Stage J.3: atomic source-replacement transaction for independently measured/calculated
/// electrical AHU devices. This is the ONLY H5050 carrier ledger: no additive 'AHU ledger'
/// is created. A physically calculated kWh replaces exactly one exclusively identified
/// national device component (or a verified whole-device row). An aggregate with unknown
/// equipment ownership cannot be used. Coil *useful heat* is not a final-energy source.
/// </summary>
public static class H5050NativeAhuAtomicPosting
{
    public sealed record ElectricalDeviceMonth(string PhysicalDeviceId,
        MonthlyValues<EnergyKWh> PhysicalElectricity, string IndependentSource);
    public sealed record FrozenNationalBinding(string PhysicalDeviceId,
        string NationalRowSourceId, string? NationalComponentPath,
        H5050EnergyUse NationalUse, string FrozenIdentityEvidence);
    public sealed record DeviceAudit(string DeviceId, string OriginalRowSourceId,
        double PriorNationalKwh, double PhysicalKwh, double DifferenceKwh);
    public sealed record CommitResult(H5050ScenarioInput Input,
        IReadOnlyList<DeviceAudit> Devices, double PriorImportedKwh,
        double UpdatedImportedKwh, string Status);

    private static void Hold(bool ok,string why)
    { if (!ok) throw new InvalidOperationException("STAGEJ3-H5050-POSTING-HOLD: "+why); }
    private static bool Near(double a,double b)
        => Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static void Evidence(string value,string where)
        => Hold(!string.IsNullOrWhiteSpace(value)&&
            (value.StartsWith("MODEL:",StringComparison.Ordinal)||
             value.StartsWith("MEASURED:",StringComparison.Ordinal)||
             value.StartsWith("PRODUCT:",StringComparison.Ordinal)),where+" provenance missing");

    /// <summary>
    /// Atomically replace exactly identified, already included electricity in an H5050 scenario.
    /// All other physical uses and monthly components retain the original input values. Calling
    /// this twice with the SAME source is idempotent, not an extra energy addition.
    /// Caller must separately prove system/zone, climate, source calendar, generator thermal basis.
    /// </summary>
    public static CommitResult Commit(H5050ScenarioInput original,
        IReadOnlyList<ElectricalDeviceMonth> physical,
        IReadOnlyList<FrozenNationalBinding> binding)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(physical);
        ArgumentNullException.ThrowIfNull(binding);
        Hold(original.SourceInputsClosed,"national source inputs are incomplete");
        Hold(physical.Count>0 && physical.Count==binding.Count,"device/identity roster incomplete");
        Hold(physical.Select(x=>x.PhysicalDeviceId).Distinct(StringComparer.Ordinal).Count()==physical.Count,
            "physical DeviceId reused");
        Hold(binding.Select(x=>x.PhysicalDeviceId).Distinct(StringComparer.Ordinal).Count()==binding.Count &&
            physical.Select(x=>x.PhysicalDeviceId).ToHashSet(StringComparer.Ordinal)
                .SetEquals(binding.Select(x=>x.PhysicalDeviceId)),"binding/device roster mismatch");
        Hold(binding.Select(x=>(x.NationalRowSourceId,x.NationalComponentPath)).Distinct().Count()==binding.Count,
            "national source path claimed by two devices");
        foreach (var p in physical)
        {
            Hold(!string.IsNullOrWhiteSpace(p.PhysicalDeviceId),"empty physical DeviceId");
            Evidence(p.IndependentSource,"physical energy device "+p.PhysicalDeviceId);
            Hold(Enumerable.Range(0,12).All(m=>double.IsFinite(p.PhysicalElectricity[m]) &&
                p.PhysicalElectricity[m]>=0),"invalid monthly device electricity");
        }
        foreach(var b in binding)
        {
            Hold(!string.IsNullOrWhiteSpace(b.NationalRowSourceId),"empty national row identity");
            Evidence(b.FrozenIdentityEvidence,"national frozen binding "+b.PhysicalDeviceId);
            Hold(b.NationalUse is H5050EnergyUse.Ventilation or H5050EnergyUse.HeatingAuxiliary or
                H5050EnergyUse.Cooling or H5050EnergyUse.Humidification,
                "non-AHU national electricity use");
        }
        var sourceRows=original.Ledger.Flows;
        Hold(sourceRows.Where(x=>!x.IsExport).Select(x=>x.SourceId)
            .Distinct(StringComparer.Ordinal).Count()==sourceRows.Count(x=>!x.IsExport),
            "national ledger has non-exclusive imported source IDs");
        // All binding paths must point to an EXISTING national H5050 electricity flow.
        foreach(var b in binding)
        {
            var row=sourceRows.SingleOrDefault(r=>r.SourceId==b.NationalRowSourceId && !r.IsExport);
            Hold(row is not null && row.Carrier==H5050EnergyCarrier.Electricity && row.Use==b.NationalUse,
                "source row missing, carrier/use mismatch or duplicate: "+b.NationalRowSourceId);
            if(b.NationalComponentPath is { Length: >0 } path)
            {
                H5050NativeAuxiliaryProvenance.Validate(row!.EnergyKilowattHours,row.NativeAuxiliaryComponents);
                var matching=row.NativeAuxiliaryComponents.Where(c=>c.SourceComponentPath==path).ToArray();
                Hold(matching.Length==1 && matching[0].IsSingleDeviceVerified &&
                    matching[0].PhysicalDeviceId==b.PhysicalDeviceId &&
                    matching[0].FrozenDeviceEvidence==b.FrozenIdentityEvidence,
                    "component is not independently tied to exactly this device: "+path);
                Hold(sourceRows.Where(r=>!r.IsExport).SelectMany(r=>r.NativeAuxiliaryComponents)
                    .Count(c=>c.PhysicalDeviceId==b.PhysicalDeviceId)==1,
                    "physical ID occurs in more than one national component");
            }
            else
            {
                Hold(row!.SourceId=="DEVICE:"+b.PhysicalDeviceId && row.NativeAuxiliaryComponents.Count==0,
                    "whole-row replacement requires an exclusive DEVICE:<id> source with no components");
                Hold(binding.Count(x=>x.NationalRowSourceId==b.NationalRowSourceId)==1,
                    "whole-device source row has multiple claimants");
            }
        }
        var byId=physical.ToDictionary(x=>x.PhysicalDeviceId,StringComparer.Ordinal);
        var bindingsByRow=binding.GroupBy(x=>x.NationalRowSourceId,StringComparer.Ordinal)
            .ToDictionary(x=>x.Key,x=>x.ToArray(),StringComparer.Ordinal);
        var changed=new List<H5050MonthlyEnergyFlow>();
        var audits=new List<DeviceAudit>();
        foreach(var row in sourceRows)
        {
            if(row.IsExport||!bindingsByRow.TryGetValue(row.SourceId,out var owners))
            { changed.Add(row);continue; }
            if(owners.Length==1 && owners[0].NationalComponentPath is null)
            {
                var b=owners[0];var p=byId[b.PhysicalDeviceId];
                changed.Add(row with {EnergyKilowattHours=p.PhysicalElectricity});
                audits.Add(new(b.PhysicalDeviceId,row.SourceId,
                    row.EnergyKilowattHours.AnnualSum,p.PhysicalElectricity.AnnualSum,
                    p.PhysicalElectricity.AnnualSum-row.EnergyKilowattHours.AnnualSum));
                continue;
            }
            Hold(owners.All(b=>!string.IsNullOrWhiteSpace(b.NationalComponentPath)),
                "cannot mix component and whole-row replacement");
            var comps=row.NativeAuxiliaryComponents.Select(c=>
            {
                var b=owners.SingleOrDefault(x=>x.NationalComponentPath==c.SourceComponentPath);
                if(b is null)return c;
                var p=byId[b.PhysicalDeviceId];
                audits.Add(new(b.PhysicalDeviceId,row.SourceId,
                    c.MonthlyKilowattHours.AnnualSum,p.PhysicalElectricity.AnnualSum,
                    p.PhysicalElectricity.AnnualSum-c.MonthlyKilowattHours.AnnualSum));
                return c with {MonthlyKilowattHours=p.PhysicalElectricity};
            }).ToArray();
            var monthly=Enumerable.Range(0,12).Select(m=>comps.Sum(c=>c.MonthlyKilowattHours[m]));
            var total=new MonthlyValues<EnergyKWh>(monthly);
            H5050NativeAuxiliaryProvenance.Validate(total,comps);
            changed.Add(row with {EnergyKilowattHours=total, NativeAuxiliaryComponents=comps});
        }
        Hold(audits.Count==physical.Count&&audits.Select(a=>a.DeviceId)
            .ToHashSet(StringComparer.Ordinal).SetEquals(byId.Keys),"not all devices were posted exactly once");
        var ledger=original.Ledger with {Flows=changed.AsReadOnly()};
        var result=original with {Ledger=ledger,
            SourceNote=original.SourceNote+" | STAGEJ3 atomic AHU device electricity replacement"};
        var prior=original.Ledger.AnnualImportedKilowattHours;
        var updated=ledger.AnnualImportedKilowattHours;
        Hold(Near(updated-prior,audits.Sum(a=>a.DifferenceKwh)),
            "one-to-one H5050 energy delta does not equal replaced physical components");
        return new(result,audits.AsReadOnly(),prior,updated,
            "POSTED_ONCE_IN_CANONICAL_H5050_INPUT; no separate ledger");
    }

    /// <summary>Recompute EEB, PEB and CO2 in the ORIGINAL H5050 calculator after replacement.
    /// This is not a competing national method or a manual correction to indicators.</summary>
    public static H5050ScenarioResult CalculateCommitted(CommitResult committed,
        Func<H5050EnergyCarrier,H5050ConversionFactorProfile>? factors=null)
        => new H5050ScenarioCalculator().Calculate(committed.Input,factors);
}
