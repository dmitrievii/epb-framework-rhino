using System.Globalization;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using Energy=IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger;
using Native=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalHourlyCalculationCoordinator;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Read-only projection of accepted physical evidence. Never a replacement H5050 scenario or EPC.</summary>
public static class AustrianReporting
{
    public const string Schema="ivancalc.r7h6.at-reporting.v1";
    public enum FactorBasis { Oib2025AnnualReference, ExternalMonthly, NoConversion }
    public sealed record CarrierBinding(string Device,string PhysicalCarrier,H5050EnergyCarrier NationalCarrier,string Evidence);
    public sealed record Options(FactorBasis Basis=FactorBasis.Oib2025AnnualReference,
        IReadOnlyList<CarrierBinding>? Bindings=null,IReadOnlyList<H5050ConversionFactorProfile>? MonthlyProfiles=null)
    { public NationalReporting.Request? National { get; init; } }
    public sealed record Transfer(string Period,Energy.Kind Kind,string From,string To,double PositiveKwh,double NegativeMagnitudeKwh);
    public sealed record PhysicalMonth(string Period,int ReportingHours,double PurchasedKwh,double RoomHeatingKwh,double RoomCoolingKwh,
        double AhHeatingKwh,double AhCoolingKwh,double DhwDeliveredKwh,double LightingElectricityKwh,double FanElectricityKwh,double PumpElectricityKwh,
        double HumidificationElectricityKwh,double AhuAuxiliaryElectricityKwh);
    public sealed record ConversionRow(string Period,string Device,string PhysicalCarrier,double PurchasedKwh,H5050EnergyCarrier? NationalCarrier,string? CarrierEvidence,
        H5050ConversionFactors? Factors,double? PrimaryKwh,double? NonRenewablePrimaryKwh,double? RenewablePrimaryKwh,double? Co2EquivalentKg,string? Hold);
    public sealed record Projection(double PurchasedKwh,double UnconvertedKwh,double? PrimaryKwh,double? NonRenewablePrimaryKwh,double? RenewablePrimaryKwh,double? Co2EquivalentKg);
    public sealed record MonthProjection(string Period,Projection Totals);
    public sealed record Report(string Schema,string AcceptedEvidenceFingerprint,FactorBasis Basis,string Status,string NationalCompliance,string FactorSourceStatus,
        string ReportingBasis,IReadOnlyList<PhysicalMonth> PhysicalMonths,IReadOnlyList<Transfer> MonthlyTransfers,
        IReadOnlyList<ConversionRow> ConversionRows,IReadOnlyList<MonthProjection> MonthlyProjection,Projection ReportingProjection,
        IReadOnlyList<string> OutstandingNationalRequirements);
    private static void Need(bool ok,string msg){if(!ok)throw new InvalidOperationException("E3-HOLD: "+msg);}
    private static bool FiniteNonnegative(double x)=>double.IsFinite(x)&&x>=0;
    private static bool Equal(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Max(Math.Abs(a),Math.Abs(b));
    private static bool Allowed(string raw,H5050EnergyCarrier c)=>raw switch {
        "Electricity"=>c==H5050EnergyCarrier.Electricity,
        "DistrictHeat"=>c is H5050EnergyCarrier.DistrictHeatRenewable or H5050EnergyCarrier.DistrictHeatNonRenewable or H5050EnergyCarrier.DistrictHeatChp or H5050EnergyCarrier.WasteHeat,
        "DistrictCooling"=>false, // existing authority gate cannot be bypassed by a generic mapping
        "FuelLHV:Gaseous"=>c==H5050EnergyCarrier.GaseousFossil,
        "FuelLHV:Liquid"=>c==H5050EnergyCarrier.LiquidFossil,
        "FuelLHV:Solid"=>c is H5050EnergyCarrier.SolidFossil or H5050EnergyCarrier.SolidBiogenic,
        _=>false};
    private static void Validate(H5050ConversionFactors f)=>Need(f is not null&&FiniteNonnegative(f.PrimaryTotal)&&FiniteNonnegative(f.PrimaryNonRenewable)&&FiniteNonnegative(f.PrimaryRenewable)&&FiniteNonnegative(f.CarbonDioxideEquivalentGramsPerKilowattHour)&&Equal(f.PrimaryTotal,f.PrimaryNonRenewable+f.PrimaryRenewable)&&!string.IsNullOrWhiteSpace(f.Source),"Invalid or unsourced conversion factor");
    public static Report Reconcile(Native.Execution execution,EawModel model,Options? options=null)
    {
        var physical=PhysicalExport.Reconcile(execution,model);
        return Build(execution,physical,options??new());
    }
    // Accumulate each scalar in original chronological posting order.
    private sealed class MonthAccumulator
    {
        internal int Hours;
        internal double Purchased,RoomHeat,RoomCool,AhHeat,AhCool,Dhw,Light,Fan,Pump,Steam,Aux;
        internal readonly Dictionary<(Energy.Kind Type,string From,string To),(double Positive,double Negative)> Transfers=new();
        internal readonly Dictionary<(string To,string Carrier),double> Devices=new();
        internal void Add(Energy.Posting p)
        {
            var key=(p.Type,p.From,p.To);var q=Transfers.GetValueOrDefault(key);
            double pos=Math.Max(0,p.SignedKwh),neg=Math.Max(0,-p.SignedKwh);
            Transfers[key]=(q.Positive+pos,q.Negative+neg);
            switch(p.Type)
            {
                case Energy.Kind.TerminalDelivery:RoomHeat+=pos;RoomCool+=neg;break;
                case Energy.Kind.CoilAirTransfer:AhHeat+=pos;AhCool+=neg;break;
                case Energy.Kind.DhwDelivery:Dhw+=pos;break;
                case Energy.Kind.Carrier:
                    Purchased+=p.SignedKwh;var d=(p.To,p.From[8..]);Devices[d]=Devices.GetValueOrDefault(d)+p.SignedKwh;
                    if(p.To.StartsWith("lighting/",StringComparison.Ordinal))Light+=p.SignedKwh;
                    if(p.To.StartsWith("fan/",StringComparison.Ordinal))Fan+=p.SignedKwh;
                    if(p.To.StartsWith("pump/",StringComparison.Ordinal))Pump+=p.SignedKwh;
                    if(p.To.StartsWith("steam/",StringComparison.Ordinal))Steam+=p.SignedKwh;
                    if(p.To.StartsWith("ahu-aux/",StringComparison.Ordinal))Aux+=p.SignedKwh;
                    break;
            }
        }
    }
    // Only called after D4B fingerprint, snapshot and ledger reconciliation.
    internal static Report Build(Native.Execution e,PhysicalExport.Report physical,Options options)
    {
        Need(Enum.IsDefined(options.Basis),"Unknown factor basis");
        var bindings=options.Bindings??[];var profiles=options.MonthlyProfiles??[];
        Need(bindings.All(b=>b is not null&&!string.IsNullOrWhiteSpace(b.Evidence)&&!string.IsNullOrWhiteSpace(b.Device)&&Allowed(b.PhysicalCarrier,b.NationalCarrier)),"Invalid, incompatible or unsourced carrier binding");
        Need(bindings.Select(b=>(b.Device,b.PhysicalCarrier)).Distinct().Count()==bindings.Count,"Duplicate carrier binding");
        Need(bindings.All(b=>physical.Devices.Any(d=>d.Device==b.Device&&d.Carrier==b.PhysicalCarrier)),"Foreign carrier binding");
        Need(options.Basis==FactorBasis.ExternalMonthly||profiles.Count==0,"Monthly profiles supplied for annual reference basis");
        Need(profiles.All(p=>p is not null&&Enum.IsDefined(p.Carrier)&&p.Carrier!=H5050EnergyCarrier.DistrictCoolingUnrated&&p.MonthlyFactors is not null&&p.MonthlyFactors.Count==12&&!string.IsNullOrWhiteSpace(p.Source)&&!p.Source.Contains(H5050MonthlyConversionFactorCatalog.ProfileId,StringComparison.Ordinal)),"Monthly factor profile must contain twelve independently sourced rows, not the known fallback");
        Need(profiles.Select(p=>p.Carrier).Distinct().Count()==profiles.Count,"Duplicate monthly carrier profile");
        // The independent national materializer and the physical reference projection
        // share the same monthly source validation. Empty profiles deliberately HOLD
        // conversion rather than preventing physical export.
        Func<H5050EnergyCarrier,H5050ConversionFactorProfile>? externalResolver=null;
        if(profiles.Count>0)
        {
            try{externalResolver=H5050MonthlyConversionFactorCatalog.CreateExternalResolver(profiles);}
            catch(ArgumentException ex){throw new InvalidOperationException("E3-HOLD: "+ex.Message,ex);}
        }
        var byBinding=bindings.ToDictionary(b=>(b.Device,b.PhysicalCarrier));var byProfile=profiles.ToDictionary(p=>p.Carrier,p=>externalResolver!(p.Carrier));
        var months=new List<PhysicalMonth>();var transfers=new List<Transfer>();var conversions=new List<ConversionRow>();
        var ledger=e.PhysicalResult!.Ledger;
        var accumulator=new Dictionary<string,MonthAccumulator>(StringComparer.Ordinal);
        foreach(var h in ledger)
        {
            if(h.Initialization)continue;
            string period=e.Calendar[(int)h.HourIndex].IntervalStart.ToString("yyyy-MM",CultureInfo.InvariantCulture);
            if(!accumulator.TryGetValue(period,out var a))accumulator.Add(period,a=new());
            a.Hours++;
            foreach(var p in h.Postings)a.Add(p);
        }
        foreach(var entry in accumulator.OrderBy(x=>x.Key,StringComparer.Ordinal))
        {
            var period=entry.Key;var a=entry.Value;
            months.Add(new(period,a.Hours,a.Purchased,a.RoomHeat,a.RoomCool,a.AhHeat,a.AhCool,a.Dhw,a.Light,a.Fan,a.Pump,a.Steam,a.Aux));
            transfers.AddRange(a.Transfers.OrderBy(g=>g.Key.Type).ThenBy(g=>g.Key.From,StringComparer.Ordinal).ThenBy(g=>g.Key.To,StringComparer.Ordinal).Select(g=>new Transfer(period,g.Key.Type,g.Key.From,g.Key.To,g.Value.Positive,g.Value.Negative)));
            var monthIndex=int.Parse(period[5..],CultureInfo.InvariantCulture)-1;
            foreach(var g in a.Devices.OrderBy(g=>g.Key.To,StringComparer.Ordinal).ThenBy(g=>g.Key.Carrier,StringComparer.Ordinal))
            {
                var q=g.Value;if(q==0)continue;
                var b=byBinding.GetValueOrDefault((g.Key.To,g.Key.Carrier));
                H5050EnergyCarrier? c=g.Key.Carrier=="Electricity"?H5050EnergyCarrier.Electricity:b?.NationalCarrier;
                string? evidence=g.Key.Carrier=="Electricity"?"Accepted physical carrier/Electricity":b?.Evidence;
                H5050ConversionFactors? f=null;string? hold=null;
                if(c is null)hold=g.Key.Carrier=="DistrictCooling"?"District cooling: existing national authority approval gate required; no generic mapping admitted":"Explicit device-specific national carrier classification required";
                else if(options.Basis==FactorBasis.ExternalMonthly){if(byProfile.TryGetValue(c.Value,out var profile))f=profile[monthIndex] with {Source=profile.Source+"; "+profile[monthIndex].Source};else hold="Missing independently sourced monthly profile";}
                else if(options.Basis==FactorBasis.NoConversion)hold="National conversion withheld; physical purchased energy retained";
                else f=H5050ConversionFactorCatalog.Resolve(c.Value);
                if(f is not null)Validate(f);
                conversions.Add(new(period,g.Key.To,g.Key.Carrier,q,c,evidence,f,f is null?null:q*f.PrimaryTotal,f is null?null:q*f.PrimaryNonRenewable,f is null?null:q*f.PrimaryRenewable,f is null?null:q*f.CarbonDioxideEquivalentGramsPerKilowattHour/1000,hold));
            }
        }
        Projection Sum(IEnumerable<ConversionRow> source){var r=source.ToArray();var missing=r.Where(x=>x.Factors is null).Sum(x=>x.PurchasedKwh);var complete=r.All(x=>x.Factors is not null);return new(r.Sum(x=>x.PurchasedKwh),missing,complete?r.Sum(x=>x.PrimaryKwh!.Value):null,complete?r.Sum(x=>x.NonRenewablePrimaryKwh!.Value):null,complete?r.Sum(x=>x.RenewablePrimaryKwh!.Value):null,complete?r.Sum(x=>x.Co2EquivalentKg!.Value):null);}
        var total=Sum(conversions);var monthly=months.Select(m=>new MonthProjection(m.Period,Sum(conversions.Where(x=>x.Period==m.Period)))).ToArray();
        Need(Equal(total.PurchasedKwh,physical.Reporting.Sum(x=>x.Kwh))&&Equal(months.Sum(m=>m.PurchasedKwh),total.PurchasedKwh),"Physical carrier totals differ");
        foreach(var m in monthly)Need(Equal(m.Totals.PurchasedKwh,physical.Monthly.Where(x=>x.Period==m.Period).Sum(x=>x.Kwh)),"Monthly purchased energy differs");
        foreach(var d in physical.Devices)Need(Equal(d.Kwh,conversions.Where(x=>x.Device==d.Device&&x.PhysicalCarrier==d.Carrier).Sum(x=>x.PurchasedKwh)),"Device purchased energy differs");
        return new(Schema,e.AcceptedEvidenceFingerprint!,options.Basis,total.UnconvertedKwh>0?"HOLD_CONVERSION_SOURCE":"REFERENCE_PROJECTION_COMPLETE","Not evaluated",
            options.Basis==FactorBasis.NoConversion?"No conversion: national factors withheld":options.Basis==FactorBasis.Oib2025AnnualReference?H5050ConversionFactorCatalog.Source+"; annual factors applied to monthly physical consumption as reference, not source-exact monthly factors. "+H5050MonthlyConversionFactorCatalog.SourceNote:"Caller-supplied monthly factors; source declarations retained, authority not independently verified",
            "Accepted reporting hours only; positive/negative thermal transfers separated; no additional normative energy added; gross purchased carrier projection, not EEB/PEB or EPC",months.AsReadOnly(),transfers.AsReadOnly(),conversions.AsReadOnly(),Array.AsReadOnly(monthly),total,
            Array.AsReadOnly(new[]{"H5050 national scenario/reference climate and demand conventions not evaluated","H5056/H5057/H5058 service-specific normative adjustments not evaluated; shared generator input remains undivided","H5059 normative lighting method is separate from physical lighting electricity","Household/operational electricity and PV/CHP/export scope not qualified","H5050 humidification EEB exclusion not applied to gross physical carrier projection","Conditioned gross floor area and specific EPC indicators not evaluated","National requirements and compliance not evaluated"}));
    }
}
