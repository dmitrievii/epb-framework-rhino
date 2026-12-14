using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Climate;
using Energy=IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger;
using Native=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalHourlyCalculationCoordinator;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Physical evidence only. Never reconstruct purchased energy from useful thermal energy or normative factors.</summary>
public static class PhysicalExport
{
    public const string Schema="ivancalc.r7h6.physical.v1";
    public sealed record Clock(long Hour,DateTimeOffset WeatherTimestamp,DateTimeOffset IntervalStart,bool Initialization);
    public sealed record CarrierTotal(string Carrier,double Kwh);
    public sealed record PeriodTotal(string Period,string Carrier,double Kwh);
    public sealed record DeviceTotal(string Device,string Carrier,double Kwh);
    public sealed record Report(int AcceptedHours,int InitializationHours,int ReportingHours,IReadOnlyList<CarrierTotal> Reporting,IReadOnlyList<CarrierTotal> Initialization,IReadOnlyList<CarrierTotal> All,IReadOnlyList<PeriodTotal> Monthly,IReadOnlyList<DeviceTotal> Devices,double MaximumLedgerResidualKwh,double MaximumThermalResidualJoules);
    private static readonly JsonSerializerOptions Json=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),Converters={new JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy)}};
    private static void Need(bool b,string text){if(!b)throw new InvalidOperationException("D4B-HOLD: "+text);}
    private static void Equal(double a,double b,string label)=>Need(double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Max(Math.Abs(a),Math.Abs(b)),label);
    internal static IReadOnlyList<Clock> Calendar(EnvironmentalMaterializer.Calendar c,CoupledHourlySolver.Result r)
    {
        Need(c.Weather.Count==r.Ledger.Count,"Weather/ledger coverage");
        return Array.AsReadOnly(c.Weather.Select((w,i)=>new Clock(i,w.Timestamp,c.TimestampMeaning switch {EpbWeatherTimestampMeaning.IntervalEnd or EpbWeatherTimestampMeaning.HourNumberEnd=>w.Timestamp.AddHours(-1),EpbWeatherTimestampMeaning.IntervalMidpoint=>w.Timestamp.AddMinutes(-30),_=>w.Timestamp},r.Ledger[i].Initialization)).ToArray());
    }
    // Phase-change receipts are additional evidence only when the new physical path is active.
    private static bool ExtendedVentilation(CoupledHourlySolver.Result r)=>r.Ventilation.Count>0&&(r.Ventilation[0].SurfacePhaseChangeByZone is not null||r.Ventilation[0].MoistAirByAhu.Values.Any(b=>b.Frost is not null));
    // Hash exported accepted data, not mutable solver trial objects or unreported estimates.
    internal static string Fingerprint(Native.Execution e)
    {using var phase=CoupledHourlyPerformance.Measure("accepted_fingerprint");var r=e.PhysicalResult!;if(ExtendedVentilation(r))return EawFingerprint.OfStreaming(new{e.SnapshotFingerprint,e.ExecutionFingerprint,e.Calendar,Ledger=r.Ledger,Thermal=r.Thermal,Comfort=r.Comfort,Lighting=r.Lighting,Envelope=r.Envelope,CoilWaterSide=r.CoilWaterSide,Ventilation=r.Ventilation,GeneratorServiceTrace=GeneratorServiceTrace.All(r)});return EawFingerprint.OfStreaming(new{e.SnapshotFingerprint,e.ExecutionFingerprint,e.Calendar,Ledger=r.Ledger,Thermal=r.Thermal,Comfort=r.Comfort,Lighting=r.Lighting,Envelope=r.Envelope,CoilWaterSide=r.CoilWaterSide,GeneratorServiceTrace=GeneratorServiceTrace.All(r)});}
    private static CarrierTotal[] Totals(IEnumerable<KeyValuePair<string,double>> rows)
    {var sums=new Dictionary<string,double>(StringComparer.Ordinal);foreach(var x in rows)sums[x.Key]=sums.GetValueOrDefault(x.Key)+x.Value;return sums.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>new CarrierTotal(x.Key,x.Value)).ToArray();}
    public static Report Reconcile(Native.Execution execution,EawModel model)
    {
        using var phase=CoupledHourlyPerformance.Measure("export_reconcile");
        Need(!execution.EvidenceReleased,"The owned scratch evidence was released; rerun Calculate before export");
        Need(execution.State==Native.Status.Completed&&execution.PhysicalResult is not null&&execution.Preflight.CanMaterialize,"Only a completed accepted physical execution can be exported");
        Need(model.PhysicalResearchOnly&&model.PhysicalEquipmentSnapshot is not null,"Research model required");
        var binding=model.PhysicalEquipmentSnapshot!;
        Need(Native.Capture(model,binding.Plan).Fingerprint==binding.Fingerprint&&execution.SnapshotFingerprint==binding.Fingerprint,"Stale or foreign model snapshot");
        Need(!string.IsNullOrWhiteSpace(execution.ExecutionFingerprint)&&!string.IsNullOrWhiteSpace(execution.AcceptedEvidenceFingerprint)&&execution.AcceptedEvidenceFingerprint==Fingerprint(execution),"Accepted evidence fingerprint mismatch");
        var r=execution.PhysicalResult!;var ledger=r.Ledger;var clock=execution.Calendar;
        Need(ledger.Count>0&&ledger.Count==r.Thermal.Hours.Count&&ledger.Count==clock.Count,"Hour coverage mismatch");
        var reporting=Energy.AggregateReportingCarriers(ledger);
        var all=Energy.AggregateCarriers(ledger);
        var extended=ExtendedVentilation(r);
        if(extended)Need(r.Ventilation.Count==ledger.Count,"Phase-change ventilation hour coverage mismatch");
        var icePrior=new Dictionary<string,IVANCALC.Eaw.BuildingIntegration.E4E3D3RecoveryFrost.Inventory>(StringComparer.Ordinal);
        var mixedPrior=new Dictionary<string,IVANCALC.Eaw.BuildingIntegration.ZoneLatentSurfaceCoupling.SurfaceInventory>(StringComparer.Ordinal);
        var filmPrior=new Dictionary<string,double>(StringComparer.Ordinal);
        var bulkPrior=new Dictionary<string,IVANCALC.Eaw.BuildingIntegration.ZoneLatentSurfaceCoupling.BulkInventory>(StringComparer.Ordinal);
        var periodSums=new Dictionary<(string Period,string Carrier),double>();var deviceSums=new Dictionary<(string To,string Carrier),double>();
        for(int i=0;i<ledger.Count;i++)
        {
            var h=ledger[i];var t=r.Thermal.Hours[i];var c=clock[i];
            Need(h.HourIndex==i&&c.Hour==i&&h.Initialization==c.Initialization,"Hour identity or initialization mismatch");
            Need(h.Postings.All(p=>double.IsFinite(p.SignedKwh)&&!string.IsNullOrWhiteSpace(p.From)&&!string.IsNullOrWhiteSpace(p.To)),"Invalid physical posting");
            var purchased=h.Postings.Where(p=>p.Type==Energy.Kind.Carrier).ToArray();
            Need(purchased.All(p=>p.From.StartsWith("carrier/",StringComparison.Ordinal)&&p.From.Length>8&&p.SignedKwh>=0),"Invalid purchased carrier posting");
            var byCarrier=purchased.GroupBy(p=>p.From[8..],StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Sum(p=>p.SignedKwh),StringComparer.Ordinal);
            foreach(var k in byCarrier.Keys.Union(h.CarrierKwh.Keys))Equal(byCarrier.GetValueOrDefault(k),h.CarrierKwh.GetValueOrDefault(k),"Hourly carrier reconciliation "+i+" "+k);
            Need(t.DeliveredHvacWatts.Keys.ToHashSet(StringComparer.Ordinal).IsSupersetOf(h.ZoneTerminalKwh.Keys)&&t.DeliveredHvacWatts.Keys.ToHashSet(StringComparer.Ordinal).IsSupersetOf(h.ZoneAmbientKwh.Keys),"Foreign zone receipt");
            foreach(var z in t.DeliveredHvacWatts.Keys){Equal(t.DeliveredHvacWatts[z]/1000,h.ZoneTerminalKwh.GetValueOrDefault(z),"Zone terminal reconciliation");Equal(t.PhysicalPlantGainWatts![z]/1000,h.ZoneAmbientKwh.GetValueOrDefault(z),"Zone ambient reconciliation");}
            if(extended)
            {
                var v=r.Ventilation[i];Need(v.PreparedStep==i,"Phase-change ventilation chronology");
                Need(v.MoistAirByAhu.Count==h.AhuMoistAirBalances.Count,"AHU ledger receipt roster");
                foreach(var (id,b) in v.MoistAirByAhu)
                {
                    Need(h.AhuMoistAirBalances.TryGetValue(id,out var lb)&&lb==b,"AHU receipt/ledger mismatch: "+id);
                    if(b.Frost is not {} f)continue;
                    Need(icePrior.GetValueOrDefault(id,IVANCALC.Eaw.BuildingIntegration.E4E3D3RecoveryFrost.Empty)==f.Before,"Ice inventory chronology: "+id);
                    Equal(f.Before.Kg+f.DepositedKg-f.MeltwaterKg,f.After.Kg,"Ice mass reconciliation");
                    Equal(f.Before.EnthalpyKwh+f.DepositedEnthalpyKwh+f.DefrostElectricKwh,f.After.EnthalpyKwh,"Ice enthalpy reconciliation");
                    Equal(purchased.Where(p=>p.To=="ahu-aux/"+id+"/recovery-defrost").Sum(p=>p.SignedKwh),f.DefrostElectricKwh,"Defrost electricity reconciliation");
                    icePrior[id]=f.After;
                }
                foreach(var z in v.SurfacePhaseChangeByZone?.Values??Enumerable.Empty<IVANCALC.Eaw.BuildingIntegration.ZoneLatentSurfaceCoupling.Impact>())
                {
                    if(z.BulkAir is {} bulk)
                    {
                        if(bulkPrior.TryGetValue(z.ZoneId,out var beforeBulk))Need(beforeBulk==bulk.Before,"Bulk-air inventory chronology");
                        Need(double.IsFinite(bulk.After.LiquidKg)&&bulk.After.LiquidKg>=0&&double.IsFinite(bulk.Before.LiquidKg)&&bulk.Before.LiquidKg>=0,"Invalid bulk inventory");
                        Equal(bulk.Before.LiquidKg-bulk.SignedWaterToVaporKg,bulk.After.LiquidKg,"Bulk-air water reconciliation");
                        Equal(bulk.Before.EnthalpyKwh-bulk.After.EnthalpyKwh-bulk.SignedWaterToVaporKg*bulk.VaporEnthalpyKwhKg,bulk.HeatToZoneKwh,"Bulk-air enthalpy reconciliation");
                        Equal(bulk.After.LiquidKg*4.186*bulk.AirTemperatureCelsius/3600,bulk.After.EnthalpyKwh,"Bulk-air sensible inventory reconciliation");
                        Equal(bulk.HeatToZoneKwh*1000,z.ConvectiveWatts,"Bulk-air convective heat reconciliation");
                        Equal(bulk.SignedWaterToVaporKg+(z.LocalSurfaces??[]).Sum(l=>l.SignedWaterToVaporKg),z.SignedWaterToVaporKg,"Bulk and surface vapor reconciliation");
                        Need(Math.Abs(v.EndHumidityRatio[z.ZoneId]-bulk.EndHumidityRatio)<=1e-8&&bulk.EndHumidityRatio<=bulk.SaturationRatio+1e-8&&(bulk.After.LiquidKg<=1e-8||Math.Abs(bulk.EndHumidityRatio-bulk.SaturationRatio)<=1e-8),"Bulk-air saturation complementarity");
                        bulkPrior[z.ZoneId]=bulk.After;
                    }
                foreach(var local in z.LocalSurfaces??[])
                {
                    Need(t.InsideSurfaceTemperatureCelsius.ContainsKey(local.SurfaceId),"Foreign phase-change surface");
                    Need(double.IsFinite(local.SignedWaterToVaporKg)&&double.IsFinite(local.LiquidFilmKgAfter)&&local.LiquidFilmKgAfter>=0,"Invalid surface receipt");
                    if(local.MixedPhase is {} m)
                    {
                        if(mixedPrior.TryGetValue(local.SurfaceId,out var prior))Need(prior==m.Before,"Surface mixed inventory chronology");
                        Need(new[]{m.Before.LiquidKg,m.Before.IceKg,m.After.LiquidKg,m.After.IceKg}.All(x=>double.IsFinite(x)&&x>=0),"Invalid mixed-phase masses");
                        Equal(m.Before.LiquidKg+m.Before.IceKg-local.SignedWaterToVaporKg,m.After.LiquidKg+m.After.IceKg,"Mixed surface water reconciliation");
                        Equal(m.After.LiquidKg,local.LiquidFilmKgAfter,"Mixed liquid reconciliation");
                        Equal(m.Before.EnthalpyKwh-m.After.EnthalpyKwh-local.SignedWaterToVaporKg*m.VaporEnthalpyKwhKg,m.HeatToSurfaceKwh,"Mixed surface enthalpy reconciliation");
                        Equal(m.HeatToSurfaceKwh*1000,local.HeatToSurfaceWatts,"Mixed surface heat reconciliation");
                        mixedPrior[local.SurfaceId]=m.After;
                    }
                    else if(filmPrior.TryGetValue(local.SurfaceId,out var before))Equal(before-local.SignedWaterToVaporKg,local.LiquidFilmKgAfter,"Film inventory reconciliation");
                    filmPrior[local.SurfaceId]=local.LiquidFilmKgAfter;
                }
                }
            }
            if(!h.Initialization)
            {
                string period=c.IntervalStart.ToString("yyyy-MM",CultureInfo.InvariantCulture);
                foreach(var k in h.CarrierKwh){var key=(period,k.Key);periodSums[key]=periodSums.GetValueOrDefault(key)+k.Value;}
                foreach(var p in purchased){var key=(p.To,p.From[8..]);deviceSums[key]=deviceSums.GetValueOrDefault(key)+p.SignedKwh;}
            }
            Need(double.IsFinite(h.MaxNodeResidualKwh)&&h.MaxNodeResidualKwh>=0&&double.IsFinite(t.HourEnergyBalanceResidualJoules),"Invalid accepted residual");
        }
        var periods=periodSums.OrderBy(g=>g.Key.Period,StringComparer.Ordinal).ThenBy(g=>g.Key.Carrier,StringComparer.Ordinal).Select(g=>new PeriodTotal(g.Key.Period,g.Key.Carrier,g.Value)).ToArray();
        var devices=deviceSums.OrderBy(g=>g.Key.To,StringComparer.Ordinal).ThenBy(g=>g.Key.Carrier,StringComparer.Ordinal).Select(g=>new DeviceTotal(g.Key.To,g.Key.Carrier,g.Value)).ToArray();
        var init=Totals(ledger.Where(h=>h.Initialization).SelectMany(h=>h.CarrierKwh));
        foreach(var k in all.Keys.Union(reporting.Keys)) {var q=reporting.GetValueOrDefault(k);Equal(q,periods.Where(p=>p.Carrier==k).Sum(p=>p.Kwh),"Monthly reporting reconciliation");Equal(q,devices.Where(p=>p.Carrier==k).Sum(p=>p.Kwh),"Device reporting reconciliation");Equal(all.GetValueOrDefault(k),q+init.Where(p=>p.Carrier==k).Sum(p=>p.Kwh),"Initialization reconciliation");}
        return new(ledger.Count,ledger.Count(h=>h.Initialization),ledger.Count(h=>!h.Initialization),Totals(reporting),init,Totals(all),periods,devices,ledger.Max(h=>h.MaxNodeResidualKwh),r.Thermal.MaxAbsoluteHourlyResidualJoules);
    }
    private static void WriteJson(ZipArchive zip,string path,object value){using var s=zip.CreateEntry(path,CompressionLevel.Optimal).Open();JsonSerializer.Serialize(s,value,Json);}
    private static void WriteLines<T>(ZipArchive zip,string path,IEnumerable<T> values)
    {
        // Serialize directly to UTF-8; do not allocate a complete UTF-16 JSON row.
        using var stream=zip.CreateEntry(path,CompressionLevel.Optimal).Open();
        var newline=Encoding.UTF8.GetBytes(Environment.NewLine);
        foreach(var row in values){JsonSerializer.Serialize(stream,row,Json);stream.Write(newline);}
    }
    private static string Csv(object? v){var s=Convert.ToString(v,CultureInfo.InvariantCulture)??"";return "\""+s.Replace("\"","\"\"")+"\"";}
    private static void WriteCsv(ZipArchive zip,string path,string header,IEnumerable<object?[]> rows){using var w=new StreamWriter(zip.CreateEntry(path,CompressionLevel.Optimal).Open(),new UTF8Encoding(false));w.WriteLine(header);foreach(var row in rows)w.WriteLine(string.Join(",",row.Select(Csv)));}
    public static string Export(Native.Execution execution,EawModel model,string path,string buildingId="",string variant="",AustrianReporting.Options? nationalOptions=null)
    {
        return Process(execution,model,true,path,buildingId,variant,nationalOptions).Path!;
    }
    // One fresh verification and reporting build per component invocation. No cached or caller-supplied verified report.
    internal sealed record ExportOutcome(Report Summary,NationalReporting.Report National,string? Path);
    internal static ExportOutcome Process(Native.Execution execution,EawModel model,bool run,string path,string buildingId="",string variant="",AustrianReporting.Options? nationalOptions=null)
    {
        using var phase=CoupledHourlyPerformance.Measure("export_operation");
        var options=nationalOptions??new();var report=Reconcile(execution,model);
        AustrianReporting.Report national;
        NationalReporting.Report contract;
        string? reportingHold=null;
        using(CoupledHourlyPerformance.Measure("austrian_reference"))
        {
            try{national=AustrianReporting.Build(execution,report,options);}
            catch(InvalidOperationException ex) when(ex.Message.StartsWith("E3-HOLD: ",StringComparison.Ordinal))
            {
                // Reconciliation above has already accepted the physical evidence. A bad
                // reporting option must not suppress its export or invent replacement factors.
                reportingHold=ex.Message;
                options=new(AustrianReporting.FactorBasis.NoConversion);
                national=AustrianReporting.Build(execution,report,options);
            }
        }
        using(CoupledHourlyPerformance.Measure("national_contract"))contract=NationalReporting.Build(execution,model,national,options,reportingHold);
        return new(report,contract,run?WriteVerified(execution,model,path,buildingId,variant,report,national,contract):null);
    }
    private static string WriteVerified(Native.Execution execution,EawModel model,string path,string buildingId,string variant,Report report,AustrianReporting.Report national,NationalReporting.Report contract)
    {
        using var phase=CoupledHourlyPerformance.Measure("zip_serialization_compression_io");
        Need(!string.IsNullOrWhiteSpace(path),"Explicit ZIP file path required");
        var target=Path.GetFullPath(path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)?path:path+".physical.zip");
        Need(!File.Exists(target)&&!Directory.Exists(target),"Target already exists; select a new file");
        var dir=Path.GetDirectoryName(target)!;Need(Directory.Exists(dir),"Output directory must exist");var temp=Path.Combine(dir,"."+Guid.NewGuid().ToString("N")+".tmp");
        var r=execution.PhysicalResult!;
        try{
            using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var zip=new ZipArchive(fs,ZipArchiveMode.Create))
            {
                if(execution.ResourceAdmission is {} resource)WriteJson(zip,"resource-admission.json",new{execution.SnapshotFingerprint,execution.ExecutionFingerprint,execution.AcceptedEvidenceFingerprint,Resource=resource});
                WriteJson(zip,"manifest.json",new{schema=Schema,route=Native.Route,researchOnly=true,modelId=model.PhysicalEquipmentSnapshot!.ModelId,buildingId,variant,execution.SnapshotFingerprint,execution.ExecutionFingerprint,execution.AcceptedEvidenceFingerprint,report.AcceptedHours,report.InitializationHours,report.ReportingHours,energyUnit="kWh",thermalSigns="Heating positive, cooling negative; purchased carriers nonnegative",reportingBasis="Physical purchased carriers only; initialization excluded; monthly buckets use local source interval start",nationalCompliance="Not evaluated",legacyResult="Not generated"});
                WriteJson(zip,"reporting/at_reference_projection.json",national);
                WriteJson(zip,"reporting/at_national_contract.json",contract);
                WriteJson(zip,"summary.json",report);WriteJson(zip,"preflight.json",execution.Preflight);
                WriteLines(zip,"hourly/ledger.jsonl",r.Ledger);WriteLines(zip,"hourly/thermal.jsonl",r.Thermal.Hours.Select((h,i)=>new{hour=i,initialization=r.Ledger[i].Initialization,state=h}));
                if(ExtendedVentilation(r))WriteLines(zip,"hourly/ventilation.jsonl",r.Ventilation);
                WriteLines(zip,"hourly/comfort.jsonl",r.Comfort);WriteLines(zip,"hourly/lighting.jsonl",r.Lighting);WriteLines(zip,"hourly/envelope.jsonl",r.Envelope);WriteLines(zip,"hourly/coil_water_side.jsonl",r.CoilWaterSide);
                WriteCsv(zip,"hourly/calendar.csv","hour,weather_timestamp,interval_start,initialization",execution.Calendar.Select(c=>new object?[]{c.Hour,c.WeatherTimestamp.ToString("O"),c.IntervalStart.ToString("O"),c.Initialization}));
                WriteCsv(zip,"hourly/postings.csv","hour,initialization,substep,type,from,to,signed_kwh",r.Ledger.SelectMany(h=>h.Postings.Select(p=>new object?[]{h.HourIndex,h.Initialization,p.Substep,p.Type,p.From,p.To,p.SignedKwh})));
                WriteCsv(zip,"reporting/monthly_carriers.csv","source_month,carrier,kwh",report.Monthly.Select(p=>new object?[]{p.Period,p.Carrier,p.Kwh}));
                WriteCsv(zip,"reporting/device_carriers.csv","device,carrier,kwh",report.Devices.Select(p=>new object?[]{p.Device,p.Carrier,p.Kwh}));
                WriteCsv(zip,"hourly/generator_service_carriers.csv","hour,initialization,substep,generator_id,carrier,heating_conversion_kwh,cooling_conversion_kwh,dhw_conversion_kwh,intermediate_kwh,shared_auxiliary_kwh,unresolved_kwh,total_kwh,has_decomposition",GeneratorServiceTrace.All(r).Select(x=>new object?[]{x.Hour,x.Initialization,x.Substep,x.GeneratorId,x.Carrier,x.HeatingKwh,x.CoolingKwh,x.DhwKwh,x.IntermediateKwh,x.SharedAuxiliaryKwh,x.UnresolvedKwh,x.TotalKwh,x.HasDecomposition}));
                WriteCsv(zip,"reporting/monthly_generator_service_carriers.csv","source_month,generator_id,carrier,heating_conversion_kwh,cooling_conversion_kwh,dhw_conversion_kwh,intermediate_kwh,shared_auxiliary_kwh,unresolved_kwh,total_kwh,unresolved_receipts",GeneratorServiceTrace.Monthly(GeneratorServiceTrace.All(r),execution.Calendar).Select(x=>new object?[]{x.SourceMonth,x.GeneratorId,x.Carrier,x.HeatingKwh,x.CoolingKwh,x.DhwKwh,x.IntermediateKwh,x.SharedAuxiliaryKwh,x.UnresolvedKwh,x.TotalKwh,x.UnresolvedReceipts}));
            }
            File.Move(temp,target);return target;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
