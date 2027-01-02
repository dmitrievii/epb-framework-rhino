using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Physical storage ledger at the climate-specific H5050 scenario boundary.
/// These numbers are NOT H5056 solar offsets or substitute generator efficiency.
/// Generation carrier replacement must be an atomic separate normative transaction.
/// </summary>
public sealed record EawUnifiedStorageMonthEvidence(
    int MonthIndex, double InitialStorageKwh, double FinalStorageKwh,
    double SolarAcceptedKwh, double NonSolarAcceptedKwh,
    double HeatingDeliveredKwh, double DhwDeliveredKwh,
    double StorageLossKwh, double PumpElectricKwh,
    IReadOnlyDictionary<string,double> GeneratorCarrierInputsKwh)
{
    // REF7S: preserve unmet load and thermal recovery in the physical evidence.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public double UnmetHeatingKwh { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public double UnmetDhwKwh { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public double RecoverableStorageLossKwh { get; init; }
    // REF7T opt-in posting requires explicit evidence that all three boundary terms
    // were measured, rather than zero-initialized by a historical receipt.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ServiceBoundaryMeasured { get; init; }
    public IReadOnlyDictionary<string,double> SourceAcceptedHeatByDeviceKwh { get; init; }
        = new Dictionary<string,double>();
    /// <summary>Exact source-specific carrier receipts, not shared monthly carrier totals.</summary>
    public IReadOnlyList<EawUnifiedStorageDeviceCarrierReceipt> DeviceCarrierReceipts { get; init; }
        = Array.Empty<EawUnifiedStorageDeviceCarrierReceipt>();
    public IReadOnlyDictionary<string,double> SolarAcceptedHeatByDeviceKwh { get; init; }
        = new Dictionary<string,double>();
}

public sealed record EawUnifiedStorageDeviceCarrierReceipt(
    string DeviceId, string Carrier, double FinalInputKwh, string Evidence);

public sealed record EawUnifiedStoragePhysicalEvidence(
    ZoneId ZoneId, string PhysicalStorageId, int Year,
    ClimateBasis ClimateBasis, bool HasMultipleHeatSources,
    IReadOnlyList<EawUnifiedStorageMonthEvidence> Months,
    string FrozenSourceEvidence)
{
    /// <summary>REF7V: comparative coupled output cannot enter the older uncoupled replacement path,
    /// even when the tank has zero recoverable losses. No inferred normative service attribution.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool RequiresCoupledNationalAuthority { get; init; }

    /// <summary>Incomplete delivery or unresolved thermal recovery cannot be posted as a complete national plant.</summary>
    public void RequireNationalPostingBoundary(ClimateBasis expectedClimate)
    {
        Validate();
        if(!Enum.IsDefined(ClimateBasis) || ClimateBasis!=expectedClimate)
            throw new InvalidOperationException("EN15316-5-REF7S-CLIMATE: physical trajectory differs from scenario climate");
        if(Months.Any(m=>m.UnmetHeatingKwh>1e-8 || m.UnmetDhwKwh>1e-8))
            throw new InvalidOperationException("EN15316-5-REF7S-UNMET: incomplete service supply cannot replace the national plant");
        if(Months.Any(m=>m.RecoverableStorageLossKwh>1e-8))
            throw new InvalidOperationException("EN15316-5-REF7S-RECOVERY: coupled building loss recovery required before national posting");
        if(RequiresCoupledNationalAuthority)
            throw new InvalidOperationException("EN15316-5-REF7V-COMPARATIVE: coupled thermal/conversion comparison is not a national service posting");
    }
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(ZoneId.Value)||string.IsNullOrWhiteSpace(PhysicalStorageId)||
            string.IsNullOrWhiteSpace(FrozenSourceEvidence) || Months is null || Months.Count!=12 ||
            Year<1900 || Year>2200)
            throw new InvalidOperationException("EN15316-5-6C7-REQUEST: complete frozen zone/storage/calendar provenance required");
        var distinctPhysicalSources=new HashSet<string>(StringComparer.Ordinal);
        for(int i=0;i<12;i++)
        {
            var m=Months[i];
            if(m is null || m.MonthIndex!=i || m.GeneratorCarrierInputsKwh is null)
                throw new InvalidOperationException("EN15316-5-6C7-ORDER: expected twelve ordered physical month receipts");
            if(m.SourceAcceptedHeatByDeviceKwh is null || m.SolarAcceptedHeatByDeviceKwh is null ||
               m.SourceAcceptedHeatByDeviceKwh.Any(x=>string.IsNullOrWhiteSpace(x.Key)||!double.IsFinite(x.Value)||x.Value<0) ||
               m.SolarAcceptedHeatByDeviceKwh.Any(x=>string.IsNullOrWhiteSpace(x.Key)||!double.IsFinite(x.Value)||x.Value<0 ||
                   !m.SourceAcceptedHeatByDeviceKwh.ContainsKey(x.Key) ||
                   x.Value>m.SourceAcceptedHeatByDeviceKwh[x.Key]+1e-8))
                throw new InvalidOperationException("EN15316-5-6C7-SOURCE-OWNER: source device identity/solar provenance missing or invalid");
            if(m.DeviceCarrierReceipts is null ||
                m.DeviceCarrierReceipts.Any(x=>x is null || string.IsNullOrWhiteSpace(x.DeviceId) ||
                    string.IsNullOrWhiteSpace(x.Carrier) || string.IsNullOrWhiteSpace(x.Evidence) ||
                    !double.IsFinite(x.FinalInputKwh)||x.FinalInputKwh<0) ||
                m.DeviceCarrierReceipts.GroupBy(x=>(x.DeviceId,x.Carrier)).Any(x=>x.Count()!=1) ||
                m.DeviceCarrierReceipts.Any(x=>m.SolarAcceptedHeatByDeviceKwh.ContainsKey(x.DeviceId) ||
                    !m.SourceAcceptedHeatByDeviceKwh.ContainsKey(x.DeviceId)))
                throw new InvalidOperationException("EN15316-5-6C8-DEVICE-CARRIER: invalid physical generator receipt");
            // Stage 7: exact bidirectional carrier ownership. The earlier check
            // compared only carrier keys already present in the aggregate. That
            // silently admitted a device fuel with no matching ledger row.
            var carrierOwners=m.DeviceCarrierReceipts
                .GroupBy(x=>x.Carrier,StringComparer.Ordinal)
                .ToDictionary(x=>x.Key,x=>x.Sum(r=>r.FinalInputKwh),StringComparer.Ordinal);
            if(carrierOwners.Any(x=>!m.GeneratorCarrierInputsKwh.TryGetValue(x.Key,out var total) ||
                    !double.IsFinite(total) || total<0 ||
                    Math.Abs(x.Value-total)>1e-8*Math.Max(1,Math.Max(x.Value,total))) ||
                m.GeneratorCarrierInputsKwh.Any(x=>
                    !double.IsFinite(x.Value) || x.Value<0 ||
                    Math.Abs(x.Value-carrierOwners.GetValueOrDefault(x.Key))>
                        1e-8*Math.Max(1,Math.Max(x.Value,carrierOwners.GetValueOrDefault(x.Key)))))
                throw new InvalidOperationException("EN15316-5-6C8-CARRIER-TOTAL-STAGE7-CARRIER-BIJECTION: device receipts must reproduce every final-energy carrier, with no shadow input");
            foreach(var source in m.SourceAcceptedHeatByDeviceKwh)
                if(source.Value>1e-9 && !m.SolarAcceptedHeatByDeviceKwh.ContainsKey(source.Key) &&
                    !m.DeviceCarrierReceipts.Any(x=>x.DeviceId==source.Key))
                    throw new InvalidOperationException("EN15316-5-STAGE7-SOURCE-RECEIPT: non-solar heat without a source-exact final-energy receipt");
            if(m.InitialStorageKwh < -1e-10 || m.FinalStorageKwh < -1e-10)
                throw new InvalidOperationException("EN15316-5-STAGE7-NEGATIVE-STORAGE: stored thermal energy must be nonnegative");
            var qSolar=m.SolarAcceptedHeatByDeviceKwh.Sum(x=>x.Value);
            var qTotal=m.SourceAcceptedHeatByDeviceKwh.Sum(x=>x.Value);
            if(Math.Abs(qSolar-m.SolarAcceptedKwh)>1e-8*Math.Max(1,qSolar) ||
                Math.Abs(qTotal-qSolar-m.NonSolarAcceptedKwh)>1e-8*Math.Max(1,qTotal))
                throw new InvalidOperationException("EN15316-5-6C7-SOURCE-HEAT: physical source receipts disagree with tank balance");
            foreach(var x in m.SourceAcceptedHeatByDeviceKwh.Where(x=>x.Value>1e-10))distinctPhysicalSources.Add(x.Key);
            var numbers=new[]{m.InitialStorageKwh,m.FinalStorageKwh,m.SolarAcceptedKwh,
                m.NonSolarAcceptedKwh,m.HeatingDeliveredKwh,m.DhwDeliveredKwh,
                m.StorageLossKwh,m.PumpElectricKwh};
            if(numbers.Any(x=>!double.IsFinite(x)) ||
                numbers.Skip(2).Any(x=>x < -1e-10) ||
                m.GeneratorCarrierInputsKwh.Any(x=>string.IsNullOrWhiteSpace(x.Key) ||
                    !double.IsFinite(x.Value) || x.Value<0))
                throw new InvalidOperationException("EN15316-5-6C7-NUMERIC: nonfinite/negative physical receipt");
            if(new[]{m.UnmetHeatingKwh,m.UnmetDhwKwh,m.RecoverableStorageLossKwh}.Any(x=>!double.IsFinite(x)||x<0) ||
                m.RecoverableStorageLossKwh>m.StorageLossKwh+1e-8*Math.Max(1,m.StorageLossKwh))
                throw new InvalidOperationException("EN15316-5-REF7S-SERVICE-BOUNDARY: invalid unmet load or recoverable tank loss");
            var residual=EawThermalServiceBalance.StorageResidual(m.InitialStorageKwh,
                new[]{m.SolarAcceptedKwh,m.NonSolarAcceptedKwh},new[]{m.HeatingDeliveredKwh,m.DhwDeliveredKwh},
                m.StorageLossKwh,m.FinalStorageKwh);
            if(!EawThermalServiceBalance.WithinTolerance(residual,1e-8*Math.Max(1,Math.Abs(m.InitialStorageKwh)+m.SolarAcceptedKwh+m.NonSolarAcceptedKwh)))
                throw new InvalidOperationException("EN15316-5-6C7-CLOSURE: monthly tank energy not conserved");
            if(i>0 && Math.Abs(m.InitialStorageKwh-Months[i-1].FinalStorageKwh)>1e-8*Math.Max(1,Math.Abs(m.InitialStorageKwh)))
                throw new InvalidOperationException("EN15316-5-6C7-CONTINUITY: storage month boundary discontinuous");
        }
        if(HasMultipleHeatSources!=(distinctPhysicalSources.Count>1))
            throw new InvalidOperationException("EN15316-5-6C7-MIXED-OWNER: mixed source classification must be derived from physical device IDs");
    }
}
