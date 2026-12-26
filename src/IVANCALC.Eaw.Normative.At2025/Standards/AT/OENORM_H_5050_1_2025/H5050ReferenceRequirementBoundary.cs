using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Core.Diagnostics;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Two service ratios from the SAME combined reference calculation. This receipt is
/// annual, before PV and conversion, and never an independently selectable physical source.</summary>
public sealed record H5050ReferenceServicePair(
    H5050ReferenceElectricityExpenditureReceipt Heating,
    H5050ReferenceElectricityExpenditureReceipt Dhw)
{
    public double CombinedAllowanceKwh => Heating.AllowableElectricityKwh + Dhw.AllowableElectricityKwh;
    public bool StatutoryAdmission => false;
    public double SelectDirectServiceAllowance(H5050DirectElectricReferencePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.HeatingApplies && !plan.DhwApplies) throw new InvalidOperationException("No direct electric service selected.");
        var result = (plan.HeatingApplies ? Heating.AllowableElectricityKwh : 0) + (plan.DhwApplies ? Dhw.AllowableElectricityKwh : 0);
        if (!double.IsFinite(result)) throw new ArithmeticException("Nonfinite combined allowance.");
        return result;
    }
}

public sealed record H5050ReferenceRequirementBoundary(
    IReadOnlyList<H5050ReferenceEquipmentPlan> Plans,
    H5050ReferenceServicePair? ServiceExpenditure,
    string Status)
{
    public H5050ReferencePlantReceipt? IndependentPlant { get; init; }
    // A selected conventional RH plant is distinct from the combined HP
    // benchmark used only for the electric TW expenditure.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ReferencePlantReceipt? IndependentConventionalPlant {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public H5050ReferencePlantReceipt? IndependentSpacePlant {get;init;}
    // Nonposting selection. Diagnostic HP timebases and missing auxiliary
    // evidence cannot be promoted to an independent building result.
    [System.Text.Json.Serialization.JsonIgnore]
    public H5050EnergyCarrierLedger? SelectedThermalServices {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public bool MixedServicesPosted {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public double? MixedCommonRecoveryResidualKwh {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public string? MixedRecoveryHold {get;init;}
    public sealed record AgeAlternative(H5056AuxiliaryComponentAge Age,H5050ReferencePlantReceipt Space,
        H5050EnergyCarrierLedger? Services);
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<AgeAlternative> AgeAlternatives {get;init;}=Array.Empty<AgeAlternative>();
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? CalculatedServiceAllowanceKwh {get;init;}
    public bool NormativeLimitAvailable => false;
    public bool RequiresDirectElectricityExpenditure => Plans.Any(x => x.DirectHeatingExpenditure || x.DirectDhwExpenditure);

    public static H5050ReferenceRequirementBoundary Evaluate(IReadOnlyList<H5050ReferenceEquipmentPlan> plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        // No independently materialized reference plant receipt currently exists. Actual equipment
        // HEB is not a reference projection. Never read an actual/allowable legacy ledger as one.
        if (plans.Any(p => string.IsNullOrWhiteSpace(p.ZoneId)) || plans.Select(p => p.ZoneId).Distinct(StringComparer.Ordinal).Count() != plans.Count)
            return new(Array.AsReadOnly(plans.ToArray()), null, "REFERENCE_ZONE_OWNERSHIP_HOLD");
        return new(Array.AsReadOnly(plans.ToArray()), null, plans.Count == 0 ? "REFERENCE_EQUIPMENT_MISSING" :
            plans.Any(p => p.DirectHeatingExpenditure || p.DirectDhwExpenditure) ? "REFERENCE_COMBINED_HP_SERVICE_RECEIPT_HOLD" : "REFERENCE_EQUIPMENT_EXECUTION_HOLD");
    }

    /// <summary>Only a separate, source-closed combined air/water reference result may supply the
    /// numerator. The caller must pass the *allowable* useful reference heating demand and
    /// useful DHW demand on the same annual kWh basis, not Q* or actual HWB. No output posting.
    /// Current source gate is intentionally closed pending independent reference materialization.</summary>
    public static H5050ReferenceServicePair CalculatePair(H5050ReferenceEquipmentPlan plan,
        H5056HeatingDhwResult reference, double allowableUsefulHeatingKwh, double usefulDhwKwh)
    {
        ArgumentNullException.ThrowIfNull(plan); ArgumentNullException.ThrowIfNull(reference);
        if (plan.DirectElectricBenchmark is not { Executable: true } ||
            !reference.NormativelyClosed || !reference.CompleteHeatingEnergyDemandCalculated ||
            reference.Diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            throw new InvalidOperationException("EAW-H5050-REF6B: independently source-closed combined reference HP required.");
        if (reference.Zones.Count != 1 || reference.Zones.Any(z => z.GeneratorClassification is not
            { GeneratorKind: H5056GeneratorKind.HeatPump, Fuel: H5056EnergyCarrier.Electricity, HeatPumpSourceSinkFamily: H5056HeatPumpSourceSinkFamily.OutdoorAirToWater }))
            throw new InvalidOperationException("EAW-H5050-REF6B: combined single reference ownership not established.");
        var ledger = reference.Zones.Single().Ledger;
        return CalculatePairArithmetic(allowableUsefulHeatingKwh, usefulDhwKwh,
            ledger.GenerationFinalEnergyElectricityHeating.AnnualSum, ledger.GenerationFinalEnergyElectricityDhw.AnnualSum,
            ledger.AuxiliaryEnergyHeating.AnnualSum, ledger.AuxiliaryEnergyDhw.AnnualSum);
    }

    /// <summary>Bind the two independently executed reference plants to their
    /// selected services. The same combined HP receipt supplies both annual
    /// service ratios; only the selected TW service enters the mixed ledger.
    /// No new generator, demand, or nominal rating is inferred here.</summary>
    public static H5050ReferenceRequirementBoundary BindExecutedMixedServices(
        IReadOnlyList<H5050ReferenceEquipmentPlan> plans,H5050ReferencePlantReceipt conventional,
        H5050ReferencePlantReceipt heatPump,H5050EnergyCarrierLedger selectedLedger)
    {
        ArgumentNullException.ThrowIfNull(plans);ArgumentNullException.ThrowIfNull(conventional);
        ArgumentNullException.ThrowIfNull(heatPump);ArgumentNullException.ThrowIfNull(selectedLedger);
        bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
        void Need(bool condition,string message){if(!condition)throw new InvalidOperationException("H5050 reference service binding: "+message);}
        double[] Vector(double[]? x,string name)
        {
            Need(x is {Length:12}&&x.All(v=>double.IsFinite(v)&&v>=0),"missing or invalid "+name);
            return x!;
        }
        Need(plans.Count>0&&plans.All(p=>!string.IsNullOrWhiteSpace(p.ZoneId)&&
            p.ReferenceGenerator==H5050ReferenceGenerator.GasCondensing&&p.DirectElectricBenchmark is {HeatingApplies:false,DhwApplies:true}&&
            !p.DirectHeatingExpenditure&&p.DirectDhwExpenditure)&&
            plans.Select(p=>p.ZoneId).Distinct(StringComparer.Ordinal).Count()==plans.Count,
            "unique physical zone plans, conventional gas RH and independent direct TW");
        Need(conventional.ReferenceTechnology=="GasCondensing"&&heatPump.ReferenceTechnology=="AirWaterHeatPump"&&
            heatPump.ReferenceDirectHeatingApplies==false&&heatPump.ReferenceDirectDhwApplies==true&&
            heatPump.CombinedRatingKw is >0&&heatPump.CrossClassCells is {Count:>0}&&
            selectedLedger.Flows.All(f=>!f.IsExport&&(f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary)),
            "independent conventional and combined heat-pump service ownership");
        var fuel=Vector(conventional.FuelHeating,"conventional RH fuel");
        var conventionalAux=Vector(conventional.AuxiliaryHeating,"conventional RH auxiliary");
        var usefulH=Vector(heatPump.UsefulHeating,"combined HP useful RH");
        var usefulW=Vector(heatPump.UsefulDhw,"combined HP useful TW");
        var driveH=Vector(heatPump.ElectricityHeating,"combined HP RH electricity");
        var driveW=Vector(heatPump.ElectricityDhw,"combined HP TW electricity");
        var auxH=Vector(heatPump.AuxiliaryHeating,"combined HP RH auxiliary");
        var auxW=Vector(heatPump.AuxiliaryDhw,"combined HP TW auxiliary");
        var requirementH=Vector(heatPump.RequiredHeating,"combined HP RH inlet");
        var requirementW=Vector(heatPump.RequiredDhw,"combined HP TW inlet");
        var envH=Vector(heatPump.EnvironmentalHeating,"combined HP RH environment");
        var envW=Vector(heatPump.EnvironmentalDhw,"combined HP TW environment");
        var cells=heatPump.CrossClassCells!;
        Need(cells.All(c=>c.Month is >=1 and <=12 && double.IsFinite(c.CalendarHours) && c.CalendarHours>0 &&
                c.HeatingHours>=0 && c.DhwHours>=0 && c.HeatingHours+c.DhwHours<=c.CalendarHours+1e-8 &&
                Near(c.Occupancy,(c.HeatingHours+c.DhwHours)/c.CalendarHours)) &&
            cells.Select(c=>(c.Month,c.DailyClass,c.HourlyClass)).Distinct().Count()==cells.Count,
            "unique monthly compressor cells with conserved operating hours");
        var byMonth=cells.ToLookup(c=>c.Month);
        for(int m=0;m<12;m++)
        {
            var bin=byMonth[m+1];
            Need(bin.Any()&&Near(bin.Sum(c=>c.Heat),requirementH[m])&&Near(bin.Sum(c=>c.Dhw),requirementW[m])&&
                Near(bin.Sum(c=>c.HeatingDrive),driveH[m])&&Near(bin.Sum(c=>c.DhwDrive),driveW[m]),
                "monthly reference service must originate in the same compressor intervals "+(m+1));
            Need(Near(requirementH[m],driveH[m]+envH[m])&&Near(requirementW[m],driveW[m]+envW[m]),"heat-pump energy conservation "+(m+1));
            double Service(H5050EnergyUse use)=>selectedLedger.Flows.Where(f=>f.Use==use).Sum(f=>f.EnergyKilowattHours[m]);
            Need(Near(Service(H5050EnergyUse.SpaceHeating),fuel[m])&&Near(Service(H5050EnergyUse.DomesticHotWater),driveW[m])&&
                Near(Service(H5050EnergyUse.HeatingAuxiliary),conventionalAux[m]+auxW[m])&&
                selectedLedger.Flows.All(f=>f.Use==H5050EnergyUse.SpaceHeating?f.Carrier==H5050EnergyCarrier.GaseousFossil:
                    f.Carrier==H5050EnergyCarrier.Electricity),"selected mixed service and carrier balance "+(m+1));
        }
        var dhw=H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.DomesticHotWater,
            usefulW.Sum(),driveW.Sum(),auxW.Sum());
        Need(heatPump.ReferenceDhwService is {} prior&&Near(prior.UsefulDemandKwh,dhw.UsefulDemandKwh)&&
            Near(prior.ReferenceFinalEnergyKwh,dhw.ReferenceFinalEnergyKwh)&&Near(prior.ReferenceAuxiliaryKwh,dhw.ReferenceAuxiliaryKwh)&&
            Near(prior.AllowableElectricityKwh,dhw.AllowableElectricityKwh),"independent TW allowance arithmetic");
        // When heating is absent the unselected RH ratio is undefined;
        // never create a zero-denominator allowance merely to fill the pair.
        H5050ReferenceServicePair? pair=usefulH.Sum()>0?
            CalculatePairArithmetic(usefulH.Sum(),usefulW.Sum(),driveH.Sum(),driveW.Sum(),auxH.Sum(),auxW.Sum()):null;
        Need(pair is null||Near(pair.Dhw.AllowableElectricityKwh,dhw.AllowableElectricityKwh),"paired service expenditure");
        return new(Array.AsReadOnly(plans.ToArray()),pair,"REFERENCE_MIXED_SERVICES_CALCULATED_AUTHORITY_HOLD")
        {
            IndependentPlant=heatPump with{ConditionalServicePair=pair},
            IndependentConventionalPlant=conventional,
            CalculatedServiceAllowanceKwh=dhw.AllowableElectricityKwh
        };
    }

    // Algebraic kernel tests only; does not create source proof or enter an EEB ledger.
    public static H5050ReferenceServicePair CalculatePairArithmetic(double h, double w, double eh, double ew, double ah, double aw) =>
        new(H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.SpaceHeating,h,eh,ah),
            H5050ReferenceElectricityExpenditure.Calculate(H5050ReferenceElectricService.DomesticHotWater,w,ew,aw));
}
