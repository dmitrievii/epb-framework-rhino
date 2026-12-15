using IVANCALC.Eaw.Core.Primitives;
namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

/// <summary>Arithmetic reconciliation only; does not decide the normative cooling period,
/// or reinterpret positive B8110 demand as a prescribed operation calendar.</summary>
public sealed record H5058CoolingAllocationMonth(int Month,double CorrectedDemand,double RltRoom,double StaticUseful,double CoolingDays,double Unallocated,double ExcessRlt)
{
    public double OutsidePeriodDemand=>CoolingDays<=1e-12?Unallocated:0;
    public double InPeriodShortfall=>CoolingDays>1e-12?Unallocated:0;
}
public sealed record H5058CoolingAllocationReceipt(IReadOnlyList<H5058CoolingAllocationMonth> Months)
{
    public double UnallocatedKilowattHours=>Months.Sum(x=>x.Unallocated);
    public double ZeroPeriodUnallocatedKilowattHours=>Months.Where(x=>x.CoolingDays<=1e-12).Sum(x=>x.Unallocated);
    public static H5058CoolingAllocationMonth Allocate(int month,double correctedDemand,double rltAtSite,double coolingDays,bool hasRlt,bool hasStatic)
    {
        if(month<1||month>12||new[]{correctedDemand,rltAtSite,coolingDays}.Any(v=>!double.IsFinite(v)||v<0)) throw new ArgumentException("Invalid monthly allocation boundary.");
        var r=hasRlt?H5058EquationKernel.Eq9To10RltRoomCooling(rltAtSite,coolingDays):0;
        var s=H5058EquationKernel.Eq2To3StaticCoolingShare(correctedDemand,r,coolingDays,hasStatic);
        return new(month,correctedDemand,r,s,coolingDays,Math.Max(0,correctedDemand-r-s),Math.Max(0,r+s-correctedDemand));
    }
    public static H5058CoolingAllocationReceipt Create(H5058ZoneResult zone)
        =>Create(zone.Eq1To18??throw new InvalidOperationException("REF9T: cooling allocation ledger missing."));

    public static H5058CoolingAllocationReceipt Create(H5058Eq1To18MonthlyLedger l)
    {
        ArgumentNullException.ThrowIfNull(l);
        var months=Enumerable.Range(0,12).Select(i=>{
            double q=l.CorrectedCoolingDemand[i],r=l.RltRoomCooling[i],s=l.StaticUsefulCooling[i],d=l.CoolingDays[i],u=l.UnallocatedCorrectedCooling[i];
            if(new[]{q,r,s,d,u}.Any(v=>!double.IsFinite(v)||v<0))throw new InvalidOperationException("REF9T: invalid cooling allocation values.");
            double excess=Math.Max(0,r+s-q);
            if(Math.Abs(q+excess-r-s-u)>1e-7*Math.Max(1,q))throw new InvalidOperationException("REF9T: monthly cooling allocation identity not closed.");
            return new H5058CoolingAllocationMonth(i+1,q,r,s,d,u,excess);
        }).ToArray();
        return new(Array.AsReadOnly(months));
    }

    /// <summary>Re-evaluate Eq4–8 and the topology-specific Eq2/3 and Eq9/10
    /// for every month of every branch before aggregating. Outside-period
    /// demand is not generator duty; active-period shortfall is separately
    /// exposed. No new cooling schedule or fictitious equipment is introduced.</summary>
    public static H5058CoolingCoverageReceipt VerifyCommonRltOnly(IReadOnlyList<H5058SharedCoolingBranch> branches)
    {
        ArgumentNullException.ThrowIfNull(branches);
        if(branches.Count==0||branches.Select(b=>b.ZoneId).Distinct().Count()!=branches.Count)
            throw new InvalidOperationException("Cooling allocation requires a unique nonempty branch roster.");
        var days=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
        bool Near(double x,double y)=>double.IsFinite(x)&&double.IsFinite(y)&&Math.Abs(x-y)<=1e-8+1e-10*Math.Abs(y);
        var receipts=branches.Select(b=>{
            var l=b.Ledger;
            var fractions=H5058EquationKernel.CoolingPeriodFractionsFromEq8Inputs(l.ModifiedCoolingGains.ToArray(),
                l.CoolingLosses.ToArray(),l.CoolingNumericalParameter.ToArray());
            var receipt=Create(l);
            for(int m=0;m<12;m++)
            {
                var row=receipt.Months[m];
                var expected=Allocate(m+1,row.CorrectedDemand,l.RltCoolingAtSite[m],H5058EquationKernel.Eq4CoolingDays(days[m],fractions[m]),true,false);
                if(!Near(l.ModifiedCoolingGains[m],Math.Max(0,l.RawCoolingGains[m])+Math.Max(0,l.RecoverableDhwGains[m]))||
                    !Near(l.CoolingPeriodFraction[m],fractions[m])||!Near(row.CoolingDays,expected.CoolingDays)||
                    !Near(row.RltRoom,expected.RltRoom)||!Near(row.StaticUseful,expected.StaticUseful)||
                    !Near(row.Unallocated,expected.Unallocated)||!Near(row.ExcessRlt,expected.ExcessRlt))
                    throw new InvalidOperationException("Common RLT Eq4–10 allocation mismatch: "+b.ZoneId.Value+"/"+(m+1));
            }
            return new H5058ZoneCoolingCoverage(b.ZoneId,receipt);
        }).ToArray();
        return new H5058CoolingCoverageReceipt(Array.AsReadOnly(receipts));
    }
}

/// <summary>Zone-resolved coverage retains the real operating periods.
/// There is deliberately no artificial common number of cooling days.</summary>
public sealed record H5058ZoneCoolingCoverage(ZoneId ZoneId,H5058CoolingAllocationReceipt Allocation);
public sealed record H5058MonthlyCoolingCoverage(int Month,double CorrectedDemand,double RltRoom,double StaticUseful,
    double Unallocated,double ExcessRlt,double OutsidePeriodDemand,double InPeriodShortfall);

public sealed class H5058CoolingCoverageReceipt
{
    internal H5058CoolingCoverageReceipt(IReadOnlyList<H5058ZoneCoolingCoverage> zones)
    {
        if(zones.Count==0||zones.Select(z=>z.ZoneId).Distinct().Count()!=zones.Count||
            zones.Any(z=>z.Allocation.Months.Count!=12))
            throw new InvalidOperationException("Invalid cooling coverage zone roster.");
        Zones=zones;
        Months=Array.AsReadOnly(Enumerable.Range(0,12).Select(m=>{
            var rows=zones.Select(z=>z.Allocation.Months[m]).ToArray();
            return new H5058MonthlyCoolingCoverage(m+1,rows.Sum(x=>x.CorrectedDemand),rows.Sum(x=>x.RltRoom),
                rows.Sum(x=>x.StaticUseful),rows.Sum(x=>x.Unallocated),rows.Sum(x=>x.ExcessRlt),
                rows.Sum(x=>x.OutsidePeriodDemand),rows.Sum(x=>x.InPeriodShortfall));
        }).ToArray());
    }
    public IReadOnlyList<H5058ZoneCoolingCoverage> Zones {get;}
    public IReadOnlyList<H5058MonthlyCoolingCoverage> Months {get;}
    public double UnallocatedKilowattHours=>Months.Sum(x=>x.Unallocated);
    public double ZeroPeriodUnallocatedKilowattHours=>Months.Sum(x=>x.OutsidePeriodDemand);
    public double InPeriodShortfallKilowattHours=>Months.Sum(x=>x.InPeriodShortfall);
}
