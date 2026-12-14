using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Iso52022;

public sealed record Iso52022LouvreEquivalentResult(double DirectTransmittance,double DirectOutwardReflectance,double DiffuseTransmittance,double DiffuseOutwardReflectance,double GlobalTransmittance);

public static class Iso52022AnnexD
{
    // Normative Table D.1, reference geometry d/l=1 and slats perpendicular to the sunbeam.
    public static IReadOnlyDictionary<(int i,int j),double> TableD1ViewFactors { get; } = new Dictionary<(int,int),double>
    {
        [(1,1)]=0,[(1,2)]=.307,[(1,3)]=.076,[(1,4)]=.617,
        [(2,1)]=.307,[(2,2)]=0,[(2,3)]=.617,[(2,4)]=.076,
        [(3,1)]=.076,[(3,2)]=.617,[(3,3)]=0,[(3,4)]=.307,
        [(4,1)]=.617,[(4,2)]=.076,[(4,3)]=.307,[(4,4)]=0,
        [(5,1)]=.059,[(5,2)]=.707,[(5,3)]=0,[(5,4)]=.233,
        [(6,1)]=.538,[(6,2)]=.089,[(6,3)]=.373,[(6,4)]=0,
    };
    private static double P(int i,int j)=>TableD1ViewFactors[(i,j)];
    public static double D3Z(double tau,double rho){Iso52022Math.Fraction(tau,nameof(tau));Iso52022Math.Fraction(rho,nameof(rho));return P(3,4)*rho/(1-P(3,4)*tau);}
    public static double D3ZPrime(double tau,double rhoPrime){Iso52022Math.Fraction(tau,nameof(tau));Iso52022Math.Fraction(rhoPrime,nameof(rhoPrime));return P(3,4)*rhoPrime/(1-P(3,4)*tau);}
    private static (double z,double zp,double den) Helpers(double tau,double rho,double rp){if(tau+rho>1+1e-12||tau+rp>1+1e-12)throw new ArgumentException("Louvre material tau+rho exceeds 1.");var z=D3Z(tau,rho);var zp=D3ZPrime(tau,rp);var den=P(3,4)*rho*(1-z*zp);if(den<=0)throw new InvalidOperationException("Annex D interreflection denominator is non-positive.");return(z,zp,den);}
    public static double D1DirectTransmittance(double tau,double rho,double rhoPrime)
    {
        var(z,zp,d)=Helpers(tau,rho,rhoPrime);var numerator=(z*P(5,4)*rhoPrime+P(6,3)*tau)*(P(3,1)*rho+P(4,1)*tau)+(zp*P(6,3)*tau+P(5,4)*rho)*(P(4,1)*rhoPrime+P(3,1)*tau);return P(5,1)*rho+P(6,1)*tau+numerator/d*z;
    }
    public static double D2DirectReflectance(double tau,double rho,double rhoPrime)
    {
        var(z,zp,d)=Helpers(tau,rho,rhoPrime);var numerator=(z*P(5,4)*rhoPrime+P(6,3)*tau)*(P(3,2)*rho+P(4,2)*tau)+(zp*P(6,3)*tau+P(5,4)*rho)*(P(4,2)*rhoPrime+P(3,2)*tau);return P(5,2)*rho+P(6,2)*tau+numerator/d*z;
    }
    public static double D4DiffuseTransmittance(double tau,double rho,double rhoPrime)
    {
        var(z,zp,d)=Helpers(tau,rho,rhoPrime);var numerator=(P(2,3)*rho+P(2,4)*tau)*(P(3,1)+zp*P(4,1))+(P(2,4)*rhoPrime+P(2,3)*tau)*(P(4,1)+z*P(3,1));return P(2,1)+numerator/d*z;
    }
    public static double D5DiffuseReflectance(double tau,double rho,double rhoPrime)
    {
        var(z,zp,d)=Helpers(tau,rho,rhoPrime);var numerator=(P(2,3)*rho+P(2,4)*tau)*(P(3,2)+zp*P(4,2))+(P(2,4)*rhoPrime+P(2,3)*tau)*(P(4,2)+z*P(3,2));return numerator/d*z;
    }
    public static Iso52022LouvreEquivalentResult CalculateReferenceGeometry(double tau,double rho,double? rhoPrime=null)
    {
        var rp=rhoPrime??rho;var td=D1DirectTransmittance(tau,rho,rp);var rd=D2DirectReflectance(tau,rho,rp);var tf=D4DiffuseTransmittance(tau,rho,rp);var rf=D5DiffuseReflectance(tau,rho,rp);return new(td,rd,tf,rf,.85*td+.15*tf);
    }
    public static EpbBidirectionalOpticalProperties ThermalInfraredEquivalent(double tauTh,double emissivityFront,double emissivityBack)
    {
        var rf=1-tauTh-emissivityFront;var rb=1-tauTh-emissivityBack;if(rf<0||rb<0)throw new ArgumentException("Thermal reflectance 1-tau-epsilon must be non-negative.");var t=D4DiffuseTransmittance(tauTh,rf,rb);var r=D5DiffuseReflectance(tauTh,rf,rb);return new(t,t,r,r);
    }
}

public static class Iso52022InformativeAuthoringCatalog
{
    private static EpbSourceReference Tr(string table)=>new("ISO_TR_52022_2","ISO/TR 52022-2:2017",null,null,table,null,EpbSourceEvidenceStatus.Derived,"Informative authoring default; not a normative provision.");
    public static EpbGlazingOpticalProperties TypicalGlazing(string id) => id.Trim().ToUpperInvariant() switch
    {
        "SINGLE_CLEAR"=>Glazing("SINGLE_CLEAR",5.8,.85,.90,.08),
        "DOUBLE_CLEAR_AIR"=>Glazing("DOUBLE_CLEAR_AIR",2.9,.76,.82,.15),
        "DOUBLE_LOW_E_ARGON"=>Glazing("DOUBLE_LOW_E_ARGON",1.2,.59,.80,.13),
        "TRIPLE_LOW_E_ARGON"=>Glazing("TRIPLE_LOW_E_ARGON",.8,.55,.73,.16),
        _=>throw new KeyNotFoundException($"Unknown ISO/TR 52022-2 typical glazing '{id}'.")
    };
    // TR Table E.1 supplies g/Tv/rho_v but not direct-solar tau/rho. For simplified Part-1 direct-solar calculations,
    // direct solar must therefore come from a product/EN410/ISO9050 source. These informative rows deliberately use NaN sentinel? No: fail closed.
    private static EpbGlazingOpticalProperties Glazing(string id,double ug,double g,double tv,double rv)=>new(id,g,new(0,0,0,0),new(tv,tv,rv,rv),ug,Tr("Annex E / Table E.1"),new[]{"ISO/TR 52022-2 Table E.1 does not provide a complete direct-solar bidirectional set; replace Solar properties with EN 410/ISO 9050/product data before ISO 52022 calculation."});

    public static EpbSolarProtectionOpticalState TypicalProtection(string product,string colour,EpbSolarProtectionPosition position)
    {
        var p=product.Trim().ToUpperInvariant();var c=colour.Trim().ToUpperInvariant();double tau=p switch{"OPAQUE_ROLLER_SHUTTER"=>0,"CLOSED_VENETIAN"=>.1,"MEDIUM_TRANSLUCENT"=>.2,"HIGH_TRANSLUCENT"=>.4,_=>throw new KeyNotFoundException(product)};double rho=(p,c) switch
        {
            ("OPAQUE_ROLLER_SHUTTER","WHITE")=>.7,("OPAQUE_ROLLER_SHUTTER","PASTEL")=>.5,("OPAQUE_ROLLER_SHUTTER","DARK")=>.3,("OPAQUE_ROLLER_SHUTTER","BLACK")=>.1,
            ("CLOSED_VENETIAN","WHITE")=>.7,("CLOSED_VENETIAN","PASTEL")=>.5,("CLOSED_VENETIAN","DARK")=>.3,("CLOSED_VENETIAN","BLACK")=>.1,
            ("MEDIUM_TRANSLUCENT","WHITE")=>.6,("MEDIUM_TRANSLUCENT","PASTEL")=>.4,("MEDIUM_TRANSLUCENT","DARK")=>.2,("MEDIUM_TRANSLUCENT","BLACK")=>.1,
            ("HIGH_TRANSLUCENT","WHITE")=>.4,("HIGH_TRANSLUCENT","PASTEL")=>.3,("HIGH_TRANSLUCENT","DARK")=>.2,("HIGH_TRANSLUCENT","BLACK")=>.1,_=>throw new KeyNotFoundException($"Unsupported protection/colour {product}/{colour}")
        };var solar=new EpbBidirectionalOpticalProperties(tau,tau,rho,rho);return new($"TR-{p}-{c}",position,solar,solar,0,.9,.9,Tr("Annex E / Table E.2"),new[]{"Visible and thermal-IR values are not supplied by TR Table E.2; the convenience object mirrors solar into visible and uses epsilon=0.9 only as an explicit authoring placeholder. Replace these fields before detailed/product characterization."});
    }
}
