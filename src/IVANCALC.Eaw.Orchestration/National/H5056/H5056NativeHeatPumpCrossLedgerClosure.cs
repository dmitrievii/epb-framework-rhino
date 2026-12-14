using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 6B.5: guarded H5056-first rebasing, followed by independent H5050 factory
/// reconstruction and exact twelve-month equivalence to the already validated 6B.4
/// posting. All changes are prepared locally; the caller commits only on PASS.
/// </summary>
public static class H5056NativeHeatPumpCrossLedgerClosure
{
    public sealed record Result(H5056HeatingDhwResult H5056,
        H5050EnergyCarrierLedger H5050, IReadOnlyList<string> GeneratorPaths,
        string Status);

    private static bool Near(double a,double b) => double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static void Require(bool condition,string code,string note)
    {
        if(!condition)throw new InvalidOperationException($"EN4-6B5-{code}: {note}");
    }
    private static MonthlyValues<EnergyKWh> Monthly(Func<int,double> f) =>
        new(Enumerable.Range(0,12).Select(f));

    /// <summary>Does not mutate input ledger or the frozen authoring/source graph.
    /// project-specific caller supplies a full H5050 built directly from original H5056,
    /// and a factory that rebuilds the ledger from the newly rebased H5056.</summary>
    public static Result Apply(H5056HeatingDhwResult original,
        H5050EnergyCarrierLedger originalLedger,
        IReadOnlyList<H5050NativeHeatPumpCandidate> candidates,
        H5050ScenarioKind scenario,
        Func<H5056HeatingDhwResult,H5050EnergyCarrierLedger> rebuild)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(originalLedger);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(rebuild);
        var selected=candidates.Where(c=>c.Scenario==scenario).ToArray();
        Require(scenario==H5050ScenarioKind.RealSiteClimate&&selected.Length==1,
            "100","physical H5056 rebase requires one source-verified real-site plant");
        Require(original.Zones.Count==1 && original.PreBalance.Zones.Count==1,
            "101","a single exclusive H5056 zone and canonical pre-balance area are required");
        var c=selected[0];
        var zone=original.Zones.Single();
        Require(zone.ZoneId.Value==c.ZoneId && original.PreBalance.Zones[0].ZoneId==zone.ZoneId,
            "102","mismatched H5056 zone and physical source ownership");
        var bgf=original.PreBalance.Zones[0].GrossFloorAreaSquareMetres;
        Require(double.IsFinite(bgf)&&bgf>0,"103","canonical zone gross floor area is unavailable");
        Require(zone.FinalBalance is not null && zone.Section17Indicators is not null &&
            zone.AuxiliaryEnergy is not null &&
            (zone.RequiredHeatingGeneratorInletKilowattHours is not null || zone.HeatingGeneration is not null) &&
            zone.PhysicalHeatingGeneration is null,"104","complete non-rebased H5056 source diagnostics required");
        // 6B.4 is the original source-identity gate. It checks exclusive source rows,
        // signed source evidence, DHW absence and monthly physical conservation.
        var expected=H5050NativeHeatPumpReplacement.Apply(originalLedger,original.Zones,selected,scenario);
        Require(expected.Flows.Any(f=>f.NativeGeneratorComponents.Any(g=>g.GeneratorId==c.HeatPumpGeneratorId)),
            "105","physical H5050 row is not generator-owned");

        var generationPath=$"H5056/{c.ZoneId}/HEATING_GENERATION";
        var auxRows=originalLedger.Flows.Where(f=>f.Use==H5050EnergyUse.HeatingAuxiliary &&
            f.Carrier==H5050EnergyCarrier.Electricity && !f.IsExport &&
            f.NativeAuxiliaryComponents.Any(x=>x.SourceComponentPath==generationPath)).ToArray();
        Require(auxRows.Length==1,"106","cannot rebase source-unattributed generation auxiliary");
        var oldAux=auxRows[0].NativeAuxiliaryComponents.Single(x=>x.SourceComponentPath==generationPath).MonthlyKilowattHours;
        var d=zone.AuxiliaryEnergy!;
        Require(Enumerable.Range(0,12).All(m=>Near(d.HeatingGenerationAuxiliary[m],oldAux[m])&&
            Near(d.HeatPumpAuxiliary[m],0)),"107",
            "H5056 generator auxiliary is not independently attributable; old HP auxiliary may not be double counted");
        Require(zone.Ledger.PhotovoltaicGrossYield.AnnualSum<=1e-9 &&
            zone.Ledger.SolarThermalYieldHeating.AnnualSum<=1e-9 &&
            zone.Ledger.ChpElectricalYield.AnnualSum<=1e-9,"108",
            "combined renewable/cogeneration generation routes require separate allocation");
        // H5056 Eq.(15) is affine in generation loss and environmental yield for the
        // frozen heating-useful-demand state.  Net loss is fuel input minus backup
        // delivered heat; its sign may be negative for LHV condensing equipment.
        // The HP source heat is an environmental yield, NOT final electricity.
        var loss=Monthly(m=>c.BackupFuelKwh[m]-c.BackupUsefulKwh[m]);
        var env=c.SourceExtractionKwh;
        var heatingPart=Monthly(m=>zone.FinalBalance!.HeatingComponentKilowattHours[m]+
            (loss[m]-zone.Ledger.HeatingGenerationLosses[m])-
            (env[m]-zone.Ledger.HeatPumpEnvironmentalYieldHeating[m]));
        var newAux=Monthly(m=>zone.Ledger.AuxiliaryEnergyHeating[m]-oldAux[m]+
            c.GenerationAuxiliaryElectricityKwh[m]);
        for(var m=0;m<12;m++)
        {
            Require(Near(heatingPart[m],c.CompressorElectricityKwh[m]+c.BackupFuelKwh[m]),
                "109",$"H5056 Eq.(15) and physical generator final energy disagree in month {m+1}");
            Require(heatingPart[m]>=-1e-9 && newAux[m]>=-1e-9,
                "110",$"negative net final-energy or generator auxiliary in month {m+1}");
            Require(Near(c.HeatPumpUsefulKwh[m]+c.BackupUsefulKwh[m],
                c.CompressorElectricityKwh[m]+env[m]+c.BackupUsefulKwh[m]),
                "111",$"first-law generator identity fails month {m+1}");
            Require(Near(zone.HeatingEnergyDemandKilowattHours[m],
                zone.FinalBalance!.HeatingComponentKilowattHours[m]
                +zone.FinalBalance.DhwComponentKilowattHours[m]
                +zone.Ledger.AuxiliaryEnergyHeating[m]+zone.Ledger.AuxiliaryEnergyDhw[m]),
                "112",$"original H5056 Eq.(14) system ledger is not source-consistent in month {m+1}");
            Require(Near(zone.FinalBalance!.DhwComponentKilowattHours[m],0),
                "113","physical source may not be rebased across a nonzero DHW service");
        }
        var qheb=Monthly(m=>heatingPart[m]+zone.FinalBalance!.DhwComponentKilowattHours[m]
            +newAux[m]+zone.Ledger.AuxiliaryEnergyDhw[m]);
        var hteb=Monthly(m=>zone.HeatingTechnologyEnergyDemandKilowattHours[m]
            +(qheb[m]-zone.HeatingEnergyDemandKilowattHours[m])
            +(env[m]-zone.Ledger.HeatPumpEnvironmentalYieldHeating[m]));
        var updatedDiag=d with {
            Source=d.Source+"; EN15316-4-2:PHYSICAL_VERIFIED:Stage6B5",
            HeatingGenerationAuxiliary=c.GenerationAuxiliaryElectricityKwh,
            HeatingTotalAuxiliary=Monthly(m=>d.HeatingTotalAuxiliary[m]-oldAux[m]+c.GenerationAuxiliaryElectricityKwh[m]),
            TotalSection13Auxiliary=Monthly(m=>d.TotalSection13Auxiliary[m]-oldAux[m]+c.GenerationAuxiliaryElectricityKwh[m])
        };
        var l=zone.Ledger with {
            HeatingGenerationLosses=loss,
            HeatPumpEnvironmentalYieldHeating=env,
            GenerationFinalEnergyElectricityHeating=c.CompressorElectricityKwh,
            GenerationFinalEnergyGaseousHeating=c.BackupCarrier==H5050EnergyCarrier.GaseousFossil?c.BackupFuelKwh:MonthlyValues<EnergyKWh>.Zero,
            GenerationFinalEnergyLiquidFossilHeating=c.BackupCarrier==H5050EnergyCarrier.LiquidFossil?c.BackupFuelKwh:MonthlyValues<EnergyKWh>.Zero,
            GenerationFinalEnergySolidBiogenicHeating=c.BackupCarrier==H5050EnergyCarrier.SolidBiogenic?c.BackupFuelKwh:MonthlyValues<EnergyKWh>.Zero,
            AuxiliaryEnergyHeating=newAux
        };
        var oldTech=zone.Section17Indicators!;
        var section17=oldTech with {
            SpecificAnnualHeatingTechnologyEnergyDemandKilowattHoursPerSquareMetreYear=hteb.AnnualSum/bgf,
            SpecificAnnualSpaceHeatingTechnologyEnergyDemandKilowattHoursPerSquareMetreYear=
                (heatingPart.AnnualSum-zone.UsefulSpaceHeatingDemandKilowattHours.AnnualSum)/bgf,
            Source=oldTech.Source+"; Stage6B5 independently rebased H5056 generator"
        };
        var alloc=new H5056PhysicalHeatingGeneratorAllocation(c.SystemId,c.HeatPumpGeneratorId,
            c.BackupGeneratorId,c.ZoneId,c.BackupCarrier?.ToString(),
            c.HeatPumpUsefulKwh,c.BackupUsefulKwh,c.CompressorElectricityKwh,env,
            c.BackupFuelKwh,c.GenerationAuxiliaryElectricityKwh,loss,c.Source);
        var rebasedZone=zone with {
            Ledger=l,
            HeatingEnergyDemandKilowattHours=qheb,
            HeatingTechnologyEnergyDemandKilowattHours=hteb,
            AuxiliaryEnergy=updatedDiag,
            FinalBalance=zone.FinalBalance! with {HeatingComponentKilowattHours=heatingPart,
                Source=zone.FinalBalance.Source+"; Stage6B5 physical monthly source rebase"},
            Section17Indicators=section17,
            PhysicalHeatingGeneration=alloc,
            CoverageNote=zone.CoverageNote+" Stage6B5: source-verified HP+backup generation, environmental yield, loss and generation-only auxiliaries rebased; manufacturer/national acceptance unchanged."
        };
        var rebased=original with{Zones=new[]{rebasedZone}};
        var rebuilt=rebuild(rebased);
        // The old independently source-verified 6B.4 posting and the new H5056-derived
        // carrier ledger MUST match every imported/exported month by service/carrier;
        // mere annual equality would conceal month shifts and cross-carrier leakage.
        var keys=rebuilt.Flows.Concat(expected.Flows)
            .Select(f=>(f.Use,f.Carrier,f.IsExport)).Distinct().ToArray();
        foreach(var key in keys)
            for(var m=0;m<12;m++)
            {
                double A=rebuilt.Flows.Where(f=>f.Use==key.Use&&f.Carrier==key.Carrier&&f.IsExport==key.IsExport).Sum(f=>f.EnergyKilowattHours[m]);
                double B=expected.Flows.Where(f=>f.Use==key.Use&&f.Carrier==key.Carrier&&f.IsExport==key.IsExport).Sum(f=>f.EnergyKilowattHours[m]);
                Require(Near(A,B),"114",$"H5056->H5050 physical carrier mismatch: {key.Use}/{key.Carrier}, month {m+1}");
            }
        Require(rebuilt.PhotovoltaicAllocationSourceClosed==expected.PhotovoltaicAllocationSourceClosed &&
            rebuilt.PhotovoltaicElectricalStoragePresent==expected.PhotovoltaicElectricalStoragePresent &&
            rebuilt.PhotovoltaicMaximumCoverageFraction==expected.PhotovoltaicMaximumCoverageFraction,
            "115","non-generator PV allocation metadata changed during H5056 rebase");
        var generatorPaths=expected.Flows.SelectMany(f=>f.NativeGeneratorComponents)
            .Select(g=>g.SourceComponentPath).Distinct(StringComparer.Ordinal).ToArray();
        Require(generatorPaths.Length==(c.BackupGeneratorId is null?1:2),"116",
            "physical HP and backup identity cannot be accounted once each");
        return new(rebased,expected,generatorPaths,
            "STAGE6B5_H5056_GENERATION_REBASED_H5050_MONTHLY_CARRIER_EXACT");
    }
}
