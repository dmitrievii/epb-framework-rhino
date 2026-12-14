using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso52022;

public static class Iso52022Part3Calculator
{
    public static Iso52022DetailedResult CalculateDetailed(
        Iso52022SystemDefinition system,
        EpbSolarProtectionPosition position,
        Iso52022BoundaryConditions? boundaryConditions=null,
        double residualToleranceWattsPerSquareMetre=1e-6,
        int maxIterations=80)
    {
        ArgumentNullException.ThrowIfNull(system); system.ValidateDetailed(); var bc=boundaryConditions ?? Iso52022BoundaryConditions.Reference;bc.Validate();
        if(!(residualToleranceWattsPerSquareMetre>0)||!double.IsFinite(residualToleranceWattsPerSquareMetre))throw new ArgumentOutOfRangeException(nameof(residualToleranceWattsPerSquareMetre));if(maxIterations<=0)throw new ArgumentOutOfRangeException(nameof(maxIterations));
        foreach(var g in system.GapsOutsideToInside) if(g.Ventilation!=Iso52022GapVentilationKind.Unventilated && !g.GasName.Equals("air",StringComparison.OrdinalIgnoreCase)) throw new Iso52022ApplicabilityException("ISO 52022-3 ventilated spaces are modelled as air spaces; non-air gas is not accepted for the ventilated-gap route.");
        var solar=Iso52022Optics.Eq1To4Solve(system.LayersOutsideToInside,Iso52022OpticalBand.Solar);var visible=Iso52022Optics.Eq1To4Solve(system.LayersOutsideToInside,Iso52022OpticalBand.Visible);
        var off=SolveThermal(system,solar.LayerAbsorptances,bc,0.0,null,residualToleranceWattsPerSquareMetre,maxIterations);
        var on=SolveThermal(system,solar.LayerAbsorptances,bc,bc.SolarIrradianceWattsPerSquareMetre,off.LayerTemperaturesKelvin.ToArray(),residualToleranceWattsPerSquareMetre,maxIterations);
        var es=bc.SolarIrradianceWattsPerSquareMetre;if(!(es>0))throw new Iso52022ApplicabilityException("Detailed result factors require positive solar irradiance so that solar-on minus solar-off factors can be formed.");
        var gth=(on.InwardThermalRadiationWattsPerSquareMetre-off.InwardThermalRadiationWattsPerSquareMetre)/es;
        var gc=(on.InwardConvectionWattsPerSquareMetre-off.InwardConvectionWattsPerSquareMetre)/es;
        var gv=(on.InwardVentilationWattsPerSquareMetre-off.InwardVentilationWattsPerSquareMetre)/es;
        var gtot=solar.SystemTransmittance+gth+gc+gv;
        var diagnostics=new List<string>
        {
            "Full ISO 52022-3 stationary 1D coupled optical/thermal calculation: layer optics, long-wave radiation, closed/ventilated gaps and nonlinear layer energy balance are solved from raw inputs.",
            "Layer and gap order is outside -> inside. Solid-layer thermal resistance is neglected as specified by the ISO 52022-3 physical model.",
            "Closed-gap gas conductance uses the ISO 52022-3 Eq. (9) dependency with Annex-F gas properties and the EN 673 / ISO 10292 vertical-gap Nusselt relation required by the referenced dependency.",
            "Natural ventilated-gap velocity is solved from Annex E stack effect; wind-pressure-driven convection is deliberately excluded by Annex E.",
            $"{Iso52022Standard.SourceIssueInwardFluxSign}: Formula (13) is retained literally as h_c,i*(T_i-T_n), while its national footnote says heat flow 'to indoor air' and Table 4 / Annex-H positive inward factors require the opposite sign for downstream inward delivery. Both the literal Formula (13) flux and the physically inward flux are preserved; no formula text is silently overwritten.",
            "The same sign ownership is applied to Formula (21): layer-absorbed convective terms are retained literally, while heat delivered by that airflow to an interior connected space is their negative for the positive-inward result factor.",
            "Control schedules and fixed geometric shading are outside ISO 52022 component-state calculation and remain separate owners."
        };
        var perf=new EpbSolarDaylightPerformance(Iso52022Standard.Part3StandardId,EpbSolarDaylightMethodKind.Iso52022Part3Detailed,position,gtot,solar.SystemTransmittance,visible.SystemTransmittance,gth,gc,gv,EpbSolarDaylightUseEligibility.ComponentProperty,Iso52022Standard.Part3Source("Clauses 6.4.3-6.4.6; Annexes E/F","Formulae (1)-(22)"),diagnostics);
        perf.Validate();return new(perf,solar,visible,on,off,bc);
    }

    private sealed record Eval(double[] Residual,ThermalRadiationSolution Radiation,double[] Convection,double InwardVentilation,List<double> Velocities);
    private static Iso52022ThermalState SolveThermal(Iso52022SystemDefinition system,IReadOnlyList<double> alpha,Iso52022BoundaryConditions bc,double es,double[]? initial,double tol,int maxIterations)
    {
        int n=system.LayersOutsideToInside.Count;var T=initial is not null?(double[])initial.Clone():Enumerable.Range(1,n).Select(i=>bc.ExteriorAirTemperatureKelvin+(bc.InteriorAirTemperatureKelvin-bc.ExteriorAirTemperatureKelvin)*i/(n+1.0)).ToArray();
        Eval Evaluate(double[] x)
        {
            var rad=Iso52022ThermalPhysics.Eq5To8Radiation(system.LayersOutsideToInside,x,bc.ExteriorRadiantTemperatureKelvin,bc.InteriorRadiantTemperatureKelvin);var qc=new double[n];qc[0]+=bc.ExteriorConvectiveCoefficientWattsPerSquareMetreKelvin*(bc.ExteriorAirTemperatureKelvin-x[0]);qc[n-1]+=bc.InteriorConvectiveCoefficientWattsPerSquareMetreKelvin*(bc.InteriorAirTemperatureKelvin-x[n-1]);double qvIn=0;var velocities=new List<double>();
            for(int j=0;j<system.GapsOutsideToInside.Count;j++)
            {
                var gap=system.GapsOutsideToInside[j];
                if(gap.Ventilation==Iso52022GapVentilationKind.Unventilated)
                {
                    var h=Iso52022Part3Equations.ClosedGapConductance(x[j],x[j+1],gap.WidthMetres,gap.GasName);qc[j]+=h*(x[j+1]-x[j]);qc[j+1]+=h*(x[j]-x[j+1]);
                }
                else
                {
                    var toInterior=gap.Ventilation is Iso52022GapVentilationKind.NaturalToInterior or Iso52022GapVentilationKind.MechanicalToInterior;var connected=toInterior?bc.InteriorAirTemperatureKelvin:bc.ExteriorAirTemperatureKelvin;var v=Iso52022ThermalPhysics.VentilatedGap(x[j],x[j+1],gap,connected);qc[j]+=v.QaOuterLayer;qc[j+1]+=v.QaInnerLayer;velocities.Add(v.Velocity);if(toInterior)qvIn+=v.PhysicalHeatToConnectedSpace;
                }
            }
            var r=new double[n];for(int i=0;i<n;i++)r[i]=Iso52022Part3Equations.Eq22Residual(alpha[i],es,rad.Absorbed[i],qc[i]);return new(r,rad,qc,qvIn,velocities);
        }
        int iterations=0;double maxRes=double.PositiveInfinity;
        for(;iterations<maxIterations;iterations++)
        {
            var e=Evaluate(T);maxRes=e.Residual.Max(v=>Math.Abs(v));if(maxRes<=tol)break;var J=new double[n,n];const double step=1e-3;
            for(int k=0;k<n;k++){var tp=(double[])T.Clone();tp[k]+=step;var rp=Evaluate(tp).Residual;for(int i=0;i<n;i++)J[i,k]=(rp[i]-e.Residual[i])/step;}
            var rhs=e.Residual.Select(v=>-v).ToArray();var dx=Linear.Solve(J,rhs);double lambda=1;bool accepted=false;
            while(lambda>=1.0/65536){var candidate=new double[n];for(int i=0;i<n;i++)candidate[i]=T[i]+lambda*dx[i];if(candidate.All(v=>v>100&&v<1000)){var nr=Evaluate(candidate).Residual.Max(v=>Math.Abs(v));if(nr<maxRes){T=candidate;accepted=true;break;}}lambda*=.5;}
            if(!accepted) throw new Iso52022ConvergenceException($"ISO 52022-3 nonlinear temperature solve failed to reduce residual at iteration {iterations}; residual={maxRes:R} W/m2.");
        }
        var final=Evaluate(T);maxRes=final.Residual.Max(v=>Math.Abs(v));if(maxRes>tol)throw new Iso52022ConvergenceException($"ISO 52022-3 nonlinear temperature solve did not converge after {maxIterations} iterations; residual={maxRes:R} W/m2.");
        var literal=Iso52022Part3Equations.Eq13LiteralInteriorFlux(bc.InteriorConvectiveCoefficientWattsPerSquareMetreKelvin,bc.InteriorAirTemperatureKelvin,T[^1]);var inward=-literal;
        return new(T,final.Radiation.InwardFlux,literal,inward,final.InwardVentilation,iterations,maxRes,final.Velocities);
    }
}
