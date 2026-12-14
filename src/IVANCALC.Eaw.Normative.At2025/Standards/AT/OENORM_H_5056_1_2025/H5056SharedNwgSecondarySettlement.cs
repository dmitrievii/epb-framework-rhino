using IVANCALC.Eaw.Core.Primitives;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Source-open post-local-loss boundary for one storage-free NWG secondary district exchanger.
/// The native generation calculator is called once per building. Local inlets must already include
/// distribution and recovery credits, including auxiliary heat recovery. Not a national posting.</summary>
public static class H5056SharedNwgSecondarySettlement
{
    public enum Service { Heating, Dhw, SharedUnallocated }
    public sealed record LocalInlet(H5056NativeGeneratorIdentity Owner,string SourceId,
        MonthlyValues<EnergyKWh> PreparedHeatingIncludingAhu,MonthlyValues<EnergyKWh> AhuHeatingIncluded,
        MonthlyValues<EnergyKWh> PreparedDhw);
    public sealed record Auxiliary(string DeviceId,string SourceId,Service Service,MonthlyValues<EnergyKWh> Electricity);
    public sealed record CommonHeatingPump(string DeviceId,string SourceId,double RatedKw,IReadOnlyList<double> RuntimeHours);
    public sealed record Timebase(IReadOnlyList<double> HeatingDays,IReadOnlyList<double> UsageDays,double DailyHeatingHours,
        IReadOnlyList<double> MeanCircuitCelsius,IReadOnlyList<double> OutdoorCelsius,IReadOnlyList<double> DhwPipeCelsius,
        double ReferenceArea,double DailyDhwWhPerSquareMetre,double RoomCelsius,string SourceId);
    public sealed record Month(int Number,double RoomHeating,double AhuHeating,double Dhw,double HeatingGenerationLoss,
        double DhwGenerationLoss,double HeatingCarrier,double DhwCarrier,double DistrictHeatPurchase,
        double HeatingAuxiliary,double DhwAuxiliary,double UnallocatedSharedAuxiliary,double ElectricityPurchase);
    public sealed record Receipt(string GeneratorId,H5056EnergyCarrier Carrier,IReadOnlyList<Month> Months,
        H5056HeatingGenerationDiagnostics Generation,IReadOnlyList<Auxiliary> AuxiliaryReceipts)
    {
        public bool SourceInputsClosed=>false;
        public bool StatutoryAdmission=>false;
    }
    private static void Need(bool b,string msg){if(!b)throw new InvalidOperationException("RC2HF4 shared NWG secondary: "+msg);}
    private static bool Text(string? x)=>!string.IsNullOrWhiteSpace(x);
    private static bool N(double x)=>double.IsFinite(x)&&x>=0;
    private static bool E(MonthlyValues<EnergyKWh> x)=>x is not null&&x.ToArray().All(N);
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static readonly int[] Days={31,28,31,30,31,30,31,31,30,31,30,31};
    public static Receipt Calculate(IReadOnlyList<H5056HeatingDhwDefinition> definitions,IReadOnlyList<LocalInlet> inlets,
        Timebase time,IReadOnlyList<Auxiliary> localAuxiliaries,IReadOnlyList<CommonHeatingPump> commonPumps)
    {
        ArgumentNullException.ThrowIfNull(definitions);ArgumentNullException.ThrowIfNull(inlets);ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(localAuxiliaries);ArgumentNullException.ThrowIfNull(commonPumps);
        var defs=definitions.ToArray();var local=inlets.ToArray();
        Need(defs.Length>=2&&defs.Length==local.Length&&defs.Select(d=>d.ZoneId).Distinct().Count()==defs.Length&&
            local.Select(l=>l.Owner.ZoneId).Distinct().Count()==local.Length&&local.Select(l=>l.Owner.ZoneId).ToHashSet().SetEquals(defs.Select(d=>d.ZoneId)),"exact unique zone roster required");
        Need(defs.All(d=>d.Preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35&&d.DirectEquipmentRows is null&&d.NativeGeneratorIdentity is not null&&d.StorageTopology.Count==0&&d.HeatingStorageAuthoring is null&&d.GeneratorClassification is {GeneratorKind:H5056GeneratorKind.DistrictHeating,Fuel:H5056EnergyCarrier.DistrictHeat}),"only native NWG district secondary without storage");
        var owner=defs[0].NativeGeneratorIdentity!;owner.Validate();
        foreach(var d in defs)
        {
            var id=d.NativeGeneratorIdentity!;id.Validate();
            Need(id.ZoneId==d.ZoneId&&id.GeneratorId==owner.GeneratorId&&id.SystemId==owner.SystemId&&id.Kind==H5056GeneratorKind.DistrictHeating&&id.Carrier==H5056EnergyCarrier.DistrictHeat&&id.ServesHeating,"conflicting generator lineage");
            if(id.ServesDhw)
            {
                var t=d.DhwTopology;
                Need(t is not null&&t.GeneratorPhysicalId==owner.GeneratorId&&t.GeneratorConnection==H5056DhwGeneratorConnection.SharedHeatingGenerator&&t.LossInput.StorageType==H5056DhwStorageType.None&&!t.LossInput.HasCirculation,"explicit storage-free noncirculating DHW on same owner required");
            }
            else Need(d.DhwTopology is null,"unexpected DHW topology");
            var l=local.Single(x=>x.Owner.ZoneId==d.ZoneId);
            Need(l.Owner==id&&Text(l.SourceId)&&E(l.PreparedHeatingIncludingAhu)&&E(l.AhuHeatingIncluded)&&E(l.PreparedDhw)&&Enumerable.Range(0,12).All(m=>l.AhuHeatingIncluded[m]<=l.PreparedHeatingIncludingAhu[m]&&(id.ServesDhw||l.PreparedDhw[m]==0)),"invalid or double-counted local inlet");
        }
        Need(local.Select(l=>l.SourceId).Distinct(StringComparer.Ordinal).Count()==local.Length,"duplicate upstream source receipt");
        Need(Text(time.SourceId)&&N(time.ReferenceArea)&&time.ReferenceArea>0&&N(time.DailyDhwWhPerSquareMetre)&&double.IsFinite(time.RoomCelsius)&&N(time.DailyHeatingHours)&&time.DailyHeatingHours>0&&time.DailyHeatingHours<=24&&
            new[]{time.HeatingDays,time.UsageDays,time.MeanCircuitCelsius,time.OutdoorCelsius,time.DhwPipeCelsius}.All(v=>v.Count==12&&v.All(double.IsFinite))&&
            Enumerable.Range(0,12).All(m=>N(time.HeatingDays[m])&&time.HeatingDays[m]<=Days[m]&&N(time.UsageDays[m])&&time.UsageDays[m]<=Days[m]),"invalid explicit non-leap normative timebase");
        var row=H5056ResolvedHeatingEquipment.Generation(defs[0]);
        Need(row.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary&&row.SystemUnitCount==1&&!row.HasDhwStorage&&defs.All(d=>H5056ResolvedHeatingEquipment.Generation(d)==row),"competing native generation rows");
        var heating=Enumerable.Range(0,12).Select(m=>local.Sum(l=>l.PreparedHeatingIncludingAhu[m])).ToArray();
        var ahu=Enumerable.Range(0,12).Select(m=>local.Sum(l=>l.AhuHeatingIncluded[m])).ToArray();
        var dhw=Enumerable.Range(0,12).Select(m=>local.Sum(l=>l.PreparedDhw[m])).ToArray();
        Need(Enumerable.Range(0,12).All(m=>N(heating[m])&&N(dhw[m])&&N(ahu[m])&&(heating[m]==0||time.HeatingDays[m]>0)&&(dhw[m]==0||time.UsageDays[m]>0)),"invalid aggregate demand or positive demand outside declared period");
        var g=H5056HeatingGenerationCalculator.Calculate(row,heating,dhw,heating,time.HeatingDays,time.UsageDays,time.DailyHeatingHours,
            time.MeanCircuitCelsius,time.OutdoorCelsius,time.ReferenceArea,time.DailyDhwWhPerSquareMetre,time.RoomCelsius,time.RoomCelsius,time.DhwPipeCelsius,
            H5056NormativeDefaults.HigherToLowerHeatingValueFactor(H5056EnergyCarrier.DistrictHeat),resolvedDhwStorageVolumePerSystemLitres:0);
        var aux=localAuxiliaries.ToList();
        foreach(var p in commonPumps)
        {
            Need(Text(p.DeviceId)&&Text(p.SourceId)&&N(p.RatedKw)&&p.RuntimeHours.Count==12&&Enumerable.Range(0,12).All(m=>N(p.RuntimeHours[m])&&p.RuntimeHours[m]<=Days[m]*24.0&&(p.RatedKw>0||p.RuntimeHours[m]==0)),"invalid explicit common pump");
            aux.Add(new(p.DeviceId,p.SourceId,Service.Heating,new MonthlyValues<EnergyKWh>(p.RuntimeHours.Select(h=>K.Eq243HydronicHeatingPumpAuxiliary(p.RatedKw,h)))));
        }
        Need(aux.All(a=>Text(a.DeviceId)&&a.DeviceId!=owner.GeneratorId&&Text(a.SourceId)&&Enum.IsDefined(a.Service)&&E(a.Electricity))&&aux.Select(a=>a.DeviceId).Distinct(StringComparer.Ordinal).Count()==aux.Count&&aux.Select(a=>a.SourceId).Distinct(StringComparer.Ordinal).Count()==aux.Count&&!aux.Any(a=>local.Any(l=>l.SourceId==a.SourceId)),"duplicate or invalid auxiliary owner/source");
        var months=new List<Month>();
        for(int m=0;m<12;m++)
        {
            var h=g.HeatingGenerationLosses[m];var w=g.DhwGenerationLosses[m];
            Need(N(h)&&N(w)&&Near(h+w,g.Diagnostics.Months[m].CombinedGenerationLossBeforeAllocationKilowattHours),"native common loss conservation failed");
            var hp=heating[m]+h;var wp=dhw[m]+w;
            var ea=aux.Where(a=>a.Service==Service.Heating).Sum(a=>a.Electricity[m]);var eb=aux.Where(a=>a.Service==Service.Dhw).Sum(a=>a.Electricity[m]);var ec=aux.Where(a=>a.Service==Service.SharedUnallocated).Sum(a=>a.Electricity[m]);
            Need(N(hp+wp)&&N(ea+eb+ec),"nonfinite carrier total");
            months.Add(new(m+1,heating[m]-ahu[m],ahu[m],dhw[m],h,w,hp,wp,hp+wp,ea,eb,ec,ea+eb+ec));
        }
        return new(owner.GeneratorId,H5056EnergyCarrier.DistrictHeat,months.AsReadOnly(),g.Diagnostics,aux.AsReadOnly());
    }
}
