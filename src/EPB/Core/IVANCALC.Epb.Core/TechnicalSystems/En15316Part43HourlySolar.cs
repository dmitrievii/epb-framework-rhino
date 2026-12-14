using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>EN 15316-4-3:2017 Method 3, Clauses 6.1.3.4.1–4.3, Table 14.
/// Four coupled passes; EN 15316-5 storage physics is injected, never approximated.</summary>
public static class En15316Part43HourlySolar
{
    public sealed record Input(
        En15316Part43FrozenContract Contract,
        string LoopLocation,double HeatedRoomTemperatureC,double OutsideAirTemperatureC,
        double PlaneIrradianceWm2,double ModuleAreaM2,double ModuleCount,
        double PeakCollectorEfficiency,double IncidenceModifier,double FirstOrderLossWm2K,
        double SecondOrderLossWm2K2,double CollectorMassFlowKgS,double WaterSpecificHeatJKgK,
        double PumpPowerW,double ControllerPowerW,double LoopHeatLossWK,
        double PreviousLoopInletC,double PreviousHourAcceptedHeatKWh,double SpaceHeatingDemandKWh);
    public sealed record StorageRequest(double RequestedHeatKWh,int IterationNumber,bool IsFinal);
    public sealed record StorageResponse(double BottomTemperatureC,double LoopInletTemperatureC,double AcceptedHeatKWh);
    public sealed record Pass(
        int IterationNumber,bool IsFinal,double RequestedHeatKWh,double AbsorberHeatKWh,
        double CollectorOutputKWh,double LoopOutputKWh,double LoopLossKWh,
        double CollectorEfficiency,double AverageCollectorTemperatureC,
        double NextAverageCollectorTemperatureC,double BottomTemperatureC,double LoopInletTemperatureC,
        double AcceptedStorageHeatKWh,bool ThresholdApplied,bool FinalRequestCapped,bool ZeroOutputInletOverride);
    public sealed record Result(string DeviceId,IReadOnlyList<Pass> Iterations,
        double FinalLoopOutputRequestKWh,double FinalAbsorberHeatKWh,
        double FinalCollectorOutputKWh,double FinalLoopHeatOutputKWh,
        double FinalLoopLossKWh,double RecoverableLossKWh,double AuxiliaryElectricityKWh,
        double FinalStorageAcceptedKWh,double FinalStorageBottomTemperatureC,double FinalLoopInletTemperatureC,
        string PostingBoundary);

    private static double Value(double x,string name)
    {
        if (!double.IsFinite(x))throw new ArgumentOutOfRangeException(name,"Finite value required");
        return x;
    }
    private static double NonNeg(double x,string name)
    {
        Value(x,name);if(x<0)throw new ArgumentOutOfRangeException(name,"Nonnegative value required");return x;
    }
    private static double Pos(double x,string name)
    {
        Value(x,name);if(x<=0)throw new ArgumentOutOfRangeException(name,"Positive value required");return x;
    }
    public static Result Calculate(Input i,Func<StorageRequest,StorageResponse> storage)
    {
        ArgumentNullException.ThrowIfNull(i);
        ArgumentNullException.ThrowIfNull(storage);
        En15316Part43FrozenContractValidator.Validate(i.Contract);
        if(i.Contract.Selection.Method!=En15316Part43Method.SolarThermalHourlyCollectorStorage ||
            i.Contract.Selection.SourceKind!=En15316Part43SourceKind.SolarThermal)
            throw new InvalidOperationException("EN43-6C2-M3-CONTRACT: frozen Method 3 solar source required");
        var area=Pos(i.ModuleAreaM2,nameof(i.ModuleAreaM2))*Pos(i.ModuleCount,nameof(i.ModuleCount));
        if(Math.Abs(area-i.Contract.Selection.CollectorOrModuleAreaM2)>1e-8)
            throw new InvalidOperationException("EN43-6C2-M3-AREA: module area/count diverged from frozen geometry");
        NonNeg(i.PlaneIrradianceWm2,nameof(i.PlaneIrradianceWm2));
        NonNeg(i.PreviousHourAcceptedHeatKWh,nameof(i.PreviousHourAcceptedHeatKWh));
        NonNeg(i.PumpPowerW,nameof(i.PumpPowerW));NonNeg(i.ControllerPowerW,nameof(i.ControllerPowerW));
        Pos(i.CollectorMassFlowKgS,nameof(i.CollectorMassFlowKgS));Pos(i.WaterSpecificHeatJKgK,nameof(i.WaterSpecificHeatJKgK));
        var ambient=i.LoopLocation switch
        {
            "HS"=>i.HeatedRoomTemperatureC,
            "NHS"=>(i.HeatedRoomTemperatureC+i.OutsideAirTemperatureC)/2,
            "OUT"=>i.OutsideAirTemperatureC,
            _=>throw new ArgumentException("Loop location must be HS, NHS or OUT")
        }; // (49)
        var average=i.PreviousLoopInletC+0.4*i.PlaneIrradianceWm2*area/
            (2*i.CollectorMassFlowKgS*i.WaterSpecificHeatJKgK); // (51)
        var passes=new List<Pass>(4);
        // Physical reconciliation of the ambiguous final-call instruction in
        // EN 15316-4-3:2017 6.1.3.4.2. The limiting quantity is the accepted
        // heat of the preceding storage feedback IN THE SAME HOUR (pass 2),
        // never the prior calendar hour (which produces a night-to-day latch).
        double precedingIterationAcceptedKWh=0;
        const double tci=1.0; // source Table 17 fixes 1h
        for(var n=0;n<4;n++)
        {
            double efficiency,absorber,collector,loopLoss,loopOutput;
            var threshold=i.PumpPowerW*tci*3.0/1000.0;
            bool suppressed;
            // G=0: evaluate the zero-output limit of the minimum-output gate
            // rather than forming (Tcol-Text)/0 in Eq.(53). No generated solar heat.
            if(i.PlaneIrradianceWm2==0)
            {
                efficiency=0;absorber=0;collector=0;loopLoss=0;loopOutput=0;suppressed=true;
            }
            else
            {
                var reduced=(average-i.OutsideAirTemperatureC)/i.PlaneIrradianceWm2; // (53)
                efficiency=i.PeakCollectorEfficiency*i.IncidenceModifier-i.FirstOrderLossWm2K*reduced-
                    i.SecondOrderLossWm2K2*reduced*reduced*i.PlaneIrradianceWm2; // (52)
                absorber=i.PeakCollectorEfficiency*i.PlaneIrradianceWm2*area*tci/1000; // (54)
                collector=efficiency*i.PlaneIrradianceWm2*area*tci/1000; // (55)
                loopLoss=i.LoopHeatLossWK*(average-ambient)*tci/1000; // (56)
                loopOutput=collector-loopLoss; // (57)
                suppressed=loopOutput<threshold;
                if(suppressed){absorber=0;collector=0;loopLoss=0;loopOutput=0;}
            }
            var final=n==3;
            var capped=final && loopOutput>precedingIterationAcceptedKWh;
            var requested=capped?precedingIterationAcceptedKWh:loopOutput;
            var feedback=storage(new StorageRequest(requested,n,final));
            if(feedback is null)throw new InvalidOperationException("EN43-6C2-M3-STORAGE: missing feedback");
            Value(feedback.BottomTemperatureC,nameof(feedback.BottomTemperatureC));
            Value(feedback.LoopInletTemperatureC,nameof(feedback.LoopInletTemperatureC));
            NonNeg(feedback.AcceptedHeatKWh,nameof(feedback.AcceptedHeatKWh));
            if(feedback.AcceptedHeatKWh>requested+1e-9)
                throw new InvalidOperationException("EN43-6C2-M3-CLOSURE: storage accepted more heat than requested");
            precedingIterationAcceptedKWh=feedback.AcceptedHeatKWh;
            var zero=loopOutput==0;
            var inlet=zero?feedback.BottomTemperatureC:feedback.LoopInletTemperatureC;
            var oldAverage = average;
            average = (i.PreviousLoopInletC+inlet)/2 +
                loopOutput*1000/(2*i.CollectorMassFlowKgS*i.WaterSpecificHeatJKgK); // (58), dimensionally normalized to 1h
            passes.Add(new Pass(n,final,requested,absorber,collector,loopOutput,loopLoss,
                efficiency,oldAverage,
                average,feedback.BottomTemperatureC,inlet,feedback.AcceptedHeatKWh,suppressed,capped,zero));
        }
        var last=passes[^1];
        var aux=(last.LoopOutputKWh==0?i.ControllerPowerW+i.PumpPowerW:i.ControllerPowerW)*tci/1000; // (59),(60)
        var recover=i.SpaceHeatingDemandKWh==0?0:last.LoopLossKWh; // (61)
        return new Result(i.Contract.Selection.DeviceId,passes.AsReadOnly(),last.RequestedHeatKWh,last.AbsorberHeatKWh,
            last.CollectorOutputKWh,last.LoopOutputKWh,last.LoopLossKWh,recover,aux,last.AcceptedStorageHeatKWh,
            last.BottomTemperatureC,last.LoopInletTemperatureC,"NO_H5056_H5050_POSTING_PENDING_EXCLUSIVE_OWNER");
    }
}
