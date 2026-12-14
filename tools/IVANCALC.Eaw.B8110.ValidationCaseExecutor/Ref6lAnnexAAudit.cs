using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.B8110.ValidationCaseExecutor;

// Synthetic non-posting probe on an explicitly selected opaque exterior element.
// This does not claim that a real fixture has a surface heater on this element.
internal static class Ref6lAnnexAAudit
{
    public static object Probe(MonthlyHeatLossResult losses, TransmissionConductanceResult transmission, ClimateResult climate)
    {
        var e=transmission.Elements.First(x=>!x.IsTransparent && x.IncludedInExternalTransmission && x.BoundaryType==BoundaryType.OutdoorAir);
        var z=losses.Zones.Single(x=>x.ZoneId==e.ZoneId);
        var a=new H5056SurfaceHeatingEnvelopeAssociation(z.ZoneId,new[]{e.ElementId.Value},"REF6L-synthetic-surface","REF6L_COUNTERFACTUAL_NOT_SOURCE");
        H5056HeatingDhwDefinition Def(double f,double r)=>new H5056HeatingDhwDefinition(z.ZoneId,H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,"REF6L_COUNTERFACTUAL_NOT_SOURCE",new H5056SystemOverrides(HeatingFlowTemperatureCelsius:f,HeatingReturnTemperatureCelsius:r)) {SurfaceHeatingEnvelopeAssociations=new[]{a}};
        var baseline=H5056AnnexASurfaceHeatingCoupling.Apply(losses,transmission,climate,Array.Empty<H5056HeatingDhwDefinition>());
        if(!ReferenceEquals(baseline.HeatTransfer,losses)||baseline.AnnexA.AdditionalTransmissionHeatTransfer.AnnualSum!=0) throw new InvalidOperationException("REF6L no association changed baseline");
        var probes=new List<object>();
        foreach(var (f,r) in new[]{(40d,30d),(55d,45d)})
        {
            var d=Def(f,r);var result=H5056AnnexASurfaceHeatingCoupling.Apply(losses,transmission,climate,new[]{d});
            if(!result.AnnexA.SourceInputsClosed||result.AnnexA.Elements.Count!=1)throw new InvalidOperationException("REF6L explicit association not resolved");
            var factor=1+(.5*(f+r)-z.HeatingSetpointCelsius)/(z.HeatingSetpointCelsius-climate.NormalOutdoorTemperatureCelsius);
            var deltas=new double[12];var errors=new double[12];var a1errors=new double[12];
            for(int m=0;m<12;m++)
            {
                var dt=z.HeatingSetpointCelsius-z.OutdoorTemperatureCelsius[m];
                deltas[m]=e.CorrectedConductanceHeatingWattsPerKelvin*(factor-1)*dt*z.MonthDurationHours[m]/1000;
                errors[m]=result.HeatTransfer.TotalHeatTransferHeating[m]-losses.TotalHeatTransferHeating[m]-deltas[m];
                a1errors[m]=Math.Abs(dt)<1e-12?0:H5056AnnexASurfaceHeatingCoupling.EqA1CorrectionFactor(z.HeatingSetpointCelsius,z.OutdoorTemperatureCelsius[m],f,r,climate.NormalOutdoorTemperatureCelsius)-factor;
                if(Math.Abs(errors[m])>1e-8||Math.Abs(a1errors[m])>1e-10||Math.Abs(result.AnnexA.AdditionalTransmissionHeatTransfer[m]-deltas[m])>1e-8||result.HeatTransfer.VentilationHeatTransferHeating[m]!=losses.VentilationHeatTransferHeating[m]||result.HeatTransfer.TotalHeatTransferCooling[m]!=losses.TotalHeatTransferCooling[m])throw new InvalidOperationException("REF6L Annex A thermal ownership error");
            }
            var duplicate=H5056AnnexASurfaceHeatingCoupling.Apply(losses,transmission,climate,new[]{d,d});
            if(duplicate.AnnexA.SourceInputsClosed||!duplicate.Diagnostics.Any(x=>x.Code=="EAW-H5056-ANNEXA-005")||duplicate.AnnexA.Elements.Count!=1)throw new InvalidOperationException("REF6L duplicate association not rejected");
            probes.Add(new {flow=f,returnTemperature=r,factor,deltaKWh=deltas,errors,a1errors,duplicateRejected=true});
        }
        var bad=Def(40,30) with {SurfaceHeatingEnvelopeAssociations=new[]{a with{BoundaryElementIds=new[]{"REF6L_NONEXISTENT"}}}};
        var invalid=H5056AnnexASurfaceHeatingCoupling.Apply(losses,transmission,climate,new[]{bad});
        if(invalid.AnnexA.SourceInputsClosed||!invalid.Diagnostics.Any(x=>x.Code=="EAW-H5056-ANNEXA-006"))throw new InvalidOperationException("REF6L unknown element accepted");
        return new {synthetic=true,posting=false,element=e.ElementId.Value,zone=z.ZoneId.Value,conductanceWPerK=e.CorrectedConductanceHeatingWattsPerKelvin,probes,noAssociationUnchanged=true,missingElementRejected=true, scenarioOwnership=Ref6mAnnexAOwnershipAudit.Probe(losses,transmission,climate)};
    }
}
