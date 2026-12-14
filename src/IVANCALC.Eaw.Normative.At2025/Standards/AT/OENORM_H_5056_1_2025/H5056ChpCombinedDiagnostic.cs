namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Opt-in section 15 combined-service equation diagnostic. No statutory or physical ledger posting.
/// Literal indexed-source operators and a separate explicitly LHV-rated physical balance candidate.</summary>
public static class H5056ChpCombinedDiagnostic
{
    public const string Profile = "E5D4C3-CHP-COMBINED-DUAL-BOUNDARY-v1";
    public enum Technology { Otto, Diesel, FuelCell, Stirling }
    public sealed record Ratings(double NominalKW, bool Modulating, H5056ChpEfficiencyPoint Full,
        H5056ChpEfficiencyPoint? Half, double TestStandbyFactor, string Evidence);
    public sealed record Request(string GeneratorId, int Year, int Month, double HeatingKWh, double DhwKWh,
        int UsageDays, int HeatingDays, double HeatingMeanC, double DhwStoreC, double AmbientC,
        double HigherToLowerRatio, double ExternalAuxiliaryKW, bool StandbyEnabled, string FuelCarrier, bool BivalentFullRuntime = false);
    public sealed record Allocation(double HeatingFuelKWh, double DhwFuelKWh, double UnallocatedFuelKWh,
        double HeatingElectricityKWh, double DhwElectricityKWh, double HeatingAuxKWh, double DhwAuxKWh, double UnallocatedAuxKWh);
    public sealed record Result(string ProfileId, Request Input, Ratings Equipment, double AvailableHours, double LoadFactor,
        double RequestedKWh, bool CapacityAdequate, string Finding, bool StatutoryAdmitted,
        double? RuntimeHours, double? StandbyFactor, double? LiteralLossKWh, double? LiteralElectricRawKWh,
        double? LiteralElectricNonnegativeKWh, double? LiteralDerivedFuelKWh, double? PhysicalFuelHhvKWh,
        double? PhysicalElectricityKWh, double? PhysicalLossHhvKWh, double? StandbyFuelHhvKWh,
        double? ExternalAuxiliaryKWh, Allocation? ServiceAllocation);

    /// <summary>Table 68, Eq. 328–334; log10 follows the inherited source interpretation.
    /// Fuel-cell and Stirling rows do not supply C/D; a missing half-load point is not inferred.</summary>
    public static Ratings Table68(Technology kind, bool modulating, double nominalKW)
    {
        Positive(nominalKW); 
        (double a,double b,double? c,double? d,double e,double f,double g) = kind switch
        {
            Technology.Otto => modulating ? (79.0,3.0,(double?)72.0,(double?)3.0,3.6,.5,27.3) : (78.0,3.0,(double?)null,(double?)null,3.6,.5,27.8),
            Technology.Diesel => modulating ? (79.0,2.5,(double?)72.0,(double?)2.5,3.6,.5,25.5) : (78.0,2.5,(double?)null,(double?)null,3.6,.5,26.5),
            Technology.FuelCell => (80.0,1.5,(double?)null,(double?)null,6.4,1.0,36.4),
            Technology.Stirling => (79.0,2.5,(double?)null,(double?)null,3.6,.5,20.5),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        H5056ChpEfficiencyPoint Point(double x,double y) { var overall=(x+y*Math.Log10(nominalKW))/100; return new H5056ChpEfficiencyPoint(overall,overall*g/100,overall*(1-g/100)).Validate(); }
        var full=Point(a,b); var half=c.HasValue&&d.HasValue?Point(c.Value,d.Value):null;
        var standby=(e-f*Math.Log10(nominalKW/full.ThermalEfficiency))/100;
        Nonnegative(standby);
        return new(nominalKW,modulating,full,half,standby,"H5056-1:2025 Table68 Eq328-334 (indexed source)");
    }

    /// <summary>Eq288–291 default sizing only; authored equipment ratings take precedence in Calculate.
    /// The caller must supply DHW storage charging power or heat-exchanger capacity at the correct boundary.</summary>
    public static double DefaultCombinedNominalKW(double heatingKW, double dhwKW, bool hasDhwStorage, bool bivalent)
    {
        Nonnegative(heatingKW); Nonnegative(dhwKW);
        var value=(hasDhwStorage?heatingKW+dhwKW:Math.Max(heatingKW,dhwKW))*(bivalent?.2:1);
        Positive(value); return value;
    }

    /// <summary>One generator/month receipt, with already allocated generator-boundary heat requests.
    /// No priority, bivalent sizing, storage dispatch or legal service credit implied.</summary>
    public static Result Calculate(Request r, Ratings p)
    {
        if(string.IsNullOrWhiteSpace(r.GeneratorId)||string.IsNullOrWhiteSpace(r.FuelCarrier)||string.IsNullOrWhiteSpace(p.Evidence)) throw new ArgumentException("Explicit equipment, carrier and rating evidence required.");
        int days=DateTime.DaysInMonth(r.Year,r.Month);
        if(r.UsageDays<0||r.HeatingDays<0||r.UsageDays>days||r.HeatingDays>days) throw new ArgumentOutOfRangeException(nameof(r));
        Nonnegative(r.HeatingKWh); Nonnegative(r.DhwKWh); Positive(p.NominalKW); Nonnegative(p.TestStandbyFactor); Nonnegative(r.ExternalAuxiliaryKW);
        if(!double.IsFinite(r.HigherToLowerRatio)||r.HigherToLowerRatio<1) throw new ArgumentOutOfRangeException(nameof(r.HigherToLowerRatio));
        if(!double.IsFinite(r.HeatingMeanC)||!double.IsFinite(r.DhwStoreC)||!double.IsFinite(r.AmbientC)) throw new ArgumentOutOfRangeException(nameof(r));
        p.Full.Validate(); p.Half?.Validate();
        // Diagnostic physical candidate explicitly assumes efficiencies on LHV and requires eta <= 1.
        if(p.Full.OverallEfficiency>1||p.Half?.OverallEfficiency>1) throw new ArgumentException("LHV efficiency domain not admitted for this candidate.");
        double q=r.HeatingKWh+r.DhwKWh, h=24.0*Math.Max(r.UsageDays,r.HeatingDays), potential=p.NominalKW*h;
        if(!double.IsFinite(q)||!double.IsFinite(potential)) throw new ArgumentOutOfRangeException(nameof(r));
        double load=potential==0?0:q/potential;
        Result Hold(string why,bool capacity)=>new(Profile,r,p,h,load,q,capacity,why,false,null,null,null,null,null,null,null,null,null,null,null,null);
        if(q>potential) return Hold("CAPACITY: required heat exceeds combined available thermal energy",false);
        if(p.NominalKW*p.Full.ElectricalEfficiency/p.Full.ThermalEfficiency>50+1e-10 ||
            (p.Half is { } halfRating && p.NominalKW*.5*halfRating.ElectricalEfficiency/halfRating.ThermalEfficiency>50+1e-10))
            return Hold("SCOPE: section 15 maximum electrical output 50 kW exceeded",true);
        if(p.Modulating&&p.Half is null&&q>0) return Hold("SOURCE: missing explicit 50%-load rating",true);
        // Eq293 prescribes the full combined available duration for bivalent operation.
        // Do not use this to generate surplus heat or silently change the assigned heat request.
        if(r.BivalentFullRuntime&&(p.Modulating||Math.Abs(q-potential)>1e-9*Math.Max(1,potential)))
            return Hold("SOURCE: bivalent Eq293 full runtime conflicts with assigned heat or modulation; explicit dispatch needed",true);
        // Eq296 candidate: heat-weighted operating temperature, minimum 40 C; zero-load state explicitly authored.
        var mean=Math.Max(40,q==0?r.HeatingMeanC:r.HeatingMeanC+(r.DhwStoreC-r.HeatingMeanC)*(r.DhwKWh/q));
        double sb=r.StandbyEnabled?p.TestStandbyFactor*(mean-r.AmbientC)/50:0;
        Nonnegative(sb);
        double rt=0, rawLoss=0, rawElectric=0, fullHours=0, halfHours=0, idle=0;
        var full=p.Full;
        double Ratio(H5056ChpEfficiencyPoint a)=>a.ElectricalEfficiency/a.ThermalEfficiency;
        if(q==0) { idle=potential*sb; rawLoss=idle; }
        else if(!p.Modulating) {
            rt=q/p.NominalKW; idle=p.NominalKW*(h-rt)*sb;
            rawLoss=q*(r.HigherToLowerRatio/full.OverallEfficiency-1)+idle; rawElectric=q*Ratio(full); fullHours=rt;
        } else {
            var half=p.Half!;
            if(load<.5) {
                rt=2*q/p.NominalKW; idle=p.NominalKW*(h-rt)*sb;
                rawLoss=potential*(load*(r.HigherToLowerRatio/half.OverallEfficiency-1-sb/.5)+sb);
                rawElectric=q*Ratio(half); halfHours=rt;
            } else {
                rt=h; double fullShare=2*load-1, halfShare=1-fullShare;
                rawLoss=potential*(fullShare*(r.HigherToLowerRatio/full.OverallEfficiency-.5*r.HigherToLowerRatio/half.OverallEfficiency-.5)+.5*r.HigherToLowerRatio/half.OverallEfficiency-.5);
                // Indexed Eq309 has MINUS, not plus. Keep raw value and explicit >=0 convention.
                rawElectric=potential*(fullShare*Ratio(full)-(1-load)*Ratio(half));
                fullHours=h*fullShare; halfHours=h*halfShare;
            }
        }
        var physical=H5056ChpPhysicalDispatch.Calculate(new(r.GeneratorId,p.Evidence,p.NominalKW,p.Full,p.Half,r.HigherToLowerRatio,p.NominalKW*sb,r.ExternalAuxiliaryKW),
            new(h,fullHours,halfHours,Math.Max(0,h-rt),r.HeatingKWh,r.DhwKWh,0));
        double fuel=physical.FuelHhvKilowattHours,electric=physical.GrossElectricityKilowattHours,physicalLoss=physical.ConversionAndStandbyLossKilowattHours,aux=physical.AuxiliaryKilowattHours;
        double literalElectric=Math.Max(0,rawElectric), literalFuel=q+Math.Max(0,rawLoss)+literalElectric;
        if(new[]{rt,sb,rawLoss,rawElectric,fuel,electric,physicalLoss,aux,literalFuel}.Any(x=>!double.IsFinite(x))||physicalLoss < -1e-9) throw new InvalidOperationException("Nonfinite or nonconserving candidate.");
        // Heat-proportional analytical attribution, NOT statutory allocation; one gross co-product.
        double share=q==0?0:r.HeatingKWh/q;
        var allocation=q==0?new Allocation(0,0,fuel,0,0,0,0,aux):new Allocation(fuel*share,fuel-fuel*share,0,electric*share,electric-electric*share,aux*share,aux-aux*share,0);
        string finding=rawElectric<0?"SOURCE-CONFLICT: indexed Eq309 negative raw electricity":p.Modulating&&load>=.5&&Math.Abs(electric-literalElectric)>1e-9?"SOURCE-CONFLICT: indexed Eq309 differs from endpoint blend":"DIAGNOSTIC: statutory carrier/standby boundary unresolved";
        return new(Profile,r,p,h,load,q,true,finding,false,rt,sb,rawLoss,rawElectric,literalElectric,literalFuel,fuel,electric,physicalLoss,idle,aux,allocation);
    }

    /// <summary>Check aggregation identity: exactly one combined receipt per generator and calendar month.
    /// Neither this nor service allocation posts any electricity to H5050.</summary>
    public static double SumGrossElectricity(IReadOnlyList<Result> results)
    {
        var keys=new HashSet<(string,int,int)>(); double sum=0;
        foreach(var x in results) { if(!keys.Add((x.Input.GeneratorId,x.Input.Year,x.Input.Month))) throw new InvalidOperationException("Duplicate physical generator/month receipt."); if(x.PhysicalElectricityKWh is not double e) throw new InvalidOperationException("Unresolved generator receipt."); sum+=e; }
        if(!double.IsFinite(sum)) throw new InvalidOperationException("Nonfinite aggregate."); return sum;
    }
    private static void Nonnegative(double x) { if(!double.IsFinite(x)||x<0) throw new ArgumentOutOfRangeException(nameof(x)); }
    private static void Positive(double x) { if(!double.IsFinite(x)||x<=0) throw new ArgumentOutOfRangeException(nameof(x)); }
}
