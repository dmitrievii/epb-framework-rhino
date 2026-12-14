using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>
/// Stage 6E.2 detailed district plant, clause 6.2. Source inputs and external network auxiliary
/// consumption have disjoint physical owners; CHP is calculated from its own fuel/heat/electricity
/// metering, never reinterpreted as an on-site building generator.
/// </summary>
public static class En15316Part45DetailedDistrictEnergy
{
    private static void Require(bool ok,string code,string message)
    {
        if (!ok) throw new InvalidOperationException("EN45-6E2-"+code+": "+message);
    }
    private static void Nonnegative(double v,string name) =>
        Require(double.IsFinite(v)&&v>=0,"DETAILED_ENERGY",name+" must be finite and nonnegative");
    private static void Evidence(string? text,string label) =>
        Require(!string.IsNullOrWhiteSpace(text),"DETAILED_EVIDENCE",label+" must have independent physical evidence");
    private static double Divide(double value,double divisor)
    {
        Require(divisor>0&&double.IsFinite(divisor)&&double.IsFinite(value),"DETAILED_ZERO","invalid detailed divisor or nonfinite weighted input");
        var result=value/divisor;
        Require(double.IsFinite(result),"DETAILED_OVERFLOW","nonfinite district indicator");
        return result;
    }
    private static void VerifyFactor(En15316Part45DistrictAuthoring a,En15316Part45Factor value)
    {
        Require(a.InputCarrierFactors.Any(x=>x.Equals(value)),"DETAILED_FACTOR",
            "detailed energy carrier factor must equal a frozen Zone Manager factor");
    }
    /// <summary>
    /// Numerically executes detailed attribution for an external district plant. No building-side pumps,
    /// no arbitrary CHP ratio, no separately uncredited exports; M3-6 losses are physical closure only.
    /// The selected CHP heat-only or heat-and-electricity method determines exactly one attributed numerator.
    /// </summary>
    public static En15316Part45NumericalIndicators Calculate(
        En15316Part45FrozenDistrictEnergyContract frozen,
        En15316Part45DeliveryRequest delivery,
        IReadOnlyList<En15316Part45DetailedDeviceFlow> otherAttributedInputs,
        En15316Part45DetailedChpFlow? chp,
        double districtNetworkLossKWh,
        string networkLossEvidence)
    {
        En15316Part45FrozenDistrictEnergyValidator.ValidateDelivery(frozen,delivery);
        ArgumentNullException.ThrowIfNull(otherAttributedInputs);
        var a=frozen.Authoring;
        Require(a.Method==En15316Part45CalculationMethod.Detailed,"DETAILED_METHOD","frozen method must be Detailed");
        Require(delivery.DeliveredKilowattHours>0,"ZERO_DELIVERY","detailed indicators undefined at zero delivery");
        Require(a.ExportMeterId is null,"DETAILED_EXPORT","separately metered external exports require an additional verified boundary, not a silent credit");
        Nonnegative(districtNetworkLossKWh,"external M3-6 network loss");
        Evidence(networkLossEvidence,"M3-6 network loss");
        Require(networkLossEvidence.StartsWith("M3-6:",StringComparison.Ordinal),"DETAILED_NETWORK_OWNER",
            "external network losses require independently referenced M3-6 method/evidence");
        double generated=En15316Part45NumericalDistrictEnergy.GenerationOutputKWh(delivery.DeliveredKilowattHours,districtNetworkLossKWh);
        var ownedMeters = new HashSet<string>(StringComparer.Ordinal);
        double measuredGenerationOutput=0;
        double nren=0,ren=0,tot=0,co2=0;
        foreach(var flow in otherAttributedInputs)
        {
            ArgumentNullException.ThrowIfNull(flow);
            Require(!string.IsNullOrWhiteSpace(flow.DeviceId) &&
                (a.DistrictGenerationDeviceIds.Contains(flow.DeviceId,StringComparer.Ordinal) ||
                 a.DistrictNetworkAuxiliaryDeviceIds.Contains(flow.DeviceId,StringComparer.Ordinal)),
                "DETAILED_OWNER","device must belong to external generator or district M3-6 auxiliary owner");
            Require(flow.DeviceId!=a.DistrictChpSystemId,"DETAILED_CHP_DUP","CHP fuel must be allocated exactly once via CHP calculator");
            Evidence(flow.MeterId,"detailed device meter"); Evidence(flow.EvidenceReceipt,"detailed device input");
            Require(ownedMeters.Add(flow.MeterId),"DETAILED_METER_DUP","same energy meter must not be counted twice");
            Require(flow.MeterId!=a.BuildingDeliveryMeterId && flow.MeterId!=a.ExportMeterId,
                "DETAILED_METER_BOUNDARY","device meter and delivery/export meters must be disjoint");
            Nonnegative(flow.InputKilowattHours,"attributed device energy");
            Nonnegative(flow.GenerationOutputKilowattHours,"source heat or cooling produced");
            if (flow.GenerationOutputKilowattHours>0)
            {
                Require(a.DistrictGenerationDeviceIds.Contains(flow.DeviceId,StringComparer.Ordinal),
                    "DETAILED_OUTPUT_OWNER","external network pump cannot claim generation output");
                Evidence(flow.GenerationOutputMeterId,"source generation output meter");
                Require(flow.GenerationOutputMeterId!=a.BuildingDeliveryMeterId &&
                    flow.GenerationOutputMeterId!=a.ExportMeterId,"DETAILED_METER_BOUNDARY",
                    "generator output meter cannot represent building delivery or export");
                Require(ownedMeters.Add(flow.GenerationOutputMeterId!),"DETAILED_METER_DUP",
                    "generation output meter must not be reused");
                measuredGenerationOutput+=flow.GenerationOutputKilowattHours;
            }
            else Require(flow.GenerationOutputMeterId is null,"DETAILED_UNUSED_METER",
                "an output meter cannot be declared without an output flow");
            VerifyFactor(a,flow.CarrierFactors);
            nren+=flow.InputKilowattHours*flow.CarrierFactors.NonRenewablePrimary;
            ren+=flow.InputKilowattHours*flow.CarrierFactors.RenewablePrimary;
            tot+=flow.InputKilowattHours*flow.CarrierFactors.TotalPrimary;
            co2+=flow.InputKilowattHours*flow.CarrierFactors.KgCo2PerKilowattHour;
        }
        if (a.ChpAllocation==En15316Part45ChpAllocation.NotApplicable)
            Require(chp is null,"DETAILED_UNSELECTED_CHP","CHP energy cannot be allocated without an explicit frozen method");
        else
        {
            Require(chp is not null,"DETAILED_CHP_REQUIRED","selected CHP method requires CHP physical flow");
            Require(chp!.ChpDeviceId==a.DistrictChpSystemId,"DETAILED_CHP_ID","CHP device must match frozen external generation owner");
            Evidence(chp.FuelMeterId,"CHP fuel meter"); Evidence(chp.FuelEvidenceReceipt,"CHP fuel data");
            Require(chp.FuelMeterId!=a.BuildingDeliveryMeterId && ownedMeters.Add(chp.FuelMeterId),
                "DETAILED_METER_DUP","CHP fuel meter must not be duplicated");
            VerifyFactor(a,chp.FuelCarrierFactors);
            var result=En15316Part45NumericalDistrictEnergy.CalculateChp(chp.PhysicalInputs,a.ChpAllocation);
            measuredGenerationOutput+=chp.PhysicalInputs.ProducedHeatKWh;
            double heatFuel;
            double electricityCredit;
            bool needsElectricityFactor=false;
            switch(a.ChpAllocation)
            {
                case En15316Part45ChpAllocation.PowerBonusHeatOnly:
                    Require(result.CogenerationFuelKWh.HasValue && result.CogenerationElectricityKWh.HasValue,
                        "DETAILED_CHB_SPLIT","power bonus requires metered/sourced CHP operation split");
                    heatFuel=result.CogenerationFuelKWh!.Value+result.NonCogenerationHeatFuelKWh;
                    electricityCredit=-result.CogenerationElectricityKWh!.Value;
                    needsElectricityFactor=true;
                    break;
                case En15316Part45ChpAllocation.PowerLossSimpleHeatOnly:
                    Require(result.ElectricityPowerLossKWh.HasValue,"DETAILED_POWER_LOSS","power loss requires reference efficiency");
                    heatFuel=result.NonCogenerationHeatFuelKWh;
                    electricityCredit=result.ElectricityPowerLossKWh!.Value;
                    needsElectricityFactor=true;
                    break;
                default:
                    Require(result.HeatRelatedFuelKWh.HasValue,"DETAILED_ALLOCATION","CHP thermal fuel allocation is undefined");
                    heatFuel=result.HeatRelatedFuelKWh!.Value;
                    electricityCredit=0;
                    break;
            }
            Nonnegative(heatFuel,"allocated CHP heat-related fuel");
            nren+=heatFuel*chp.FuelCarrierFactors.NonRenewablePrimary;
            ren+=heatFuel*chp.FuelCarrierFactors.RenewablePrimary;
            tot+=heatFuel*chp.FuelCarrierFactors.TotalPrimary;
            co2+=heatFuel*chp.FuelCarrierFactors.KgCo2PerKilowattHour;
            if(needsElectricityFactor)
            {
                Require(chp.ElectricityReference is not null,"DETAILED_CHP_ELECTRICITY_FACTOR",
                    "heat-only CHP credit/loss needs explicit electricity source weights");
                var e=chp.ElectricityReference!;
                Evidence(e.FactorSourceReference,"electricity reference factor source");
                Nonnegative(e.NonRenewablePrimary,"electricity nonrenewable weighting factor");
                Nonnegative(e.RenewablePrimary,"electricity renewable weighting factor");
                Nonnegative(e.TotalPrimary,"electricity total weighting factor");
                Nonnegative(e.KgCo2PerKilowattHour,"electricity CO2 weighting factor");
                nren+=electricityCredit*e.NonRenewablePrimary;
                ren+=electricityCredit*e.RenewablePrimary;
                tot+=electricityCredit*e.TotalPrimary;
                co2+=electricityCredit*e.KgCo2PerKilowattHour;
            }
            else Require(chp.ElectricityReference is null,"DETAILED_CHP_DOUBLE_CREDIT",
                "electricity credit is forbidden when CHP fuel was already allocated to heat");
        }
        Require(Math.Abs(measuredGenerationOutput-generated)<=1e-8*Math.Max(1,generated),
            "DETAILED_GENERATION_BALANCE", "physical generator outputs must match delivered heat/cooling plus M3-6 network loss");
        return new En15316Part45NumericalIndicators(a.DistrictEnergySystemId,a.BuildingDeliveryMeterId,
            delivery.TimeStep,delivery.ClimateScenarioId,delivery.DeliveredKilowattHours,generated,
            Divide(nren,delivery.DeliveredKilowattHours),Divide(ren,delivery.DeliveredKilowattHours),
            Divide(tot,delivery.DeliveredKilowattHours),Divide(co2,delivery.DeliveredKilowattHours),
            null,null,null,"CLAUSE_6_2/EXTERNAL_GENERATION_AND_M3-6/NO_H5056_H5050_POSTING");
    }
}
public sealed record En15316Part45DetailedDeviceFlow(
    string DeviceId,string MeterId,En15316Part45Factor CarrierFactors,
    double InputKilowattHours,string EvidenceReceipt,
    double GenerationOutputKilowattHours=0,string? GenerationOutputMeterId=null);
public sealed record En15316Part45DetailedChpFlow(
    string ChpDeviceId,string FuelMeterId,En15316Part45Factor FuelCarrierFactors,
    En15316Part45ChpNumericalInput PhysicalInputs,string FuelEvidenceReceipt,
    En15316Part45DetailedElectricityReference? ElectricityReference=null);
public sealed record En15316Part45DetailedElectricityReference(
    double NonRenewablePrimary,double RenewablePrimary,double TotalPrimary,
    double KgCo2PerKilowattHour,string FactorSourceReference);
