using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using S=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedNwgSecondarySettlement;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Native Eq.74/38 upstream extraction, with no local generator assessment.
/// Source-open pending ordinary shared network materialization. Explicit local networks only;
/// default lengths, common pipe allocation, absent air treatment, and unresolved pumps must not be inferred.</summary>
public static class H5056NativeNwgUpstream
{
    public sealed record LocalReceipt(H5056NativeGeneratorIdentity Owner,string SourceId,
        MonthlyValues<EnergyKWh> RequiredHeating,MonthlyValues<EnergyKWh> RequiredDhw,
        MonthlyValues<EnergyKWh> HeatingEmission,MonthlyValues<EnergyKWh> HeatingDistribution,
        MonthlyValues<EnergyKWh> ConditionedHeatingDistribution,MonthlyValues<EnergyKWh> DhwEmission,
        MonthlyValues<EnergyKWh> DhwDistribution,MonthlyValues<EnergyKWh> DhwStorage,
        MonthlyValues<EnergyKWh> HeatingRecovery,MonthlyValues<EnergyKWh> DhwRecovery,
        H5056AirHeatingCalculation AirHeating,MonthlyValues<EnergyKWh> DhwDistributionAuxiliary,
        MonthlyValues<EnergyKWh> DhwExchangerAuxiliary,MonthlyValues<EnergyKWh> DhwStorageAuxiliary,
        IReadOnlyList<double> HeatingDays,IReadOnlyList<double> UsageDays,double DailyHeatingHours,
        MonthlyValues<TemperatureCelsius> CircuitMean,H5056DhwLossDiagnostics? DhwDiagnostics,
        H5056HeatingDistributionDiagnostics DistributionDiagnostics,IReadOnlyList<double> Utilization,
        MonthlyValues<EnergyKWh> BaseGains,IReadOnlyList<double> HeatingFractions)
    {
        // RequiredDhw retains the native local gross inlet when the common exchanger owns the credit.
        // This optional analytical share is the actual allocated common-service generator inlet.
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public MonthlyValues<EnergyKWh>? AllocatedCommonDhwInlet {get;init;}
        public bool GeneratorEvaluated=>false;
        public bool StatutoryAdmission=>false;
    }
    public sealed record ZoneInput(EawUseZone Zone,ResolvedUsageProfile Profile,H5056HeatingDhwDefinition Definition,
        H5056ZonePreBalanceResult PreBalance,ZoneMonthlyDemandResult Demand,H5056ZoneHeatingPeriodResult Period,
        double TransmissionWattsPerKelvin,MonthlyValues<ThermalConductanceWattsPerKelvin> Ventilation,
        H5057ZoneResult? Rlt,H5057RltDefinition? RltDefinition);
    // These identities belong to explicitly authored independent local circuits, never generated from the zone ID.
    public sealed record LocalNetwork(ZoneId ZoneId,string HeatingCircuitId,string DhwCircuitId,string SourceId,
        string? HeatingPumpId,string? DhwExchangerPumpId,double HeatingPumpRatedKw,IReadOnlyList<double> HeatingPumpHours);
    public sealed record BuildingReceipt(IReadOnlyList<LocalReceipt> Local,S.Receipt Generation,
        IReadOnlyList<LocalNetwork> Networks,MonthlyValues<EnergyKWh> HeatingPumpRecoveryReceipt)
    {
        public bool StatutoryAdmission=>false;
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5056CanonicalNwgCommonServices.DirectDhwReceipt? CommonDirectDhw {get;init;}
    }
    private static void Need(bool b,string msg){if(!b)throw new InvalidOperationException("RC2HF5 native upstream: "+msg);}
    private static bool Text(string? x)=>!string.IsNullOrWhiteSpace(x);
    private static bool N(double x)=>double.IsFinite(x)&&x>=0;
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<1e-8;
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    internal static void Scope(H5056HeatingDhwDefinition d)
    {
        Need(d.Preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35 && d.NativeGeneratorIdentity is {Kind:H5056GeneratorKind.DistrictHeating,Carrier:H5056EnergyCarrier.DistrictHeat,ServesHeating:true,ServesDhw:true} && d.DirectEquipmentRows is null && d.StorageTopology.Count==0 && d.HeatingStorageAuthoring is null && d.AnnexCProjectPlant is null && d.DhwTopology is {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,LossInput:{StorageType:H5056DhwStorageType.None,HasCirculation:false,SystemUnitCount:1}} && d.DhwTopology.GeneratorPhysicalId==d.NativeGeneratorIdentity.GeneratorId && d.GeneratorClassification is {GeneratorKind:H5056GeneratorKind.DistrictHeating,Fuel:H5056EnergyCarrier.DistrictHeat},"only storage-free native NWG district secondary scope");
        d.NativeGeneratorIdentity!.Validate();
    }
    /// <summary>Returns a non-posting diagnostic receipt from the original full-system pre-generation code. No independent generator is evaluated.</summary>
    public static LocalReceipt Capture(ZoneInput z,ClimateResult climate)=>Capture(z,climate,false);
    private static LocalReceipt Capture(ZoneInput z,ClimateResult climate,bool commonDirectDhw)
    {
        var d=z.Definition; Scope(d);
        Need(d.ZoneId==z.Zone.Id&&d.NativeGeneratorIdentity!.ZoneId==z.Zone.Id&&z.PreBalance.ZoneId==d.ZoneId&&z.Demand.ZoneId==d.ZoneId&&z.PreBalance.UsageProfileId==z.Profile.Id&&z.Profile.Group==UsageProfileGroup.NonResidential&&N(z.TransmissionWattsPerKelvin)&&z.Ventilation.ToArray().All(N),"incompatible zone/profile or conductance");
        var nativePre=new H5056HeatingDhwCalculator().CalculateZonePreBalance(z.Zone,z.Profile,z.PreBalance.ReferenceFloorAreaSquareMetres,d);
        Need(nativePre.UsefulDhwHeatDemandKilowattHours.ToArray().SequenceEqual(z.PreBalance.UsefulDhwHeatDemandKilowattHours.ToArray())&&nativePre.RecoverableDhwLossesKilowattHours.ToArray().SequenceEqual(z.PreBalance.RecoverableDhwLossesKilowattHours.ToArray()),"DHW pre-balance does not match local physical definition");
        H5056HeatingPeriodCalculator.RequireCanonicalPeriod(z.Demand,z.PreBalance,z.Period,climate);
        Need((z.Rlt is null)==(z.RltDefinition is null),"incomplete air-treatment handoff");
        if(z.Rlt is not null)Need(z.Rlt.ZoneId==d.ZoneId&&z.Rlt.VentilationId==z.RltDefinition!.VentilationId,"air-treatment owner mismatch");
        var air=H5056AirHeatingCalculator.Resolve(z.Rlt,z.RltDefinition);
        Need(air.SourceClosed&&air.DirectSupply.AnnualSum==0&&air.FrostProtectionElectricity.AnnualSum==0,"only native indirect or absent air treatment admitted");
        return new H5056FullSystemCalculator().CaptureUpstream(z.PreBalance,z.Demand,d,climate,z.Profile,z.Period,z.TransmissionWattsPerKelvin,z.Ventilation,air,commonDirectDhw);
    }
    /// <summary>Connect native local receipts to HF4 once. Shared pipe sections are not admitted until a source-exact allocation exists.
    /// No numeric energy vectors are supplied by the caller. Pump hours are explicit independent normative operation evidence.</summary>
    public static BuildingReceipt Calculate(IReadOnlyList<ZoneInput> zones,ClimateResult climate,IReadOnlyList<LocalNetwork> networks,
        IReadOnlyList<S.CommonHeatingPump> commonPumps,string timebaseSource)=>CalculateCore(zones,climate,networks,commonPumps,timebaseSource,null);
    internal static BuildingReceipt CalculateCore(IReadOnlyList<ZoneInput> zones,ClimateResult climate,IReadOnlyList<LocalNetwork> networks,
        IReadOnlyList<S.CommonHeatingPump> commonPumps,string timebaseSource,H5056CanonicalNwgCommonServices.DirectDhwReceipt? commonDhw)
    {
        Need(zones.Count>=2&&zones.Select(z=>z.Zone.Id).Distinct().Count()==zones.Count&&networks.Count==zones.Count&&networks.Select(n=>n.ZoneId).ToHashSet().SetEquals(zones.Select(z=>z.Zone.Id))&&Text(timebaseSource),"exact owner roster required");
        if(commonDhw is not null)Need(networks.All(n=>n.DhwCircuitId==commonDhw.CircuitId&&n.DhwExchangerPumpId is null),"common DHW cannot compete with local circuit or pump");
        var ids=networks.SelectMany(n=>new[]{n.HeatingCircuitId,commonDhw is null?n.DhwCircuitId:null,n.HeatingPumpId,n.DhwExchangerPumpId}).Where(x=>x is not null).Concat(commonPumps.Select(p=>p.DeviceId)).Concat(commonDhw is null?Array.Empty<string>():new[]{commonDhw.CircuitId,commonDhw.ExchangerPumpId}).ToArray();
        Need(ids.All(Text)&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length&&networks.All(n=>Text(n.HeatingCircuitId)&&Text(n.DhwCircuitId)&&Text(n.SourceId))&&networks.Select(n=>n.SourceId).Distinct(StringComparer.Ordinal).Count()==networks.Count,"duplicate or missing distribution/pump identities");
        var receipts=new List<LocalReceipt>();var aux=new List<S.Auxiliary>();var inlets=new List<S.LocalInlet>();
        foreach(var z in zones.OrderBy(z=>z.Zone.Id.Value,StringComparer.Ordinal))
        {
            var d=z.Definition; Scope(d);var n=networks.Single(n=>n.ZoneId==z.Zone.Id);
            var h=d.HeatingDistributionAuthoring;var w=d.DhwTopology!.LossInput;
            Need(h is {DistributionLengthMetres:>=0,RiserLengthMetres:>=0,BranchLengthMetres:>=0,SharedTwoPipeDistribution:false} && w is {DistributionLengthMetres:>=0,RiserLengthMetres:>=0,BranchLengthMetres:>=0} && !w.GrossFloorAreaPerSystemSquareMetres.HasValue && !w.LocalStorageUnitCount.HasValue,"default or shared distribution lengths unresolved");
            Need(n.HeatingPumpHours.Count==12&&n.HeatingPumpHours.All(N)&&N(n.HeatingPumpRatedKw),"invalid pump operation");
            var r=Capture(z,climate,commonDhw is not null);receipts.Add(r);
            if(commonDhw is not null)
            {
                var cp=commonDhw.PreBalance.Zones.Single(p=>p.ZoneId==z.Zone.Id);
                Need(cp.UsefulDhwHeatDemandKilowattHours.ToArray().SequenceEqual(z.PreBalance.UsefulDhwHeatDemandKilowattHours.ToArray())&&cp.RecoverableDhwLossesKilowattHours.ToArray().SequenceEqual(z.PreBalance.RecoverableDhwLossesKilowattHours.ToArray()),"common DHW prebalance changed");
                // Local gross Eq38 receipts are used only for conservative analytical shares.
                // The building-level Eq38 and its one pump purchase remain authoritative.
                Need(r.DhwExchangerAuxiliary.AnnualSum==0&&r.DhwDistribution.AnnualSum==0&&r.DhwStorage.AnnualSum==0,"unexpected local common-DHW purchase/loss");
            }
            Need(r.DhwDiagnostics is not null&&r.DhwStorage.AnnualSum==0&&r.DhwStorageAuxiliary.AnnualSum==0&&r.DhwDistributionAuxiliary.AnnualSum==0,"unsupported DHW storage/circulation auxiliary");
            Need(Enumerable.Range(0,12).All(m=>r.AirHeating.IndirectSupply[m]<=r.RequiredHeating[m]),"Eq188 exceeds Eq74; cannot allocate room residual");
            Need(Enumerable.Range(0,12).All(m=>n.HeatingPumpHours[m]<=r.HeatingDays[m]*24.0),"local pump hours outside heating period");
            Need(n.HeatingPumpId is not null ? n.HeatingPumpRatedKw>0 : n.HeatingPumpRatedKw==0&&n.HeatingPumpHours.All(x=>x==0),"explicit local pump identity required");
            Need(n.DhwExchangerPumpId is not null ? r.DhwExchangerAuxiliary.AnnualSum>0 : r.DhwExchangerAuxiliary.AnnualSum==0,"native DHW exchanger auxiliary ownership unresolved");
            if(n.HeatingPumpId is not null)aux.Add(new(n.HeatingPumpId,n.SourceId+":H-PUMP",S.Service.Heating,V(m=>K.Eq243HydronicHeatingPumpAuxiliary(n.HeatingPumpRatedKw,n.HeatingPumpHours[m]))));
            if(n.DhwExchangerPumpId is not null)aux.Add(new(n.DhwExchangerPumpId,n.SourceId+":DHW-PUMP",S.Service.Dhw,r.DhwExchangerAuxiliary));
            inlets.Add(new(r.Owner,n.SourceId+":INLET",r.RequiredHeating,r.AirHeating.IndirectSupply,r.RequiredDhw));
        }
        if(commonDhw is not null)
        {
            var gross=V(m=>receipts.Sum(r=>r.RequiredDhw[m]));
            Need(Enumerable.Range(0,12).All(m=>Near(gross[m],commonDhw.Useful[m]+commonDhw.CommonLosses.EmissionLosses[m])),"common DHW gross receipt mismatch");
            for(int i=0;i<inlets.Count;i++)
            {
                var local=inlets[i];var r=receipts[i];
                // Account for clipping at the common service boundary, never per-zone clipping.
                var share=V(m=>gross[m]==0?0:commonDhw.RequiredDhw[m]*r.RequiredDhw[m]/gross[m]);
                inlets[i]=local with{PreparedDhw=share};
                receipts[i]=r with{AllocatedCommonDhwInlet=share};
            }
            Need(Enumerable.Range(0,12).All(m=>Near(inlets.Sum(l=>l.PreparedDhw[m]),commonDhw.RequiredDhw[m])),"common DHW allocation mismatch");
            aux.Add(new(commonDhw.ExchangerPumpId,commonDhw.SourceId+":DHW-PUMP",S.Service.Dhw,commonDhw.ExchangerAuxiliary));
        }
        var first=receipts[0];var profile=zones[0].Profile;
        Need(receipts.All(r=>r.HeatingDays.SequenceEqual(first.HeatingDays)&&r.UsageDays.SequenceEqual(first.UsageDays)&&Near(r.DailyHeatingHours,first.DailyHeatingHours)&&r.CircuitMean.ToArray().Zip(first.CircuitMean.ToArray()).All(x=>Near(x.First,x.Second))&&r.DhwDiagnostics!.MeanPipeTemperatureCelsius.ToArray().Zip(first.DhwDiagnostics!.MeanPipeTemperatureCelsius.ToArray()).All(x=>Near(x.First,x.Second)))&&zones.All(z=>Near(z.Profile.HeatingSetpointCelsius,profile.HeatingSetpointCelsius)&&Near(z.Profile.DailyDhwHeatDemandWhPerSquareMetre,profile.DailyDhwHeatDemandWhPerSquareMetre)),"common generation timebase not resolved; no averaging or calendar substitution");
        var t=new S.Timebase(first.HeatingDays,first.UsageDays,first.DailyHeatingHours,first.CircuitMean.ToArray(),climate.MonthlyOutdoorTemperatureCelsius.ToArray(),first.DhwDiagnostics!.MeanPipeTemperatureCelsius.ToArray(),zones.Sum(z=>z.PreBalance.ReferenceFloorAreaSquareMetres),profile.DailyDhwHeatDemandWhPerSquareMetre,profile.HeatingSetpointCelsius,timebaseSource);
        var settled=S.Calculate(zones.Select(z=>z.Definition).ToArray(),inlets,t,aux,commonPumps);
        // Eq22/24 are separately reported; do not insert pump heat into Eq19/Eq74 a second time.
        var recovery=V(m=>K.Eq22HeatingPumpRecoveredHeat(settled.Months[m].HeatingAuxiliary));
        return new(receipts.AsReadOnly(),settled,networks.ToArray(),recovery){CommonDirectDhw=commonDhw};
    }
}
