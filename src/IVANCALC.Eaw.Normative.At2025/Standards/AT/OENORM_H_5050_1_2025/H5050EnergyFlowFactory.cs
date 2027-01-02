using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Creates the carrier-resolved H 5050 ledger from upstream normative results.</summary>
public static class H5050EnergyFlowFactory
{
    /// <summary>Settled generator imports across every carrier for one
    /// thermal service. Reporting is a projection of the final H5050 ledger,
    /// not a second incomplete list of generator carrier arrays.</summary>
    public static MonthlyValues<EnergyKWh> GeneratorServiceEnergy(H5050EnergyCarrierLedger ledger,H5050EnergyUse service)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        if(service is not (H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater))
            throw new ArgumentOutOfRangeException(nameof(service));
        var rows=ledger.Flows.Where(f=>f.Use==service&&!f.IsExport).ToArray();
        return new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>
        {
            var value=rows.Sum(f=>f.EnergyKilowattHours[m]);
            if(!double.IsFinite(value)||value<0)throw new InvalidOperationException("Invalid settled generator service import.");
            return value;
        }));
    }

    public static H5050EnergyCarrierLedger Build(
        EawProject project,
        H5056HeatingDhwResult? heating,
        H5059LightingResult? lighting,
        H5050ExternalSystemEnergy? external,
        IReadOnlyList<double> monthlyUsageWeights,
        List<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var flows = new List<H5050MonthlyEnergyFlow>();
        var pvStoragePresent = false;
        var pvAllocationSourceClosed = true;
        var pvAllocationNotes = new List<string>();
        var pvPresent = false;

        if (heating is not null)
        {
            foreach (var zone in heating.Zones)
            {
                var zoneFlowStart = flows.Count;
                var meta = H5056HeatingDhwCatalog.Metadata(zone.Preset);
                var aux = H5050EquationKernel.Sum(zone.Ledger.AuxiliaryEnergyHeating, zone.Ledger.AuxiliaryEnergyDhw);
                var ventilationFanAux = ClampSubset(zone.Ledger.VentilationFanAuxiliaryElectricity, aux);
                var heatingDhwSystemAux = Subtract(aux, ventilationFanAux);
                var thermal = new MonthlyValues<EnergyKWh>(Enumerable.Range(0, 12)
                    .Select(i => Math.Max(0.0, zone.HeatingEnergyDemandKilowattHours[i] - aux[i])));

                if (HasExplicitGenerationCarrierLedger(zone.Ledger))
                {
                    var displayName=zone.GeneratorClassification is {IndependentProductionGenerator:true,GeneratorKind:H5056GeneratorKind.CombinationBoiler,Fuel:H5056EnergyCarrier.NaturalGas} g
                        ? $"{g.GeneratorTypeId} (independent physical gas boiler)" : zone.GeneratorClassification is {IndependentProductionGenerator:true,Fuel:H5056EnergyCarrier.Biomass,Section18BoilerFamily:H5056Section18BoilerFamily.PelletAutomatic or H5056Section18BoilerFamily.PelletCondensing} p
                        ? $"{p.GeneratorTypeId} (independent physical pellet boiler)" : meta.DisplayName;
                    AddExplicitGenerationCarrierFlows(flows, zone, heatingDhwSystemAux, ventilationFanAux, aux, diagnostics, displayName);
                }
                else if (meta.EnergyCarrier == H5056EnergyCarrier.Mixed)
                {
                    AddMixedPresetFlows(flows, zone, thermal, heatingDhwSystemAux, ventilationFanAux, diagnostics);
                }
                else
                {
                    // Eq.(14)-(16) already provide the source-separated non-auxiliary HEB
                    // components. Do not collapse DHW into SpaceHeating merely because both
                    // services use the same carrier (the former district-heating path did that,
                    // which made DHW disappear from the H 5050 ledger and every downstream chart).
                    var carrier = zone.GeneratorClassification is {IndependentProductionGenerator:true, GeneratorKind:H5056GeneratorKind.DistrictHeating, Fuel:H5056EnergyCarrier.DistrictHeat, DistrictSupplyClass:H5056DistrictSupplyClass.NonRenewable}
                        ? H5050EnergyCarrier.DistrictHeatNonRenewable : MapCarrier(meta.EnergyCarrier, zone.Preset);
                    if (zone.FinalBalance is { } finalBalance)
                    {
                        var h = finalBalance.HeatingComponentKilowattHours;
                        var dhw = finalBalance.DhwComponentKilowattHours;
                        if (h.AnnualSum > 1e-12)
                            flows.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating, carrier, h,
                                $"ÖNORM H 5056-1:2025-10 Eq.(15) service-separated heating — {meta.DisplayName}"));
                        if (dhw.AnnualSum > 1e-12)
                            flows.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.DomesticHotWater, carrier, dhw,
                                $"ÖNORM H 5056-1:2025-10 Eq.(16) service-separated DHW — {meta.DisplayName}"));

                        var maxServiceDelta = Enumerable.Range(0, 12)
                            .Max(i => Math.Abs((h[i] + dhw[i]) - thermal[i]));
                        if (maxServiceDelta > 1e-6)
                            diagnostics.Add(new Diagnostic(
                                "EAW-H5050-LEDGER-SERVICE-002", DiagnosticSeverity.Error,
                                $"H 5056 Eq.(15)+(16) service split differs from QHEB excluding auxiliaries by up to {maxServiceDelta:F6} kWh/month for {meta.DisplayName}. The source-separated service ledger is retained and certification remains fail-closed.",
                                zone.ZoneId.Value));
                    }
                    else
                    {
                        diagnostics.Add(new Diagnostic(
                            "EAW-H5050-LEDGER-SERVICE-001", DiagnosticSeverity.Error,
                            $"H 5056 result for {meta.DisplayName} has no Eq.(15)/(16) FinalBalance service split. H 5050 refuses to relabel the combined thermal demand as space heating because that would hide DHW.",
                            zone.ZoneId.Value));
                    }
                    AddAuxiliaryServiceFlows(flows, heatingDhwSystemAux, ventilationFanAux, meta.DisplayName, zone);
                }

                // The inherited fixture ID describes the actual system, not this isolated reference generator.
                // Do not publish a groundwater or source-exact label for the conditional B11E ledger.
                if (zone.ReferenceHeatPumpCrossClassCells is not null)
                {
                    for(var index=zoneFlowStart;index<flows.Count;index++)
                    {
                        if(zone.PhysicalSecondaryBoiler is {} secondary)
                        {
                            // Preserve the typed fuel owner; do not overwrite it with an archived HP label.
                            if(flows[index].Carrier!=H5050EnergyCarrier.Electricity) continue;
                            flows[index]=flows[index] with {SourceId=$"H5056 REF7P comparative physical bivalent system {secondary.SystemId} — {flows[index].Use}; source-open"};
                        }
                        else flows[index]=flows[index] with {SourceId=$"H5056 B11E validation-only OIB air/water reference HP — {flows[index].Use}; source-open"};
                    }
                }

                if (zone.BivalentJointCells is not null)
                {
                    for(var index=zoneFlowStart;index<flows.Count;index++)
                        flows[index]=flows[index] with {SourceId=$"H5056 B11G validation-only bivalent A/W + logwood — {flows[index].Use}; source-open"};
                }

                // Attach non-additive H5056 native generation lineage at the source boundary,
                // only after service/carrier decomposition has been determined by H5056.
                H5050NativeGenerationLineage.Attach(flows, zoneFlowStart, zone);
                H5050SharedPhysicalGeneratorLineage.Attach(flows, zoneFlowStart, zone);
                var pvGross = zone.Ledger.PhotovoltaicGrossYield;
                if (pvGross.AnnualSum > 0.0)
                {
                    pvPresent = true;
                    pvStoragePresent |= zone.Ledger.ElectricalStoragePresent;
                    if (zone.Ledger.PhotovoltaicAllocation is not { } allocation)
                    {
                        pvAllocationSourceClosed = false;
                        diagnostics.Add(new Diagnostic(
                            "EAW-H5050-PV-037", DiagnosticSeverity.Error,
                            $"H 5056 reports {pvGross.AnnualSum:G17} kWh/a gross PV for {meta.DisplayName}, but no Phase-5.7 three-part allocation boundary is present. H 5050 refuses to reconstruct a hidden aggregate PV stream."));
                    }
                    else
                    {
                        AddPvPartition(flows, H5050EnergyUse.PhotovoltaicSolargebotGeneration, allocation.GrossSolargebot, meta.DisplayName, "PPK,SolG / Eq.(198),(201)");
                        AddPvPartition(flows, H5050EnergyUse.PhotovoltaicCompensationGeneration, allocation.GrossCompensation, meta.DisplayName, "PPK,Komp / Eq.(199),(202)");
                        AddPvPartition(flows, H5050EnergyUse.PhotovoltaicOptimizationGeneration, allocation.GrossOptimization, meta.DisplayName, "PPK,Opt / Eq.(203)");
                        // Legal monthly PV credit does not require physical battery dispatch (OIB RL6:2025 4.9.4).
                        pvAllocationSourceClosed &= allocation.Readiness.SourceInputsClosed;
                        pvAllocationNotes.Add(zone.Ledger.RenewableRouteSourceNote);
                    }
                }

                var chpYield = zone.Ledger.ChpElectricalYield;
                if (chpYield.AnnualSum > 0.0)
                    flows.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.OnSiteGeneration, H5050EnergyCarrier.Electricity, chpYield,
                        $"ÖNORM H 5056-1:2025-10 CHP electrical yield — {meta.DisplayName}", true));
                AddHumidificationCarrierFlows(flows, zone, diagnostics, meta.DisplayName);
            }
        }

        if (lighting is not null)
        {
            foreach (var zone in lighting.Zones)
                flows.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.Lighting, H5050EnergyCarrier.Electricity,
                    zone.MonthlyLightingEnergyKilowattHours,
                    zone.Segments.Any(x => x.Method == H5059LightingMethod.DetailedEn15193Method1)
                        ? "ÖNORM H 5059-1:2025-10 §5.1 / EN 15193-1:2021 Method 1; BGF-normalized annual kWh, SINGLE national lighting posting; sources=" +
                          string.Join(",",zone.Segments.Select(x=>x.SourceId))
                        : "ÖNORM H 5059-1:2025-10 " + (zone.Segments.All(x => x.Method == H5059LightingMethod.Benchmark) ? "§6 Benchmark" : "§5 FastTrack") + "; SINGLE national lighting posting")
                { NativeLightingComponents = new[]{new H5050NativeLightingComponent(
                    zone.ZoneId.Value,zone.Segments.Count==1?zone.Segments[0].SourceId:string.Empty,
                    zone.Segments.Count==1,zone.MonthlyLightingEnergyKilowattHours)} });
        }

        external ??= new H5050ExternalSystemEnergy();
        var resolved = external.CarrierResolvedFlows ?? Array.Empty<H5050MonthlyEnergyFlow>();
        // One lighting-energy owner across H 5050. An external receipt must not be
        // additive to the selected national H 5059/EN 15193 result.
        var externalLightingCount = resolved.Count(x=> x.Use == H5050EnergyUse.Lighting);
        if (externalLightingCount > 1 || (externalLightingCount > 0 && lighting?.Zones.Count > 0))
            throw new InvalidOperationException("EAW-H5050-LIGHT-OWNER-001: Competing national and external lighting electricity postings; select exactly one BelEB source.");
        if (project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding && resolved.Any(x=>x.ResidentialCoolingFanOutsideNormativeScope))
            throw new InvalidOperationException("EAW-H5050-RES-B10F: residential scope marker in NWG.");
        if (resolved.Any(x=>x.UncooledNwgFanOutsideCertificateScope) &&
            (project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding ||
             project.UseZones.Any(z=>z.IsCooled) || external.CoolingFinalEnergy is not null ||
             resolved.Any(x=>x.Use==H5050EnergyUse.Cooling)))
            throw new InvalidOperationException("Uncooled NWG certificate fan scope conflicts with physical cooling authority.");
        flows.AddRange(resolved);
        if (external.CoolingFinalEnergy is not null && !resolved.Any(x => x.Use == H5050EnergyUse.Cooling))
            flows.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.Cooling, external.CoolingCarrier, external.CoolingFinalEnergy, "Validated H 5058 transfer"));
        if (external.VentilationFinalEnergy is not null && !resolved.Any(x => x.Use == H5050EnergyUse.Ventilation))
            flows.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.Ventilation, external.VentilationCarrier, external.VentilationFinalEnergy, "Validated H 5057 transfer"));
        if (external.HumidificationFinalEnergy is not null && !resolved.Any(x => x.Use == H5050EnergyUse.Humidification))
            flows.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.Humidification, external.HumidificationCarrier, external.HumidificationFinalEnergy, "Validated H 5057/H 5056 transfer"));

        var grossArea = project.UseZones.Sum(x => x.ConditionedGrossFloorAreaSquareMetres);
        var category = project.RegulatoryContext.BuildingCategory;
        var baseElectricity = external.HouseholdOrOperationalElectricity;
        if (baseElectricity is null && category != BuildingCategory.NonResidentialBuilding)
        {
            baseElectricity = AllocateAnnual(
                grossArea * OibRl6_2025Requirements.ResidentialHouseholdElectricityKilowattHoursPerSquareMetreYear,
                monthlyUsageWeights);
        }

        if (baseElectricity is not null)
        {
            flows.Add(new H5050MonthlyEnergyFlow(
                category != BuildingCategory.NonResidentialBuilding ? H5050EnergyUse.HouseholdElectricity : H5050EnergyUse.OperationalElectricity,
                H5050EnergyCarrier.Electricity,
                baseElectricity,
                category != BuildingCategory.NonResidentialBuilding
                    ? (external.HouseholdOrOperationalElectricity is null ? "Legacy HHSB fallback (unresolved profile)" : "H5050-1 §5.2 HHSB resolved or explicitly supplied series")
                    : "Externally supplied BSB/operational-electricity series"));
        }
        else
        {
            diagnostics.Add(new Diagnostic(
                "EAW-H5050-UPSTREAM-BSB",
                DiagnosticSeverity.Warning,
                "A non-residential H 5050 calculation requires the B 8110-5 use-profile operational-electricity demand (BSB). No value was supplied, therefore no invented default is inserted and the H 5050 scenario remains incomplete."));
        }

        double? pvXmax = null;
        if (pvPresent)
        {
            if (category != BuildingCategory.NonResidentialBuilding)
                pvXmax = pvStoragePresent ? 0.70 : 0.60;
            else
            {
                pvAllocationSourceClosed = false;
                diagnostics.Add(new Diagnostic(
                    "EAW-H5050-PV-XMAX-NWG", DiagnosticSeverity.Error,
                    "Phase 5.7 does not infer a non-residential OIB xmax usage category from building category alone. An explicit legal-use profile is required before non-residential PV allocation can execute."));
            }
        }

        return new H5050EnergyCarrierLedger(flows.ToArray())
        {
            PhotovoltaicMaximumCoverageFraction = pvXmax,
            PhotovoltaicElectricalStoragePresent = pvStoragePresent,
            PhotovoltaicAllocationSourceClosed = !pvPresent || pvAllocationSourceClosed,
            PhotovoltaicAllocationSourceNote = !pvPresent
                ? string.Empty
                : $"H 5056-1 Eq.(197)-(222) three-part boundary; residential 24 h OIB xmax={(pvXmax?.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) ?? "UNRESOLVED")}. "
                  + string.Join(" ", pvAllocationNotes.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct())
        };
    }

    private static void AddPvPartition(
        List<H5050MonthlyEnergyFlow> flows,
        H5050EnergyUse use,
        MonthlyValues<EnergyKWh> gross,
        string displayName,
        string route)
    {
        if (gross.AnnualSum <= 1e-12) return;
        flows.Add(new H5050MonthlyEnergyFlow(
            use, H5050EnergyCarrier.Electricity, gross,
            $"ÖNORM H 5056-1:2025-10 §12 {route} gross PV — {displayName}", true));
    }


    private static void AddHumidificationCarrierFlows(
        List<H5050MonthlyEnergyFlow> flows,
        H5056ZoneHeatingDhwSystemResult zone,
        List<Diagnostic> diagnostics,
        string displayName)
    {
        var ledger = zone.Ledger;
        void Add(MonthlyValues<EnergyKWh> energy, H5050EnergyCarrier carrier, string carrierNote)
        {
            if (energy.AnnualSum <= 0.0) return;
            flows.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.Humidification, carrier, energy,
                $"ÖNORM H 5056-1:2025-10 humidification — {displayName}; {carrierNote}; {ledger.HumidificationSourceNote}"));
        }

        Add(ledger.HumidificationFinalEnergyElectricity, H5050EnergyCarrier.Electricity, "Table 61/62 electricity");
        Add(ledger.HumidificationFinalEnergyGaseousFossil, H5050EnergyCarrier.GaseousFossil, "Table 62 gas");
        Add(ledger.HumidificationFinalEnergyLiquidFossil, H5050EnergyCarrier.LiquidFossil, "Table 62 oil");

        if (ledger.HumidificationFinalEnergyDistrictSteam.AnnualSum > 0.0)
            diagnostics.Add(new Diagnostic(
                "EAW-H5050-HUM-STEAM-CARRIER",
                DiagnosticSeverity.Error,
                "H 5056 Table 62 district-steam humidification is numerically source-closed, but the current H 5050/OIB carrier taxonomy has no authoritative district-steam conversion-factor mapping. The energy is not relabelled as district heat; downstream certification remains fail-closed."));

        var resolved = H5050EquationKernel.Sum(
            H5050EquationKernel.Sum(ledger.HumidificationFinalEnergyElectricity, ledger.HumidificationFinalEnergyGaseousFossil),
            H5050EquationKernel.Sum(ledger.HumidificationFinalEnergyLiquidFossil, ledger.HumidificationFinalEnergyDistrictSteam));
        if (Math.Abs(resolved.AnnualSum - ledger.HumidificationFinalEnergy.AnnualSum) > 1e-7)
            diagnostics.Add(new Diagnostic(
                "EAW-H5050-HUM-CONSERVATION",
                DiagnosticSeverity.Error,
                $"Carrier-resolved humidification energy ({resolved.AnnualSum:G17} kWh/a) does not equal the H 5056 aggregate ({ledger.HumidificationFinalEnergy.AnnualSum:G17} kWh/a)."));
    }

    public static H5050EnergyCarrier MapCarrier(H5056EnergyCarrier carrier, H5056HeatingDhwPreset preset) => carrier switch
    {
        H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips => H5050EnergyCarrier.SolidBiogenic,
        H5056EnergyCarrier.NaturalGas => H5050EnergyCarrier.GaseousFossil,
        H5056EnergyCarrier.HeatingOil => H5050EnergyCarrier.LiquidFossil,
        H5056EnergyCarrier.Hydrogen => H5050EnergyCarrier.Hydrogen,
        H5056EnergyCarrier.Electricity => H5050EnergyCarrier.Electricity,
        H5056EnergyCarrier.DistrictHeat => preset == H5056HeatingDhwPreset.NwgDistrictHeating60_35
            ? H5050EnergyCarrier.DistrictHeatChp
            : H5050EnergyCarrier.DistrictHeatNonRenewable,
        _ => H5050EnergyCarrier.Electricity,
    };


    private static bool HasExplicitGenerationCarrierLedger(H5056MonthlySystemLedger ledger) =>
        ledger.GenerationFinalEnergyElectricityHeating.AnnualSum
        + ledger.GenerationFinalEnergyElectricityDhw.AnnualSum
        + ledger.GenerationFinalEnergyGaseousHeating.AnnualSum
        + ledger.GenerationFinalEnergyGaseousDhw.AnnualSum
        + ledger.GenerationFinalEnergySolidBiogenicHeating.AnnualSum
        + ledger.GenerationFinalEnergySolidBiogenicDhw.AnnualSum
        + ledger.GenerationFinalEnergyHydrogenHeating.AnnualSum
        + ledger.GenerationFinalEnergyHydrogenDhw.AnnualSum
        + ledger.GenerationFinalEnergyLiquidFossilHeating.AnnualSum
        + ledger.GenerationFinalEnergyLiquidFossilDhw.AnnualSum > 1e-12;

    private static void AddExplicitGenerationCarrierFlows(
        List<H5050MonthlyEnergyFlow> flows,
        H5056ZoneHeatingDhwSystemResult zone,
        MonthlyValues<EnergyKWh> heatingDhwSystemAux,
        MonthlyValues<EnergyKWh> ventilationFanAux,
        MonthlyValues<EnergyKWh> totalAux,
        List<Diagnostic> diagnostics,
        string displayName)
    {
        AddExplicit(flows, H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.Electricity,
            zone.Ledger.GenerationFinalEnergyElectricityHeating, displayName, "electric heat-pump drive", zone.ZoneId.Value);
        AddExplicit(flows, H5050EnergyUse.DomesticHotWater, H5050EnergyCarrier.Electricity,
            zone.Ledger.GenerationFinalEnergyElectricityDhw, displayName, "electric DHW generation", zone.ZoneId.Value);
        var secondary=zone.PhysicalSecondaryBoiler;
        var secondaryRoute=secondary is null?null:$"REF7P heating-only secondary {secondary.GeneratorId} / {secondary.Selector.BoilerFamily} / {secondary.Dispatch}";
        var genericGas=zone.GeneratorClassification is {IndependentProductionGenerator:true,GeneratorKind:H5056GeneratorKind.CombinationBoiler,Fuel:H5056EnergyCarrier.NaturalGas};
        AddExplicit(flows, H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.GaseousFossil,
            zone.Ledger.GenerationFinalEnergyGaseousHeating, displayName, secondaryRoute??(genericGas?"generic gas boiler input":"gas heat-pump drive"), zone.ZoneId.Value,secondary is not null);
        AddExplicit(flows, H5050EnergyUse.DomesticHotWater, H5050EnergyCarrier.GaseousFossil,
            zone.Ledger.GenerationFinalEnergyGaseousDhw, displayName, "gas DHW heat-pump drive / generic gas generator", zone.ZoneId.Value);
        AddExplicit(flows, H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.LiquidFossil,
            zone.Ledger.GenerationFinalEnergyLiquidFossilHeating, displayName, "generic oil generator", zone.ZoneId.Value);
        AddExplicit(flows, H5050EnergyUse.DomesticHotWater, H5050EnergyCarrier.LiquidFossil,
            zone.Ledger.GenerationFinalEnergyLiquidFossilDhw, displayName, "generic oil DHW generator", zone.ZoneId.Value);
        AddExplicit(flows, H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.SolidBiogenic,
            zone.Ledger.GenerationFinalEnergySolidBiogenicHeating, displayName, secondaryRoute??(zone.GeneratorClassification is {IndependentProductionGenerator:true,Fuel:H5056EnergyCarrier.Biomass} ? "generic solid-biogenic generator" : "bivalent log-wood generator"), zone.ZoneId.Value,secondary is not null);
        AddExplicit(flows, H5050EnergyUse.DomesticHotWater, H5050EnergyCarrier.SolidBiogenic,
            zone.Ledger.GenerationFinalEnergySolidBiogenicDhw, displayName, "solid-biogenic DHW generator", zone.ZoneId.Value);
        AddExplicit(flows, H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.Hydrogen,
            zone.Ledger.GenerationFinalEnergyHydrogenHeating, displayName, "hydrogen fuel-cell input", zone.ZoneId.Value);
        AddExplicit(flows, H5050EnergyUse.DomesticHotWater, H5050EnergyCarrier.Hydrogen,
            zone.Ledger.GenerationFinalEnergyHydrogenDhw, displayName, "hydrogen fuel-cell DHW input", zone.ZoneId.Value);

        AddAuxiliaryServiceFlows(flows, heatingDhwSystemAux, ventilationFanAux, displayName, zone);

        var explicitFinal = Enumerable.Range(0, 12).Select(i =>
            zone.Ledger.GenerationFinalEnergyElectricityHeating[i]
            + zone.Ledger.GenerationFinalEnergyElectricityDhw[i]
            + zone.Ledger.GenerationFinalEnergyGaseousHeating[i]
            + zone.Ledger.GenerationFinalEnergyGaseousDhw[i]
            + zone.Ledger.GenerationFinalEnergySolidBiogenicHeating[i]
            + zone.Ledger.GenerationFinalEnergySolidBiogenicDhw[i]
            + zone.Ledger.GenerationFinalEnergyHydrogenHeating[i]
            + zone.Ledger.GenerationFinalEnergyHydrogenDhw[i]
            + zone.Ledger.GenerationFinalEnergyLiquidFossilHeating[i]
            + zone.Ledger.GenerationFinalEnergyLiquidFossilDhw[i]).ToArray();
        var qhebWithoutAux = Enumerable.Range(0, 12)
            .Select(i => Math.Max(0.0, zone.HeatingEnergyDemandKilowattHours[i] - totalAux[i])).ToArray();
        var maxDelta = Enumerable.Range(0, 12).Max(i => Math.Abs(explicitFinal[i] - qhebWithoutAux[i]));
        if (maxDelta > 1e-6)
            diagnostics.Add(new Diagnostic(
                "EAW-H5050-LEDGER-CARRIER-001",
                DiagnosticSeverity.Warning,
                $"Explicit H 5056 carrier ledger differs from QHEB excluding auxiliaries by up to {maxDelta:F6} kWh/month. The explicit source-equation carrier ledger is retained.",
                zone.ZoneId.Value));
    }

    private static MonthlyValues<EnergyKWh> ClampSubset(
        MonthlyValues<EnergyKWh> subset,
        MonthlyValues<EnergyKWh> total) =>
        new(Enumerable.Range(0, 12).Select(i => Math.Clamp(subset[i], 0.0, Math.Max(0.0, total[i]))));

    private static MonthlyValues<EnergyKWh> Subtract(
        MonthlyValues<EnergyKWh> total,
        MonthlyValues<EnergyKWh> subset) =>
        new(Enumerable.Range(0, 12).Select(i => Math.Max(0.0, total[i] - subset[i])));

    private static void AddAuxiliaryServiceFlows(
        List<H5050MonthlyEnergyFlow> flows,
        MonthlyValues<EnergyKWh> heatingDhwSystemAux,
        MonthlyValues<EnergyKWh> ventilationFanAux,
        string displayName, H5056ZoneHeatingDhwSystemResult zone)
    {
        if (heatingDhwSystemAux.AnnualSum > 0.0)
            flows.Add(new H5050MonthlyEnergyFlow(
                H5050EnergyUse.HeatingAuxiliary, H5050EnergyCarrier.Electricity, heatingDhwSystemAux,
                $"ÖNORM H 5056-1:2025-10 heating/DHW system auxiliary energy — {displayName}")
            {
                NativeAuxiliaryComponents = H5050NativeAuxiliaryProvenance.FromH5056(
                    zone, heatingDhwSystemAux),NativeSourceZoneId=zone.ZoneId.Value
            });
        if (ventilationFanAux.AnnualSum > 0.0)
            flows.Add(new H5050MonthlyEnergyFlow(
                H5050EnergyUse.Ventilation, H5050EnergyCarrier.Electricity, ventilationFanAux,
                $"ÖNORM H 5057-1 Eq.(244) fan electricity transferred through H 5056 QHEB — {displayName}")
            {
                NativeAuxiliaryComponents = H5050NativeAuxiliaryProvenance.SingleAggregate(
                    "H5057", zone.ZoneId.Value, "AIR_TRANSPORT_FAN_TRANSFER", "VENTILATION",
                    ventilationFanAux, "H5057->H5056 Eq244: aggregated transfer, not a unique fan")
            });
    }

    private static void AddExplicit(
        List<H5050MonthlyEnergyFlow> flows,
        H5050EnergyUse use,
        H5050EnergyCarrier carrier,
        MonthlyValues<EnergyKWh> monthly,
        string displayName,
        string route,string zoneId,bool comparative=false)
    {
        if (monthly.AnnualSum <= 1e-12) return;
        flows.Add(new(use, carrier, monthly, $"ÖNORM H 5056-1:2025-10 {(comparative?"comparative":"source-exact")} {route} — {displayName}")
            {NativeSourceZoneId=zoneId});
    }

    private static void AddMixedPresetFlows(
        List<H5050MonthlyEnergyFlow> flows,
        H5056ZoneHeatingDhwSystemResult zone,
        MonthlyValues<EnergyKWh> thermal,
        MonthlyValues<EnergyKWh> heatingDhwSystemAux,
        MonthlyValues<EnergyKWh> ventilationFanAux,
        List<Diagnostic> diagnostics)
    {
        switch (zone.Preset)
        {
            case H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler:
                AddSeparatedMixedServiceFlows(flows, zone, thermal, H5050EnergyCarrier.GaseousFossil, H5050EnergyCarrier.Electricity, diagnostics);
                break;
            case H5056HeatingDhwPreset.EfhWorstCase: // H5056-2 Table 4: biomass room stove, direct electric DHW.
            case H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler:
                AddSeparatedMixedServiceFlows(flows, zone, thermal, H5050EnergyCarrier.SolidBiogenic, H5050EnergyCarrier.Electricity, diagnostics);
                break;
            case H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler:
                var hpShare = new MonthlyValues<EnergyKWh>(Enumerable.Range(0, 12).Select(i =>
                    thermal[i] <= 0.0 ? 0.0 : Math.Clamp(zone.Ledger.HeatPumpEnvironmentalYieldHeating[i] /
                        Math.Max(1e-12, zone.UsefulSpaceHeatingDemandKilowattHours[i]), 0.0, 1.0) * thermal[i]));
                var woodShare = new MonthlyValues<EnergyKWh>(Enumerable.Range(0, 12).Select(i => Math.Max(0.0, thermal[i] - hpShare[i])));
                flows.Add(new(H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.Electricity, hpShare, "H 5056-1 bivalent heat-pump share"));
                flows.Add(new(H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.SolidBiogenic, woodShare, "H 5056-1 bivalent log-wood share"));
                break;
            default:
                diagnostics.Add(new Diagnostic("EAW-H5050-LEDGER-001", DiagnosticSeverity.Warning,
                    $"Mixed H 5056 preset '{zone.Preset}' has no exact carrier split; electricity is used as a conservative explicit fallback.", zone.ZoneId.Value));
                flows.Add(new(H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.Electricity, thermal, $"H 5056-1 mixed fallback — {zone.Preset}"));
                break;
        }
        AddAuxiliaryServiceFlows(flows, heatingDhwSystemAux, ventilationFanAux, zone.Preset.ToString(), zone);
    }

    // Use actual Eq.(15)/(16) final-energy components, never a useful-demand ratio.
    private static void AddSeparatedMixedServiceFlows(
        List<H5050MonthlyEnergyFlow> flows,
        H5056ZoneHeatingDhwSystemResult zone,
        MonthlyValues<EnergyKWh> thermal,
        H5050EnergyCarrier heatingCarrier,
        H5050EnergyCarrier dhwCarrier,
        List<Diagnostic> diagnostics)
    {
        if (zone.FinalBalance is not { } balance)
        {
            diagnostics.Add(new Diagnostic("EAW-H5050-MIXED-SERVICE-001", DiagnosticSeverity.Error,
                "Mixed service carriers require H5056 Eq.(15)/(16) final-energy components; no useful-demand allocation is permitted.", zone.ZoneId.Value));
            return;
        }
        var heating = balance.HeatingComponentKilowattHours;
        var dhw = balance.DhwComponentKilowattHours;
        if (Enumerable.Range(0, 12).Any(i => !double.IsFinite(heating[i]) || !double.IsFinite(dhw[i]) || heating[i] < 0 || dhw[i] < 0 || Math.Abs(heating[i]+dhw[i]-thermal[i]) > 1e-6))
        {
            diagnostics.Add(new Diagnostic("EAW-H5050-MIXED-SERVICE-002", DiagnosticSeverity.Error,
                "Mixed carrier final-energy split does not reconcile with H5056 QHEB excluding auxiliaries.", zone.ZoneId.Value));
            return;
        }
        AddExplicit(flows, H5050EnergyUse.SpaceHeating, heatingCarrier, heating, zone.Preset.ToString(), "Eq.(15) mixed-service heating", zone.ZoneId.Value);
        AddExplicit(flows, H5050EnergyUse.DomesticHotWater, dhwCarrier, dhw, zone.Preset.ToString(), "Eq.(16) mixed-service DHW", zone.ZoneId.Value);
    }

    private static MonthlyValues<EnergyKWh> AllocateAnnual(double annual, IReadOnlyList<double> weights)
    {
        var w = weights.Count == 12 ? weights.ToArray() : new[] { 31d,28d,31d,30d,31d,30d,31d,31d,30d,31d,30d,31d };
        var sum = w.Sum();
        return new MonthlyValues<EnergyKWh>(w.Select(x => sum <= 0.0 ? annual / 12.0 : annual * x / sum));
    }
}
