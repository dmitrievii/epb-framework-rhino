using System.Collections.ObjectModel;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// EN 16798-5-1:2017-12 physical AHU energy operators coupled to EN 16798-7 actual
/// mechanical flow receipts. This is a READ-ONLY physical ledger, NOT an independent
/// H5057/H5050 final-energy posting. National reconciliation requires exact equipment IDs.
/// All equipment coefficients and air states are source-supplied, never inferred from
/// EN 16798-1 required flow or the H5057 monthly national result.
/// </summary>
public static class En16798Part51NativeHourlyAhuEnergy
{
    public sealed record HourInput(
        string ZoneId, string Scenario, int Hour, string AhuId, string Source,
        double AirDensityKgM3, double AirSpecificHeatKwhKgK,
        double SupplyFanPressurePa, double ExtractFanPressurePa,
        double SupplyFanEfficiency, double ExtractFanEfficiency,
        double PreCoilTemperatureC, double PostCoolingTemperatureC,
        double RequiredPostHeatingTemperatureC, double HumidifierSupplyTemperatureChangeK,
        double PreCoolingHumidityRatio, double PostCoolingHumidityRatio, double PostHumidifierHumidityRatio,
        double EvaporationEnthalpyKwhKg,
        double HeatRecoveryAuxiliaryKwh, double FrostPreheaterEnergyKwh,
        double ControlsAuxiliaryKwh,
        double MechanicalSupplyTemperatureC);

    public sealed record HourReceipt(
        string ZoneId, string Scenario, int Hour, string AhuId, string Source,
        double MechanicalSupplyM3H, double MechanicalExtractM3H,
        double SupplyFanElectricKwh, double ExtractFanElectricKwh,
        double CoolingCoilRemovedKwh, double HeatingCoilRequiredKwh,
        double HumidificationWaterDemandKg, double AuxiliaryKwh,
        string Provenance)
    {
        public double FanElectricKwh => SupplyFanElectricKwh + ExtractFanElectricKwh;
        public double TotalElectricAuxiliaryAndFansKwh => FanElectricKwh + AuxiliaryKwh;
    }

    private static double Number(double x, string n, bool nonnegative=false)
    {
        if (!double.IsFinite(x) || (nonnegative && x < 0)) throw new ArgumentOutOfRangeException(n);
        return x;
    }
    private static double Positive(double x, string n)
    {
        if (!double.IsFinite(x) || x <= 0) throw new ArgumentOutOfRangeException(n);
        return x;
    }
    private static string Identifier(string s, string n)
    {
        if(string.IsNullOrWhiteSpace(s)) throw new ArgumentException("HOLD: missing physical AHU identity/provenance: " + n);
        return s;
    }

    /// <summary>Eq. (72): fan power, actual m3/h * Pa / eta * h / 3,600,000.</summary>
    public static double FanElectricKwh(double supplyM3H,double extractM3H,double supplyPa,double extractPa,
        double supplyEfficiency,double extractEfficiency,double intervalHours)
        => (Number(supplyM3H,nameof(supplyM3H),true)*Number(supplyPa,nameof(supplyPa),true)/Positive(supplyEfficiency,nameof(supplyEfficiency))+
            Number(extractM3H,nameof(extractM3H),true)*Number(extractPa,nameof(extractPa),true)/Positive(extractEfficiency,nameof(extractEfficiency))) *
            Number(intervalHours,nameof(intervalHours),true)/3600000d;

    /// <summary>Eq. (73), manufacturer-factor-sourced, not inferred.</summary>
    public static double FanEfficiency(double nominal,double characteristicFactor)
        => Positive(nominal,nameof(nominal))*Positive(characteristicFactor,nameof(characteristicFactor));

    /// <summary>Eq. (76): signed geothermal preconditioning; explicit current outdoor fraction.</summary>
    public static double GroundExchangeKwh(double rho,double cp,double volumeM3H,double outdoorFraction,
        double groundOutletC,double outdoorC,double hours)
        => Positive(rho,nameof(rho))*Positive(cp,nameof(cp))*Number(volumeM3H,nameof(volumeM3H),true)*
            Number(outdoorFraction,nameof(outdoorFraction))*(Number(groundOutletC,nameof(groundOutletC))-
            Number(outdoorC,nameof(outdoorC)))*Number(hours,nameof(hours),true);

    /// <summary>Eq. (78): required heating without recovery; does not imply generator fuel.</summary>
    public static double HeatingWithoutRecoveryKwh(double rho,double cp,double volumeM3H,double targetC,
        double humidifierDeltaK,double outdoorC,double hours)
        => Math.Max(0,Positive(rho,nameof(rho))*Positive(cp,nameof(cp))*Number(volumeM3H,nameof(volumeM3H),true)*
            (Number(targetC,nameof(targetC))+Number(humidifierDeltaK,nameof(humidifierDeltaK))-
            Number(outdoorC,nameof(outdoorC)))*Number(hours,nameof(hours),true));

    /// <summary>Eq. (79): signed recirculation energy, not additive with coil energy.</summary>
    public static double RecirculationKwh(double rho,double cp,double extractM3H,double outdoorFraction,
        double extractTemperatureC,double outdoorTemperatureC,double hours)
        => Positive(rho,nameof(rho))*Positive(cp,nameof(cp))*Number(extractM3H,nameof(extractM3H),true)*
            (1-Number(outdoorFraction,nameof(outdoorFraction)))*
            (Number(extractTemperatureC,nameof(extractTemperatureC))-Number(outdoorTemperatureC,nameof(outdoorTemperatureC)))*
            Number(hours,nameof(hours),true);

    /// <summary>Eq. (80): signed sensible + latent cooling-coil required removal, no clipping.</summary>
    public static double CoolingCoilKwh(double rho,double cp,double volumeM3H,double inletC,double outletC,
        double evaporationKwhKg,double inletX,double outletX,double hours)
        => Number(volumeM3H,nameof(volumeM3H),true)*Positive(rho,nameof(rho))*
           (Positive(cp,nameof(cp))*(Number(inletC,nameof(inletC))-Number(outletC,nameof(outletC)))+
            Positive(evaporationKwhKg,nameof(evaporationKwhKg))*(Number(inletX,nameof(inletX),true)-Number(outletX,nameof(outletX),true)))*
            Number(hours,nameof(hours),true);

    /// <summary>Eq. (83): humidity-ratio difference is signed, allowing explicit diagnostics.</summary>
    public static double HumidificationWaterKg(double volumeM3H,double rho,double postHumidifierX,double postCoolerX,double hours)
        => Number(volumeM3H,nameof(volumeM3H),true)*Positive(rho,nameof(rho))*
           (Number(postHumidifierX,nameof(postHumidifierX),true)-Number(postCoolerX,nameof(postCoolerX),true))*
           Number(hours,nameof(hours),true);

    /// <summary>Eq. (84): reference heating-coil energy after cooling and humidifier change.</summary>
    public static double HeatingCoilKwh(double rho,double cp,double volumeM3H,double requiredHeatedC,
        double humidifierDeltaK,double postCoolingC,double hours)
        => Positive(rho,nameof(rho))*Positive(cp,nameof(cp))*Number(volumeM3H,nameof(volumeM3H),true)*
           (Number(requiredHeatedC,nameof(requiredHeatedC))+Number(humidifierDeltaK,nameof(humidifierDeltaK))-
            Number(postCoolingC,nameof(postCoolingC)))*Number(hours,nameof(hours),true);

    /// <summary>Eq. (87): only independently identified NON-FAN auxiliary consumers.</summary>
    public static double AuxiliaryKwh(double heatRecoveryKwh,double frostProtectionKwh,double controlsKwh)
        => Number(heatRecoveryKwh,nameof(heatRecoveryKwh),true)+
           Number(frostProtectionKwh,nameof(frostProtectionKwh),true)+
           Number(controlsKwh,nameof(controlsKwh),true);

    public static HourReceipt Evaluate(HourInput input, En16798Part7Iso52016Coupling.HourBoundary physicalFlow,
        double intervalHours, double flowToleranceM3H=1e-6)
    {
        ArgumentNullException.ThrowIfNull(input); ArgumentNullException.ThrowIfNull(physicalFlow);
        Identifier(input.ZoneId,nameof(input.ZoneId));Identifier(input.Scenario,nameof(input.Scenario));
        Identifier(input.AhuId,nameof(input.AhuId));Identifier(input.Source,nameof(input.Source));
        if(input.Hour<0 || input.ZoneId!=physicalFlow.Airflow.ZoneId ||
           input.Scenario!=physicalFlow.Airflow.Scenario || input.Hour!=physicalFlow.Airflow.Hour)
            throw new InvalidOperationException("HOLD: AHU vs EN16798-7 hour/zone/scenario lineage mismatch.");
        if (input.Source is not { } source || !(source.StartsWith("MODEL:",StringComparison.Ordinal)||
           source.StartsWith("MEASURED:",StringComparison.Ordinal)||source.StartsWith("PRODUCT:",StringComparison.Ordinal)))
            throw new InvalidOperationException("HOLD: missing independently identified AHU source.");
        var supplied=physicalFlow.Airflow.MechanicalSupplyM3H;
        var extracted=physicalFlow.Airflow.MechanicalExtractM3H;
        if(!double.IsFinite(supplied)||!double.IsFinite(extracted)||supplied<0||extracted<0)
            throw new InvalidOperationException("HOLD: invalid EN16798-7 source-volume receipts.");
        if(Math.Abs(input.MechanicalSupplyTemperatureC-physicalFlow.MechanicalSupplyTemperatureC)>1e-6)
            throw new InvalidOperationException("HOLD: AHU mechanical supply temperature differs from ISO52016 actual boundary.");
        Number(flowToleranceM3H,nameof(flowToleranceM3H),true);
        // EN 16798-7 mechanical categories are the ONLY admitted source for AHU fan volumes.
        var qSup=physicalFlow.Airflow.Receipts.Where(x=>x.Category==En16798Part7Method1Expanded.PathCategory.MechanicalSupply && x.SignedMassKgH>0)
            .Sum(x=>x.SignedVolumeM3H);
        var qExt=-physicalFlow.Airflow.Receipts.Where(x=>x.Category==En16798Part7Method1Expanded.PathCategory.MechanicalExtract && x.SignedMassKgH<0)
            .Sum(x=>x.SignedVolumeM3H);
        if(Math.Abs(qSup-supplied)>flowToleranceM3H || Math.Abs(qExt-extracted)>flowToleranceM3H)
            throw new InvalidOperationException("HOLD: mechanical actual-flow receipts do not match pressure-network category totals.");
        var rho=Positive(input.AirDensityKgM3,nameof(input.AirDensityKgM3));
        var cp=Positive(input.AirSpecificHeatKwhKgK,nameof(input.AirSpecificHeatKwhKgK));
        var hours=Positive(intervalHours,nameof(intervalHours));
        var fs=FanElectricKwh(qSup,0,input.SupplyFanPressurePa,0,input.SupplyFanEfficiency,1,hours);
        var fe=FanElectricKwh(0,qExt,0,input.ExtractFanPressurePa,1,input.ExtractFanEfficiency,hours);
        var cooling=CoolingCoilKwh(rho,cp,qSup,input.PreCoilTemperatureC,input.PostCoolingTemperatureC,
            input.EvaporationEnthalpyKwhKg,input.PreCoolingHumidityRatio,input.PostCoolingHumidityRatio,hours);
        var heating=HeatingCoilKwh(rho,cp,qSup,input.RequiredPostHeatingTemperatureC,
            input.HumidifierSupplyTemperatureChangeK,input.PostCoolingTemperatureC,hours);
        var aux=AuxiliaryKwh(input.HeatRecoveryAuxiliaryKwh,input.FrostPreheaterEnergyKwh,input.ControlsAuxiliaryKwh);
        var humidWater=HumidificationWaterKg(qSup,rho,input.PostHumidifierHumidityRatio,input.PostCoolingHumidityRatio,hours);
        return new HourReceipt(input.ZoneId,input.Scenario,input.Hour,input.AhuId,input.Source,
            qSup,qExt,fs,fe,cooling,heating,humidWater,aux,
            "EN16798-7:PHYSICAL_MECHANICAL_ONLY+EN16798-5-1:EQ72/EQ80/EQ84/EQ87:NON_ADDITIVE:H5057_H5050_HOLD");
    }

    public sealed record YearAudit(int Hours, int PhysicalDevices, double FanKwh, double CoilHeatKwh,
        double CoilCoolKwh, double AuxiliaryKwh, IReadOnlyDictionary<string,double> FanByAhuKwh,
        string NationalPostingStatus);

    public static YearAudit AuditYear(
        IReadOnlyDictionary<string,IReadOnlyList<HourInput>> inputByZone,
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>> physicalByZone,
        IReadOnlyList<double> durationHours)
    {
        ArgumentNullException.ThrowIfNull(inputByZone); ArgumentNullException.ThrowIfNull(physicalByZone);
        ArgumentNullException.ThrowIfNull(durationHours);
        if(durationHours.Count==0 || inputByZone.Count!=physicalByZone.Count ||
           physicalByZone.Keys.Any(id=>!inputByZone.ContainsKey(id)))
            throw new InvalidOperationException("HOLD: complete hourly AHU source for every physical EN16798-7 zone required.");
        var deviceSources=new Dictionary<string,string>(StringComparer.Ordinal);
        var ownerByDevice=new Dictionary<string,string>(StringComparer.Ordinal);
        string? globalScenario=null;
        var byDevice=new Dictionary<string,double>(StringComparer.Ordinal);
        double fans=0,heat=0,cool=0,aux=0;
        foreach(var (zone,physical) in physicalByZone)
        {
            var series=inputByZone[zone];
            string? frozenAhuId=null;
            if(series is null||series.Count!=durationHours.Count||physical.Count!=durationHours.Count)
                throw new InvalidOperationException("HOLD: incomplete AHU/airflow time axis for " + zone);
            for(var h=0;h<series.Count;h++)
            {
                var x=series[h];
                var v=Evaluate(x,physical[h],durationHours[h]);
                if(globalScenario is null) globalScenario=v.Scenario;
                else if(globalScenario!=v.Scenario)
                    throw new InvalidOperationException("HOLD: SITE/REFERENCE mixed within AHU calendar.");
                if(frozenAhuId is null) frozenAhuId=v.AhuId;
                else if(frozenAhuId!=v.AhuId)
                    throw new InvalidOperationException("HOLD: physical AHU identity changes within zone calendar.");
                if(!ownerByDevice.TryAdd(v.AhuId,zone) && ownerByDevice[v.AhuId]!=zone)
                    throw new InvalidOperationException("HOLD: shared multi-zone AHU requires plant-level fan receipt, not sum of zone fans.");
                if(!deviceSources.TryAdd(v.AhuId,v.Source) && deviceSources[v.AhuId]!=v.Source)
                    throw new InvalidOperationException("HOLD: AHU identity source changes during year.");
                // A shared AHU appearing in two zones is NOT allowed to be counted twice.
                // Multi-zone shared fans require a dedicated plant-level solver and explicit allocation.
                var e=v.FanElectricKwh;
                byDevice[v.AhuId]=byDevice.GetValueOrDefault(v.AhuId)+e;
                fans+=e;heat+=v.HeatingCoilRequiredKwh;cool+=v.CoolingCoilRemovedKwh;aux+=v.AuxiliaryKwh;
            }
        }
        return new YearAudit(durationHours.Count,byDevice.Count,fans,heat,cool,aux,
            new ReadOnlyDictionary<string,double>(byDevice),
            "HOLD: national H5057 fan/device identity and monthly H5050 electric ownership not independently reconciled; no energy posted");
    }
    /// <summary>Independent national evidence supplied by the H5057->H5050 owner.
    /// Never synthesize a physical device identity from a zone's monthly fan total.</summary>
    public sealed record NationalFanMonth(string AhuId, string H5057SourceId,
        string H5050ComponentId, int MonthOneBased, double H5057FanKwh, double H5050PostedFanKwh);

    public sealed record NationalReconciliation(int MatchedDeviceMonths,double PhysicalFanKwh,
        double H5057FanKwh,double H5050FanKwh,string Status);

    /// <summary>Read-only month-by-month reconciliation. No writes to the native H5050 ledger.
    /// The month axis must be sourced from the ISO/AT climate calendar, never guessed from
    /// the count of hourly rows. Requires exact per-device H5057 and H5050 evidence.</summary>
    public static NationalReconciliation ReconcileNationalFanMonths(
        IReadOnlyList<HourReceipt> physical,
        IReadOnlyList<int> oneBasedMonthByHour,
        IReadOnlyList<NationalFanMonth> national,
        double toleranceKwh=1e-6)
    {
        ArgumentNullException.ThrowIfNull(physical);ArgumentNullException.ThrowIfNull(national);
        ArgumentNullException.ThrowIfNull(oneBasedMonthByHour);
        Number(toleranceKwh,nameof(toleranceKwh),true);
        if(physical.Count!=oneBasedMonthByHour.Count || physical.Count==0)
            throw new InvalidOperationException("HOLD: complete source-derived month axis required.");
        if(oneBasedMonthByHour.Any(m=>m<1||m>12))
            throw new InvalidOperationException("HOLD: invalid national month/calendar source.");
        var phys=new Dictionary<(string,int),double>();
        var seen=new HashSet<(string,int)>();
        for(int i=0;i<physical.Count;i++)
        {
            var r=physical[i];
            if(r.Hour!=i || !seen.Add((r.AhuId,r.Hour)))
                throw new InvalidOperationException("HOLD: duplicate or noncontiguous physical AHU receipt.");
            var key=(r.AhuId,oneBasedMonthByHour[i]);
            phys[key]=phys.GetValueOrDefault(key)+r.FanElectricKwh;
        }
        var nat=new Dictionary<(string,int),NationalFanMonth>();
        var ledgerRowIds=new HashSet<string>(StringComparer.Ordinal);
        var frozenH5057=new Dictionary<string,string>(StringComparer.Ordinal);
        var frozenH5050=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var row in national)
        {
            Identifier(row.AhuId,nameof(row.AhuId));Identifier(row.H5057SourceId,nameof(row.H5057SourceId));
            Identifier(row.H5050ComponentId,nameof(row.H5050ComponentId));
            if(!row.H5057SourceId.StartsWith("H5057:",StringComparison.Ordinal)||
               !row.H5050ComponentId.StartsWith("H5050:",StringComparison.Ordinal))
                throw new InvalidOperationException("HOLD: expected native national H5057/H5050 device-row lineage.");
            if(frozenH5057.TryGetValue(row.AhuId,out var old7) && old7!=row.H5057SourceId ||
               frozenH5050.TryGetValue(row.AhuId,out var old0) && old0!=row.H5050ComponentId)
                throw new InvalidOperationException("HOLD: H5057/H5050 identity changed between device months.");
            frozenH5057[row.AhuId]=row.H5057SourceId;
            frozenH5050[row.AhuId]=row.H5050ComponentId;
            if(row.MonthOneBased<1||row.MonthOneBased>12 ||
               !nat.TryAdd((row.AhuId,row.MonthOneBased),row) ||
               !ledgerRowIds.Add(row.H5050ComponentId+":"+row.MonthOneBased))
                throw new InvalidOperationException("HOLD: duplicate national physical device/month/electrical ledger component.");
            Number(row.H5057FanKwh,nameof(row.H5057FanKwh),true);
            Number(row.H5050PostedFanKwh,nameof(row.H5050PostedFanKwh),true);
        }
        if(nat.Count!=phys.Count || phys.Keys.Any(key=>!nat.ContainsKey(key)))
            throw new InvalidOperationException("HOLD: national device-month coverage differs from actual physical source.");
        foreach(var (key,e) in phys)
        {
            var n=nat[key];
            if(Math.Abs(e-n.H5057FanKwh)>toleranceKwh || Math.Abs(e-n.H5050PostedFanKwh)>toleranceKwh)
                throw new InvalidOperationException("HOLD: EN16798-5-1 physical fan electricity not equal to H5057/H5050 device month " + key);
        }
        return new NationalReconciliation(phys.Count,phys.Values.Sum(),
            national.Sum(x=>x.H5057FanKwh),national.Sum(x=>x.H5050PostedFanKwh),
            "MATCHED_INDEPENDENT_MONTHLY_DEVICE_EVIDENCE:READ_ONLY:NO_SECOND_POSTING");
    }

}
