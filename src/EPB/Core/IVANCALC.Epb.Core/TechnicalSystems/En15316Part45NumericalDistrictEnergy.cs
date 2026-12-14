using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>
/// Stage 6E.2: independently callable numerical district-energy indicators.
/// EN 15316-4-5:2017 clauses 6-7; formula structure cross-checked against FprEN 15316-4-5:2016.
/// No silent default coefficients, Zone Manager readback, on-site CHP ledger, or H5056/H5050 posting.
/// Source formula images and the independently authored Python v1.0 are not available for final parity.
/// </summary>
public static class En15316Part45NumericalDistrictEnergy
{
    private const double Tolerance = 1e-8;
    private static void Demand(bool predicate, string code, string detail)
    {
        if (!predicate) throw new InvalidOperationException("EN45-6E2-" + code + ": " + detail);
    }
    private static void Energy(double value, string name) => Demand(double.IsFinite(value) && value >= 0, "ENERGY", name + " must be finite, nonnegative kWh");
    private static void Factor(double value, string name) => Demand(double.IsFinite(value) && value >= 0, "FACTOR", name + " must be a nonnegative finite weighting factor");
    private static void Fraction(double value, string name) => Demand(double.IsFinite(value) && value >= 0 && value <= 1, "FRACTION", name + " must be within [0,1]");
    private static double Divide(double numerator, double denominator, string name)
    {
        Demand(double.IsFinite(numerator) && double.IsFinite(denominator) && denominator > 0, "DIV", name + " requires a positive finite denominator and finite numerator");
        double result = numerator / denominator;
        Demand(double.IsFinite(result), "OVERFLOW", name + " produced a nonfinite result");
        return result;
    }
    private static double VerifiedFraction(double value, string name)
    {
        // No clamping: an out-of-range result identifies inconsistent inputs or a source conflict.
        Fraction(value, name);
        return value;
    }

    /// <summary>Formula (1): sum(E_in,cr * f_we,cr) / E_del. One explicit factor per input carrier.</summary>
    public static double SingleOutputWeightedFactor(IReadOnlyList<En15316Part45NumericalCarrierInput> inputs,
        double deliveredKWh, Func<En15316Part45Factor, double> factorSelector)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(factorSelector);
        Energy(deliveredKWh, nameof(deliveredKWh));
        Demand(deliveredKWh > 0, "ZERO_DELIVERY", "weighting factor undefined for zero delivered energy");
        Demand(inputs.Count > 0, "INPUTS", "at least one explicitly metered input carrier required");
        Demand(inputs.Select(x=>x.Factors.CarrierId).Distinct(StringComparer.Ordinal).Count()==inputs.Count,
            "DUPLICATE", "each input carrier must have a distinct identity");
        double weighted = 0;
        foreach (var input in inputs)
        {
            Energy(input.InputKilowattHours, "carrier input " + input.Factors.CarrierId);
            Demand(!string.IsNullOrWhiteSpace(input.EvidenceReference), "EVIDENCE", "carrier receipt is required");
            double factor = factorSelector(input.Factors);
            Factor(factor, "carrier factor " + input.Factors.CarrierId);
            weighted += input.InputKilowattHours * factor;
        }
        return Divide(weighted, deliveredKWh, "formula 1");
    }

    /// <summary>Formula (2): (weighted carrier inputs - metered weighted exports) / delivered energy.</summary>
    public static double MultiOutputWeightedFactor(IReadOnlyList<En15316Part45NumericalCarrierInput> inputs,
        double deliveredKWh, IReadOnlyList<En15316Part45NumericalExport> exports,
        Func<En15316Part45Factor, double> factorSelector, Func<En15316Part45NumericalExport, double> exportSelector)
    {
        ArgumentNullException.ThrowIfNull(exports);
        ArgumentNullException.ThrowIfNull(exportSelector);
        double baseFactor = SingleOutputWeightedFactor(inputs, deliveredKWh, factorSelector);
        Demand(exports.Count > 0, "EXPORT_REQUIRED", "formula 2 needs separately metered export energy");
        Demand(exports.Select(x=>x.ExportMeterId).Distinct(StringComparer.Ordinal).Count()==exports.Count,
            "EXPORT_DUP", "one export meter must not be credited twice");
        double weightedExport = 0;
        foreach (var x in exports)
        {
            Energy(x.ExportedKilowattHours, "export energy");
            Demand(!string.IsNullOrWhiteSpace(x.ExportMeterId) && !string.IsNullOrWhiteSpace(x.EvidenceReference),
                "EXPORT_EVIDENCE", "export owner, meter, and evidence mandatory");
            var weight = exportSelector(x);
            Factor(weight, "export weighting factor");
            weightedExport += x.ExportedKilowattHours * weight;
        }
        // A negative weighted indicator is possible under an explicit M1-7 export credit. Do not cap it.
        return baseFactor - Divide(weightedExport, deliveredKWh, "formula 2 export");
    }

    /// <summary>Formula (17): generation output = separately owned metered delivery + M3-6 network loss.</summary>
    public static double GenerationOutputKWh(double deliveredKWh, double districtDistributionLossKWh)
    {
        Energy(deliveredKWh, nameof(deliveredKWh));
        Energy(districtDistributionLossKWh, nameof(districtDistributionLossKWh));
        double value = deliveredKWh + districtDistributionLossKWh;
        Energy(value, "generation output");
        return value;
    }

    /// <summary>Formula (22): cogenerated heat / total generated heat. Not electric CHP efficiency.</summary>
    public static double CogeneratedHeatRatio(double cogeneratedHeatKWh, double totalHeatKWh)
    {
        Energy(cogeneratedHeatKWh, nameof(cogeneratedHeatKWh)); Energy(totalHeatKWh, nameof(totalHeatKWh));
        Demand(cogeneratedHeatKWh <= totalHeatKWh, "CHR_ENERGY", "cogenerated heat exceeds total heat");
        return VerifiedFraction(Divide(cogeneratedHeatKWh, totalHeatKWh, "formula 22"), "CHR");
    }

    /// <summary>Formula (19): renewable share of a multi-input device from carrier-origin shares.</summary>
    public static double MultiInputRenewableRatio(double singleOutputInputKWh, double multiOutputInputKWh,
        double singleOutputRenewablePrimary, double singleOutputTotalPrimary, double multiOutputRer)
    {
        Energy(singleOutputInputKWh, nameof(singleOutputInputKWh)); Energy(multiOutputInputKWh, nameof(multiOutputInputKWh));
        Factor(singleOutputRenewablePrimary, nameof(singleOutputRenewablePrimary));
        Factor(singleOutputTotalPrimary, nameof(singleOutputTotalPrimary));
        Fraction(multiOutputRer, nameof(multiOutputRer));
        double sosShare = singleOutputInputKWh > 0 ? VerifiedFraction(Divide(singleOutputRenewablePrimary,
            singleOutputTotalPrimary, "formula 19 SOS source factor"), "single-output RER") : 0;
        return VerifiedFraction(Divide(singleOutputInputKWh * sosShare + multiOutputInputKWh * multiOutputRer,
            singleOutputInputKWh + multiOutputInputKWh, "formula 19"), "RERmig");
    }

    /// <summary>Formula (18), vector version: every distinct single-/multi-output energy carrier retains its own weighting factors.</summary>
    public static double DistrictRenewableRatio(IReadOnlyList<En15316Part45SingleOutputSource> sos,
        IReadOnlyList<En15316Part45MultiOutputSource> mos, double migOutputKWh, double migRenewableRatio)
    {
        ArgumentNullException.ThrowIfNull(sos); ArgumentNullException.ThrowIfNull(mos);
        Demand(sos.Count+mos.Count>0 || migOutputKWh>0,"SOURCE_EMPTY","at least one district generation output is required");
        Energy(migOutputKWh,nameof(migOutputKWh)); Fraction(migRenewableRatio,nameof(migRenewableRatio));
        double numerator=migOutputKWh*migRenewableRatio, denominator=migOutputKWh;
        foreach (var x in sos)
        {
            Energy(x.GenerationOutputKWh,"SOS generation output");
            Factor(x.RenewablePrimaryFactor,"SOS renewable primary"); Factor(x.TotalPrimaryFactor,"SOS total primary");
            if(x.GenerationOutputKWh>0)
                numerator+=x.GenerationOutputKWh*VerifiedFraction(Divide(x.RenewablePrimaryFactor,x.TotalPrimaryFactor,"formula 18 SOS source factor"),"SOS renewable share");
            denominator+=x.GenerationOutputKWh;
        }
        foreach (var x in mos)
        {
            Energy(x.GenerationOutputKWh,"MOS generation output"); Fraction(x.RenewableEnergyRatio,"MOS RER");
            numerator+=x.GenerationOutputKWh*x.RenewableEnergyRatio;
            denominator+=x.GenerationOutputKWh;
        }
        return VerifiedFraction(Divide(numerator,denominator,"formula 18"),"RERdes");
    }

    /// <summary>Formula (18), scalar special case with exactly one SOS and one MOS weighting tuple.</summary>
    public static double DistrictRenewableRatio(double sosOutputKWh, double mosOutputKWh, double migOutputKWh,
        double sosRenewablePrimary, double sosTotalPrimary, double mosRenewableRatio, double migRenewableRatio)
        => DistrictRenewableRatio(new[]{new En15316Part45SingleOutputSource(sosOutputKWh,sosRenewablePrimary,sosTotalPrimary)},
            new[]{new En15316Part45MultiOutputSource(mosOutputKWh,mosRenewableRatio,0)},migOutputKWh,migRenewableRatio);

    /// <summary>Formula (21): non-single-output carrier contribution to waste heat in multi-input generation.</summary>
    public static double MultiInputWasteHeatRatio(double sosInputKWh, double mosInputKWh, double mosWasteHeatRatio)
    {
        Energy(sosInputKWh, nameof(sosInputKWh)); Energy(mosInputKWh, nameof(mosInputKWh));
        Fraction(mosWasteHeatRatio, nameof(mosWasteHeatRatio));
        return VerifiedFraction(Divide(mosInputKWh * mosWasteHeatRatio,
            sosInputKWh + mosInputKWh, "formula 21"), "WHRmig");
    }

    /// <summary>Formula (20), explicit distinct Eout,gen,mig numerator and Eout,mig denominator.
    /// The standard prints different symbols; the API intentionally does not equate them.</summary>
    public static double DistrictWasteHeatRatio(double sosOutputKWh, double mosOutputKWh,
        double migOutputForWhrNumeratorKWh, double migOutputDenominatorKWh,
        double mosWasteHeatRatio, double migWasteHeatRatio)
        => DistrictWasteHeatRatio(sosOutputKWh,
            new[]{new En15316Part45MultiOutputSource(mosOutputKWh,0,mosWasteHeatRatio)},
            migOutputForWhrNumeratorKWh,migOutputDenominatorKWh,migWasteHeatRatio);

    /// <summary>Formula (20) with distinct MOS streams and distinct MIG energy symbols.</summary>
    public static double DistrictWasteHeatRatio(double sosOutputKWh, IReadOnlyList<En15316Part45MultiOutputSource> mos,
        double migOutputForWhrNumeratorKWh, double migOutputDenominatorKWh,double migWasteHeatRatio)
    {
        ArgumentNullException.ThrowIfNull(mos);
        Energy(sosOutputKWh,nameof(sosOutputKWh));
        Energy(migOutputForWhrNumeratorKWh,nameof(migOutputForWhrNumeratorKWh));
        Energy(migOutputDenominatorKWh,nameof(migOutputDenominatorKWh));
        Fraction(migWasteHeatRatio,nameof(migWasteHeatRatio));
        double numerator=migOutputForWhrNumeratorKWh*migWasteHeatRatio;
        double denominator=sosOutputKWh+migOutputDenominatorKWh;
        foreach (var x in mos)
        {
            Energy(x.GenerationOutputKWh,"MOS output"); Fraction(x.WasteHeatRatio,"MOS WHR");
            numerator+=x.GenerationOutputKWh*x.WasteHeatRatio;
            denominator+=x.GenerationOutputKWh;
        }
        return VerifiedFraction(Divide(numerator,denominator,"formula 20"),"WHRdes");
    }

    /// <summary>Backward-compatible restricted special case: MIG numerator explicitly equals MIG denominator.</summary>
    public static double DistrictWasteHeatRatio(double sosOutputKWh, double mosOutputKWh, double migOutputKWh,
        double mosWasteHeatRatio, double migWasteHeatRatio)
        => DistrictWasteHeatRatio(sosOutputKWh,mosOutputKWh,migOutputKWh,migOutputKWh,mosWasteHeatRatio,migWasteHeatRatio);

    /// <summary>Formulae (3)-(16), with explicit operational mode, fuel/heat identities and allocation.</summary>
    public static En15316Part45ChpNumericalResult CalculateChp(
        En15316Part45ChpNumericalInput input, En15316Part45ChpAllocation selectedMethod)
    {
        ArgumentNullException.ThrowIfNull(input);
        Energy(input.FuelInputKWh, "CHP fuel input"); Energy(input.ProducedHeatKWh, "CHP produced heat");
        Energy(input.CogeneratedHeatKWh, "CHP cogenerated heat"); Energy(input.ProducedElectricityKWh, "CHP electricity");
        Demand(input.CogeneratedHeatKWh <= input.ProducedHeatKWh, "CHP_HEAT", "CHP cogenerated heat exceeds produced heat");
        Demand(input.FuelInputKWh > 0, "CHP_FUEL", "CHP fuel input must be positive");
        double nonCogeneratedHeat = input.ProducedHeatKWh - input.CogeneratedHeatKWh; // (3)
        double nonCogeneratedHeatFuel = 0;
        if (nonCogeneratedHeat > 0)
            nonCogeneratedHeatFuel = Divide(nonCogeneratedHeat,
                PositiveParameter(input.NonCogenerationHeatEfficiency, "noncogeneration thermal efficiency"), "formula 4");
        Demand(nonCogeneratedHeatFuel <= input.FuelInputKWh + Tolerance, "CHP_HEAT_FUEL",
            "non-cogenerated heat fuel exceeds total CHP fuel");
        double fuelForPowerAndCogeneration = input.FuelInputKWh - nonCogeneratedHeatFuel;
        Demand(fuelForPowerAndCogeneration > 0, "CHP_NO_FUEL", "no remaining fuel to allocate to CHP");
        double totalEfficiency = Divide(input.ProducedElectricityKWh + input.CogeneratedHeatKWh,
            fuelForPowerAndCogeneration, "formula 5");
        if (input.MeasuredFullCogenerationMode)
            Demand(nonCogeneratedHeat==0, "FULL_COGEN_HEAT", "measured full cogeneration cannot include non-cogeneration heat");
        double? nonCogeneratedElectricity = null;
        double? electricityFuel = null;
        double? cogenerationElectricity = null;
        double? cogenerationFuel = null;
        if (input.FullCogenerationElectricityToHeatRatio.HasValue)
        {
            var sigma = input.FullCogenerationElectricityToHeatRatio.Value;
            Factor(sigma, "full-cogeneration power/heat ratio");
            cogenerationElectricity = input.CogeneratedHeatKWh * sigma; // (6)
            Demand(cogenerationElectricity.Value <= input.ProducedElectricityKWh + Tolerance,
                "CHP_ELECTRICITY", "cogenerated electricity exceeds measured electricity");
            nonCogeneratedElectricity = input.ProducedElectricityKWh - cogenerationElectricity.Value; // (7)
            if (nonCogeneratedElectricity.Value > 0)
                electricityFuel = Divide(nonCogeneratedElectricity.Value,
                    PositiveParameter(input.NonCogenerationElectricEfficiency, "noncogeneration electric efficiency"),
                    "formula 8 non-cogenerated electricity fuel");
            else electricityFuel = 0;
            cogenerationFuel = fuelForPowerAndCogeneration - electricityFuel.Value; // (8)
            Demand(cogenerationFuel >= -Tolerance, "CHP_COGEN_FUEL", "non-cogeneration electric fuel exceeds available fuel");
        }
        // A verified full-cogeneration mode needs no sigma to split electricity: all electricity is cogenerated.
        if (input.MeasuredFullCogenerationMode && !cogenerationElectricity.HasValue)
        {
            cogenerationElectricity=input.ProducedElectricityKWh;
            nonCogeneratedElectricity=0;
            electricityFuel=0;
            cogenerationFuel=fuelForPowerAndCogeneration;
        }
        bool? cogenerationOnly = null;
        if(input.ReferenceTotalEfficiency.HasValue)
            cogenerationOnly = totalEfficiency >= PositiveParameter(input.ReferenceTotalEfficiency,
                "reference total efficiency");
        if (input.MeasuredFullCogenerationMode)
        {
            Demand(cogenerationOnly is not false, "CHP_MODE_CONFLICT",
                "measured full-cogeneration assertion conflicts with reference-efficiency mode selection");
            Demand(nonCogeneratedElectricity is null or 0, "FULL_COGEN_ELECTRICITY",
                "measured full cogeneration cannot have electricity in non-cogeneration mode");
            cogenerationOnly=true;
        }
        double? powerLoss = null;
        if (input.NonCogenerationElectricEfficiency.HasValue)
        {
            double eta = PositiveParameter(input.NonCogenerationElectricEfficiency, "noncogeneration electric efficiency");
            // Clause 6.2.2.1.1 requires removal of non-cogeneration heat/fuel before
            // (9): work on the isolated electricity/CHP fuel boundary, not total fuel.
            powerLoss = fuelForPowerAndCogeneration * eta - input.ProducedElectricityKWh; // (9), isolated
            Demand(powerLoss >= -Tolerance, "CHP_NEGATIVE_POWER_LOSS", "measured power exceeds all-electric reference; loss is not physical");
        }
        double? alpha = null;
        switch(selectedMethod)
        {
            case En15316Part45ChpAllocation.NotApplicable:
            case En15316Part45ChpAllocation.PowerBonusHeatOnly:
            case En15316Part45ChpAllocation.PowerLossSimpleHeatOnly:
                // These are the heat-only numerator terms of (2) or (1), not a unique fuel allocation.
                if (selectedMethod==En15316Part45ChpAllocation.PowerBonusHeatOnly)
                    Demand(cogenerationElectricity.HasValue && cogenerationFuel.HasValue,
                        "POWER_BONUS_INPUT", "power bonus requires explicit cogeneration heat/electricity split");
                if (selectedMethod==En15316Part45ChpAllocation.PowerLossSimpleHeatOnly)
                    Demand(powerLoss.HasValue, "POWER_LOSS_INPUT", "power-loss heat-only method requires non-cogeneration electric efficiency");
                break;
            case En15316Part45ChpAllocation.PowerLossHeatAndElectricity:
                alpha = Divide(RequirePowerLoss(powerLoss), input.ProducedElectricityKWh + powerLoss!.Value, "formula 12");
                break;
            case En15316Part45ChpAllocation.CarnotHeatAndElectricity:
                Demand(cogenerationElectricity.HasValue && cogenerationFuel.HasValue,
                    "CARNOT_MODE", "Carnot requires evidenced cogeneration-mode electricity/fuel flows");
                double Ta = PositiveParameter(input.AmbientKelvin,"ambient Kelvin");
                double Th = PositiveParameter(input.HeatSupplyKelvin,"CHP heat Kelvin");
                Demand(Th > Ta,"CARNOT_TEMPERATURE", "CHP heat temperature must exceed ambient Kelvin");
                double heatExergy = input.CogeneratedHeatKWh * (1-Ta/Th);
                alpha = Divide(heatExergy, cogenerationElectricity!.Value + heatExergy, "formula 13");
                break;
            case En15316Part45ChpAllocation.AlternativeProductionHeatAndElectricity:
                Demand(cogenerationElectricity.HasValue && cogenerationFuel.HasValue,
                    "ALTERNATIVE_MODE", "alternative production requires evidenced cogeneration-mode electricity/fuel flows");
                double alternativeHeat = Divide(input.CogeneratedHeatKWh,
                    PositiveParameter(input.ReferenceHeatEfficiency,"alternative heat reference efficiency"),"formula 14 heat");
                double alternativeElectric = Divide(cogenerationElectricity!.Value,
                    PositiveParameter(input.ReferenceElectricEfficiency,"alternative electric reference efficiency"),"formula 14 electricity");
                alpha = Divide(alternativeHeat, alternativeHeat + alternativeElectric,"formula 14");
                break;
            case En15316Part45ChpAllocation.ResidualHeatHeatAndElectricity:
                Demand(cogenerationElectricity.HasValue && electricityFuel.HasValue,
                    "RESIDUAL_SPLIT", "residual heat method requires isolated electricity in cogeneration mode");
                double refElectric = PositiveParameter(input.ReferenceElectricEfficiency,"residual electric reference efficiency");
                alpha = 1-Divide(cogenerationElectricity!.Value,
                    refElectric * (input.FuelInputKWh-electricityFuel!.Value), "formula 15");
                break;
            case En15316Part45ChpAllocation.PowerLossReferenceHeatAndElectricity:
                alpha = Divide(RequirePowerLoss(powerLoss), PositiveParameter(input.ReferenceElectricEfficiency,
                    "power-loss reference electric efficiency") * fuelForPowerAndCogeneration,"formula 16");
                break;
            default: throw new InvalidOperationException("EN45-6E2-METHOD: unsupported CHP method");
        }
        if (alpha.HasValue) VerifiedFraction(alpha.Value,"CHP thermal fuel allocation factor");
        // (10)-(11) represent a single partition of the fuel being allocated; auxiliary noncogeneration
        // heat has been separated in (4) and is added as a distinct heat-only fuel flow.
        bool excludeElectricityNcm = selectedMethod is En15316Part45ChpAllocation.CarnotHeatAndElectricity
            or En15316Part45ChpAllocation.AlternativeProductionHeatAndElectricity
            or En15316Part45ChpAllocation.ResidualHeatHeatAndElectricity;
        bool excludeHeatNcm = selectedMethod is En15316Part45ChpAllocation.CarnotHeatAndElectricity
            or En15316Part45ChpAllocation.AlternativeProductionHeatAndElectricity
            or En15316Part45ChpAllocation.PowerLossHeatAndElectricity
            or En15316Part45ChpAllocation.PowerLossReferenceHeatAndElectricity;
        double allocatedFuel = input.FuelInputKWh - (excludeElectricityNcm ? electricityFuel ?? 0 : 0)
            - (excludeHeatNcm ? nonCogeneratedHeatFuel : 0);
        Demand(allocatedFuel >= 0, "CHP_ALLOCATED_FUEL", "remaining CHP fuel is negative");
        double? heatFuel = alpha * allocatedFuel;
        if (heatFuel.HasValue && excludeHeatNcm) heatFuel += nonCogeneratedHeatFuel;
        double? electricFuel = alpha.HasValue ? allocatedFuel - alpha.Value*allocatedFuel : null;
        if (electricFuel.HasValue && excludeElectricityNcm) electricFuel += electricityFuel ?? 0;
        return new En15316Part45ChpNumericalResult(
            nonCogeneratedHeat,nonCogeneratedHeatFuel,totalEfficiency,cogenerationOnly,
            cogenerationElectricity,nonCogeneratedElectricity,cogenerationFuel,powerLoss,
            alpha,heatFuel,electricFuel);
    }
    private static double PositiveParameter(double? value, string name)
    {
        Demand(value.HasValue && double.IsFinite(value.Value) && value.Value > 0,"CHP_PARAMETER",name+" must be explicitly supplied, finite and positive");
        return value!.Value;
    }
    private static double RequirePowerLoss(double? loss)
    {
        Demand(loss.HasValue,"CHP_POWER_LOSS_REQUIRED","power loss requires electric reference efficiency");
        return loss!.Value;
    }

    /// <summary>Clause 7 physical source indicators. Each source output belongs exactly once to the district plant.</summary>
    public static En15316Part45SourceRatios CalculateSourceRatios(En15316Part45SourceRatioInputs source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Demand(!string.IsNullOrWhiteSpace(source.GenerationFlowEvidenceReference) &&
            !string.IsNullOrWhiteSpace(source.DistrictEnergySystemId) &&
            !string.IsNullOrWhiteSpace(source.ClimateScenarioId) && Enum.IsDefined(source.TimeStep),
            "SOURCE_EVIDENCE", "physical generation flow source, district identity, time step and scenario are required");
        double migRer = source.MultiInputGenerationOutputKWh > 0
            ? MultiInputRenewableRatio(source.MultiInputSosInputKWh,source.MultiInputMosInputKWh,
                source.SingleOutputRenewablePrimaryFactor,source.SingleOutputTotalPrimaryFactor,source.MultiOutputRenewableRatio)
            : 0;
        double migWhr = source.MultiInputGenerationOutputKWh > 0
            ? MultiInputWasteHeatRatio(source.MultiInputSosInputKWh,source.MultiInputMosInputKWh,source.MultiOutputWasteHeatRatio)
            : 0;
        var sos=source.SingleOutputSources ?? new[]{new En15316Part45SingleOutputSource(
            source.SingleOutputGenerationKWh,source.SingleOutputRenewablePrimaryFactor,source.SingleOutputTotalPrimaryFactor)};
        var mos=source.MultiOutputSources ?? new[]{new En15316Part45MultiOutputSource(
            source.MultiOutputGenerationKWh,source.MultiOutputRenewableRatio,source.MultiOutputWasteHeatRatio)};
        double sosSum=sos.Sum(x=>x.GenerationOutputKWh), mosSum=mos.Sum(x=>x.GenerationOutputKWh);
        Demand(double.IsFinite(sosSum) && double.IsFinite(mosSum) &&
            Math.Abs(sosSum-source.SingleOutputGenerationKWh)<=Tolerance*Math.Max(1,source.SingleOutputGenerationKWh) &&
            Math.Abs(mosSum-source.MultiOutputGenerationKWh)<=Tolerance*Math.Max(1,source.MultiOutputGenerationKWh),
            "SOURCE_COMPONENT_SUM", "source components must close to the independently stated generation totals");
        double rer=DistrictRenewableRatio(sos,mos,source.MultiInputGenerationOutputKWh,migRer);
        double migNumerator=source.MultiInputGenerationOutputForWhrNumeratorKWh ?? 0;
        Demand(source.MultiInputGenerationOutputKWh==0 || source.MultiInputGenerationOutputForWhrNumeratorKWh.HasValue,
            "SOURCE_MIG_WHR_SYMBOL", "formula 20 requires explicit MIG numerator separately from generation denominator");
        double whr=DistrictWasteHeatRatio(sosSum,mos,migNumerator,
            source.MultiInputGenerationOutputKWh,migWhr);
        Energy(source.TotalGeneratedHeatKWh,"total generated heat for CHR");
        Energy(source.CogeneratedHeatKWh,"cogenerated heat for CHR");
        Demand(source.CogeneratedHeatKWh<=source.TotalGeneratedHeatKWh,"CHR_ENERGY","cogenerated heat exceeds total heat");
        double? chr=source.TotalGeneratedHeatKWh>0
            ? CogeneratedHeatRatio(source.CogeneratedHeatKWh,source.TotalGeneratedHeatKWh) : null;
        return new En15316Part45SourceRatios(rer,whr,chr,migRer,migWhr,
            source.SingleOutputGenerationKWh+source.MultiOutputGenerationKWh+source.MultiInputGenerationOutputKWh);
    }

    /// <summary>Attach optional source indicators only after verifying generation-side M3-6 energy closure.</summary>
    public static En15316Part45NumericalIndicators AttachSourceRatios(
        En15316Part45NumericalIndicators result, En15316Part45SourceRatioInputs source)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(source);
        Demand(result.DistrictEnergySystemId==source.DistrictEnergySystemId &&
            result.TimeStep==source.TimeStep && result.ClimateScenarioId==source.ClimateScenarioId,
            "SOURCE_IDENTITY", "source indicators must match frozen district system, calculation time step and scenario");
        Demand(result.GenerationOutputKilowattHours.HasValue, "SOURCE_NETWORK_LOSS",
            "source ratios cannot be attached until external M3-6 network production is resolved");
        var ratios=CalculateSourceRatios(source);
        double balance=Math.Abs(result.GenerationOutputKilowattHours!.Value-ratios.SumGenerationOutputKilowattHours);
        Demand(balance<=Tolerance*Math.Max(1,result.GenerationOutputKilowattHours!.Value),"SOURCE_BALANCE",
            "generation-owner outputs do not balance delivered energy plus M3-6 network loss");
        return result with {RenewableEnergyRatio=ratios.RenewableEnergyRatio,
            WasteHeatRatio=ratios.WasteHeatRatio,CogeneratedHeatRatio=ratios.CogeneratedHeatRatio};
    }

    /// <summary>Single selected pathway for fPnren/fPren/fPtot/fCO2. Factors use kg CO2/kWh.</summary>
    public static En15316Part45NumericalIndicators CalculateSimplified(
        En15316Part45FrozenDistrictEnergyContract frozen,
        En15316Part45DeliveryRequest delivery,
        IReadOnlyList<En15316Part45NumericalCarrierInput> inputs,
        IReadOnlyList<En15316Part45NumericalExport>? exports = null,
        double? districtDistributionLossKWh = null)
    {
        En15316Part45FrozenDistrictEnergyValidator.ValidateDelivery(frozen,delivery);
        var a=frozen.Authoring;
        Demand(a.Method is En15316Part45CalculationMethod.SimplifiedSingleOutput or En15316Part45CalculationMethod.SimplifiedMultiOutput,
            "DETAILED_SELECTED","detailed flows must be resolved explicitly before indicators");
        Demand(inputs.Count==a.InputCarrierFactors.Count,"INPUT_SET","every frozen input carrier must appear exactly once");
        foreach(var x in inputs)
        {
            var factor=a.InputCarrierFactors.SingleOrDefault(f=>f.CarrierId==x.Factors.CarrierId);
            Demand(factor is not null && factor.Equals(x.Factors),"INPUT_FACTOR","numerical factors must equal frozen Zone Manager selection");
        }
        var multi=a.Method==En15316Part45CalculationMethod.SimplifiedMultiOutput;
        if(multi)
        {
            Demand(exports is not null && exports.Count==1 && exports[0].ExportMeterId==a.ExportMeterId,
                "EXPORT_BOUNDARY","export must match the single frozen external export meter");
        }
        else Demand(exports is null || exports.Count==0,"UNAUTHORIZED_EXPORT","single-output method prohibits export credit");
        double Eval(Func<En15316Part45Factor,double> s,Func<En15316Part45NumericalExport,double> e) =>
            multi ? MultiOutputWeightedFactor(inputs,delivery.DeliveredKilowattHours,exports!,s,e)
                  : SingleOutputWeightedFactor(inputs,delivery.DeliveredKilowattHours,s);
        double pnren=Eval(x=>x.NonRenewablePrimary,x=>x.NonRenewablePrimaryExportFactor);
        double pren=Eval(x=>x.RenewablePrimary,x=>x.RenewablePrimaryExportFactor);
        double ptot=Eval(x=>x.TotalPrimary,x=>x.TotalPrimaryExportFactor);
        double co2=Eval(x=>x.KgCo2PerKilowattHour,x=>x.KgCo2PerKilowattHourExportFactor);
        double? generated=null;
        if(districtDistributionLossKWh.HasValue)
        {
            Demand(a.DistrictDistributionProcedureReference.StartsWith("M3-6:",StringComparison.Ordinal),
                "M3_6_OWNER","network loss must be owned by M3-6");
            generated=GenerationOutputKWh(delivery.DeliveredKilowattHours,districtDistributionLossKWh.Value);
        }
        // The 4 weighted indicators need not be arithmetically forced to close: source factor triples may deviate.
        return new En15316Part45NumericalIndicators(a.DistrictEnergySystemId,a.BuildingDeliveryMeterId,
            delivery.TimeStep,delivery.ClimateScenarioId,delivery.DeliveredKilowattHours,generated,pnren,pren,ptot,co2,
            null,null,null,"CLAUSE_6_1/NO_H5056_H5050_POSTING");
    }
}

public sealed record En15316Part45NumericalCarrierInput(
    En15316Part45Factor Factors, double InputKilowattHours, string EvidenceReference);

public sealed record En15316Part45NumericalExport(
    string ExportMeterId, double ExportedKilowattHours, string EvidenceReference,
    double NonRenewablePrimaryExportFactor, double RenewablePrimaryExportFactor,
    double TotalPrimaryExportFactor, double KgCo2PerKilowattHourExportFactor);

public sealed record En15316Part45ChpNumericalInput(
    double FuelInputKWh, double ProducedHeatKWh, double CogeneratedHeatKWh, double ProducedElectricityKWh,
    double? NonCogenerationHeatEfficiency=null, double? NonCogenerationElectricEfficiency=null,
    double? FullCogenerationElectricityToHeatRatio=null, double? ReferenceTotalEfficiency=null,
    double? ReferenceHeatEfficiency=null, double? ReferenceElectricEfficiency=null,
    double? AmbientKelvin=null, double? HeatSupplyKelvin=null,
    bool MeasuredFullCogenerationMode=false);

public sealed record En15316Part45ChpNumericalResult(
    double NonCogenerationHeatKWh, double NonCogenerationHeatFuelKWh,
    double ChpTotalEfficiency, bool? FullCogenerationMode,
    double? CogenerationElectricityKWh, double? NonCogenerationElectricityKWh,
    double? CogenerationFuelKWh, double? ElectricityPowerLossKWh,
    double? HeatAllocationFraction, double? HeatRelatedFuelKWh, double? ElectricityRelatedFuelKWh);

public sealed record En15316Part45NumericalIndicators(
    string DistrictEnergySystemId, string BuildingDeliveryMeterId,En15316Part45TimeStep TimeStep,
    string ClimateScenarioId,double DeliveredKilowattHours,double? GenerationOutputKilowattHours,
    double NonRenewablePrimaryFactor,double RenewablePrimaryFactor,double TotalPrimaryFactor,
    double KgCo2PerKilowattHour,double? RenewableEnergyRatio,double? WasteHeatRatio,
    double? CogeneratedHeatRatio,string CalculationBoundary);

/// <summary>Clause 7 input flows. Single-output generation, multi-output generation and MIG are disjoint.
/// Input energy to MIG is not double-counted as direct generation output.
/// All flows are energy, kWh for the SAME accounting period.</summary>
public sealed record En15316Part45SourceRatioInputs(
    string DistrictEnergySystemId,En15316Part45TimeStep TimeStep,string ClimateScenarioId,
    double SingleOutputGenerationKWh,double MultiOutputGenerationKWh,double MultiInputGenerationOutputKWh,
    double SingleOutputRenewablePrimaryFactor,double SingleOutputTotalPrimaryFactor,
    double MultiOutputRenewableRatio,double MultiOutputWasteHeatRatio,
    double MultiInputSosInputKWh,double MultiInputMosInputKWh,
    double CogeneratedHeatKWh,double TotalGeneratedHeatKWh,string GenerationFlowEvidenceReference,
    double? MultiInputGenerationOutputForWhrNumeratorKWh=null,
    IReadOnlyList<En15316Part45SingleOutputSource>? SingleOutputSources=null,
    IReadOnlyList<En15316Part45MultiOutputSource>? MultiOutputSources=null);
/// <summary>Distinct single-output carrier stream for Formula (18).</summary>
public sealed record En15316Part45SingleOutputSource(double GenerationOutputKWh,double RenewablePrimaryFactor,double TotalPrimaryFactor);
/// <summary>Distinct multi-output carrier stream for Formulae (18), (20).</summary>
public sealed record En15316Part45MultiOutputSource(double GenerationOutputKWh,double RenewableEnergyRatio,double WasteHeatRatio);
public sealed record En15316Part45SourceRatios(double RenewableEnergyRatio,double WasteHeatRatio,
    double? CogeneratedHeatRatio,double MultiInputRenewableEnergyRatio,
    double MultiInputWasteHeatRatio,double SumGenerationOutputKilowattHours);
