using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>EN 15316-4-8:2017, Clauses 5.2 and 8. Device families (not fuel classifications).</summary>
public enum En15316Part48HeaterFamily { AirHeating, OverheadRadiant, LocalStove }
/// <summary>LRH_CTRL_POW; Clause 5.2. Do not infer the route from heat demand.</summary>
public enum En15316Part48PowerControl { OnOff, HighLow, Modulating }
/// <summary>Frozen calculation route. Clause 8 water-connected stoves use Clause 6 with extensions.</summary>
public enum En15316Part48Procedure { Clause6OnOff, Clause7HighLowOrModulating, Clause8WaterConnectedStoveOnOff }
public enum En15316Part48EvidenceBasis { ManufacturerDeclared, FieldMeasurement, ExplicitInformativeAnnexB }
public enum En15316Part48FuelHeatingValueBasis { Net, GrossRequiresEquation1To3Conversion }
public enum En15316Part48Interval { Hourly, Monthly, Annual, Bin }
/// <summary>The supply fan/blower is owned exactly once; a shared AHU fan is not heater-generator auxiliary consumption.</summary>
public enum En15316Part48AirMoverOwner { NotApplicable, LocalGenerator, SharedVentilation }
public enum En15316Part48AuxiliaryOwner { Generator, Ventilation, HydronicCirculation, EmissionDistribution }
/// <summary>Selected typed product parameters; units are fixed per code, not inferred from names.</summary>
public enum En15316Part48ParameterCode {
    ChimneyLossOnPercent, ChimneyLossAtMinimumPercent, ChimneyCorrectionPercentPerKelvin,
    ChimneyTestAirTemperatureCelsius, ChimneyLoadExponent,
    BurnerAuxiliaryPowerKilowatts, BlowerAuxiliaryPowerKilowatts, StandbyAuxiliaryPowerKilowatts,
    GeneratorEnvelopeLossPercent, PilotFlameLossPercent, FullLoadCombustionEfficiencyPercent,
    MinimumThermalInputKilowatts, MaximumThermalInputKilowatts
}

/// <summary>All declared quantities remain static. No automatic Annex B values or gross/net conversions at freeze time.</summary>
public sealed record En15316Part48ProductRating(
    double? RatedNetThermalInputKilowatts,
    double? RatedDirectRoomOutputKilowatts,
    double? DeclaredNetEfficiencyPercent,
    double? RatedFuelFlowPerHour,
    double? NetCalorificKilowattHoursPerFuelUnit,
    double? GrossCalorificKilowattHoursPerFuelUnit,
    string ProductDeclarationReference,
    string CalorificValueReference);

public sealed record En15316Part48StaticParameter(
    En15316Part48ParameterCode Code, double Value, string EvidenceReference);

/// <summary>Clause 5.3: no heat delivery to a neighbouring room without a dedicated, capacity-evidenced transfer system.</summary>
public sealed record En15316Part48DedicatedRoomTransfer(
    string ReceivingRoomId, string DedicatedTransferDeviceId, double RatedTransferCapacityKilowatts,
    string DesignOrMeasurementEvidence);

/// <summary>Clause 8.3: room-air and water outputs have distinct energy owners; water is not independently controlled.</summary>
public sealed record En15316Part48WaterConnection(
    string HydronicCircuitId, string WaterHeatDeliveryOwnerId, double RatedWaterOutputKilowatts,
    bool AutomaticFeedControl, string ManufacturerTestEvidence);

public sealed record En15316Part48AuxiliaryDevice(
    string DeviceId, En15316Part48AuxiliaryOwner Owner, string OwnershipEvidence);

/// <summary>
/// Immutable Stage 6F.1 authoring inputs from Zone Manager. No numerical generation results,
/// hourly controller resolution, Annex B auto-selection or H5056/H5050 posting is permitted here.
/// </summary>
public sealed record En15316Part48HeaterAuthoring(
    string SystemSetId, string HeaterId, string InstallationRoomId, string FuelCarrierId,
    En15316Part48HeaterFamily Family, En15316Part48PowerControl PowerControl,
    En15316Part48EvidenceBasis ProductEvidence, En15316Part48FuelHeatingValueBasis CalorificBasis,
    En15316Part48AirMoverOwner AirMoverOwner, string? LinkedVentilationSystemId,
    string ZoneManagerSourceReference, string ApplicableAnnexAOrNationalDataSheetReference,
    En15316Part48ProductRating Product,
    IReadOnlyList<En15316Part48StaticParameter> StaticParameters,
    IReadOnlyList<En15316Part48DedicatedRoomTransfer> DedicatedRoomTransfers,
    IReadOnlyList<En15316Part48AuxiliaryDevice> AuxiliaryDevices,
    En15316Part48WaterConnection? WaterConnection,
    bool UseInformativeAnnexB = false,
    string? InformativeAnnexBSelectionReference = null);

public sealed record En15316Part48FrozenHeaterContract(
    En15316Part48HeaterAuthoring Authoring,
    En15316Part48Procedure Procedure,
    string Boundary = En15316Part48FrozenValidator.FrozenBoundary);

/// <summary>Upstream ISO 52016 demand receipt; it is a dynamic input, not part of the static frozen snapshot.</summary>
public sealed record En15316Part48RoomDemandReceipt(
    string HeaterId, string InstallationRoomId, string ClimateScenarioId,
    En15316Part48Interval Interval, double StepDurationHours,
    double RequestedRoomHeatKilowattHours, string UpstreamDemandEvidence,
    string ControllerReceipt);

public static class En15316Part48FrozenValidator
{
    public const string FrozenBoundary = "EN15316-4-8:2017/STAGE6F1/FROZEN_ONLY/NO_GENERATION_NUMERICS/NO_H5056_H5050_POSTING";
    private static void Require(bool condition, string code, string message)
    {
        if (!condition) throw new InvalidOperationException("EN48-6F1-" + code + ": " + message);
    }
    private static bool Has(string? x) => !string.IsNullOrWhiteSpace(x);
    private static bool Source(string? x) => x?.StartsWith("ZONE_MANAGER:", StringComparison.Ordinal) == true;
    private static void FiniteNonnegative(double x, string code) => Require(double.IsFinite(x) && x >= 0, code, "quantity must be finite and non-negative");
    private static void Positive(double x, string code) => Require(double.IsFinite(x) && x > 0, code, "quantity must be finite and positive");

    public static En15316Part48Procedure SelectProcedure(En15316Part48HeaterAuthoring a)
    {
        ArgumentNullException.ThrowIfNull(a);
        // Clause 8.3.4 explicitly requires Clause 6 for stoves with a water-based connection.
        if (a.WaterConnection is not null)
        {
            Require(a.Family == En15316Part48HeaterFamily.LocalStove, "M01", "water-connected Clause 8.3 extension requires a local stove");
            Require(a.PowerControl == En15316Part48PowerControl.OnOff, "M02", "Clause 8.3.4 uses Clause 6; no implicit Clause 7 water route");
            return En15316Part48Procedure.Clause8WaterConnectedStoveOnOff;
        }
        return a.PowerControl == En15316Part48PowerControl.OnOff
            ? En15316Part48Procedure.Clause6OnOff
            : En15316Part48Procedure.Clause7HighLowOrModulating;
    }

    public static En15316Part48FrozenHeaterContract Freeze(En15316Part48HeaterAuthoring authored)
    {
        ArgumentNullException.ThrowIfNull(authored);
        ValidateAuthoring(authored);
        var copy = authored with {
            StaticParameters = new ReadOnlyCollection<En15316Part48StaticParameter>(authored.StaticParameters.ToArray()),
            DedicatedRoomTransfers = new ReadOnlyCollection<En15316Part48DedicatedRoomTransfer>(authored.DedicatedRoomTransfers.ToArray()),
            AuxiliaryDevices = new ReadOnlyCollection<En15316Part48AuxiliaryDevice>(authored.AuxiliaryDevices.ToArray())
        };
        return new En15316Part48FrozenHeaterContract(copy, SelectProcedure(copy));
    }

    public static void Validate(En15316Part48FrozenHeaterContract frozen)
    {
        ArgumentNullException.ThrowIfNull(frozen);
        Require(frozen.Boundary == FrozenBoundary, "B01", "cannot claim execution or posting at frozen-contract stage");
        ValidateAuthoring(frozen.Authoring);
        Require(frozen.Procedure == SelectProcedure(frozen.Authoring), "B02", "forged method selection");
        Require(frozen.Authoring.StaticParameters is ReadOnlyCollection<En15316Part48StaticParameter>
            && frozen.Authoring.DedicatedRoomTransfers is ReadOnlyCollection<En15316Part48DedicatedRoomTransfer>
            && frozen.Authoring.AuxiliaryDevices is ReadOnlyCollection<En15316Part48AuxiliaryDevice>, "B03", "frozen lists must be immutable");
    }

    private static void ValidateAuthoring(En15316Part48HeaterAuthoring a)
    {
        Require(Has(a.SystemSetId) && Has(a.HeaterId) && Has(a.InstallationRoomId) && Has(a.FuelCarrierId),
            "001", "system set, heater, room and fuel carrier identities required");
        Require(new [] {a.SystemSetId,a.HeaterId,a.InstallationRoomId,a.FuelCarrierId}.Distinct(StringComparer.Ordinal).Count()==4,
            "002", "system, heater, room and fuel identities must be distinct");
        Require(Enum.IsDefined(a.Family) && Enum.IsDefined(a.PowerControl) && Enum.IsDefined(a.ProductEvidence)
            && Enum.IsDefined(a.CalorificBasis) && Enum.IsDefined(a.AirMoverOwner), "003", "unrecognized product or method selection");
        Require(Source(a.ZoneManagerSourceReference), "004", "only Zone Manager may author static generator parameters");
        Require(Has(a.ApplicableAnnexAOrNationalDataSheetReference) &&
           (a.ApplicableAnnexAOrNationalDataSheetReference.StartsWith("NATIONAL:",StringComparison.Ordinal) ||
            a.ApplicableAnnexAOrNationalDataSheetReference.StartsWith("STANDARD:EN15316-4-8:2017/ANNEX_A/",StringComparison.Ordinal)),
            "005", "national/Annex A choices must be explicit and traceable");
        if (a.ProductEvidence == En15316Part48EvidenceBasis.ExplicitInformativeAnnexB)
            Require(a.UseInformativeAnnexB, "006", "informative Annex B data must be explicitly selected");
        if (a.UseInformativeAnnexB)
            Require(a.InformativeAnnexBSelectionReference?.StartsWith("STANDARD:EN15316-4-8:2017/ANNEX_B/",StringComparison.Ordinal)==true,
                "007", "Annex B selection requires precise evidence");
        else Require(!Has(a.InformativeAnnexBSelectionReference), "008", "unused Annex B selection cannot be smuggled into frozen inputs");
        Require(a.Product is not null && Has(a.Product.ProductDeclarationReference) && Has(a.Product.CalorificValueReference),
            "009", "product and fuel calorific evidence are mandatory");
        var p=a.Product!;
        foreach(var q in new double?[]{p.RatedNetThermalInputKilowatts,p.RatedDirectRoomOutputKilowatts,p.DeclaredNetEfficiencyPercent,
            p.RatedFuelFlowPerHour,p.NetCalorificKilowattHoursPerFuelUnit,p.GrossCalorificKilowattHoursPerFuelUnit})
            if(q.HasValue) FiniteNonnegative(q.Value, "010");
        if(p.DeclaredNetEfficiencyPercent.HasValue)
            Require(p.DeclaredNetEfficiencyPercent.Value>0 && p.DeclaredNetEfficiencyPercent.Value<=120,"011","declared net efficiency must be in (0,120]%");
        // Clauses 6.3.1.2.2 (4)/(5), 8.2.2.1 (74), 8.3.3 (77): an executable source
        // of rated input is explicit. Freeze does not calculate or reconcile competing measurements.
        Require(p.RatedNetThermalInputKilowatts is >0 ||
            (p.RatedDirectRoomOutputKilowatts is >0 && p.DeclaredNetEfficiencyPercent is >0) ||
            (p.RatedFuelFlowPerHour is >0 && p.NetCalorificKilowattHoursPerFuelUnit is >0),
            "012", "provide declared thermal input, output plus efficiency, or fuel flow plus net calorific value");
        if(a.CalorificBasis == En15316Part48FuelHeatingValueBasis.GrossRequiresEquation1To3Conversion)
            Require(p.NetCalorificKilowattHoursPerFuelUnit is >0 && p.GrossCalorificKilowattHoursPerFuelUnit is >0 &&
                    p.GrossCalorificKilowattHoursPerFuelUnit >= p.NetCalorificKilowattHoursPerFuelUnit,
                "013", "gross-calorific input requires both heating values for Clauses 5.5 (1)-(3)");
        Require(a.StaticParameters is not null && a.DedicatedRoomTransfers is not null && a.AuxiliaryDevices is not null,
            "014", "static collections cannot be null");
        var paramSet=new HashSet<En15316Part48ParameterCode>();
        foreach(var param in a.StaticParameters!)
        {
            Require(param is not null && Enum.IsDefined(param.Code) && Has(param.EvidenceReference),"015","parameter code and provenance required");
            Require(paramSet.Add(param!.Code),"016","duplicate heater parameter has two owners");
            Require(double.IsFinite(param.Value),"017","non-finite static quantity");
            if(param.Code is En15316Part48ParameterCode.ChimneyLossOnPercent or
                En15316Part48ParameterCode.ChimneyLossAtMinimumPercent or
                En15316Part48ParameterCode.GeneratorEnvelopeLossPercent or
                En15316Part48ParameterCode.PilotFlameLossPercent)
                Require(param.Value>=0 && param.Value<=100,"018","loss percent must be in [0,100]");
            if(param.Code == En15316Part48ParameterCode.FullLoadCombustionEfficiencyPercent)
                Require(param.Value>0 && param.Value<=120,"019","net combustion efficiency must be in (0,120]%");
            if(param.Code is En15316Part48ParameterCode.BurnerAuxiliaryPowerKilowatts or
                En15316Part48ParameterCode.BlowerAuxiliaryPowerKilowatts or
                En15316Part48ParameterCode.StandbyAuxiliaryPowerKilowatts or
                En15316Part48ParameterCode.MinimumThermalInputKilowatts or
                En15316Part48ParameterCode.MaximumThermalInputKilowatts)
                Require(param.Value>=0,"020","power must not be negative");
            if(param.Code == En15316Part48ParameterCode.ChimneyLoadExponent)
                Require(param.Value>=0 && param.Value<=1,"021","Clause 6 Table 5 exponent domain [0,1]");
        }
        var adjacentRooms=new HashSet<string>(StringComparer.Ordinal);
        var entityIds=new HashSet<string>(new []{a.SystemSetId,a.HeaterId,a.InstallationRoomId,a.FuelCarrierId},StringComparer.Ordinal);
        foreach(var link in a.DedicatedRoomTransfers!)
        {
            Require(link is not null && Has(link.ReceivingRoomId) && Has(link.DedicatedTransferDeviceId) && Has(link.DesignOrMeasurementEvidence),
                "022", "neighbouring-room heating requires dedicated evidenced transfer equipment");
            Require(link!.ReceivingRoomId!=a.InstallationRoomId && adjacentRooms.Add(link.ReceivingRoomId),
                "023", "neighbouring room must differ from installation room and occur only once");
            Positive(link.RatedTransferCapacityKilowatts,"024");
            Require(entityIds.Add(link.DedicatedTransferDeviceId),"025","transfer equipment ID must be unique");
            Require(entityIds.Add(link.ReceivingRoomId),"026","receiving room ID must be distinct from other physical objects");
        }
        if(a.Family == En15316Part48HeaterFamily.AirHeating)
            Require(a.AirMoverOwner != En15316Part48AirMoverOwner.NotApplicable,"027","warm-air generator must declare fan ownership");
        if(a.AirMoverOwner == En15316Part48AirMoverOwner.SharedVentilation)
            Require(a.Family == En15316Part48HeaterFamily.AirHeating && Has(a.LinkedVentilationSystemId),
                "028", "shared ventilation fan requires identified AHU and warm-air device");
        else Require(!Has(a.LinkedVentilationSystemId),"029","linked AHU is allowed only for shared ventilation auxiliary owner");
        if(Has(a.LinkedVentilationSystemId))
            Require(entityIds.Add(a.LinkedVentilationSystemId!),"030","linked ventilation system must be distinct from physical heater objects");
        var water=a.WaterConnection;
        if(water is not null)
        {
            Require(a.Family == En15316Part48HeaterFamily.LocalStove && a.PowerControl == En15316Part48PowerControl.OnOff,
                "031","water-connected stoves require Clause 8.3 with Clause 6 method");
            Require(Has(water.HydronicCircuitId) && Has(water.WaterHeatDeliveryOwnerId) && Has(water.ManufacturerTestEvidence),
                "032","water output requires identified circuit, service owner and manufacturer evidence");
            Positive(water.RatedWaterOutputKilowatts,"033");
            Require(p.RatedDirectRoomOutputKilowatts is >0,"034","Clause 8.3 (80) requires positive direct room-air output denominator");
            Require(entityIds.Add(water.HydronicCircuitId) && entityIds.Add(water.WaterHeatDeliveryOwnerId),
                "035","hydronic circuit and heat owner must be independent of room heat owner");
        }
        var auxIds=new HashSet<string>(StringComparer.Ordinal);
        foreach(var aux in a.AuxiliaryDevices!)
        {
            Require(aux is not null && Has(aux.DeviceId) && Has(aux.OwnershipEvidence) && Enum.IsDefined(aux.Owner),
                "036", "auxiliary device, evidence and owner are mandatory");
            Require(auxIds.Add(aux!.DeviceId) && entityIds.Add(aux.DeviceId),"037","auxiliary may be owned exactly once, and not also a heater/transfer element");
            if(aux.Owner == En15316Part48AuxiliaryOwner.Ventilation)
                Require(a.AirMoverOwner == En15316Part48AirMoverOwner.SharedVentilation,"038","ventilation-owned auxiliary requires linked shared AHU");
            if(aux.Owner == En15316Part48AuxiliaryOwner.HydronicCirculation)
                Require(water is not null,"039","hydronic-owned auxiliary requires declared hydronic connection");
        }
        if(a.AirMoverOwner == En15316Part48AirMoverOwner.SharedVentilation)
            Require(a.AuxiliaryDevices.Any(x=>x.Owner==En15316Part48AuxiliaryOwner.Ventilation),"040","AHU-owned fan must be represented in an ownership ledger");
        // Selection must remain a pure function of static authoring.
        _=SelectProcedure(a);
    }

    public static void ValidateDemand(En15316Part48FrozenHeaterContract frozen, En15316Part48RoomDemandReceipt demand)
    {
        Validate(frozen);
        ArgumentNullException.ThrowIfNull(demand);
        Require(demand.HeaterId==frozen.Authoring.HeaterId && demand.InstallationRoomId==frozen.Authoring.InstallationRoomId,
            "D01","demand identity must match frozen heater and installation room");
        Require(Enum.IsDefined(demand.Interval) && Has(demand.ClimateScenarioId) &&
            demand.UpstreamDemandEvidence?.StartsWith("ISO52016:",StringComparison.Ordinal)==true &&
            Has(demand.ControllerReceipt), "D02", "interval, scenario, upstream room demand and controller receipt required");
        Positive(demand.StepDurationHours,"D03");
        FiniteNonnegative(demand.RequestedRoomHeatKilowattHours,"D04");
        if(demand.Interval==En15316Part48Interval.Hourly)
            Require(demand.StepDurationHours==1,"D05","hourly time step must have one-hour duration");
    }
}
