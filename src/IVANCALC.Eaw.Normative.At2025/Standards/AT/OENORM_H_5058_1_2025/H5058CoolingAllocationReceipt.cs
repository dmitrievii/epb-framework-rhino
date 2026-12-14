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
    {
        var l=zone.Eq1To18??throw new InvalidOperationException("REF9T: cooling allocation ledger missing.");
        var months=Enumerable.Range(0,12).Select(i=>{
            double q=l.CorrectedCoolingDemand[i],r=l.RltRoomCooling[i],s=l.StaticUsefulCooling[i],d=l.CoolingDays[i],u=l.UnallocatedCorrectedCooling[i];
            if(new[]{q,r,s,d,u}.Any(v=>!double.IsFinite(v)||v<0))throw new InvalidOperationException("REF9T: invalid cooling allocation values.");
            double excess=Math.Max(0,r+s-q);
            if(Math.Abs(q+excess-r-s-u)>1e-7*Math.Max(1,q))throw new InvalidOperationException("REF9T: monthly cooling allocation identity not closed.");
            return new H5058CoolingAllocationMonth(i+1,q,r,s,d,u,excess);
        }).ToArray();
        return new(Array.AsReadOnly(months));
    }
}
