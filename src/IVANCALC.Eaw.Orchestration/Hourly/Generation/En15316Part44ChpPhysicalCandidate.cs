using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Epb.Core.TechnicalSystems;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>One CHP M10-8 hourly command with the ACTUAL thermal heat accepted at
/// the EN 15316-5 physical tank. Cannot be inferred from shared tank discharge.</summary>
public sealed record En15316Part44ChpHourlyReceipt(
    En15316Part44DispatchRequest Dispatch, double StorageAcceptedKilowattHours,
    string FrozenStorageReceipt);

/// <summary>Source-exact, immutable 12-month CHP co-product evidence. Construct ONLY
/// by executing the original EN 15316-4-4 C# kernel on 8760/8784 dispatch commands.
/// Fuel, gross electricity and generator auxiliaries are three independent quantities.</summary>
public sealed class H5050NativeChpCandidate
{
    public H5050ScenarioKind Scenario { get; }
    public string ZoneId { get; }
    public string SystemId { get; }
    public string GeneratorId { get; }
    public string StorageId { get; }
    public string ElectricalBusId { get; }
    public H5050EnergyCarrier FuelCarrier { get; }
    public IReadOnlyList<string> AuxiliaryDeviceIds { get; }
    public int Year { get; }
    public MonthlyValues<EnergyKWh> UsefulHeat { get; }
    public MonthlyValues<EnergyKWh> FuelInput { get; }
    public MonthlyValues<EnergyKWh> GrossElectricity { get; }
    public MonthlyValues<EnergyKWh> AuxiliaryElectricity { get; }
    public MonthlyValues<EnergyKWh> GenerationLoss { get; }
    public MonthlyValues<EnergyKWh> RecoverableLoss { get; }
    public string FrozenSourceEvidence { get; }
    private H5050NativeChpCandidate(H5050ScenarioKind scenario,string zone,string system,
        En15316Part44FrozenChpContract frozen,int year,H5050EnergyCarrier carrier,
        MonthlyValues<EnergyKWh> useful,MonthlyValues<EnergyKWh> fuel,
        MonthlyValues<EnergyKWh> electric,MonthlyValues<EnergyKWh> auxiliary,
        MonthlyValues<EnergyKWh> losses,MonthlyValues<EnergyKWh> recovered)
    {
        Scenario=scenario;ZoneId=zone;SystemId=system;Year=year;
        GeneratorId=frozen.Authoring.GeneratorId;
        StorageId=frozen.Authoring.PhysicalStorageId!;
        ElectricalBusId=frozen.Authoring.ElectricalBusId;
        FuelCarrier=carrier;
        AuxiliaryDeviceIds=frozen.Authoring.ChpAuxiliaryDeviceIds.ToArray();
        UsefulHeat=useful;FuelInput=fuel;GrossElectricity=electric;
        AuxiliaryElectricity=auxiliary;GenerationLoss=losses;RecoverableLoss=recovered;
        FrozenSourceEvidence=frozen.Authoring.TestReportReference;
    }
    private static void Check(bool ok,string code,string text)
    { if(!ok) throw new InvalidOperationException("EN44-6D3-"+code+": "+text); }
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    public static H5050EnergyCarrier Carrier(En15316Part44Fuel fuel)=>fuel switch
    {
        En15316Part44Fuel.NG=>H5050EnergyCarrier.GaseousFossil,
        En15316Part44Fuel.OI=>H5050EnergyCarrier.LiquidFossil,
        En15316Part44Fuel.BM=>H5050EnergyCarrier.SolidBiogenic,
        // Bio-oil / biogas need a distinct explicit national carrier classification;
        // never silently recode biofuel as fossil fuel.
        _=>throw new InvalidOperationException("EN44-6D3-FUEL-CLASS: BF/BG need a sourced national carrier mapping; fossil substitution forbidden")
    };
    public static H5050NativeChpCandidate Build(
        string zoneId,string systemId,H5050ScenarioKind scenario,int year,
        En15316Part44FrozenChpContract frozen,
        IReadOnlyList<En15316Part44ChpHourlyReceipt> receipts)
    {
        ArgumentNullException.ThrowIfNull(frozen);ArgumentNullException.ThrowIfNull(receipts);
        var a=frozen.Authoring;
        En15316Part44FrozenChpValidator.Freeze(a);
        Check(!string.IsNullOrWhiteSpace(zoneId)&&!string.IsNullOrWhiteSpace(systemId)&&
            a.SystemSetId==systemId && !string.IsNullOrWhiteSpace(a.PhysicalStorageId),
            "OWNER","Frozen device must have a physical storage and exact Zone Manager system owner");
        Check(scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate,
            "SCENARIO","Only real installed-plant scenarios may be settled");
        var climate=scenario==H5050ScenarioKind.RealSiteClimate?"SITE":"REFERENCE";
        Check(year>=1900&&year<=2200 && a.TimeBasis==En15316Part44TimeBasis.Hourly &&
            receipts.Count==(DateTime.IsLeapYear(year)?8784:8760),
            "CALENDAR","Full 8760/8784 hourly dispatch series required, no repeated monthly approximation");
        Check(a.ChpAuxiliaryDeviceIds.Count>0&&a.ChpAuxiliaryDeviceIds.All(x=>!string.IsNullOrWhiteSpace(x)),
            "AUX-OWNER","Internal CHP auxiliary device identities must be explicit");
        var carrier=Carrier(a.Fuel);
        var generated=new List<En15316Part44GenerationStep>(receipts.Count);
        var unique=new HashSet<string>(StringComparer.Ordinal);
        for(int i=0;i<receipts.Count;i++)
        {
            var r=receipts[i] ?? throw new InvalidOperationException("EN44-6D3-HOUR: null receipt");
            var dispatch=r.Dispatch ?? throw new InvalidOperationException("EN44-6D3-HOUR: null dispatch");
            Check(!string.IsNullOrWhiteSpace(r.FrozenStorageReceipt) &&
                dispatch.GeneratorId==a.GeneratorId &&
                dispatch.ClimateScenarioId==climate && Near(dispatch.StepHours,1) &&
                unique.Add(dispatch.ControllerReceipt+"|"+dispatch.UsefulHeatGenerationOutputReceipt),
                "HOUR","Missing, duplicated or cross-climate M10-8/storage receipt");
            var s=En15316Part44LoadProfileCalculator.Calculate(frozen,dispatch);
            Check(Near(s.UsefulHeatKilowattHours,r.StorageAcceptedKilowattHours),
                "ACCEPTED","CHP heat offered must equal actual storage accepted heat; redispatch when tank curtails");
            Check(s.RawChp100Sup0LossKilowatts>=0&&s.RawChp100Sup100LossKilowatts>=0,
                "PRODUCT","Negative source algebraic losses are not eligible for national posting");
            Check(s.GenerationInputKilowattHours>=s.UsefulHeatKilowattHours+s.ElectricalOutputKilowattHours-1e-9,
                "ENERGY","Fuel/heat/electric coproduct closure invalid");
            generated.Add(s);
        }
        MonthlyValues<EnergyKWh> Sum(Func<En15316Part44GenerationStep,double> f)=>
            new(Enumerable.Range(1,12).Select(m=>
                generated.Where((s,i)=>new DateTime(year,1,1).AddHours(i).Month==m).Sum(f)));
        return new(scenario,zoneId,systemId,frozen,year,carrier,
            Sum(s=>s.UsefulHeatKilowattHours),Sum(s=>s.GenerationInputKilowattHours),
            Sum(s=>s.ElectricalOutputKilowattHours),Sum(s=>s.AuxiliaryKilowattHours),
            Sum(s=>s.LossKilowattHours),Sum(s=>s.RecoverableLossKilowattHours));
    }
}
