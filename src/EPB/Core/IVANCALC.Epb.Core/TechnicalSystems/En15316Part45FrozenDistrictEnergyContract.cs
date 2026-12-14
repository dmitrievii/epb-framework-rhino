using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>EN 15316-4-5:2017 Scope / Table 1. A district energy system is not an on-site generator.</summary>
public enum En15316Part45DistrictCarrier { DistrictHeating, DistrictCooling, OtherDistrictCarrier }
/// <summary>Clauses 6.1 / 6.2. The chosen procedure is frozen before Calculate.</summary>
public enum En15316Part45CalculationMethod { SimplifiedSingleOutput, SimplifiedMultiOutput, Detailed }
/// <summary>Clause 5.3 time series evidence; design-only data must be explicitly distinguished from measured data.</summary>
public enum En15316Part45EvidenceBasis { MeasuredExistingThreeYears, MeasuredChangedSchemeAtLeastOneYear, DesignConditions }
public enum En15316Part45TimeStep { Hourly, Monthly, Annual }
/// <summary>6.2.2.1.5–.6. No implicit method selection from Annex B.11.</summary>
public enum En15316Part45ChpAllocation {
    NotApplicable, PowerBonusHeatOnly, PowerLossSimpleHeatOnly, PowerLossHeatAndElectricity,
    CarnotHeatAndElectricity, AlternativeProductionHeatAndElectricity,
    ResidualHeatHeatAndElectricity, PowerLossReferenceHeatAndElectricity
}
/// <summary>One coherent factor selection. Values must not be inferred from EN 15316-4-4 CHP efficiencies.</summary>
public enum En15316Part45FactorsSource { NationalOrRegionalM1_7, SupplierVerifiedSystemSpecific, ExplicitInformativeAnnexB }
/// <summary>Defines the semantics of a *physical boundary*, not an energy transfer within the building.</summary>
public sealed record En15316Part45Factor(
    string CarrierId, double NonRenewablePrimary, double RenewablePrimary,
    double TotalPrimary, double KgCo2PerKilowattHour, En15316Part45FactorsSource Source,
    string DataReference, string? PublishedFactorArithmeticDeviationEvidence=null);

/// <summary>Immutable static selections for exactly one district energy supply and one external network boundary.</summary>
public sealed record En15316Part45DistrictAuthoring(
    string DistrictEnergySystemId,
    string SystemSetId,
    string BuildingDeliveryMeterId,
    string DistrictNetworkBoundaryId,
    string SupplierId,
    En15316Part45DistrictCarrier DeliveredCarrier,
    En15316Part45CalculationMethod Method,
    En15316Part45EvidenceBasis EvidenceBasis,
    En15316Part45TimeStep TimeStep,
    int? MeasurementYears,
    string EvidencePeriodOrDesignReference,
    string SourceProvenance,
    string NationalChoiceSheetReference,
    string PrimaryEnergyProcedureReference,
    string DistrictDistributionProcedureReference,
    En15316Part45ChpAllocation ChpAllocation,
    string? ChpAllocationSelectionReference,
    string? DistrictChpSystemId,
    string? ExportMeterId,
    string? ExportWeightingFactorsReference,
    string? RenewableAndWasteHeatInputsReference,
    IReadOnlyList<En15316Part45Factor> InputCarrierFactors,
    IReadOnlyList<string> DistrictGenerationDeviceIds,
    IReadOnlyList<string> DistrictNetworkAuxiliaryDeviceIds,
    IReadOnlyList<string> BuildingSideAuxiliaryDeviceIds,
    bool UseInformativeAnnexB=false,
    string? InformativeAnnexBSelectionReference=null);

/// <summary>
/// Frozen authoring snapshot only. No fP/fCO2/RER/WHR/CHR results, no implicit national weighting,
/// no H5056/H5050 ledger posting and no external district generation within the building boundary.
/// </summary>
public sealed record En15316Part45FrozenDistrictEnergyContract(
    En15316Part45DistrictAuthoring Authoring,
    string Boundary="EN15316-4-5:2017/STAGE6E1/FROZEN_ONLY/NO_INDICATOR_EXECUTION/NO_H5056_H5050_POSTING");

/// <summary>External time-varying data: a measured/simulated carrier crossing the building delivery meter.</summary>
public sealed record En15316Part45DeliveryRequest(
    string DistrictEnergySystemId, string BuildingDeliveryMeterId, string DistrictNetworkBoundaryId,
    string ClimateScenarioId, En15316Part45TimeStep TimeStep, double DurationHours,
    double DeliveredKilowattHours, string MeterOrDesignDataReceipt,
    string BuildingServiceOwnerId);

public static class En15316Part45FrozenDistrictEnergyValidator
{
    private static void Require(bool condition, string code, string explanation)
    {
        if(!condition) throw new InvalidOperationException("EN45-6E1-"+code+": "+explanation);
    }
    private static bool Has(string? text) => !string.IsNullOrWhiteSpace(text);
    private static bool Tagged(string? text, string prefix) => text?.StartsWith(prefix, StringComparison.Ordinal) == true;
    private static void NonNegative(double x,string code,string label) => Require(double.IsFinite(x)&&x>=0,code,label+" must be nonnegative and finite");

    public static En15316Part45FrozenDistrictEnergyContract Freeze(En15316Part45DistrictAuthoring source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ValidateAuthoring(source);
        // Defensive immutable copies: callers cannot edit a frozen Zone Manager snapshot via retained arrays.
        var factors = new ReadOnlyCollection<En15316Part45Factor>(source.InputCarrierFactors.ToArray());
        var gen = new ReadOnlyCollection<string>(source.DistrictGenerationDeviceIds.ToArray());
        var net = new ReadOnlyCollection<string>(source.DistrictNetworkAuxiliaryDeviceIds.ToArray());
        var building = new ReadOnlyCollection<string>(source.BuildingSideAuxiliaryDeviceIds.ToArray());
        return new En15316Part45FrozenDistrictEnergyContract(source with {
            InputCarrierFactors=factors, DistrictGenerationDeviceIds=gen,
            DistrictNetworkAuxiliaryDeviceIds=net, BuildingSideAuxiliaryDeviceIds=building
        });
    }

    public static void Validate(En15316Part45FrozenDistrictEnergyContract frozen)
    {
        ArgumentNullException.ThrowIfNull(frozen);
        Require(frozen.Boundary=="EN15316-4-5:2017/STAGE6E1/FROZEN_ONLY/NO_INDICATOR_EXECUTION/NO_H5056_H5050_POSTING",
            "B01","cannot replace the frozen audit boundary with an executable posting claim");
        ValidateAuthoring(frozen.Authoring);
    }

    private static void ValidateAuthoring(En15316Part45DistrictAuthoring a)
    {
        Require(Has(a.DistrictEnergySystemId)&&Has(a.SystemSetId)&&Has(a.BuildingDeliveryMeterId)&&
            Has(a.DistrictNetworkBoundaryId)&&Has(a.SupplierId),"001","district system, system-set, meter, network boundary and supplier IDs are mandatory");
        Require(new []{a.DistrictEnergySystemId,a.SystemSetId,a.BuildingDeliveryMeterId,a.DistrictNetworkBoundaryId,a.SupplierId}
            .Distinct(StringComparer.Ordinal).Count()==5,"002","physical identifiers must be distinct");
        Require(Enum.IsDefined(a.DeliveredCarrier)&&Enum.IsDefined(a.Method)&&Enum.IsDefined(a.EvidenceBasis)&&
            Enum.IsDefined(a.TimeStep)&&Enum.IsDefined(a.ChpAllocation),"003","unrecognized normative method, carrier, period or CHP method");
        Require(Tagged(a.SourceProvenance,"ZONE_MANAGER:"),"004","frozen static authoring must originate in Zone Manager, not Calculate");
        Require(Tagged(a.NationalChoiceSheetReference,"NATIONAL:")||Tagged(a.NationalChoiceSheetReference,"STANDARD:EN15316-4-5:2017/ANNEX_A/"),
            "005","Annex A choices / national data sheet must be explicit");
        Require(Tagged(a.PrimaryEnergyProcedureReference,"M1-7:")&&Tagged(a.DistrictDistributionProcedureReference,"M3-6:"),
            "006","M1-7 weighting and M3-6 district distribution references required; no building-side network-loss reuse");
        Require(Has(a.EvidencePeriodOrDesignReference),"007","evidence period or design basis required");
        if(a.EvidenceBasis==En15316Part45EvidenceBasis.MeasuredExistingThreeYears)
            Require(a.MeasurementYears is >=3,"008","Clause 5.3 unchanged existing scheme requires at least 3 years");
        else if(a.EvidenceBasis==En15316Part45EvidenceBasis.MeasuredChangedSchemeAtLeastOneYear)
            Require(a.MeasurementYears is >=1&&Tagged(a.EvidencePeriodOrDesignReference,"CHANGED_SCHEME:"),"009",
                "Clause 5.3 shortened measured basis requires at least one year and proof of scheme change");
        else Require(a.MeasurementYears is null && Tagged(a.EvidencePeriodOrDesignReference,"DESIGN:"),"010",
            "new or retrofitted scheme must explicitly declare design conditions, not fabricated measurements");
        Require(a.InputCarrierFactors is not null&&a.InputCarrierFactors.Count>0,"011","explicit input carrier factor records required");
        var factorNames=new HashSet<string>(StringComparer.Ordinal);
        foreach(var f in a.InputCarrierFactors!)
        {
            Require(f is not null&&Has(f.CarrierId)&&Has(f.DataReference)&&Enum.IsDefined(f.Source),"012","factor source, identifier and evidence required");
            Require(factorNames.Add(f!.CarrierId),"013","input carrier weighting factor must have one owner");
            NonNegative(f.NonRenewablePrimary,"014","fPnren");
            NonNegative(f.RenewablePrimary,"015","fPren");
            NonNegative(f.TotalPrimary,"016","fPtot");
            NonNegative(f.KgCo2PerKilowattHour,"017","fCO2 [kg/kWh]");
            if(f.Source==En15316Part45FactorsSource.ExplicitInformativeAnnexB)
            {
                Require(a.UseInformativeAnnexB && Tagged(f.DataReference,"STANDARD:EN15316-4-5:2017/ANNEX_B/"),"018",
                    "informative Annex B factor must be explicitly selected and traced");
            }
            else Require(f.Source != En15316Part45FactorsSource.NationalOrRegionalM1_7 || Tagged(f.DataReference,"M1-7:") ||
                Tagged(f.DataReference,"NATIONAL:"),"019","national factor must have its original M1-7/national source");
            // Annex B.2 includes published rows where fPtot != fPnren+fPren.
            // Never silently change them: explicit source-specific deviation evidence is mandatory.
            if(Math.Abs(f.TotalPrimary-(f.NonRenewablePrimary+f.RenewablePrimary))>1e-8)
                Require(Has(f.PublishedFactorArithmeticDeviationEvidence)&&
                    (Tagged(f.PublishedFactorArithmeticDeviationEvidence,"STANDARD:")||Tagged(f.PublishedFactorArithmeticDeviationEvidence,"NATIONAL:")),
                    "020","inconsistent primary-factor triple requires explicit published source evidence, not an invented correction");
        }
        if(a.UseInformativeAnnexB)
            Require(Tagged(a.InformativeAnnexBSelectionReference,"STANDARD:EN15316-4-5:2017/ANNEX_B/"),"021",
                "Annex B is informative; explicit reference and opt-in are mandatory");
        else Require(a.InformativeAnnexBSelectionReference is null&&a.InputCarrierFactors!.All(x=>x.Source!=En15316Part45FactorsSource.ExplicitInformativeAnnexB),
            "022","no hidden Annex B factor selection");
        Require(a.DistrictGenerationDeviceIds is not null&&a.DistrictNetworkAuxiliaryDeviceIds is not null&&
            a.BuildingSideAuxiliaryDeviceIds is not null,"023","explicit device ownership lists required");
        var ids=a.DistrictGenerationDeviceIds!.Concat(a.DistrictNetworkAuxiliaryDeviceIds!).Concat(a.BuildingSideAuxiliaryDeviceIds!).ToArray();
        Require(ids.All(Has)&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"024",
            "network and building-side device identities may not be shared or counted twice");
        Require(!ids.Contains(a.BuildingDeliveryMeterId,StringComparer.Ordinal),"025","a delivery meter cannot be counted as an auxiliary energy device");
        if(a.Method==En15316Part45CalculationMethod.SimplifiedSingleOutput)
        {
            Require(a.ExportMeterId is null && a.ExportWeightingFactorsReference is null,"026",
                "single-output formula (1) does not accept an unverified export bonus");
        }
        else if(a.Method==En15316Part45CalculationMethod.SimplifiedMultiOutput)
        {
            Require(Has(a.ExportMeterId)&&Has(a.ExportWeightingFactorsReference),"027",
                "multi-output formula (2) requires a separately metered export and a weighting source");
        }
        if(a.ExportMeterId is not null)
            Require(Has(a.ExportMeterId) && a.ExportMeterId!=a.BuildingDeliveryMeterId &&
                a.ExportMeterId!=a.DistrictNetworkBoundaryId,"028","export meter must be independent from building delivery");
        if(a.ExportMeterId is not null)
            Require(Has(a.ExportWeightingFactorsReference),"034","all declared exports require separately sourced weighting factors");
        else Require(a.ExportWeightingFactorsReference is null,"035","export weighting without an export meter cannot affect a district energy indicator");
        if(a.ChpAllocation!=En15316Part45ChpAllocation.NotApplicable)
        {
            Require(a.Method==En15316Part45CalculationMethod.Detailed && Has(a.DistrictChpSystemId) &&
                Has(a.ChpAllocationSelectionReference),"029","CHP allocation is a detailed network-level method, not an on-site CHP result");
            Require(a.DistrictGenerationDeviceIds!.Contains(a.DistrictChpSystemId!,StringComparer.Ordinal),"030",
                "network CHP must belong to the external generation boundary");
        }
        else Require(a.ChpAllocationSelectionReference is null && a.DistrictChpSystemId is null,"031",
            "no hidden CHP allocation when no CHP network methodology is selected");
        if(a.ChpAllocation is En15316Part45ChpAllocation.PowerBonusHeatOnly or En15316Part45ChpAllocation.PowerLossSimpleHeatOnly)
            Require(a.DeliveredCarrier==En15316Part45DistrictCarrier.DistrictHeating,"032","heat-only CHP allocation requires a heat delivery service");
        if(a.RenewableAndWasteHeatInputsReference is not null)
            Require(Has(a.RenewableAndWasteHeatInputsReference),"033","RER/WHR/CHR input source cannot be blank");
    }

    public static void ValidateDelivery(En15316Part45FrozenDistrictEnergyContract frozen, En15316Part45DeliveryRequest request)
    {
        Validate(frozen);
        ArgumentNullException.ThrowIfNull(request);
        var a=frozen.Authoring;
        Require(request.DistrictEnergySystemId==a.DistrictEnergySystemId &&
            request.BuildingDeliveryMeterId==a.BuildingDeliveryMeterId &&
            request.DistrictNetworkBoundaryId==a.DistrictNetworkBoundaryId,"D01","time-varying delivery must match frozen network and meter identity");
        Require(request.TimeStep==a.TimeStep,"D02","time-step mismatch; never silently interpolate an annual network indicator into hours");
        Require(Has(request.ClimateScenarioId)&&Has(request.BuildingServiceOwnerId)&&Has(request.MeterOrDesignDataReceipt),"D03",
            "explicit climate/service and delivery-meter receipt required");
        Require(double.IsFinite(request.DurationHours)&&request.DurationHours>0&&
            double.IsFinite(request.DeliveredKilowattHours)&&request.DeliveredKilowattHours>=0,"D04",
            "metered or designed delivered energy and period must be finite and physical");
        // Stage 6E.1 does not calculate or post any network energy indicators.
    }
}
