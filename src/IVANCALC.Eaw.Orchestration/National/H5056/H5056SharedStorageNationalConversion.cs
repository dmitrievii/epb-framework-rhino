using System;
using System.Collections.Generic;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Ephemeral climate-specific independent charging allocation. Not a serialized user energy input.</summary>
public sealed record H5056NationalStorageConversionPlan(
    H5056SharedStorageGeneratorConversion.HeatPumpInput HeatPump,
    H5056SharedStorageGeneratorConversion.BoilerInput Boiler,
    double DeclaredExternalBoilerAuxiliaryKw);

/// <summary>Reconcile independently established service charging duties against the
/// committed physical tank trajectory before using the national boiler operator.
/// This is a conversion receipt, not a carrier-ledger replacement or an inferred
/// allocation of mixed storage withdrawals.</summary>
public static class H5056SharedStorageNationalConversion
{
    public static IReadOnlyList<H5056SharedStorageGeneratorConversion.BoilerReceipt> PrepareBoiler(
        EawUnifiedStoragePhysicalEvidence physical, ClimateBasis expectedClimate,
        H5056SharedStorageGeneratorConversion.BoilerInput input)
    {
        ArgumentNullException.ThrowIfNull(physical);
        ArgumentNullException.ThrowIfNull(input);
        physical.RequireNationalPostingBoundary(expectedClimate);
        if(physical.PhysicalStorageId!=input.StorageId || physical.Year!=input.Year || input.Months is not {Count:12})
            throw new InvalidOperationException("EN15316-5-REF7S-BOILER-IDENTITY: storage/calendar differ from committed trajectory");
        for(int i=0;i<12;i++){
            var m=physical.Months[i];
            if(!m.SourceAcceptedHeatByDeviceKwh.TryGetValue(input.GeneratorId,out var accepted)||m.SolarAcceptedHeatByDeviceKwh.ContainsKey(input.GeneratorId))
                throw new InvalidOperationException("EN15316-5-REF7S-BOILER-SOURCE: boiler is not the committed non-solar source");
            var duty=input.Months[i];
            if(duty is null||!double.IsFinite(duty.AcceptedHeatKwh)||Math.Abs(accepted-duty.AcceptedHeatKwh)>1e-8*Math.Max(1,accepted))
                throw new InvalidOperationException("EN15316-5-REF7S-BOILER-HEAT: declared charging duties differ from committed source heat");
        }
        return H5056SharedStorageGeneratorConversion.ConvertCombinedBoiler(input);
    }
    public static IReadOnlyList<H5056SharedStorageGeneratorConversion.HeatPumpReceipt> PrepareHeatPump(
        EawUnifiedStoragePhysicalEvidence physical, ClimateBasis expectedClimate,
        H5056SharedStorageGeneratorConversion.HeatPumpInput input)
    {
        ArgumentNullException.ThrowIfNull(physical);
        ArgumentNullException.ThrowIfNull(input);
        physical.RequireNationalPostingBoundary(expectedClimate);
        if(physical.PhysicalStorageId!=input.StorageId||physical.Year!=input.Year||input.Months is not {Count:12})
            throw new InvalidOperationException("EN15316-5-REF7T-HP-IDENTITY: storage/calendar differ from committed trajectory");
        for(int i=0;i<12;i++){
            var m=physical.Months[i];
            if(!m.SourceAcceptedHeatByDeviceKwh.TryGetValue(input.GeneratorId,out var accepted)||m.SolarAcceptedHeatByDeviceKwh.ContainsKey(input.GeneratorId))
                throw new InvalidOperationException("EN15316-5-REF7T-HP-SOURCE: heat pump is not the committed non-solar source");
            var duty=input.Months[i];
            if(duty is null||!double.IsFinite(duty.AcceptedHeatKwh)||Math.Abs(accepted-duty.AcceptedHeatKwh)>1e-8*Math.Max(1,accepted))
                throw new InvalidOperationException("EN15316-5-REF7T-HP-HEAT: charging duties differ from committed source heat");
        }
        return H5056SharedStorageGeneratorConversion.ConvertHeatPump(input);
    }

    /// <summary>Technical atomic posting only. Existing carrier receipts must already agree with
    /// independently recalculated H5056 conversion. Does not infer service attribution, replace
    /// physical control, or authorize nonzero external generator auxiliary or coupled recovery.</summary>
    public static H5056UnifiedSharedPlantResult ApplyVerifiedNationalConversion(
        H5056HeatingDhwResult original,H5050EnergyCarrierLedger oldLedger,
        EawUnifiedStoragePhysicalEvidence physical,H5056UnifiedStorageAtomicBinding binding,
        H5056HeatingDhwDefinition frozenDefinition,
        H5056SharedStorageGeneratorConversion.HeatPumpInput heatPump,
        H5056SharedStorageGeneratorConversion.BoilerInput boiler,
        double declaredExternalBoilerAuxiliaryKw)
    {
        if(binding.Scenario is not (H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)||
           heatPump.GeneratorId==boiler.GeneratorId||binding.Devices.Count!=2||
           !binding.Devices.Any(d=>d.DeviceId==heatPump.GeneratorId&&d.Carrier==H5050EnergyCarrier.Electricity)||
           !binding.Devices.Any(d=>d.DeviceId==boiler.GeneratorId)||declaredExternalBoilerAuxiliaryKw!=0||
           heatPump.StorageLitres!=boiler.StorageLitres||frozenDefinition.HeatingStorageAuthoring?.ExplicitVolumeLitres!=boiler.StorageLitres)
            throw new InvalidOperationException("EN15316-5-REF7T-PLANT-CONTRACT: two independent generators, exact storage volume and zero external boiler drive required");
        if(physical.Months is not {Count:12} || physical.Months.Any(m=>m is null||!m.ServiceBoundaryMeasured))
            throw new InvalidOperationException("EN15316-5-REF7T-BOUNDARY-EVIDENCE: explicit measured unmet and recoverable loss boundary required for all months");
        var climate=binding.Scenario==H5050ScenarioKind.RealReferenceClimate?ClimateBasis.Reference:ClimateBasis.Site;
        var hp=PrepareHeatPump(physical,climate,heatPump);
        var b=PrepareBoiler(physical,climate,boiler);
        if(hp.Any(x=>x.SourceAuxiliaryKwh>1e-10))
            throw new InvalidOperationException("EN15316-5-REF7T-AUX-OWNER: nonzero HP source drive requires device-specific auxiliary reconciliation");
        var fuel=boiler.Selector.FuelClass switch {
            H5056Section18FuelClass.Gaseous=>H5050EnergyCarrier.GaseousFossil,
            H5056Section18FuelClass.Liquid=>H5050EnergyCarrier.LiquidFossil,
            H5056Section18FuelClass.Solid=>H5050EnergyCarrier.SolidBiogenic,
            _=>throw new InvalidOperationException("EN15316-5-REF7T-FUEL")};
        if(!binding.Devices.Any(d=>d.DeviceId==boiler.GeneratorId&&d.Carrier==fuel))
            throw new InvalidOperationException("EN15316-5-REF7T-FUEL: selector differs from physical carrier");
        MonthlyValues<EnergyKWh> M(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
        var zero=MonthlyValues<EnergyKWh>.Zero;
        var hpCandidate=new H5050NativeHeatPumpCandidate(binding.Scenario,binding.SystemId,heatPump.GeneratorId,null,binding.ZoneId.Value,null,
            M(i=>hp[i].HeatingChargeKwh+hp[i].DhwChargeKwh),zero,M(i=>hp[i].HeatingDriveKwh+hp[i].DhwDriveKwh),
            M(i=>hp[i].EnvironmentalHeatKwh),zero,zero,"H5056:REF7T:COMPARATIVE_HP:"+heatPump.ChargeAllocationEvidence);
        var boilerCandidate=new H5050NativeBoilerCandidate(binding.Scenario,binding.SystemId,boiler.GeneratorId,binding.ZoneId.Value,fuel,
            M(i=>b[i].HeatingChargeKwh+b[i].DhwChargeKwh),M(i=>b[i].FuelKwh),zero,"H5056:REF7T:COMBINED_BOILER:"+boiler.ChargeAllocationEvidence);
        return H5056UnifiedStorageSharedPlantClosure.ApplyNationalConversion(original,oldLedger,physical,binding,frozenDefinition,hpCandidate,boilerCandidate);
    }
}
