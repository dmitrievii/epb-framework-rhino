using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

var failures = new List<string>();

Run("B10 approved specific HWB tolerance", () =>
{
    var accepted = H5050EquationKernel.SolveMaximumTransmissionConductanceForSpecificHwb(100, 25, 50, _ => 50.009);
    Assert(accepted.Converged && accepted.Iterations == 1, "Absolute residual inside tolerance");
    var rejected = H5050EquationKernel.SolveMaximumTransmissionConductanceForSpecificHwb(100, 25, 1e9, _ => 1e9 + 0.02, 1);
    Assert(!rejected.Converged, "Relative residual must not override absolute tolerance");
    var result = H5050EquationKernel.SolveMaximumTransmissionConductanceForSpecificHwb(100, 25, 50, lt => lt * 0.2);
    Assert(result.Converged && Math.Abs(result.AchievedAnnualHeatingDemand - 50) <= 0.01, "Converged within approved residual");
    var strict = H5050EquationKernel.SolveMaximumTransmissionConductance(100, 25, 50, _ => 50.009, 1);
    Assert(!strict.Converged, "Research tolerance remains available");
});

Run("B10 independent Table19 and Table35 final bounds", () =>
{
    foreach(var area in new[]{10d,81.79,153.6,2355.66864,10000d})
    foreach(var t in new[]{0d,4.999,5d,5.001,9d,10.939534883720933,14.999,15d,15.001,19.999,20d,20.001,30d})
    {
        Nearly(H5056NormativeEquationKernel.Table19DhwCyclingFactor(area,t),Math.Min(.8,5/Math.Pow(1.25*area,.35)*Math.Clamp((20-t)/15,0,1)));
        Nearly(H5056NormativeEquationKernel.Table35HeatingCyclingFactor(area,t),Math.Min(.5,150/Math.Pow(1.25*area,.9)*Math.Clamp((15-t)/10,0,1)));
    }
    Nearly(H5056NormativeEquationKernel.Table19DhwCyclingFactor(10,10),.8);
    Nearly(H5056NormativeEquationKernel.Table35HeatingCyclingFactor(153.6,10.939534883720933),.5);
});

Run("B10 all diagnostic execution flags remain prohibited in production", () =>
{
    var flags=typeof(H5056ExecutionContext).GetProperties().Where(p=>p.Name.StartsWith("Diagnostic",StringComparison.Ordinal)&&p.PropertyType==typeof(bool)).ToArray();
    Assert(flags.Length==10,"Audit all ten B7–B9 flags");
    var checks=0;
    foreach(var boundary in Enum.GetValues<H5056BuildingDemandBoundaryMode>())
    for(int mask=0;mask<(1<<flags.Length);mask++)
    {
        var ctx=new H5056ExecutionContext(boundary,false,"B10 exhaustive production-context audit");
        for(int i=0;i<flags.Length;i++)flags[i].SetValue(ctx,(mask&(1<<i))!=0);
        bool accepted;
        try{ctx.Validate();accepted=true;}catch(InvalidOperationException){accepted=false;}
        Assert(accepted==(mask==0 && boundary==H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance),$"Production diagnostic leak: {boundary}/{mask}");
        checks++;
    }
    Console.WriteLine($"B10 diagnostic isolation checks: {checks}");
});

Run("OIB 2025 conversion factors", () =>
{
    Check(H5050EnergyCarrier.SolidFossil, 1.46, 1.46, 0.00, 360);
    Check(H5050EnergyCarrier.LiquidFossil, 1.20, 1.20, 0.00, 271);
    Check(H5050EnergyCarrier.GaseousFossil, 1.10, 1.10, 0.00, 201);
    Check(H5050EnergyCarrier.SolidBiogenic, 1.13, 0.10, 1.03, 9);
    Check(H5050EnergyCarrier.Electricity, 1.43, 0.43, 1.00, 74);
    Check(H5050EnergyCarrier.DistrictHeatRenewable, 1.27, 0.07, 1.20, 25);
    Check(H5050EnergyCarrier.DistrictHeatNonRenewable, 1.19, 0.80, 0.39, 118);
    Check(H5050EnergyCarrier.DistrictHeatChp, 0.71, 0.05, 0.66, 22);
    Check(H5050EnergyCarrier.WasteHeat, 0.30, 0.00, 0.30, 22);
});

Run("OIB requirement functions", () =>
{
    Nearly(OibRl6_2025Requirements.ResidentialHouseholdElectricityKilowattHoursPerSquareMetreYear, 13.89);
    Nearly(OibRl6_2025Requirements.AllowableReferenceHeatingDemand(BuildingCategory.SingleFamilyHouse,
        OibBuildingMeasure.NewBuilding, OibCompliancePath.Path1DesignReferenceDemand, 2.0), 22.5);
    Nearly(OibRl6_2025Requirements.AllowableReferenceHeatingDemand(BuildingCategory.SingleFamilyHouse,
        OibBuildingMeasure.NewBuilding, OibCompliancePath.Path2CompensatedMaximumDemand, 2.0), 32.5);
    Nearly(OibRl6_2025Requirements.AllowableExternalCoolingDemand(OibBuildingMeasure.NewBuilding), 1.0);
    Nearly(OibRl6_2025Requirements.ReferenceCoolingEnergyRatio(OibReferenceCoolingType.Compression), 0.3);
});

Run("E5D3 explicit PV optimization partition and legal battery cap", () =>
{
    var preset=H5056HeatingDhwPreset.EfhPvDirectElectricBattery;
    var def=new H5056HeatingDhwDefinition(new ZoneId("Z"),preset,"explicit synthetic PV")
        {PhotovoltaicPeakPowerPartition=new H5056PhotovoltaicPeakPowerPartition(1,2,3)};
    var defaults=H5056NormativeDefaults.Resolve(H5056HeatingDhwCatalog.Metadata(preset));
    var partition=H5056PhotovoltaicSourceSemantics.ResolvePartition(def,defaults);
    Assert(partition.SourceClosed,"Explicit optimization partition closed by conservation");
    Nearly(partition.Partition.OptimizationPeakPowerKilowatts/partition.Partition.TotalPeakPowerKilowatts,0.5);
    Assert(!H5056PhotovoltaicSourceSemantics.ResolvePartition(def with{PhotovoltaicPeakPowerPartition=null},defaults).SourceClosed,"Unpublished partition remains held");
    var flows=new H5050MonthlyEnergyFlow[]{
        new(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,Constant(100),"load"),
        new(H5050EnergyUse.PhotovoltaicSolargebotGeneration,H5050EnergyCarrier.Electricity,Constant(100),"PV",true)};
    foreach(var storage in new[]{false,true})
    {
        var cap=storage?0.7:0.6;
        var ledger=new H5050EnergyCarrierLedger(flows){PhotovoltaicMaximumCoverageFraction=cap,PhotovoltaicElectricalStoragePresent=storage,PhotovoltaicAllocationSourceClosed=true,PhotovoltaicAllocationSourceNote="OIB RL6:2025 4.9.4 explicit residential fixture"};
        var input=new H5050ScenarioInput(H5050ScenarioKind.RealReferenceClimate,ledger,Constant(0),Constant(0),Constant(0),Constant(100),100,true,"synthetic");
        var result=new H5050ScenarioCalculator().Calculate(input);
        Nearly(result.PhotovoltaicAllocation!.NetPhotovoltaicTotal[0],100*cap);
        Nearly(result.PhotovoltaicExport[0],.8*(100-100*cap));
        Nearly(result.FinalEnergyDemand[0],100-100*cap);
        Nearly(result.TechnicalGridElectricityImport[0],0);
        Assert(result.PhotovoltaicAllocation.BatteryDispatchSourceClosed==!storage,"Physical battery dispatch not certified");
        Nearly(result.PhotovoltaicAllocation.StorageCharge[0],0);
        Nearly(result.PhotovoltaicAllocation.StorageDischarge[0],0);
    }
});

Run("Monthly carrier aggregation and on-site allocation", () =>
{
    var importedElectricity = Constant(100.0);
    var gas = Constant(50.0);
    var generation = Constant(30.0);
    var ledger = new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[]
    {
        new(H5050EnergyUse.Lighting, H5050EnergyCarrier.Electricity, importedElectricity, "test"),
        new(H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.GaseousFossil, gas, "test"),
        new(H5050EnergyUse.OnSiteGeneration, H5050EnergyCarrier.Electricity, generation, "test", true),
    });
    var input = new H5050ScenarioInput(H5050ScenarioKind.RealReferenceClimate, ledger,
        gas, MonthlyValues<EnergyKWh>.Zero, importedElectricity, MonthlyValues<EnergyKWh>.Zero,
        100.0, true, "control");
    var r = new H5050ScenarioCalculator().Calculate(input);
    Nearly(r.FinalEnergyDemand[0], 120.0);
    Nearly(r.PrimaryEnergyDemand[0], 70.0 * 1.43 + 50.0 * 1.10);
    Nearly(r.CarbonDioxideEquivalentKilograms[0], 70.0 * 74.0 / 1000.0 + 50.0 * 201.0 / 1000.0);
    Nearly(r.PhotovoltaicExportKilowattHoursPerYear, 0.0);
});

Run("Phase 6.7 independent physical PV balance", () =>
{
    var importedElectricity = Constant(100.0);
    var pvGeneration = Constant(30.0);
    var ledger = new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[]
    {
        new(H5050EnergyUse.OperationalElectricity, H5050EnergyCarrier.Electricity, importedElectricity, "phase6.7-load"),
        new(H5050EnergyUse.PhotovoltaicTechnicalGeneration, H5050EnergyCarrier.Electricity, pvGeneration, "phase6.7-pv", true),
    });
    var input = new H5050ScenarioInput(H5050ScenarioKind.RealSiteClimate, ledger,
        MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, importedElectricity, importedElectricity,
        100.0, true, "Phase 6.7 physical PV control");
    var r = new H5050ScenarioCalculator().Calculate(input);

    // Independent PV must not silently become a legal H5056 SolG/Komp/Opt credit.
    Nearly(r.FinalEnergyDemand[0], 100.0);
    Assert(r.PhotovoltaicAllocation is null, "Independent technical PV must not create a legal PV allocation ledger.");

    // It must, however, close the physical on-site electricity balance.
    Nearly(r.OnSiteElectricityAllocation!.PhotovoltaicGrossGeneration[0], 30.0);
    Nearly(r.PhotovoltaicTechnicalSelfUse![0], 30.0);
    Nearly(r.PhotovoltaicTechnicalExport![0], 0.0);
    Nearly(r.TechnicalGridElectricityImport[0], 70.0);
    Nearly(r.TechnicalOperationalCarbonDioxideEquivalentKilograms[0], 70.0 * 74.0 / 1000.0);
});

Run("Phase 3.30 humidification indicator boundary", () =>
{
    var nonHumidification = Constant(100.0);
    var humidification = Constant(20.0);
    var ledger = new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[]
    {
        new(H5050EnergyUse.HeatingAuxiliary, H5050EnergyCarrier.Electricity, nonHumidification, "control"),
        new(H5050EnergyUse.Humidification, H5050EnergyCarrier.Electricity, humidification, "control")
    });
    var input = new H5050ScenarioInput(H5050ScenarioKind.RealReferenceClimate, ledger,
        MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero,
        MonthlyValues<EnergyKWh>.Zero, 1.0, true, "H5050-1 Eq.83/BefEB boundary control");
    var r = new H5050ScenarioCalculator().Calculate(input);
    Nearly(r.FinalEnergyDemand[0], 100.0);
    Nearly(r.PrimaryEnergyDemand[0], 120.0 * 1.43);
    Nearly(r.PrimaryEnergyNonRenewable[0], 120.0 * 0.43);
    Nearly(r.PrimaryEnergyRenewable[0], 120.0 * 1.00);
    Nearly(r.CarbonDioxideEquivalentKilograms[0], 120.0 * 74.0 / 1000.0);
});

Run("Monthly conversion-factor route", () =>
{
    var factors = Enumerable.Range(0, 12).Select(i => new H5050ConversionFactors(1.0 + i / 100.0, 0.5, 0.5 + i / 100.0, 100.0, "test")).ToArray();
    var profile = new H5050ConversionFactorProfile(H5050EnergyCarrier.Electricity, factors, "test");
    var ledger = new H5050EnergyCarrierLedger(new[] { new H5050MonthlyEnergyFlow(H5050EnergyUse.HouseholdElectricity, H5050EnergyCarrier.Electricity, Constant(10.0), "test") });
    var input = new H5050ScenarioInput(H5050ScenarioKind.RealSiteClimate, ledger, MonthlyValues<EnergyKWh>.Zero,
        MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, Constant(10.0), 100.0, true, "test");
    var r = new H5050ScenarioCalculator().Calculate(input, c => c == H5050EnergyCarrier.Electricity ? profile : H5050ConversionFactorProfile.Constant(c, H5050ConversionFactorCatalog.Resolve(c)));
    Nearly(r.PrimaryEnergyDemand[0], 10.0);
    Nearly(r.PrimaryEnergyDemand[11], 11.1);
});

Run("Six-scenario typed API", () =>
{
    var ledger = new H5050EnergyCarrierLedger(new[] { new H5050MonthlyEnergyFlow(H5050EnergyUse.HouseholdElectricity, H5050EnergyCarrier.Electricity, Constant(1.0), "test") });
    var inputs = Enum.GetValues<H5050ScenarioKind>().Select(k => new H5050ScenarioInput(k, ledger, MonthlyValues<EnergyKWh>.Zero,
        MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, Constant(1.0), 100.0, true, "test")).ToArray();
    var r = new H5050FinalEnergyCalculator().CalculateScenarioSet(BuildingCategory.SingleFamilyHouse, 2.0, inputs);
    Assert(r.Scenarios.Count == 6, "Expected six H 5050 scenarios.");
    Assert(!r.SourceSurfaceClosed, "H 5050 source closure must remain false while real/ref/zul gain-state and section 9.3 dependencies remain unresolved.");
    Assert(!r.H5050_2NumericallyAccepted, "H 5050-2 acceptance must remain false before oracle execution.");
});


Run("Phase 3.26 profile and bounded district-heat mapping", () =>
{
    Assert(H5050IntegratedGateProfile.ProductionProfileId == "AT2025-H5050-IntegratedProduction-v1", "Unexpected H 5050 production profile.");
    Assert(H5050IntegratedGateProfile.Decisions.Count == 15, "Expected 15 distinct Phase-3.26 decisions.");
    Assert(H5050IntegratedGateProfile.Decisions.Distinct(StringComparer.Ordinal).Count() == 15, "Phase-3.26 decision IDs must be unique.");
    Assert(!H5050IntegratedGateProfile.UniversalPart2CompatibilityAvailable, "Universal H 5050 Part2Compatibility must remain unavailable.");
    Assert(H5050EnergyFlowFactory.MapCarrier(H5056EnergyCarrier.DistrictHeat, H5056HeatingDhwPreset.NwgDistrictHeating60_35) == H5050EnergyCarrier.DistrictHeatChp,
        "NWG 60/35 district-heating fixture must retain its bounded CHP discriminator.");
    Assert(H5050EnergyFlowFactory.MapCarrier(H5056EnergyCarrier.DistrictHeat, H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe) == H5050EnergyCarrier.DistrictHeatNonRenewable,
        "MFH tertiary/two-pipe district-heating fixture must retain the non-renewable district row.");
});


Run("Phase 3.28 conventional source rows and tertiary DHW closure", () =>
{
    var newRows = new[]
    {
        H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,
        H5056HeatingDhwPreset.EfhWorstCase,
        H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler,
        H5056HeatingDhwPreset.MfhDistrictHeatingTertiary
    };
    Assert(newRows.All(x => H5056DhwLossCatalog.TryResolve(x, out var row) && row.SourceTranscribed),
        "Expected all four newly materialized DHW topology rows.");
    Assert(newRows.All(x => H5056AuxiliaryEnergyCatalog.TryResolve(x, out var row) && row.SourceTranscribed),
        "Expected all four newly materialized auxiliary rows.");

    var dhw = H5056DhwLossCatalog.Resolve(H5056HeatingDhwPreset.MfhDistrictHeatingTertiary);
    var auxiliary = H5056AuxiliaryEnergyCatalog.Resolve(H5056HeatingDhwPreset.MfhDistrictHeatingTertiary);
    Assert(dhw.SystemUnitCount == 36, "Tertiary DHW row must contain 36 units.");
    Nearly(dhw.GrossFloorAreaPerSystemSquareMetres ?? 0.0, 81.79);
    Assert(!dhw.HasCirculation, "Tertiary DHW row must have no circulation.");
    Assert(dhw.BranchMaterial == H5056DhwBranchMaterial.Plastic, "Tertiary DHW branch material must be plastic.");
    Assert(dhw.StorageType == H5056DhwStorageType.IndirectPost1994 && dhw.StorageConnectionsInsulated,
        "Tertiary DHW storage row must be indirect post-1994 with insulated connections.");
    Assert(auxiliary.HasDhwStorageChargingPump && auxiliary.HasDhwHeatExchangerChargingPump,
        "Tertiary DHW row must activate storage and heat-exchanger charging pumps.");
});

Run("H5058 Eq61 to H5050 Eq93 carrier-resolved transfer", () =>
{
    var main = Constant(10.0);
    var rejection = Constant(1.0);
    var staticPump = Constant(0.5);
    var roomFan = Constant(0.5);
    var zero = MonthlyValues<EnergyKWh>.Zero;
    var total = Constant(12.0);
    var ledger = new H5058Eq61To64FinalLedger(
        MonthlyCompressionMachineElectricity: zero,
        MonthlyAbsorptionMachineHeat: main,
        MonthlyHeatRejectionElectricity: rejection,
        MonthlyRltPumpElectricity: zero,
        MonthlyStaticPumpElectricity: staticPump,
        MonthlyRoomFanElectricity: roomFan,
        MonthlyAirTransportCoolingElectricity: zero,
        MonthlyDistrictCoolingEnergy: zero,
        MonthlyCoolingEnergyDemand: total,
        MonthlyNonNormativeAuxiliaryEnergyExcluded: zero,
        AnnualCompressionMachineElectricityKilowattHours: 0.0,
        AnnualAbsorptionMachineHeatKilowattHours: 120.0,
        AnnualHeatRejectionElectricityKilowattHours: 12.0,
        AnnualRltPumpElectricityKilowattHours: 0.0,
        AnnualStaticPumpElectricityKilowattHours: 6.0,
        AnnualRoomFanElectricityKilowattHours: 6.0,
        AnnualAirTransportCoolingElectricityKilowattHours: 0.0,
        AnnualDistrictCoolingEnergyKilowattHours: 0.0,
        AnnualCoolingEnergyDemandKilowattHours: 144.0,
        ConditionedGrossFloorAreaSquareMetres: 100.0,
        SpecificAnnualCoolingEnergyDemandKilowattHoursPerSquareMetre: 1.44,
        AnnualCoolingTechnologyEnergyDemandKilowattHours: 144.0,
        SpecificAnnualCoolingTechnologyEnergyDemandKilowattHoursPerSquareMetre: 1.44,
        SourceInputsClosed: true,
        InterpretationProfile: "test",
        SourceNote: "H 5050 Eq. 93 carrier-transfer control");
    var zone = new H5058ZoneResult(new ZoneId("Z-P326"), H5058CoolingSystemKind.AbsorptionActivatedSlab,
        zero, zero, main, zero, zero, total, H5050EnergyCarrier.DistrictHeatRenewable, true, "test")
    { Eq61To64 = ledger };
    var result = new H5058CoolingResult(new[] { zone }, Array.Empty<Diagnostic>(), true, false);
    var transfer = new H5058CoolingCalculator().ToH5050Transfer(result);
    var flows = transfer.CarrierResolvedFlows!.Where(x => x.Use == H5050EnergyUse.Cooling).ToArray();
    Assert(flows.Length == 2, $"Expected main and auxiliary cooling flows, got {flows.Length}.");
    var mainFlow = flows.Single(x => x.Carrier == H5050EnergyCarrier.DistrictHeatRenewable);
    var auxiliaryFlow = flows.Single(x => x.Carrier == H5050EnergyCarrier.Electricity);
    Nearly(mainFlow.EnergyKilowattHours[0], 10.0);
    Nearly(auxiliaryFlow.EnergyKilowattHours[0], 2.0);
    Nearly(transfer.CoolingFinalEnergy![0], 12.0);
});

Run("H5056 exact-row claim remains fail-closed for candidate presets", () =>
{
    foreach (var m in H5056HeatingDhwCatalog.All)
    {
        var d = H5056NormativeDefaults.Resolve(m);
        var x = H5056ExactDefaultCatalog.Resolve(m, d);
        Assert(!x.ExactTableRowsClosed || (m.PreBalanceInputTranscribed && m.FullSystemInputTranscribed && d.SourceInputsClosed),
            $"Preset {m.Preset} was promoted without a source-closed topology/default set.");
    }
});

Run("H5050 source/acceptance separation", () =>
{
    Assert(H5050NormativeCoverage.IsExecutableSourceSurfaceClosed, "The registered H 5050 equation surface must be executable.");
    Assert(!H5050NormativeCoverage.IsSourceSurfaceClosed, "H 5050 source closure must remain false while the AT2025 profile retains explicit open source conflicts.");
    Assert(!H5050NormativeCoverage.IsNumericallyAccepted, "H 5050-2 numerical acceptance must not auto-promote.");
});

Run("E5D2 independently declared monthly conversion factors", () =>
{
    var carrier=H5050EnergyCarrier.Electricity;
    var rows=Enumerable.Range(1,12).Select(m=>new H5050ConversionFactors(1.0+m/100.0,0.4,0.6+m/100.0,50+m,"Synthetic month "+m)).ToArray();
    var profile=new H5050ConversionFactorProfile(carrier,rows,"Synthetic test only; not national factors");
    var resolver=H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{profile});
    var january=rows[0]; rows[0]=rows[1];
    Nearly(resolver(carrier)[0].PrimaryTotal,january.PrimaryTotal);
    var input=new H5050ScenarioInput(H5050ScenarioKind.RealSiteClimate,
        new H5050EnergyCarrierLedger(new[]{new H5050MonthlyEnergyFlow(H5050EnergyUse.Lighting,carrier,Constant(100),"fixture")}),
        MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,Constant(100),MonthlyValues<EnergyKWh>.Zero,100,true,"synthetic fixture");
    var r=new H5050ScenarioCalculator().Calculate(input,resolver);
    for(int m=0;m<12;m++){
        Nearly(r.FinalEnergyDemand[m],100);
        Nearly(r.PrimaryEnergyDemand[m],100*(1+(m+1)/100.0));
        Nearly(r.CarbonDioxideEquivalentKilograms[m],100*(51+m)/1000.0);
    }
    void Reject(Action action){try{action();}catch(ArgumentException){return;}catch(InvalidOperationException){return;}throw new Exception("Expected rejection");}
    Reject(()=>resolver(H5050EnergyCarrier.GaseousFossil));
    Reject(()=>H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{profile,profile}));
    Reject(()=>H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{profile with {MonthlyFactors=rows.Take(11).ToArray()}}));
    Reject(()=>H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{H5050MonthlyConversionFactorCatalog.Resolve(carrier)}));
    Reject(()=>H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{profile with {MonthlyFactors=Enumerable.Repeat(H5050ConversionFactorCatalog.Resolve(carrier),12).ToArray()}}));
    Reject(()=>H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{profile with {MonthlyFactors=rows.Select(f=>f with {PrimaryTotal=-1}).ToArray()}}));
    Reject(()=>H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{profile with {MonthlyFactors=rows.Select(f=>f with {PrimaryTotal=99}).ToArray()}}));
    Reject(()=>H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{profile with {Carrier=H5050EnergyCarrier.DistrictCoolingUnrated}}));
});

if (failures.Count > 0)
{
    Console.Error.WriteLine($"H 5050 AT2025 PHASE2 VALIDATION TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}
Console.WriteLine("H 5050 AT2025 PHASE3.30 VALIDATION TESTS PASS: factors + bounded carrier mapping + conventional source rows + tertiary DHW closure + H5058 Eq61/Eq93 split + monthly aggregation + six-scenario API + source/acceptance guards + BefEB EEB-exclusion/PEB-inclusion guard");
return 0;

MonthlyValues<EnergyKWh> Constant(double q) => new(Enumerable.Repeat(q, 12));
void Check(H5050EnergyCarrier carrier, double total, double non, double ren, double co2)
{
    var f = H5050ConversionFactorCatalog.Resolve(carrier);
    Nearly(f.PrimaryTotal, total); Nearly(f.PrimaryNonRenewable, non); Nearly(f.PrimaryRenewable, ren); Nearly(f.CarbonDioxideEquivalentGramsPerKilowattHour, co2);
}
void Run(string name, Action action)
{
    try { action(); Console.WriteLine("PASS " + name); }
    catch (Exception ex) { failures.Add("FAIL " + name + ": " + ex.Message); }
}
void Nearly(double actual, double expected, double tolerance = 1e-10)
{
    if (Math.Abs(actual - expected) > tolerance) throw new Exception($"expected {expected:R}, got {actual:R}");
}
void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
