namespace IVANCALC.Epb.Iso13790;

public sealed record Iso13790FiveR1CNetwork(
    double FloorAreaM2,
    double TotalInternalAreaM2,
    double EffectiveMassAreaM2,
    double InternalHeatCapacityJPerK,
    double WindowTransmissionCoefficientWPerK,
    double OpaqueTransmissionCoefficientWPerK,
    double VentilationCoefficientWPerK,
    double InternalSurfaceAirCoefficientWPerK,
    double MassSurfaceCoefficientWPerK,
    double MassExternalCoefficientWPerK)
{
    public void Validate(){Pos(FloorAreaM2);Pos(TotalInternalAreaM2);Pos(EffectiveMassAreaM2);Pos(InternalHeatCapacityJPerK);NonNeg(WindowTransmissionCoefficientWPerK);Pos(OpaqueTransmissionCoefficientWPerK);NonNeg(VentilationCoefficientWPerK);Pos(InternalSurfaceAirCoefficientWPerK);Pos(MassSurfaceCoefficientWPerK);Pos(MassExternalCoefficientWPerK);}
    private static void Pos(double x){if(!(x>0)||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));}
    private static void NonNeg(double x){if(x<0||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));}
}

public sealed record Iso13790FiveR1CHourInput(
    int Month,
    double OutdoorTemperatureCelsius,
    double SupplyTemperatureCelsius,
    double InternalGainsWatts,
    double SolarGainsWatts,
    double HeatingSetpointCelsius,
    double CoolingSetpointCelsius,
    double MaximumHeatingPowerWatts,
    double MaximumCoolingPowerWattsNegative)
{
    public void Validate(){if(Month is <1 or >12)throw new ArgumentOutOfRangeException(nameof(Month));foreach(var x in new[]{OutdoorTemperatureCelsius,SupplyTemperatureCelsius,InternalGainsWatts,SolarGainsWatts,HeatingSetpointCelsius,CoolingSetpointCelsius,MaximumHeatingPowerWatts,MaximumCoolingPowerWattsNegative})if(!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));if(CoolingSetpointCelsius<HeatingSetpointCelsius)throw new ArgumentException("Cooling setpoint must be >= heating setpoint.");if(MaximumHeatingPowerWatts<0||MaximumCoolingPowerWattsNegative>0)throw new ArgumentException("Heating max is positive and cooling max is negative.");}
}

public sealed record Iso13790FiveR1CNodeResult(double MassEndC,double MassAverageC,double SurfaceC,double AirC,double OperativeC,double AppliedLoadW);
public sealed record Iso13790FiveR1CHourResult(int Month,double AppliedLoadW,double UnrestrictedLoadW,double AirC,double OperativeC,double SurfaceC,double MassEndC,double MassAverageC,string Mode,bool LimitedByAvailablePower);
public sealed record Iso13790FiveR1CSimulationResult(IReadOnlyList<Iso13790FiveR1CHourResult> Hours,double HeatingKWh,double CoolingKWh,IReadOnlyList<double> MonthlyHeatingKWh,IReadOnlyList<double> MonthlyCoolingKWh);

/// <summary>ISO 13790:2008 Annex C simple-hourly 5R1C method. Retained only as a superseded/research compatibility engine.</summary>
public static class Iso13790FiveR1C
{
    public static double Eq63MassExternalCoefficient(double opaqueTransmissionWPerK,double massSurfaceWPerK){var hop=Pos(opaqueTransmissionWPerK);var hms=Pos(massSurfaceWPerK);var d=1/hop-1/hms;if(!(d>0))throw new ArgumentOutOfRangeException(nameof(opaqueTransmissionWPerK));return 1/d;}
    public static double Eq64MassSurfaceCoefficient(double hMsWm2K,double massAreaM2)=>Pos(hMsWm2K)*Pos(massAreaM2);
    public static double Eq65EffectiveMassArea(double cmJPerK,IReadOnlyList<double> kappa,IReadOnlyList<double> area){Same(kappa,area);var den=0d;for(var i=0;i<kappa.Count;i++)den+=Pos(area[i])*Math.Pow(Pos(kappa[i]),2);return Math.Pow(Pos(cmJPerK),2)/den;}
    public static double Eq66InternalHeatCapacity(IReadOnlyList<double> kappa,IReadOnlyList<double> area){Same(kappa,area);var s=0d;for(var i=0;i<kappa.Count;i++)s+=Pos(kappa[i])*Pos(area[i]);return s;}
    public static double EqC1PhiIa(double phiIntW)=>.5*Finite(phiIntW);
    public static double EqC2PhiM(double phiIntW,double phiSolW,double am,double at)=>Pos(am)/Pos(at)*(.5*Finite(phiIntW)+Finite(phiSolW));
    public static double EqC3PhiSt(double phiIntW,double phiSolW,double am,double at,double hTrW,double hMsWm2K=9.1){var f=1-Pos(am)/Pos(at)-NonNeg(hTrW)/(Pos(hMsWm2K)*Pos(at));return f*(.5*Finite(phiIntW)+Finite(phiSolW));}
    public static double EqC6HTr1(double hVe,double hIs){hVe=NonNeg(hVe);hIs=Pos(hIs);return hVe==0?0:1/(1/hVe+1/hIs);}
    public static double EqC7HTr2(double hTr1,double hTrW)=>NonNeg(hTr1)+NonNeg(hTrW);
    public static double EqC8HTr3(double hTr2,double hMs)
    {
        hTr2=NonNeg(hTr2);hMs=Pos(hMs);
        // Exact continuous limit of Eq. C.8 for a zone with neither transparent transmission nor ventilation.
        // 1/(1/Htr2+1/Hms) -> 0 as Htr2 -> 0+. This is not a fabricated conductance.
        return hTr2==0d?0d:1/(1/hTr2+1/hMs);
    }
    public static double EqC5PhiMtot(double phiM,double phiSt,double phiIa,double phiHc,double thetaE,double thetaSup,double hEm,double hW,double hVe,double h1,double h2,double h3)
    {
        hEm=Pos(hEm);hW=NonNeg(hW);hVe=NonNeg(hVe);h1=NonNeg(h1);h2=NonNeg(h2);h3=NonNeg(h3);
        var vc=hVe==0?Finite(phiIa)+Finite(phiHc):h1*((Finite(phiIa)+Finite(phiHc))/hVe+Finite(thetaSup));
        // In Eq. C.5 Htr3/Htr2 = Hms/(Htr2+Hms). Evaluate that equivalent finite ratio
        // directly so the valid Htr2=0 boundary case remains well-defined (ratio -> 1).
        var h3OverH2=h2==0d?1d:h3/h2;
        return Finite(phiM)+hEm*Finite(thetaE)+h3OverH2*(Finite(phiSt)+hW*Finite(thetaE)+vc);
    }
    public static double EqC4ThetaMassEnd(double thetaPrev,double cm,double h3,double hEm,double phiMtot){var c=Pos(cm)/3600;var hs=NonNeg(h3)+Pos(hEm);return (Finite(thetaPrev)*(c-.5*hs)+Finite(phiMtot))/(c+.5*hs);}
    public static double EqC9ThetaMassAverage(double thetaEnd,double thetaPrev)=>.5*(Finite(thetaEnd)+Finite(thetaPrev));
    public static double EqC10ThetaSurface(double thetaMassAverage,double phiSt,double phiIa,double phiHc,double thetaE,double thetaSup,double hMs,double hW,double hVe,double h1)
    {hMs=Pos(hMs);hW=NonNeg(hW);hVe=NonNeg(hVe);h1=NonNeg(h1);var vc=hVe==0?Finite(phiIa)+Finite(phiHc):h1*(Finite(thetaSup)+(Finite(phiIa)+Finite(phiHc))/hVe);return (hMs*Finite(thetaMassAverage)+Finite(phiSt)+hW*Finite(thetaE)+vc)/(hMs+hW+h1);}
    public static double EqC11ThetaAir(double thetaSurface,double thetaSup,double phiIa,double phiHc,double hIs,double hVe)=> (Pos(hIs)*Finite(thetaSurface)+NonNeg(hVe)*Finite(thetaSup)+Finite(phiIa)+Finite(phiHc))/(hIs+hVe);
    public static double EqC12ThetaOperative(double thetaAir,double thetaSurface)=>.3*Finite(thetaAir)+.7*Finite(thetaSurface);
    public static double EqC13UnrestrictedLoad(double phi10,double thetaSet,double theta0,double theta10){var d=Finite(theta10)-Finite(theta0);if(Math.Abs(d)<1e-12)throw new InvalidOperationException("Eq.C13 interpolation denominator is zero.");return Finite(phi10)*(Finite(thetaSet)-theta0)/d;}

    public static Iso13790FiveR1CNodeResult CalculateForPower(Iso13790FiveR1CNetwork network,Iso13790FiveR1CHourInput hour,double previousMassC,double loadW)
    {
        network.Validate();hour.Validate();var ia=EqC1PhiIa(hour.InternalGainsWatts);var pm=EqC2PhiM(hour.InternalGainsWatts,hour.SolarGainsWatts,network.EffectiveMassAreaM2,network.TotalInternalAreaM2);var pst=EqC3PhiSt(hour.InternalGainsWatts,hour.SolarGainsWatts,network.EffectiveMassAreaM2,network.TotalInternalAreaM2,network.WindowTransmissionCoefficientWPerK);
        var h1=EqC6HTr1(network.VentilationCoefficientWPerK,network.InternalSurfaceAirCoefficientWPerK);var h2=EqC7HTr2(h1,network.WindowTransmissionCoefficientWPerK);var h3=EqC8HTr3(h2,network.MassSurfaceCoefficientWPerK);
        var pmt=EqC5PhiMtot(pm,pst,ia,loadW,hour.OutdoorTemperatureCelsius,hour.SupplyTemperatureCelsius,network.MassExternalCoefficientWPerK,network.WindowTransmissionCoefficientWPerK,network.VentilationCoefficientWPerK,h1,h2,h3);
        var mt=EqC4ThetaMassEnd(previousMassC,network.InternalHeatCapacityJPerK,h3,network.MassExternalCoefficientWPerK,pmt);var ma=EqC9ThetaMassAverage(mt,previousMassC);
        var ts=EqC10ThetaSurface(ma,pst,ia,loadW,hour.OutdoorTemperatureCelsius,hour.SupplyTemperatureCelsius,network.MassSurfaceCoefficientWPerK,network.WindowTransmissionCoefficientWPerK,network.VentilationCoefficientWPerK,h1);
        var ta=EqC11ThetaAir(ts,hour.SupplyTemperatureCelsius,ia,loadW,network.InternalSurfaceAirCoefficientWPerK,network.VentilationCoefficientWPerK);var op=EqC12ThetaOperative(ta,ts);
        return new(mt,ma,ts,ta,op,loadW);
    }

    public static Iso13790FiveR1CHourResult CalculateActualLoadOneHour(Iso13790FiveR1CNetwork network,Iso13790FiveR1CHourInput hour,double previousMassC,bool operativeControl=false)
    {
        var free=CalculateForPower(network,hour,previousMassC,0);var theta0=operativeControl?free.OperativeC:free.AirC;
        if(theta0>=hour.HeatingSetpointCelsius&&theta0<=hour.CoolingSetpointCelsius)return new(hour.Month,0,0,free.AirC,free.OperativeC,free.SurfaceC,free.MassEndC,free.MassAverageC,"free_floating",false);
        var heating=theta0<hour.HeatingSetpointCelsius;var set=heating?hour.HeatingSetpointCelsius:hour.CoolingSetpointCelsius;var phi10=10*network.FloorAreaM2;var trial=CalculateForPower(network,hour,previousMassC,phi10);var theta10=operativeControl?trial.OperativeC:trial.AirC;var unrestricted=EqC13UnrestrictedLoad(phi10,set,theta0,theta10);
        var final=Math.Clamp(unrestricted,hour.MaximumCoolingPowerWattsNegative,hour.MaximumHeatingPowerWatts);var limited=Math.Abs(final-unrestricted)>1e-9;var result=CalculateForPower(network,hour,previousMassC,final);
        return new(hour.Month,final,unrestricted,result.AirC,result.OperativeC,result.SurfaceC,result.MassEndC,result.MassAverageC,heating?"heating":"cooling",limited);
    }

    public static Iso13790FiveR1CSimulationResult Simulate(Iso13790FiveR1CNetwork network,IReadOnlyList<Iso13790FiveR1CHourInput> hours,double initialMassC,bool operativeControl=false)
    {
        if(hours.Count==0)throw new ArgumentException("At least one hour required.");var results=new List<Iso13790FiveR1CHourResult>(hours.Count);var mass=Finite(initialMassC);var mh=new double[12];var mc=new double[12];double h=0,c=0;
        foreach(var row in hours){var r=CalculateActualLoadOneHour(network,row,mass,operativeControl);results.Add(r);mass=r.MassEndC;if(r.AppliedLoadW>0){var e=r.AppliedLoadW/1000;h+=e;mh[r.Month-1]+=e;}else if(r.AppliedLoadW<0){var e=-r.AppliedLoadW/1000;c+=e;mc[r.Month-1]+=e;}}
        return new(results,h,c,mh,mc);
    }

    private static void Same<T,U>(IReadOnlyList<T> a,IReadOnlyList<U> b){if(a.Count==0||a.Count!=b.Count)throw new ArgumentException("Series lengths must be equal and non-zero.");}
    private static double Finite(double x){if(!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));return x;}
    private static double Pos(double x){if(!(x>0)||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));return x;}
    private static double NonNeg(double x){if(x<0||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));return x;}
}
