using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso52022;

public static class Iso52022Part1Equations
{
    public static double Eq1CorrectedSolarTransmittance45(double tau,double rho){ Iso52022Math.Fraction(tau,nameof(tau)); Iso52022Math.Fraction(rho,nameof(rho)); return .65*tau+.15*rho; }
    public static double Eq2CorrectedSolarReflectance45(double tau,double rho){ Iso52022Math.Fraction(tau,nameof(tau)); Iso52022Math.Fraction(rho,nameof(rho)); return rho*(.75+.70*tau); }
    public static double ExternalConductance(double ug)=>1.0/(1.0/Iso52022Math.Positive(ug,nameof(ug))+1.0/5.0+1.0/10.0);
    public static double InternalConductance(double ug)=>1.0/(1.0/Iso52022Math.Positive(ug,nameof(ug))+1.0/30.0);
    public static double IntegratedConductance(double ug)=>1.0/(1.0/Iso52022Math.Positive(ug,nameof(ug))+1.0/3.0);
    public static double Eq3ExternalGtot(double g,double ug,double tauB,double rhoB)
    {
        FractionInputs(g,tauB,rhoB); var a=1-tauB-rhoB; if(a< -1e-12) throw new ArgumentException("Solar-protection tau + rho exceeds 1."); var G=ExternalConductance(ug); return tauB*g+a*G/10.0+tauB*(1-g)*G/5.0;
    }
    public static double Eq4InternalGtot(double g,double ug,double tauB,double rhoB)
    {
        FractionInputs(g,tauB,rhoB); var a=1-tauB-rhoB; if(a< -1e-12) throw new ArgumentException("Solar-protection tau + rho exceeds 1."); var G=InternalConductance(ug); return g*(1-g*rhoB-a*G/30.0);
    }
    public static double Eq5IntegratedGtot(double g,double ug,double tauB,double rhoB)
    {
        FractionInputs(g,tauB,rhoB); var a=1-tauB-rhoB; if(a< -1e-12) throw new ArgumentException("Solar-protection tau + rho exceeds 1."); var G=IntegratedConductance(ug); return g*tauB+g*(a+(1-g)*rhoB)*G/3.0;
    }
    public static double Eq6ExternalVisible(double tauV,double rhoV,double tauVB,double rhoPrimeVB)=>MultipleReflection(tauV,tauVB,rhoV,rhoPrimeVB);
    public static double Eq7InternalVisible(double tauV,double rhoPrimeV,double tauVB,double rhoVB)=>MultipleReflection(tauV,tauVB,rhoPrimeV,rhoVB);
    public static double Eq8ExternalSolar(double tauE,double rhoE,double tauEB,double rhoPrimeEB)=>MultipleReflection(tauE,tauEB,rhoE,rhoPrimeEB);
    public static double Eq9InternalSolar(double tauE,double rhoPrimeE,double tauEB,double rhoEB)=>MultipleReflection(tauE,tauEB,rhoPrimeE,rhoEB);
    private static double MultipleReflection(double t1,double t2,double r1,double r2){ foreach(var (v,n) in new[]{(t1,nameof(t1)),(t2,nameof(t2)),(r1,nameof(r1)),(r2,nameof(r2))}) Iso52022Math.Fraction(v,n); var d=1-r1*r2; if(d<=0) throw new ArgumentException("Multiple-reflection denominator must be positive."); return t1*t2/d; }
    private static void FractionInputs(double g,double t,double r){ Iso52022Math.Fraction(g,nameof(g)); Iso52022Math.Fraction(t,nameof(t)); Iso52022Math.Fraction(r,nameof(r)); }
}

public static class Iso52022Part1Calculator
{
    /// <summary>Resolve only gTot by the simplified EN ISO 52022-1 formula appropriate to the protection position.
    /// This deliberately allows the between-glazing Formula (5) thermal result without pretending that Part 1 also supplies
    /// the complete visible/solar transmittance triplet delegated to the detailed route for that position.</summary>
    public static double CalculateTotalSolarEnergyTransmittance(EpbGlazingOpticalProperties glazing,EpbSolarProtectionOpticalState protection,bool apply45DegreeBlindCorrection=false)
    {
        ArgumentNullException.ThrowIfNull(glazing); ArgumentNullException.ThrowIfNull(protection); glazing.Validate(); protection.Validate();
        var g=glazing.TotalSolarEnergyTransmittance;
        if(g<.15-1e-12 || g>.85+1e-12) throw new Iso52022ApplicabilityException("ISO 52022-1 requires glazing g in [0.15, 0.85].");
        var ug=glazing.GlazingThermalTransmittanceWattsPerSquareMetreKelvin ?? throw new Iso52022ApplicabilityException("ISO 52022-1 requires glazing Ug from its owning product/dependency source.");
        var tauB=protection.Solar.TransmittanceFront; var rhoB=protection.Solar.ReflectanceFront;
        if(tauB<0 || tauB>.5+1e-12 || rhoB<.1-1e-12 || rhoB>.8+1e-12) throw new Iso52022ApplicabilityException("ISO 52022-1 requires solar-protection tau_e,B in [0,0.5] and rho_e,B in [0.1,0.8]; use ISO 52022-3 outside this range.");
        if(apply45DegreeBlindCorrection){ var t=Iso52022Part1Equations.Eq1CorrectedSolarTransmittance45(tauB,rhoB); var r=Iso52022Part1Equations.Eq2CorrectedSolarReflectance45(tauB,rhoB); tauB=t;rhoB=r; }
        return protection.Position switch
        {
            EpbSolarProtectionPosition.External=>Iso52022Part1Equations.Eq3ExternalGtot(g,ug,tauB,rhoB),
            EpbSolarProtectionPosition.Internal=>Iso52022Part1Equations.Eq4InternalGtot(g,ug,tauB,rhoB),
            EpbSolarProtectionPosition.BetweenGlazing=>Iso52022Part1Equations.Eq5IntegratedGtot(g,ug,tauB,rhoB),
            _=>throw new ArgumentOutOfRangeException(nameof(protection.Position),protection.Position,"Unsupported solar-protection position."),
        };
    }

    public static EpbSolarDaylightPerformance Calculate(EpbGlazingOpticalProperties glazing,EpbSolarProtectionOpticalState protection,bool apply45DegreeBlindCorrection=false)
    {
        ArgumentNullException.ThrowIfNull(glazing); ArgumentNullException.ThrowIfNull(protection); glazing.Validate(); protection.Validate();
        var g=glazing.TotalSolarEnergyTransmittance;
        if(g<.15-1e-12 || g>.85+1e-12) throw new Iso52022ApplicabilityException("ISO 52022-1 requires glazing g in [0.15, 0.85].");
        var ug=glazing.GlazingThermalTransmittanceWattsPerSquareMetreKelvin ?? throw new Iso52022ApplicabilityException("ISO 52022-1 requires glazing Ug from its owning product/dependency source.");
        var tauB=protection.Solar.TransmittanceFront; var rhoB=protection.Solar.ReflectanceFront;
        if(tauB<0 || tauB>.5+1e-12 || rhoB<.1-1e-12 || rhoB>.8+1e-12) throw new Iso52022ApplicabilityException("ISO 52022-1 requires solar-protection tau_e,B in [0,0.5] and rho_e,B in [0.1,0.8]; use ISO 52022-3 outside this range.");
        if(apply45DegreeBlindCorrection){ var t=Iso52022Part1Equations.Eq1CorrectedSolarTransmittance45(tauB,rhoB); var r=Iso52022Part1Equations.Eq2CorrectedSolarReflectance45(tauB,rhoB); tauB=t;rhoB=r; }
        double gtot,tauE,tauV;
        if(protection.Position==EpbSolarProtectionPosition.External)
        {
            gtot=Iso52022Part1Equations.Eq3ExternalGtot(g,ug,tauB,rhoB);
            tauE=Iso52022Part1Equations.Eq8ExternalSolar(glazing.Solar.TransmittanceFront,glazing.Solar.ReflectanceFront,tauB,protection.Solar.ReflectanceBack);
            tauV=Iso52022Part1Equations.Eq6ExternalVisible(glazing.Visible.TransmittanceFront,glazing.Visible.ReflectanceFront,protection.Visible.TransmittanceFront,protection.Visible.ReflectanceBack);
        }
        else if(protection.Position==EpbSolarProtectionPosition.Internal)
        {
            gtot=Iso52022Part1Equations.Eq4InternalGtot(g,ug,tauB,rhoB);
            tauE=Iso52022Part1Equations.Eq9InternalSolar(glazing.Solar.TransmittanceFront,glazing.Solar.ReflectanceBack,tauB,protection.Solar.ReflectanceFront);
            tauV=Iso52022Part1Equations.Eq7InternalVisible(glazing.Visible.TransmittanceFront,glazing.Visible.ReflectanceBack,protection.Visible.TransmittanceFront,protection.Visible.ReflectanceFront);
        }
        else
        {
            gtot=Iso52022Part1Equations.Eq5IntegratedGtot(g,ug,tauB,rhoB);
            throw new Iso52022ApplicabilityException($"ISO 52022-1 Formula (5) provides gTot for between-glazing protection, but tau_e,tot and tau_v,tot for this position are delegated to ISO 52022-3. Use the detailed route for the complete M2-8 output triplet. Computed gTot candidate={gtot:R}.");
        }
        var diagnostics=new List<string>{
            "ISO 52022-1 is a stationary normal-incidence simplified component-property method.",
            "The simplified gTot is explicitly restricted to the standard's approximate cooling-load use; it is not promoted to a generic heating solar-gain or thermal-comfort factor.",
            protection.Position==EpbSolarProtectionPosition.Internal ? "Part 1 internal-device air space is treated as ventilated to the interior by the simplified model." : "Part 1 external-device air space is treated as unventilated by the simplified model.",
            "Control/schedule logic and fixed geometric shading are outside this physical-state calculation."
        };
        var result=new EpbSolarDaylightPerformance(Iso52022Standard.Part1StandardId,EpbSolarDaylightMethodKind.Iso52022Part1Simplified,protection.Position,gtot,tauE,tauV,null,null,null,EpbSolarDaylightUseEligibility.SimplifiedCoolingLoadApproximationOnly,Iso52022Standard.Part1Source("Clause 6.4","Formulae (1)-(9)"),diagnostics);
        result.Validate(); return result;
    }
}
