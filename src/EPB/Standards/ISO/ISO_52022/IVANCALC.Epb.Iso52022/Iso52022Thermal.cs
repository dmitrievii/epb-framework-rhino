namespace IVANCALC.Epb.Iso52022;

public sealed record Iso52022GasProperties(double DensityKgPerM3,double DynamicViscosityPaS,double ThermalConductivityWPerMK,double SpecificHeatJPerKgK);
internal sealed record ThermalRadiationSolution(double[] Forward,double[] Backward,double[] Absorbed,double InwardFlux);
internal sealed record VentGapSolution(double Velocity,double Hc,double Tg,double QaOuterLayer,double QaInnerLayer,double LiteralEq21ToConnectedSpace,double PhysicalHeatToConnectedSpace);

public static class Iso52022GasTables
{
    private sealed record Ref(double Rho,double DRho,double Mu,double DMu,double Lambda,double DLambda,double Cp);
    private static readonly IReadOnlyDictionary<string,Ref> Data=new Dictionary<string,Ref>(StringComparer.OrdinalIgnoreCase)
    {
        ["air"]=new(1.189,-.0044,1.811e-5,5.0e-8,.02576,8.0e-5,1008),
        ["sf6"]=new(6.118,-.0242,1.497e-5,3.8e-8,.01354,7.9e-5,614),
        ["argon"]=new(1.64,-.0060,2.228e-5,6.4e-8,.01734,5.0e-5,519),
        ["krypton"]=new(3.43,-.0130,2.470e-5,7.0e-8,.00926,2.6e-5,245),
        ["xenon"]=new(5.495,-.0209,2.299e-5,7.4e-8,.00546,1.7e-5,161),
    };
    public static IReadOnlyList<string> AvailableGases=>Data.Keys.OrderBy(x=>x).ToArray();
    public static Iso52022GasProperties AnnexF(string gas,double temperatureKelvin)
    {
        Iso52022Math.Positive(temperatureKelvin,nameof(temperatureKelvin)); if(!Data.TryGetValue(gas,out var r)) throw new KeyNotFoundException($"Unsupported ISO 52022-3 Annex F gas '{gas}'.");
        var c=temperatureKelvin-273.15; var dt=c-20;
        var x=new Iso52022GasProperties(r.Rho+r.DRho*dt,r.Mu+r.DMu*dt,r.Lambda+r.DLambda*dt,r.Cp);
        if(x.DensityKgPerM3<=0||x.DynamicViscosityPaS<=0||x.ThermalConductivityWPerMK<=0) throw new InvalidOperationException("Annex F linear gas-property evaluation produced a non-positive property."); return x;
    }
}

public static class Iso52022Part3Equations
{
    public const double Sigma=5.67e-8;
    public static double Eq9GasConductance(double nu,double lambda,double width)=>Iso52022Math.Positive(nu,nameof(nu))*Iso52022Math.Positive(lambda,nameof(lambda))/Iso52022Math.Positive(width,nameof(width));
    public static double Eq11ClosedGapAbsorbed(double hLeft,double tLeft,double tLayer,double hRight,double tRight)=>hLeft*(tLeft-tLayer)+hRight*(tRight-tLayer);
    public static double Eq12ExteriorFlux(double hc,double t1,double te)=>hc*(t1-te);
    public static double Eq13LiteralInteriorFlux(double hc,double ti,double tn)=>hc*(ti-tn);
    public static double PhysicalInwardConvectionFromEq13(double hc,double ti,double tn)=>-Eq13LiteralInteriorFlux(hc,ti,tn);
    public static double Eq14AirTemperature(double z,double tm,double tin,double htp)=>tm-(tm-tin)*Math.Exp(-z/htp);
    public static double Eq15PenetrationHeight(double rho,double cp,double s,double v,double hc)=>rho*cp*s*v/(2*hc);
    public static double Eq16VentilatedHc(double hg,double v)=>2*hg+4*v;
    public static double Eq17OutletTemperature(double H,double tm,double tin,double htp)=>Eq14AirTemperature(H,tm,tin,htp);
    public static double Eq18HeatEquivalentTemperature(double tm,double htp,double H,double tout,double tin)=>tm-htp/H*(tout-tin);
    public static double Eq19AbsorbedOuterLayer(double hc,double tg,double tj)=>hc*(tg-tj);
    public static double Eq20AbsorbedInnerLayer(double hc,double tg,double tj1)=>hc*(tg-tj1);
    public static double Eq21LiteralConnectedSpaceHeat(double qj,double qj1)=>qj+qj1;
    public static double PhysicalHeatDeliveredToConnectedSpaceFromEq21(double qj,double qj1)=>-(qj+qj1);
    public static double Eq22Residual(double alpha,double es,double qthAbs,double qcAbs)=>alpha*es+qthAbs+qcAbs;

    public static double Grashof(double s,double deltaT,Iso52022GasProperties g,double tm)=>9.81*Math.Pow(s,3)*Math.Abs(deltaT)*g.DensityKgPerM3*g.DensityKgPerM3/(tm*g.DynamicViscosityPaS*g.DynamicViscosityPaS);
    public static double Prandtl(Iso52022GasProperties g)=>g.DynamicViscosityPaS*g.SpecificHeatJPerKgK/g.ThermalConductivityWPerMK;
    public static double VerticalNusselt(double gr,double pr)=>Math.Max(1.0,.035*Math.Pow(gr*pr,.38));
    public static double ClosedGapConductance(double ta,double tb,double width,string gas)
    {
        var tm=(ta+tb)/2;var gp=Iso52022GasTables.AnnexF(gas,tm);return Eq9GasConductance(VerticalNusselt(Grashof(width,ta-tb,gp,tm),Prandtl(gp)),gp.ThermalConductivityWPerMK,width);
    }

    public static double E1DrivingPressure(double rho0,double t0,double H,double tgj,double tgk)=>rho0*t0*9.81*H*Math.Abs(tgj-tgk)/(tgj*tgk);
    public static double E2Bernoulli(double rho,double v)=>rho*v*v/2;
    public static double E3HagenPoiseuille(double mu,double H,double v,double s)=>12*mu*H*v/(s*s);
    public static double E4OpeningLoss(double rho,double v,double z1,double z2)=>rho*v*v*(z1+z2)/2;
    public static double E6ConnectedGapVelocity(double vj,double sj,double sk)=>vj*sj/sk;
    public static double E7LossFactor(double areaS,double areaEq)=>Math.Pow(areaS/(.6*areaEq)-1,2);
    public static double EquivalentLowerOpening(double areaS,Iso52022VentilationOpenings o)=>Math.Min(areaS,o.BottomAreaSquareMetres+(o.LeftAreaSquareMetres+o.RightAreaSquareMetres+o.HoleAreaSquareMetres)/4.0);
    public static double EquivalentUpperOpening(double areaS,Iso52022VentilationOpenings o)=>Math.Min(areaS,o.TopAreaSquareMetres+(o.LeftAreaSquareMetres+o.RightAreaSquareMetres+o.HoleAreaSquareMetres)/4.0);
}

internal static class Iso52022ThermalPhysics
{
    public static ThermalRadiationSolution Eq5To8Radiation(IReadOnlyList<Iso52022OpticalLayer> layers,double[] T,double tre,double tri)
    {
        int n=layers.Count,N=2*n;var A=new double[N,N];var b=new double[N];double q0=Iso52022Part3Equations.Sigma*Math.Pow(tre,4), qn=Iso52022Part3Equations.Sigma*Math.Pow(tri,4);
        int F(int j)=>j-1;int B(int boundary)=>n+boundary;int row=0;
        for(int j=1;j<=n;j++)
        {
            var l=layers[j-1];var tau=l.ThermalInfraredTransmittance;var ef=l.FrontThermalEmissivity;var eb=l.BackThermalEmissivity;var rf=1-ef-tau;var rb=1-eb-tau;var em=Iso52022Part3Equations.Sigma*Math.Pow(T[j-1],4);
            A[row,F(j)]=1;double rhs=eb*em;if(j==1)rhs+=tau*q0;else A[row,F(j-1)]-=tau;if(j==n)rhs+=rb*qn;else A[row,B(j)]-=rb;b[row++]=rhs;
            A[row,B(j-1)]=1;rhs=ef*em;if(j==1)rhs+=rf*q0;else A[row,F(j-1)]-=rf;if(j==n)rhs+=tau*qn;else A[row,B(j)]-=tau;b[row++]=rhs;
        }
        var x=Linear.Solve(A,b);var f=new double[n+1];var back=new double[n+1];f[0]=q0;back[n]=qn;for(int j=1;j<=n;j++)f[j]=x[F(j)];for(int j=0;j<n;j++)back[j]=x[B(j)];
        var absorbed=new double[n];for(int j=1;j<=n;j++){var l=layers[j-1];absorbed[j-1]=l.FrontThermalEmissivity*f[j-1]+l.BackThermalEmissivity*back[j]-(l.FrontThermalEmissivity+l.BackThermalEmissivity)*Iso52022Part3Equations.Sigma*Math.Pow(T[j-1],4);}
        return new(f,back,absorbed,f[n]-back[n]);
    }

    public static VentGapSolution VentilatedGap(double ta,double tb,Iso52022GasGap gap,double connectedTemperature)
    {
        var tm=(ta+tb)/2.0;double v=gap.PrescribedMeanVelocityMetresPerSecond ?? .1;
        for(int iter=0;iter<100;iter++)
        {
            var gp=Iso52022GasTables.AnnexF(gap.GasName,tm);var hg=Iso52022Part3Equations.ClosedGapConductance(ta,tb,gap.WidthMetres,gap.GasName);var hc=Iso52022Part3Equations.Eq16VentilatedHc(hg,v);
            var htp=v>1e-12?Iso52022Part3Equations.Eq15PenetrationHeight(gp.DensityKgPerM3,gp.SpecificHeatJPerKgK,gap.WidthMetres,v,hc):1e99;
            var tout=v>1e-12?Iso52022Part3Equations.Eq17OutletTemperature(gap.HeightMetres,tm,connectedTemperature,htp):connectedTemperature;
            var tg=v>1e-12?Iso52022Part3Equations.Eq18HeatEquivalentTemperature(tm,htp,gap.HeightMetres,tout,connectedTemperature):connectedTemperature;
            if(gap.Ventilation is Iso52022GapVentilationKind.NaturalToExterior or Iso52022GapVentilationKind.NaturalToInterior)
            {
                var o=gap.Openings!;var areaS=gap.WidthMetres*gap.ElementWidthMetres;var a1=Iso52022Part3Equations.EquivalentLowerOpening(areaS,o);var a2=Iso52022Part3Equations.EquivalentUpperOpening(areaS,o);if(a1<=0||a2<=0) throw new Iso52022ApplicabilityException("Annex E equivalent opening areas must be positive.");
                var z1=Iso52022Part3Equations.E7LossFactor(areaS,a1);var z2=Iso52022Part3Equations.E7LossFactor(areaS,a2);var rho0=Iso52022GasTables.AnnexF("air",293.0).DensityKgPerM3;var dp=Iso52022Part3Equations.E1DrivingPressure(rho0,293,gap.HeightMetres,tg,connectedTemperature);
                var target=SolveVelocity(dp,gp,gap,z1,z2);if(Math.Abs(target-v)<1e-9){v=target;break;}v=.5*v+.5*target;
            }
            else break;
        }
        var gp2=Iso52022GasTables.AnnexF(gap.GasName,tm);var hg2=Iso52022Part3Equations.ClosedGapConductance(ta,tb,gap.WidthMetres,gap.GasName);var hc2=Iso52022Part3Equations.Eq16VentilatedHc(hg2,v);var htp2=Iso52022Part3Equations.Eq15PenetrationHeight(gp2.DensityKgPerM3,gp2.SpecificHeatJPerKgK,gap.WidthMetres,Math.Max(v,1e-12),hc2);var tout2=Iso52022Part3Equations.Eq17OutletTemperature(gap.HeightMetres,tm,connectedTemperature,htp2);var tg2=Iso52022Part3Equations.Eq18HeatEquivalentTemperature(tm,htp2,gap.HeightMetres,tout2,connectedTemperature);var qa=Iso52022Part3Equations.Eq19AbsorbedOuterLayer(hc2,tg2,ta);var qb=Iso52022Part3Equations.Eq20AbsorbedInnerLayer(hc2,tg2,tb);var lit=Iso52022Part3Equations.Eq21LiteralConnectedSpaceHeat(qa,qb);return new(v,hc2,tg2,qa,qb,lit,-lit);
    }
    private static double SolveVelocity(double driving,Iso52022GasProperties gp,Iso52022GasGap gap,double z1,double z2)
    {
        if(driving<=0)return 0;double Loss(double v)=>Iso52022Part3Equations.E2Bernoulli(gp.DensityKgPerM3,v)+Iso52022Part3Equations.E3HagenPoiseuille(gp.DynamicViscosityPaS,gap.HeightMetres,v,gap.WidthMetres)+Iso52022Part3Equations.E4OpeningLoss(gp.DensityKgPerM3,v,z1,z2);
        double lo=0,hi=.1;while(Loss(hi)<driving){hi*=2;if(hi>1e4)throw new Iso52022ConvergenceException("Could not bracket Annex E stack-effect velocity.");}for(int i=0;i<160;i++){var m=(lo+hi)/2;var l=Loss(m);if(Math.Abs(l-driving)<1e-10)return m;if(l<driving)lo=m;else hi=m;}return (lo+hi)/2;
    }
}
