using IVANCALC.Eaw.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>REF7S: national conversion for explicitly allocated charging duties. A mixed
/// tank's service withdrawals do not establish which generator supplied those services.
/// The supplied charging duties and calendar must be independently established; this
/// adapter does not authorize a statutory mixed-tank service allocation.</summary>
public static class H5056SharedStorageGeneratorConversion
{
    public sealed record BoilerMonth(double AcceptedHeatKwh,double HeatingChargeKwh,double DhwChargeKwh,
        double HeatingDays,double UsageDays,double HeatingCircuitC,double OutdoorC,double DhwPipeC);
    public sealed record BoilerInput(string GeneratorId,string StorageId,int Year,H5056Section18BoilerSelector Selector,
        bool Modulating,H5056BoilerPlacement Placement,double StorageLitres,double DhwRatedKw,
        double FloorArea,double DailyDhwWhPerM2,double RoomC,double StorageMeanC,double DailyHeatingHours,
        double HigherToLowerHeatingValueFactor,string ChargeAllocationEvidence,IReadOnlyList<BoilerMonth> Months);
    public sealed record BoilerReceipt(int Month,double HeatingChargeKwh,double DhwChargeKwh,
        double HeatingLossKwh,double DhwLossKwh,double FuelKwh,H5056HeatingGenerationMonthDiagnostic Detail);
    public sealed record HeatPumpMonth(double AcceptedHeatKwh,double HeatingChargeKwh,double DhwChargeKwh,
        double HeatingDays,double HeatingSinkC,double DhwSinkC,IReadOnlyDictionary<(int Daily,int Hourly),int> Calendar)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyDictionary<int,double>? HeatingSinkByDailyClass {get;init;}
    }
    public sealed record HeatPumpInput(string GeneratorId,string StorageId,int Year,H5056PhysicalHeatPumpServices Services,
        double NominalKw,double QualityFactor,double IndoorC,double StorageLitres,bool LargeAreaEmission,
        string ChargeAllocationEvidence,IReadOnlyList<HeatPumpMonth> Months);
    public sealed record HeatPumpReceipt(int Month,double HeatingChargeKwh,double DhwChargeKwh,
        double HeatingDriveKwh,double DhwDriveKwh,double EnvironmentalHeatKwh,double SourceAuxiliaryKwh,
        IReadOnlyList<H5056CrossClassReceipt> Intervals);

    /// <summary>Comparative combined-service calendar, using the existing H5056 interval operator.
    /// No source temperature, COP or service allocation is inferred from mixed tank withdrawals.</summary>
    public static IReadOnlyList<HeatPumpReceipt> ConvertHeatPump(HeatPumpInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if(string.IsNullOrWhiteSpace(input.GeneratorId)||string.IsNullOrWhiteSpace(input.StorageId)||
           input.GeneratorId==input.StorageId||string.IsNullOrWhiteSpace(input.ChargeAllocationEvidence)||
           input.Services is null||input.Services.EffectiveBackup is not null||input.Year is <1900 or >2200||
           input.Months is not {Count:12}||new[]{input.NominalKw,input.QualityFactor,input.StorageLitres}.Any(x=>!double.IsFinite(x)||x<=0)||
           !double.IsFinite(input.IndoorC)||input.IndoorC<=-273.15||input.Services.SourceAuxiliary is null)
            throw new InvalidOperationException("REF7T-HP-CONTRACT: explicit independent single HP, combined charging and COP boundary required");
        input.Services.Validate(input.Services.Family);
        var auxiliaryPower=input.Services.SourceAuxiliary.ResolvePower(input.Services.SourceKind);
        var result=new List<HeatPumpReceipt>();
        for(int i=0;i<12;i++){
            var m=input.Months[i];var days=DateTime.DaysInMonth(input.Year,i+1);
            if(m is null||m.Calendar is null||m.Calendar.Count==0||m.Calendar.Values.Any(x=>x<=0)||
               m.Calendar.Values.Sum(x=>(long)x)!=days*24L||new[]{m.AcceptedHeatKwh,m.HeatingChargeKwh,m.DhwChargeKwh,m.HeatingDays}.Any(x=>!double.IsFinite(x)||x<0)||
               !EawThermalServiceBalance.PartitionCloses(m.AcceptedHeatKwh,new[]{m.HeatingChargeKwh,m.DhwChargeKwh},1e-8,1e-8)|| (m.HeatingDays!=0 && m.HeatingDays!=days)||
               (m.HeatingDays==0&&m.HeatingChargeKwh>0)||!double.IsFinite(m.HeatingSinkC)||!double.IsFinite(m.DhwSinkC))
                throw new InvalidOperationException("REF7T-HP-ALLOCATION: complete monthly calendar and independently allocated charging duties required");
            if(m.HeatingSinkByDailyClass is {} sinks && (!sinks.Keys.ToHashSet().SetEquals(m.Calendar.Keys.Select(x=>x.Daily)) ||
                sinks.Values.Any(x=>!double.IsFinite(x)||x<input.IndoorC)))
                throw new InvalidOperationException("REF7Y: source-resolved sink map must cover exactly the executed daily classes.");
            var cells=H5056HeatPumpGenerationCalculator.CalculateStorageChargingMonth(input,m,i+1);
            var h=cells.Sum(x=>x.Heat);var w=cells.Sum(x=>x.Dhw);var eh=cells.Sum(x=>x.HeatingDrive);var ew=cells.Sum(x=>x.DhwDrive);
            var source=m.AcceptedHeatKwh-eh-ew;var aux=auxiliaryPower*cells.Sum(x=>x.HeatingHours+x.DhwHours);
            if(!Close(h,m.HeatingChargeKwh)||!Close(w,m.DhwChargeKwh)||!double.IsFinite(source)||source< -1e-8||!double.IsFinite(aux)||aux<0)
                throw new InvalidOperationException("REF7T-HP-BALANCE: conversion failed");
            result.Add(new(i+1,h,w,eh,ew,Math.Max(0,source),aux,cells));
        }
        return result.AsReadOnly();
    }

    private static bool Close(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    public static IReadOnlyList<BoilerReceipt> ConvertCombinedBoiler(BoilerInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if(string.IsNullOrWhiteSpace(input.GeneratorId)||string.IsNullOrWhiteSpace(input.StorageId)||
           input.GeneratorId==input.StorageId||string.IsNullOrWhiteSpace(input.ChargeAllocationEvidence)||
           input.Selector is null||input.Year is <1900 or >2200||input.Months is not {Count:12}||!Enum.IsDefined(input.Placement)||
           new[]{input.StorageLitres,input.DhwRatedKw,input.FloorArea,input.DailyDhwWhPerM2,input.DailyHeatingHours,input.HigherToLowerHeatingValueFactor}.Any(x=>!double.IsFinite(x)||x<=0)||
           input.DailyHeatingHours>24||input.DhwRatedKw>input.Selector.NominalPowerKilowatts||!double.IsFinite(input.RoomC)||!double.IsFinite(input.StorageMeanC))
            throw new InvalidOperationException("REF7S-BOILER-CONTRACT: explicit independent equipment, service rating and allocation required");
        var defaults=H5056Section18BoilerDefaultCatalog.Resolve(input.Selector);
        if(input.Selector.BoilerFamily==H5056Section18BoilerFamily.CombinationInstantaneous||defaults.EfficiencyAtThirtyPercent is null)
            throw new InvalidOperationException("REF7S-BOILER-CONTRACT: stored combined boiler requires compatible table row with printed part-load data");
        for(int i=0;i<12;i++){
            var m=input.Months[i];var days=DateTime.DaysInMonth(input.Year,i+1);
            if(m is null||new[]{m.AcceptedHeatKwh,m.HeatingChargeKwh,m.DhwChargeKwh,m.HeatingDays,m.UsageDays}.Any(x=>!double.IsFinite(x)||x<0)||
                !EawThermalServiceBalance.PartitionCloses(m.AcceptedHeatKwh,new[]{m.HeatingChargeKwh,m.DhwChargeKwh},1e-8,1e-8)||m.HeatingDays>days||m.UsageDays>days||
                m.HeatingChargeKwh>m.HeatingDays*input.DailyHeatingHours*input.Selector.NominalPowerKilowatts+1e-8||
                m.DhwChargeKwh>m.UsageDays*24*input.DhwRatedKw+1e-8||
                m.AcceptedHeatKwh>days*24*input.Selector.NominalPowerKilowatts+1e-8||
                !double.IsFinite(m.HeatingCircuitC)||!double.IsFinite(m.OutdoorC)||!double.IsFinite(m.DhwPipeC))
                throw new InvalidOperationException("REF7S-BOILER-ALLOCATION: independent service charges must sum to the accepted heat and fit the calendar and ratings");
        }
        var r=defaults.Row;
        var fuel=input.Selector.FuelClass switch {H5056Section18FuelClass.Gaseous=>H5056BoilerFuel.Gas,H5056Section18FuelClass.Liquid=>H5056BoilerFuel.Oil,H5056Section18FuelClass.Solid=>H5056BoilerFuel.Solid,_=>throw new InvalidOperationException("REF7S-BOILER-FUEL")};
        var row=new H5056HeatingGenerationInput(H5056HeatingGenerationRoute.CombinedBoiler,1,input.Selector.NominalPowerKilowatts,input.Modulating,input.Placement,fuel,
            r.A,r.B,r.C!.Value,r.D!.Value,r.E,r.F,0,true,true,H5056CombinedBoilerDhwTemperatureBasis.StorageMeanTemperatureTable16,defaults.SourceNote);
        double[] Get(Func<BoilerMonth,double> f)=>input.Months.Select(f).ToArray();
        var h=Get(m=>m.HeatingChargeKwh);var w=Get(m=>m.DhwChargeKwh);
        var calculated=H5056HeatingGenerationCalculator.Calculate(row,h,w,h,Get(m=>m.HeatingDays),Get(m=>m.UsageDays),input.DailyHeatingHours,
            Get(m=>m.HeatingCircuitC),Get(m=>m.OutdoorC),input.FloorArea,input.DailyDhwWhPerM2,input.RoomC,input.StorageMeanC,Get(m=>m.DhwPipeC),input.HigherToLowerHeatingValueFactor,
            resolvedDhwStorageVolumePerSystemLitres:input.StorageLitres,
            actualDhwServiceRating:new H5056ActualDhwServiceRating(input.GeneratorId,input.StorageId,input.DhwRatedKw,input.ChargeAllocationEvidence));
        return Array.AsReadOnly(Enumerable.Range(0,12).Select(i=>{
            var detail=calculated.Diagnostics.Months[i];
            var hl=calculated.HeatingGenerationLosses[i];var wl=calculated.DhwGenerationLosses[i];
            var fuelKwh=h[i]+w[i]+hl+wl;
            if(!double.IsFinite(fuelKwh)||fuelKwh<0||!Close(hl+wl,detail.CombinedGenerationLossBeforeAllocationKilowattHours))
                throw new InvalidOperationException("REF7S-BOILER-BALANCE: combined conversion failed");
            return new BoilerReceipt(i+1,h[i],w[i],hl,wl,fuelKwh,detail);
        }).ToArray());
    }
}
