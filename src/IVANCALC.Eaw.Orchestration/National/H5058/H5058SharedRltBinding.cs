using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
namespace IVANCALC.Eaw.Orchestration;
/// <summary>Reference characteristic on converged loads, not uncoupled H5057. No calendar substitution.</summary>
internal static class H5058SharedRltBinding
{
    internal static H5058SharedCoolingReceipt Calculate(EawCalculationRequest request,H5057SharedVvsResult vvs,H5057RltResult template,H5056SharedHeatingUpstream.Receipt? heatingOnly=null)
    {
        if(!vvs.Converged||vvs.TreatmentMonths is not {} t||vvs.CoupledDemand is null||(vvs.CoupledDhw is null&&heatingOnly is null)||
            request.CoolingDefinitions.Count!=1||t.Count!=vvs.Branches.Count*12||
            t.Any(x=>x.Treatment.Conditioning.CoolingCharacteristic is {SourceSupported:false}))
            throw new ArgumentException("HF2B: converged reference H5057 treatment and exactly one shared cooling definition required.");
        var zones=template.Zones.Select(z=>{
            var rows=t.Where(x=>x.ZoneId==z.ZoneId.Value&&x.VentilationId==z.VentilationId.Value).OrderBy(x=>x.Month).ToArray();
            if(!rows.Select(x=>x.Month).SequenceEqual(Enumerable.Range(0,12)))throw new ArgumentException("HF2B: treatment roster mismatch.");
            return z with{UsefulCoolingConditioning=new MonthlyValues<EnergyKWh>(rows.Select(x=>x.Treatment.Conditioning.CoolingEnergy).ToArray()),
                SourceInputsClosed=false};
        }).ToArray();
        var rlt=template with{Zones=zones,SourceSurfaceClosed=false,H5057_2NumericallyAccepted=false};
        var common=vvs.CommonFanMonths.OrderBy(m=>m.Month).ToArray();
        if(!common.Select(m=>m.Month).SequenceEqual(Enumerable.Range(0,12))||common.Any(m=>
            m.Allocations.Count!=zones.Length||!m.Allocations.Select(a=>a.VentilationId).ToHashSet().SetEquals(zones.Select(z=>z.VentilationId.Value))||
            m.Allocations.Any(a=>!double.IsFinite(a.HeatingKwh)||!double.IsFinite(a.CoolingKwh)||a.HeatingKwh<0||a.CoolingKwh<0)||
            Math.Abs(m.Allocations.Sum(a=>a.HeatingKwh+a.CoolingKwh)-m.SupplyKwh-m.ExtractKwh)>1e-8))
            throw new ArgumentException("HF2B HF1: invalid common H5057 fan receipt.");
        var fan=new MonthlyValues<EnergyKWh>(common.Select(m=>m.Allocations.Sum(a=>a.CoolingKwh)).ToArray());
        var calculator=new H5058CoolingCalculator();
        if(vvs.CoupledDhw is {} dhw&&(dhw.Zones.Count>0||heatingOnly is null))return calculator.CalculateSharedDiagnostic(request.Project,request.CoolingDefinitions.Single(),vvs.CoupledDemand,rlt,dhw,fan);
        if(heatingOnly is null||request.SharedHeatingPhysicalSource is not {} physical||request.HeatingDhwDefinitions.Count!=0||
            vvs.CoupledDhw is {IsCalculated:false}||
            request.PreBalanceTransfers.ExternalBalanceTransfers.ZoneTransfers.Any(t=>t.RecoverableDomesticHotWaterLosses.ToArray().Any(x=>x!=0)))
            throw new ArgumentException("HF6: missing DHW evidence is not proof of no DHW; explicit heating-only owner required.");
        return calculator.CalculateSharedHeatingOnlyDiagnostic(request.Project,request.CoolingDefinitions.Single(),vvs.CoupledDemand,rlt,physical,heatingOnly,fan);
    }
}
