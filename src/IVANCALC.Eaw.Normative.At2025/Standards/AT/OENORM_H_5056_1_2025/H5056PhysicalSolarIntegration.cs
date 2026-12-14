using IVANCALC.Eaw.Core.Model;
using IVANCALC.Epb.Core.TechnicalSystems;
using P = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056En15316Part43NativePosting;
using U = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056En15316Part43UnifiedRenewables;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>REF7Q restricted handoff of already settled thermal solar energy to an installed
/// physical heat-pump plant. The solar store is separate from the HP/boiler stores; a shared
/// multi-source store requires a single atomic trajectory, not multiple monthly receipts.
/// No solar generation, weather or storage-state history is manufactured here.</summary>
public static class H5056PhysicalSolarIntegration
{
    /// <summary>REF7R: existing EN Method 2 operator for an explicitly horizontal,
    /// separate DHW solar preheat store. Weather is taken directly from the selected B8110-5
    /// monthly climate, not from a guessed hourly series. Product/F-chart data and pump schedule
    /// must be supplied by the caller. Backup storage and recovery belong to other operators.
    /// Comparative handoff, not statutory approval or a reference solar plant.</summary>
    public sealed record MonthlyDhwExecution(ClimateBasis Climate, IReadOnlyList<En15316Part43Numerical.SolarMethod2MonthlyInputs> Inputs,
        En15316Part43Numerical.SolarMethod2AnnualResult Result, P.Posting Posting);

    public static MonthlyDhwExecution ExecuteSeparateMonthlyDhw(H5056HeatingDhwDefinition definition,
        ClimateResult climate, int calendarYear, En15316Part43Numerical.SolarMethod2MonthlyInputs product,
        IReadOnlyList<double> monthlyDhwUseKwh, IReadOnlyList<double> monthlyColdWaterC,
        double dhwServiceC, IReadOnlyList<double> monthlyPumpHours, string horizontalGeometryEvidence)
    {
        ArgumentNullException.ThrowIfNull(definition); ArgumentNullException.ThrowIfNull(climate);
        ArgumentNullException.ThrowIfNull(product); ArgumentNullException.ThrowIfNull(monthlyDhwUseKwh);
        ArgumentNullException.ThrowIfNull(monthlyColdWaterC); ArgumentNullException.ThrowIfNull(monthlyPumpHours);
        En15316Part43FrozenContractValidator.Validate(product.Contract);
        var sel=product.Contract.Selection;
        if(calendarYear<1900 || calendarYear>2200 || !Enum.IsDefined(climate.Basis) ||
            !double.IsFinite(dhwServiceC) || string.IsNullOrWhiteSpace(horizontalGeometryEvidence) ||
            sel.Method!=En15316Part43Method.SolarThermalMonthly || sel.Service!="DHW" ||
            sel.ServiceOwnerId!=definition.ZoneId.Value || !sel.ClimateDataReference.StartsWith("MONTHLY:",StringComparison.Ordinal) ||
            product.BackupStorageLossKWh!=0 || product.BackupInsulationFactor!=0 || product.RecoverableShare!=0 ||
            product.SolarDedicatedStorageVolumeL!=product.TotalStorageVolumeL || product.TotalStorageVolumeL<=0 ||
            monthlyDhwUseKwh.Count!=12 || monthlyColdWaterC.Count!=12 || monthlyPumpHours.Count!=12)
            throw new InvalidOperationException("REF7R: separate horizontal DHW preheat requires twelve declared months, exclusive solar volume, zero backup/recovery and climate/geometry provenance.");
        var inputs=Enumerable.Range(0,12).Select(m=>{
            var hours=24d*DateTime.DaysInMonth(calendarYear,m+1);
            var q=monthlyDhwUseKwh[m];var cold=monthlyColdWaterC[m];var pump=monthlyPumpHours[m];
            var outdoor=climate.MonthlyOutdoorTemperatureCelsius[m];var radiation=climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre[m];
            if(!double.IsFinite(q)||q<=0||!double.IsFinite(cold)||cold>=dhwServiceC||!double.IsFinite(pump)||pump<0||pump>hours||radiation<0)
                throw new InvalidOperationException("REF7R: invalid DHW use, cold water, pump schedule or monthly irradiation.");
            return product with {HeatUseKWh=q,SpaceHeatingUseKWh=0,OutsideAirTemperatureC=outdoor,
                ReferenceTemperatureC=En15316Part43Numerical.WaterHeatingReferenceTempC(dhwServiceC,cold,outdoor),
                CollectorIrradianceWPerM2=radiation*1000/hours,MonthHours=hours,PumpOperationHours=pump};
        }).ToArray();
        var result=En15316Part43Numerical.CalculateSolarMethod2Year(inputs);
        var evidence=$"EN15316-4-3:2017/METHOD2;{climate.Basis};{climate.Provenance.PackageRelease};{horizontalGeometryEvidence};{sel.EvidenceReference}";
        var settlements=result.Months.Select((r,m)=>{
            if(!double.IsFinite(r.SolarStorageLossKWh)||r.SolarStorageLossKWh<0||r.RecoverableLossKWh!=0||r.BackupStorageLossKWh!=0||r.BackupLoopLossKWh!=0)
                throw new InvalidOperationException("REF7R: unowned or negative solar losses.");
            var source=U.FromEnMethod2(r,m,evidence,"DHW");
            return new P.Settlement(source,definition.ZoneId.Value,sel.StorageContractId!,evidence,0,r.SolarUsefulHeatKWh,
                r.SolarStorageLossKWh,0,0,0,0,"DHW",evidence);
        });
        var posting=P.Prepare(definition.ZoneId.Value,settlements);
        _=ValidateSeparateStorage(definition,posting);
        return new(climate.Basis,Array.AsReadOnly(inputs),result,posting);
    }

    public static H5056SolarStorageLossOwnership ValidateSeparateStorage(H5056HeatingDhwDefinition definition,H5056En15316Part43NativePosting.Posting posting)
    {
        if(!H5056ActualReferenceMethod.IsPhysicalHeatPump(definition) || posting.ZoneId!=definition.ZoneId.Value)
            throw new InvalidOperationException("REF7Q: separate solar comparison requires an independently authored HP and matching zone.");
        var verified=H5056En15316Part43NativePosting.Prepare(posting.ZoneId,posting.Settlements);
        if(!verified.HeatingKWh.SequenceEqual(posting.HeatingKWh) || !verified.DhwKWh.SequenceEqual(posting.DhwKWh) ||
            !verified.HeatingAuxiliaryKWh.SequenceEqual(posting.HeatingAuxiliaryKWh) || !verified.DhwAuxiliaryKWh.SequenceEqual(posting.DhwAuxiliaryKWh) ||
            !verified.RecoverableLoopHeatKWh.SequenceEqual(posting.RecoverableLoopHeatKWh) || !verified.RecoverableStorageHeatKWh.SequenceEqual(posting.RecoverableStorageHeatKWh))
            throw new InvalidOperationException("REF7Q: solar posting vectors differ from independently settled receipts.");
        var services=definition.PhysicalHeatPumpServices!;
        var plantIds=definition.StorageTopology.Select(x=>x.PhysicalStorageId).Concat(new[]{definition.NativeGeneratorIdentity!.GeneratorId,services.SourceId,services.SourceAuxiliary?.SourceId,services.EffectiveBackup?.GeneratorId}).Where(x=>!string.IsNullOrWhiteSpace(x)).ToHashSet(StringComparer.Ordinal);
        var rows=verified.Settlements;
        var devices=rows.Select(x=>x.Source.DeviceId).ToHashSet(StringComparer.Ordinal);
        var stores=rows.Select(x=>x.StorageOwnerId).ToHashSet(StringComparer.Ordinal);
        if(devices.Overlaps(plantIds!) || stores.Overlaps(plantIds!) || devices.Overlaps(stores) ||
            rows.GroupBy(x=>x.Source.DeviceId,StringComparer.Ordinal).Any(g=>g.Select(x=>x.StorageOwnerId).Distinct(StringComparer.Ordinal).Count()!=1) ||
            rows.GroupBy(x=>x.StorageOwnerId,StringComparer.Ordinal).Any(g=>g.Select(x=>x.Source.DeviceId).Distinct(StringComparer.Ordinal).Count()!=1))
            throw new InvalidOperationException("REF7Q: separate solar source/store identity aliases another plant owner or changes across months; atomic shared-store evidence required.");
        // First integration only: no recovered solar heat affecting the independent building/calendar balance.
        if(rows.Any(x=>x.RecoverableCollectorLoopHeatKWh!=0 || x.StorageRecoverableHeatKWh!=0))
            throw new InvalidOperationException("REF7Q: separate solar comparison requires zero recoverable loop/store losses; coupled recovery still open.");
        return new(definition.HeatingStorageAuthoring?.PhysicalStorageId??"",definition.StorageTopology.Single(x=>x.ServiceRole==H5056StorageServiceRole.DomesticHotWater).PhysicalStorageId!,definition.HeatingStorageAuthoring is not null,true,"ZONE_MANAGER:REF7Q:EXPLICIT_DISTINCT_HP_AND_SOLAR_STORE_IDENTITIES");
    }
}
