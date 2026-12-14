using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.B8110.ValidationCaseExecutor;

// Diagnostic, non-posting state-local association contract. No claim is made that the
// reference-ventilation thermal state must exclude the actual surface correction.
internal static class Ref6mAnnexAOwnershipAudit
{
    internal sealed record Plan(H5050ScenarioKind Kind, string SourceId, IReadOnlyList<H5056HeatingDhwDefinition> Definitions);

    internal static IReadOnlyList<H5056HeatingDhwDefinition> Resolve(H5050ScenarioKind kind,
        IReadOnlyList<Plan> plans)
    {
        if (!Enum.IsDefined(kind)) throw new ArgumentException("Unknown H5050 state.");
        var matches=plans.Where(x=>x.Kind==kind).ToArray();
        if(matches.Length!=1 || string.IsNullOrWhiteSpace(matches[0].SourceId))
            throw new InvalidOperationException("REF6M_ANNEXA_OWNERSHIP_HOLD: exact scenario association plan required, including explicit empty plans.");
        var p=matches[0];
        foreach(var d in p.Definitions)
        {
            if(string.IsNullOrWhiteSpace(d.SourceId) || d.SurfaceHeatingEnvelopeAssociations.Any(x=>x.ZoneId!=d.ZoneId || string.IsNullOrWhiteSpace(x.SourceId)))
                throw new InvalidOperationException("REF6M_ANNEXA_OWNERSHIP_HOLD: missing association provenance or cross-zone association.");
            if(p.Definitions.Count(x=>x.ZoneId==d.ZoneId)!=1)
                throw new InvalidOperationException("REF6M_ANNEXA_OWNERSHIP_HOLD: duplicate zone owner.");
        }
        if(kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate)
        {
            var actual=plans.Where(x=>x.Kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate).SelectMany(x=>x.Definitions).ToArray();
            if(p.Definitions.Any(d=>actual.Any(a=>ReferenceEquals(a,d) || a.SourceId==d.SourceId)))
                throw new InvalidOperationException("REF6M_ANNEXA_OWNERSHIP_HOLD: allowable plan reuses physical equipment identity.");
        }
        return p.Definitions;
    }

    public static object Probe(MonthlyHeatLossResult losses, TransmissionConductanceResult transmission, ClimateResult climate)
    {
        var element=transmission.Elements.First(x=>!x.IsTransparent && x.IncludedInExternalTransmission && x.BoundaryType==BoundaryType.OutdoorAir);
        var zone=losses.Zones.Single(x=>x.ZoneId==element.ZoneId);
        H5056HeatingDhwDefinition Definition(string owner,double flow,double ret)=>new(zone.ZoneId,H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,owner,new H5056SystemOverrides(HeatingFlowTemperatureCelsius:flow,HeatingReturnTemperatureCelsius:ret)) {SurfaceHeatingEnvelopeAssociations=new[]{new H5056SurfaceHeatingEnvelopeAssociation(zone.ZoneId,new[]{element.ElementId.Value},"synthetic",owner)}};
        var physical=Definition("REF6M_SYNTHETIC_PHYSICAL",55,45);
        var independent=Definition("REF6M_SYNTHETIC_ALLOWABLE",40,30);
        var plans=Enum.GetValues<H5050ScenarioKind>().Select(kind=>new Plan(kind,"REF6M_SYNTHETIC_PLAN:"+kind,kind switch {
            H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate=>new[]{physical},
            H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate=>new[]{independent},
            _=>Array.Empty<H5056HeatingDhwDefinition>()})).ToArray();
        var receipts=new List<object>();
        foreach(var plan in plans)
        {
            var definitions=Resolve(plan.Kind,plans);
            var result=H5056AnnexASurfaceHeatingCoupling.Apply(losses,transmission,climate,definitions);
            if(!result.AnnexA.SourceInputsClosed || result.AnnexA.Elements.Count!=definitions.Count) throw new InvalidOperationException("REF6M ownership application failed.");
            var factor=definitions.Count==0?1:1+(.5*(definitions[0].Overrides!.HeatingFlowTemperatureCelsius!.Value+definitions[0].Overrides!.HeatingReturnTemperatureCelsius!.Value)-zone.HeatingSetpointCelsius)/(zone.HeatingSetpointCelsius-climate.NormalOutdoorTemperatureCelsius);
            double maxError=0;
            for(int m=0;m<12;m++)
            {
                var expected=element.CorrectedConductanceHeatingWattsPerKelvin*(factor-1)*(zone.HeatingSetpointCelsius-zone.OutdoorTemperatureCelsius[m])*zone.MonthDurationHours[m]/1000;
                var delta=result.HeatTransfer.TotalHeatTransferHeating[m]-losses.TotalHeatTransferHeating[m];
                maxError=Math.Max(maxError,Math.Abs(delta-expected));
                if(Math.Abs(delta-expected)>1e-8 || result.HeatTransfer.VentilationHeatTransferHeating[m]!=losses.VentilationHeatTransferHeating[m] || result.HeatTransfer.TotalHeatTransferCooling[m]!=losses.TotalHeatTransferCooling[m]) throw new InvalidOperationException("REF6M ownership heat balance failed.");
            }
            receipts.Add(new {kind=plan.Kind.ToString(),owner=definitions.Count==0?"explicit-empty":definitions[0].SourceId,planSource=plan.SourceId,factor,maxError,months=12});
        }
        void Reject(Action action){try{action();}catch(InvalidOperationException){return;}throw new InvalidOperationException("REF6M invalid plan accepted.");}
        var target=H5050ScenarioKind.AllowableReferenceClimate;
        Reject(()=>Resolve(target,plans.Where(x=>x.Kind!=target).ToArray()));
        Reject(()=>Resolve(target,plans.Append(plans.Single(x=>x.Kind==target)).ToArray()));
        Reject(()=>Resolve(target,plans.Select(x=>x.Kind==target?x with{Definitions=new[]{physical}}:x).ToArray()));
        Reject(()=>Resolve(target,plans.Select(x=>x.Kind==target?x with{SourceId=""}:x).ToArray()));
        Reject(()=>Resolve(target,plans.Select(x=>x.Kind==target?x with{Definitions=new[]{independent,independent}}:x).ToArray()));
        return new {synthetic=true,posting=false,receipts,invalidPlansRejected=5};
    }
}
