using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>
/// Carrier-resolved H 5050 scenario calculator. Phase 5.7 materializes the H 5056-1 §12 PV
/// allocation at this boundary because HEB plus household/operational electricity are both known
/// here. Gross PV is never silently reconstructed from one aggregate stream.
/// </summary>
public sealed class H5050ScenarioCalculator
{
    private static bool IsPvUse(H5050EnergyUse use) => use is
        H5050EnergyUse.PhotovoltaicSolargebotGeneration or
        H5050EnergyUse.PhotovoltaicCompensationGeneration or
        H5050EnergyUse.PhotovoltaicOptimizationGeneration or
        H5050EnergyUse.PhotovoltaicGeneration;

    public H5050ScenarioResult Calculate(
        H5050ScenarioInput input,
        Func<H5050EnergyCarrier, H5050ConversionFactorProfile>? factorResolver = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!Enum.IsDefined(input.Scenario)) throw new ArgumentOutOfRangeException(nameof(input.Scenario));
        var allowableScenario = input.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate;
        if (!allowableScenario && input.ReferenceRequirementBoundary is not null)
            throw new InvalidOperationException("EAW-H5050-REF6B: reference allowance cannot be attached to a real or reference-ventilation scenario.");
        var referenceBoundary = allowableScenario
            ? input.ReferenceRequirementBoundary ?? H5050ReferenceRequirementBoundary.Evaluate(Array.Empty<H5050ReferenceEquipmentPlan>())
            : null;
        // H5058 §9.6 Eq.(25) gives physical imported cooling. H5050 §9.1/§9.2
        // gives the conversion equations, but OIB RL6:2025 has no universal Fernkälte
        // conversion-factor row. ONLY a separately documented authority decision may
        // authorize the carrier. Arbitrary factorResolver delegates cannot bypass this.
        var hasCold = input.Ledger.Flows.Any(x => x.Carrier == H5050EnergyCarrier.DistrictCoolingUnrated);
        H5050ConversionFactorProfile? authorizedCold = null;
        if (hasCold)
            authorizedCold = H5050DistrictCoolingConversionGate.Validate(input,input.DistrictCoolingConversionApproval);
        else if (input.DistrictCoolingConversionApproval is not null)
            throw new InvalidOperationException("EN45-6E5R1-COOLING_AUTHORITY: no physical imported chilled-energy carrier to authorize");
        var providedResolver = factorResolver;
        var independentElectricity=referenceBoundary?.IndependentPlant is
            {IndependentHeatingPosted:true,InstalledRenewablesExcluded:true,InstalledElectricityFactorsExcluded:true};
        factorResolver = carrier => carrier == H5050EnergyCarrier.DistrictCoolingUnrated
            ? authorizedCold ?? throw new InvalidOperationException("EN45-6E5R1-COOLING_AUTHORITY: no approved factor")
            : (independentElectricity && carrier==H5050EnergyCarrier.Electricity
                ? null : providedResolver?.Invoke(carrier)) ?? H5050ConversionFactorProfile.Constant(
                carrier,H5050ConversionFactorCatalog.Resolve(carrier));

        if (!double.IsFinite(input.GrossFloorAreaSquareMetres) || input.GrossFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(input.GrossFloorAreaSquareMetres));

        var final = new double[12];
        var primary = new double[12];
        var primaryNon = new double[12];
        var primaryRen = new double[12];
        var co2 = new double[12];
        var compensationFinal = new double[12];
        var compensationPrimary = new double[12];
        var export = new double[12];
        var grossSol = new double[12];
        var grossKomp = new double[12];
        var grossOpt = new double[12];
        var grossTotal = new double[12];
        var coverable = new double[12];
        var netPvTotal = new double[12];
        var netPvKomp = new double[12];
        var section16ElectricDemand = new double[12];
        var section16ChpGross = new double[12];
        var section16PvGross = new double[12];
        var section16GrossProduced = new double[12];
        var section16DirectUse = new double[12];
        var section16Export = new double[12];
        var section16ChpExport = new double?[12];
        var section16PvExport = new double?[12];
        var section16ComponentClosed = true;
        var section16Notes = new List<string>();
        var technicalGridElectricityImport = new double[12];
        var technicalOperationalCo2 = new double[12];
        var technicalPvSelfUse = new double?[12];

        if (input.Ledger.Flows.Any(x=>x.ResidentialCoolingFanOutsideNormativeScope && (x.IsExport || x.Use!=H5050EnergyUse.Ventilation || x.Carrier!=H5050EnergyCarrier.Electricity ||
            x.NativeAuxiliaryComponents.Count!=1 || !x.NativeAuxiliaryComponents[0].SourceComponentPath.EndsWith("/RESIDENTIAL_COOLING_AIR_TRANSPORT",StringComparison.Ordinal))))
            throw new InvalidOperationException("EAW-H5050-RES-B10F: invalid residential cooling fan scope marker.");
        var uncooledScope = input.Ledger.Flows.Any(x=>x.UncooledNwgFanOutsideCertificateScope);
        if (uncooledScope && (input.SourceInputsClosed || input.Scenario is not (H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate) ||
            input.CoolingEnergyDemand.AnnualSum!=0 || input.Ledger.Flows.Any(x=>x.Use==H5050EnergyUse.Cooling || x.ResidentialCoolingFanOutsideNormativeScope) ||
            input.Ledger.Flows.Any(x=>x.UncooledNwgFanOutsideCertificateScope && (x.IsExport || x.Use!=H5050EnergyUse.Ventilation || x.Carrier!=H5050EnergyCarrier.Electricity ||
                x.NativeAuxiliaryComponents.Count!=1 || !x.NativeAuxiliaryComponents[0].SourceComponentPath.EndsWith("/UNCOOLED_NWG_COOLING_AIR_TRANSPORT",StringComparison.Ordinal)))))
            throw new InvalidOperationException("Invalid non-certifying uncooled NWG fan scope.");
        if (uncooledScope)
            foreach(var row in input.Ledger.Flows.Where(x=>x.UncooledNwgFanOutsideCertificateScope))
                H5050NativeAuxiliaryProvenance.Validate(row.EnergyKilowattHours,row.NativeAuxiliaryComponents);
        var residentialFanScope = input.Ledger.Flows.Any(x=>x.ResidentialCoolingFanOutsideNormativeScope);
        var scopedFan = residentialFanScope || uncooledScope;
        var hasPv = input.Ledger.Flows.Any(x => x.IsExport && IsPvUse(x.Use));
        if (scopedFan && (hasPv || input.Ledger.Flows.Any(x=>x.IsExport && x.EnergyKilowattHours.AnnualSum>0)))
            throw new InvalidOperationException("EAW-H5050-RES-B10F: annual residential fan and generation/renewable interaction requires separate qualification.");
        if (hasPv)
        {
            if (input.Ledger.Flows.Any(x => x.Use == H5050EnergyUse.PhotovoltaicGeneration))
                throw new InvalidOperationException(
                    "EAW-H5050-PV-033: legacy aggregate PhotovoltaicGeneration reached the Phase-5.7 production allocator. The three Eq.(197)-(203) legal partitions are mandatory.");
            if (input.Ledger.PhotovoltaicMaximumCoverageFraction is not { } xmax || !double.IsFinite(xmax) || xmax is < 0.0 or > 1.0)
                throw new InvalidOperationException(
                    "EAW-H5050-PV-032: a PV system is present but the legal monthly xmax value is unresolved. The calculator refuses the previous implicit xmax=1.00 fallback.");
        }

        var xMax = input.Ledger.PhotovoltaicMaximumCoverageFraction ?? 0.0;

        for (var month = 0; month < 12; month++)
        {
            grossSol[month] = SumExport(input, H5050EnergyUse.PhotovoltaicSolargebotGeneration, month);
            grossKomp[month] = SumExport(input, H5050EnergyUse.PhotovoltaicCompensationGeneration, month);
            grossOpt[month] = SumExport(input, H5050EnergyUse.PhotovoltaicOptimizationGeneration, month);
            grossTotal[month] = grossSol[month] + grossKomp[month] + grossOpt[month];

            // H 5050-1 Eq.(78)/(81)/(83): humidification is excluded from EEB but remains in PEB/CO2.
            // H 5056-1 Eq.(205)/(206) and Eq.(207)/(208) cap PV against the monthly energy demand
            // before PV; Eq.(217)/(218) requires proportional allocation to the EEB components.
            var eebBeforeByCarrier = FinalEnergyImports(input.Ledger,month);
            var allBeforeByCarrier = Enum.GetValues<H5050EnergyCarrier>()
                .ToDictionary(
                    c => c,
                    c => input.Ledger.Flows
                        .Where(x => !x.IsExport && x.Carrier == c)
                        .Sum(x => Math.Max(0.0, x.EnergyKilowattHours[month])));
            var normativeBeforeByCarrier = !scopedFan ? allBeforeByCarrier : Enum.GetValues<H5050EnergyCarrier>().ToDictionary(c=>c,c=>input.Ledger.Flows
                .Where(x=>!x.IsExport && x.Carrier==c && !x.ResidentialCoolingFanOutsideNormativeScope && !x.UncooledNwgFanOutsideCertificateScope).Sum(x=>Math.Max(0.0,x.EnergyKilowattHours[month])));
            var demandBeforePv = eebBeforeByCarrier.Values.Sum();
            coverable[month] = demandBeforePv * xMax;
            netPvTotal[month] = Math.Min(grossTotal[month], coverable[month]);       // Eq.(215)/(216)
            netPvKomp[month] = Math.Min(grossKomp[month], coverable[month]);        // Eq.(209)/(210)
            export[month] = 0.80 * Math.Max(0.0, grossTotal[month] - netPvTotal[month]); // Eq.(221)/(222)

            var chpGeneration = OnSiteGeneration(input.Ledger,month);

            // H 5056-1 §16 Eq.(311)-(316): one physical building-generation balance over CHP + PV.
            // This is separate from the OIB/H5050 legal PV-credit/export route above.
            var independentPvGeneration = SumExport(input, H5050EnergyUse.PhotovoltaicTechnicalGeneration, month);
            section16ElectricDemand[month] = allBeforeByCarrier[H5050EnergyCarrier.Electricity];
            section16ChpGross[month] = chpGeneration;
            section16PvGross[month] = grossTotal[month] + independentPvGeneration;
            var section16 = H5050OnSiteElectricitySemantics.AllocateMonth(
                section16ElectricDemand[month], chpGeneration, section16PvGross[month]);
            section16GrossProduced[month] = section16.GrossProducedKilowattHours;
            section16DirectUse[month] = section16.DirectUseKilowattHours;
            section16Export[month] = section16.ExportKilowattHours;
            section16ChpExport[month] = section16.ChpExportKilowattHours;
            section16PvExport[month] = section16.PhotovoltaicExportKilowattHours;
            if (section16.PhotovoltaicExportKilowattHours is { } pvExportTechnical)
                technicalPvSelfUse[month] = Math.Max(0.0, section16PvGross[month] - pvExportTechnical);
            section16ComponentClosed &= section16.ComponentExportAttributionSourceClosed;
            if (!section16Notes.Contains(section16.SourceNote, StringComparer.Ordinal)) section16Notes.Add(section16.SourceNote);

            // Phase 6.7 physical operational balance: on-site generation reduces only grid electricity.
            // This indicator is deliberately separate from the normative H5050/OIB legal PV-credit result.
            technicalGridElectricityImport[month] = Math.Max(0.0, section16ElectricDemand[month] - section16DirectUse[month]);
            foreach (var carrier in Enum.GetValues<H5050EnergyCarrier>())
            {
                var technicalQ = carrier == H5050EnergyCarrier.Electricity
                    ? technicalGridElectricityImport[month]
                    : allBeforeByCarrier[carrier];
                if (technicalQ <= 0.0) continue;
                var technicalFactors = factorResolver(carrier)[month];
                technicalOperationalCo2[month] += technicalQ * technicalFactors.CarbonDioxideEquivalentGramsPerKilowattHour / 1000.0;
            }

            var eebAfterTotal = AllocatePvProportionally(eebBeforeByCarrier, netPvTotal[month]);
            var eebAfterKomp = AllocatePvProportionally(eebBeforeByCarrier, netPvKomp[month]);
            var allAfterTotal = ApplySameCarrierReductions(normativeBeforeByCarrier, eebBeforeByCarrier, eebAfterTotal);
            var allAfterKomp = ApplySameCarrierReductions(normativeBeforeByCarrier, eebBeforeByCarrier, eebAfterKomp);

            // CHP remains a separate co-product. It offsets residual electricity after the normative
            // PV allocation and does not alter PV export accounting.
            ApplyElectricOnSiteGeneration(eebAfterTotal, allAfterTotal, chpGeneration);
            ApplyElectricOnSiteGeneration(eebAfterKomp, allAfterKomp, chpGeneration);

            foreach (var carrier in Enum.GetValues<H5050EnergyCarrier>())
            {
                var qEeb = eebAfterTotal[carrier];
                var qAll = allAfterTotal[carrier];
                var qCompEeb = eebAfterKomp[carrier];
                var qCompAll = allAfterKomp[carrier];
                final[month] += qEeb;
                compensationFinal[month] += qCompEeb;

                if (qAll > 0.0)
                {
                    var factors = factorResolver(carrier)[month];
                    primary[month] += qAll * factors.PrimaryTotal;
                    primaryNon[month] += qAll * factors.PrimaryNonRenewable;
                    primaryRen[month] += qAll * factors.PrimaryRenewable;
                    co2[month] += qAll * factors.CarbonDioxideEquivalentGramsPerKilowattHour / 1000.0;
                }
                if (qCompAll > 0.0)
                {
                    var factors = factorResolver(carrier)[month];
                    compensationPrimary[month] += qCompAll * factors.PrimaryTotal;
                }
            }
        }

        var area = input.GrossFloorAreaSquareMetres;
        var grossSolV = new MonthlyValues<EnergyKWh>(grossSol);
        var grossKompV = new MonthlyValues<EnergyKWh>(grossKomp);
        var grossOptV = new MonthlyValues<EnergyKWh>(grossOpt);
        var grossTotalV = new MonthlyValues<EnergyKWh>(grossTotal);
        var coverableV = new MonthlyValues<EnergyKWh>(coverable);
        var netTotalV = new MonthlyValues<EnergyKWh>(netPvTotal);
        var netKompV = new MonthlyValues<EnergyKWh>(netPvKomp);
        var exportV = new MonthlyValues<EnergyKWh>(export);
        var compensationFinalV = new MonthlyValues<EnergyKWh>(compensationFinal);
        var compensationPrimaryV = new MonthlyValues<EnergyKWh>(compensationPrimary);

        H5050PhotovoltaicAllocationResult? pvAllocation = hasPv
            ? new H5050PhotovoltaicAllocationResult(
                grossSolV, grossKompV, grossOptV, grossTotalV,
                coverableV, netTotalV, netKompV,
                MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero,
                exportV, xMax, input.Ledger.PhotovoltaicElectricalStoragePresent,
                !input.Ledger.PhotovoltaicElectricalStoragePresent,
                input.Ledger.PhotovoltaicAllocationSourceClosed,
                input.Ledger.PhotovoltaicAllocationSourceNote
                + (input.Ledger.PhotovoltaicElectricalStoragePresent
                    ? " Battery charge/discharge/SOC remain zero and source-open; storage presence affects only the source-specified legal xmax cap."
                    : string.Empty))
            : null;

        var section16Allocation = new H5050OnSiteElectricityAllocationResult(
            new MonthlyValues<EnergyKWh>(section16ElectricDemand),
            new MonthlyValues<EnergyKWh>(section16ChpGross),
            new MonthlyValues<EnergyKWh>(section16PvGross),
            new MonthlyValues<EnergyKWh>(section16GrossProduced),
            new MonthlyValues<EnergyKWh>(section16DirectUse),
            new MonthlyValues<EnergyKWh>(section16Export),
            section16ChpExport.All(x => x.HasValue) ? new MonthlyValues<EnergyKWh>(section16ChpExport.Select(x => x!.Value)) : null,
            section16PvExport.All(x => x.HasValue) ? new MonthlyValues<EnergyKWh>(section16PvExport.Select(x => x!.Value)) : null,
            section16ComponentClosed,
            H5050OnSiteElectricitySemantics.ProfileId,
            string.Join(" ", section16Notes));

        return new H5050ScenarioResult(
            input.Scenario,
            input.HeatingEnergyDemand,
            input.CoolingEnergyDemand,
            input.LightingEnergyDemand,
            input.HouseholdOrOperationalElectricity,
            new MonthlyValues<EnergyKWh>(final),
            new MonthlyValues<EnergyKWh>(primary),
            new MonthlyValues<EnergyKWh>(primaryNon),
            new MonthlyValues<EnergyKWh>(primaryRen),
            new MonthlyValues<EnergyKWh>(co2),
            area,
            input.HeatingEnergyDemand.AnnualSum / area,
            final.Sum() / area,
            primary.Sum() / area,
            primaryNon.Sum() / area,
            primaryRen.Sum() / area,
            co2.Sum() / area,
            export.Sum(),
            input.Ledger,
            input.SourceInputsClosed && !scopedFan && (!allowableScenario || referenceBoundary?.NormativeLimitAvailable == true),
            input.SourceNote + (referenceBoundary is { } rb ? " " + rb.Status + "; no normative limit." : string.Empty) + (residentialFanScope ? " H5050 residential cooling-fan scope conditional; statutory HOLD." : string.Empty) + (uncooledScope ? " H5050 uncooled NWG certificate fan scope comparative; statutory HOLD." : string.Empty),
            input.BuildingDemandState,
            input.TechnicalEnergyState)
        {
            SystemFlowMetrics = input.SystemFlowMetrics,
            ReferenceRequirementBoundary = referenceBoundary,
            PhotovoltaicExport = exportV,
            PhotovoltaicAllocation = pvAllocation,
            OnSiteElectricityAllocation = section16Allocation,
            TechnicalOnSiteElectricityExport = new MonthlyValues<EnergyKWh>(section16Export),
            ChpTechnicalExport = section16Allocation.ChpTechnicalExport,
            PhotovoltaicTechnicalExport = section16Allocation.PhotovoltaicTechnicalExport,
            PhotovoltaicTechnicalSelfUse = technicalPvSelfUse.All(x => x.HasValue) ? new MonthlyValues<EnergyKWh>(technicalPvSelfUse.Select(x => x!.Value)) : null,
            TechnicalGridElectricityImport = new MonthlyValues<EnergyKWh>(technicalGridElectricityImport),
            TechnicalOperationalCarbonDioxideEquivalentKilograms = new MonthlyValues<EnergyKWh>(technicalOperationalCo2),
            TechnicalOperationalCarbonDioxideEquivalentKilogramsPerSquareMetreYear = technicalOperationalCo2.Sum() / area,
            CompensationOnlyFinalEnergyDemand = compensationFinalV,
            CompensationOnlyPrimaryEnergyDemand = compensationPrimaryV,
            CompensationOnlyFinalEnergyKilowattHoursPerSquareMetreYear = compensationFinal.Sum() / area,
            CompensationOnlyPrimaryEnergyKilowattHoursPerSquareMetreYear = compensationPrimary.Sum() / area,
        };
    }

    private static Dictionary<H5050EnergyCarrier,double> FinalEnergyImports(H5050EnergyCarrierLedger ledger,int month) =>
        Enum.GetValues<H5050EnergyCarrier>()
                .ToDictionary(
                    c => c,
                    c => ledger.Flows
                        .Where(x => !x.IsExport && x.Carrier == c && x.Use != H5050EnergyUse.Humidification && !x.ResidentialCoolingFanOutsideNormativeScope && !x.UncooledNwgFanOutsideCertificateScope)
                        .Sum(x => Math.Max(0.0, x.EnergyKilowattHours[month])));

    private static double OnSiteGeneration(H5050EnergyCarrierLedger ledger,int month) =>
        ledger.Flows
                .Where(x => x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity && x.Use == H5050EnergyUse.OnSiteGeneration)
                .Sum(x => Math.Max(0.0, x.EnergyKilowattHours[month]));

    /// <summary>Reconcile a settled state with the original scoped imports and the
    /// credited PV and CHP. Technical exports do not constitute a second credit.</summary>
    public static double VerifyMonthlyCarrierBalance(H5050ScenarioResult state)
    {
        double largest=0;
        for(int month=0;month<12;month++)
        {
            var imports=FinalEnergyImports(state.Ledger,month);
            var credited=state.PhotovoltaicAllocation?.NetPhotovoltaicTotal[month]??0;
            if(!double.IsFinite(credited)||credited<0||credited>imports.Values.Sum()+1e-8)
                throw new InvalidOperationException("Invalid PV credit for "+state.Scenario);
            var net=AllocatePvProportionally(imports,credited);
            ApplyElectricGenerationCredit(net,OnSiteGeneration(state.Ledger,month));
            var expected=net.Values.Sum();
            var error=Math.Abs(expected-state.FinalEnergyDemand[month]);
            if(!double.IsFinite(error)||error>1e-8+1e-10*Math.Abs(expected))
                throw new InvalidOperationException($"Carrier balance mismatch for {state.Scenario}, month {month+1}.");
            largest=Math.Max(largest,error);
        }
        return largest;
    }

    private static double SumExport(H5050ScenarioInput input, H5050EnergyUse use, int month) =>
        input.Ledger.Flows
            .Where(x => x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity && x.Use == use)
            .Sum(x => Math.Max(0.0, x.EnergyKilowattHours[month]));

    private static Dictionary<H5050EnergyCarrier, double> AllocatePvProportionally(
        IReadOnlyDictionary<H5050EnergyCarrier, double> before,
        double netPv)
    {
        var total = before.Values.Sum();
        var result = before.ToDictionary(x => x.Key, x => x.Value);
        if (total <= 0.0 || netPv <= 0.0) return result;
        var bounded = Math.Min(netPv, total);
        foreach (var carrier in before.Keys)
            result[carrier] = Math.Max(0.0, before[carrier] - bounded * before[carrier] / total);
        return result;
    }

    private static Dictionary<H5050EnergyCarrier, double> ApplySameCarrierReductions(
        IReadOnlyDictionary<H5050EnergyCarrier, double> allBefore,
        IReadOnlyDictionary<H5050EnergyCarrier, double> eebBefore,
        IReadOnlyDictionary<H5050EnergyCarrier, double> eebAfter)
    {
        var result = allBefore.ToDictionary(x => x.Key, x => x.Value);
        foreach (var carrier in result.Keys.ToArray())
        {
            var reduction = Math.Max(0.0, eebBefore[carrier] - eebAfter[carrier]);
            result[carrier] = Math.Max(0.0, result[carrier] - reduction);
        }
        return result;
    }

    private static void ApplyElectricOnSiteGeneration(
        IDictionary<H5050EnergyCarrier, double> eeb,
        IDictionary<H5050EnergyCarrier, double> all,
        double generation)
    {
        if (generation <= 0.0) return;
        ApplyElectricGenerationCredit(eeb,generation);
        ApplyElectricGenerationCredit(all,generation);
    }

    private static void ApplyElectricGenerationCredit(IDictionary<H5050EnergyCarrier,double> demand,double generation)
    {
        if(generation>0)demand[H5050EnergyCarrier.Electricity]-=Math.Min(demand[H5050EnergyCarrier.Electricity],generation);
    }
}
