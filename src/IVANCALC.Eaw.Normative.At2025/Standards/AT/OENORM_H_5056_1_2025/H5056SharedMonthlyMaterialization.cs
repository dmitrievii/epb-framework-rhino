using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using K = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
using B = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBoiler;
namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>REF9J: shared physical loss materialization and zone balance at a resolved monthly
/// timebase. Explicit accounting shares and conditioned heat destinations, not inferred.
/// No automatic heating-period resolution or statutory admission.</summary>
public static class H5056SharedMonthlyMaterialization
{
    public sealed record Share(ZoneId ZoneId,double Fraction);
    public sealed record Component(string Id,IReadOnlyList<Share> Shares,ZoneId? HeatRecipient,string Source);
    // Transfer and base gains already multiplied by zone heating-period fraction; no embedded common recovery.
    public sealed record ZoneThermal(ZoneId ZoneId,MonthlyValues<EnergyKWh> Transfer,MonthlyValues<EnergyKWh> Gains,
        IReadOnlyList<double> NumericalParameter,MonthlyValues<EnergyKWh> HeatingEmission,
        MonthlyValues<EnergyKWh> LocalHeatingDistribution,MonthlyValues<EnergyKWh> LocalConditionedHeatingDistribution,
        MonthlyValues<EnergyKWh> UsefulDhw,MonthlyValues<EnergyKWh> DhwEmission,MonthlyValues<EnergyKWh> LocalDhwDistribution,
        MonthlyValues<EnergyKWh> LocalRecoverableDhw);
    // A dedicated heating buffer is a physical network component, not a second
    // generator or an additional posting at the heat-pump kernel.
    public sealed record HeatingBuffer(Component Boundary,H5056HeatingStorageInput Storage,double? ChargingRatingKw);
    public sealed record PhysicalInput(H5056HeatingDistributionInput HeatingNetwork,double MainLengthMetres,double RiserLengthMetres,
        H5056DhwLossInput DhwNetwork,double GrossFloorAreaSquareMetres,double DhwDailyOperatingHours,
        IReadOnlyList<double> HeatingPumpHours,Component HeatingCircuit,Component DhwCircuit,Component DhwStorage)
    { public H5056ActualHeatingServiceRating? HeatingPumpRating {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool LocalDhwOutlets {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public HeatingBuffer? Buffer {get;init;}
    }
    public sealed record ZoneBalance(ZoneId ZoneId,MonthlyValues<EnergyKWh> RecoverableHeating,MonthlyValues<EnergyKWh> RecoverableDhw,
        IReadOnlyList<double> Utilization,MonthlyValues<EnergyKWh> HeatingInlet,MonthlyValues<EnergyKWh> DhwInlet);
    public sealed record Result(B.Result Settlement,H5056DhwLossDiagnostics DhwDiagnostics,MonthlyValues<EnergyKWh> GrossHeatingDistribution,
        MonthlyValues<EnergyKWh> ConditionedHeatingDistribution,MonthlyValues<EnergyKWh> DhwCirculationCredit,IReadOnlyList<ZoneBalance> Zones)
    { public bool StatutoryAdmission=>false; public IReadOnlyList<double> ResolvedHeatingPumpHours {get;init;}=Array.Empty<double>(); }
    private static readonly double[] Days={31,28,31,30,31,30,31,31,30,31,30,31};
    private static void Require(bool ok,string detail){if(!ok)throw new InvalidOperationException("REF9J-HOLD: "+detail);}
    private static bool N(double x)=>double.IsFinite(x)&&x>=0;
    private static bool P(double x)=>N(x)&&x>0;
    private static bool Text(string? x)=>!string.IsNullOrWhiteSpace(x);
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-12*Math.Max(Math.Abs(a),Math.Abs(b));
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    private static bool Location(H5056PipeLocation x)=>x is H5056PipeLocation.Conditioned or H5056PipeLocation.Unconditioned;
    public static Result Calculate(EawBuildingOwnershipView ownership,string buildingId,string plantId,string generatorId,
        ClimateBasis climate,H5056HeatingGenerationInput generator,H5056AuxiliaryEnergyInput aux,B.Timebase t,PhysicalInput input,IReadOnlyList<ZoneThermal> zones)
    {
        var ratingInput=input.HeatingPumpRating;
        Require(ratingInput is null ? input.HeatingPumpHours.Count==12 : input.HeatingPumpHours.Count==0&&ratingInput.GeneratorPhysicalId==generatorId&&Text(ratingInput.SourceId)&&P(ratingInput.Kilowatts),"exclusive declared operation or source-rated heating service required");
        double? ratingKw;
        if(ratingInput is not null&&generator.Fuel==H5056BoilerFuel.Solid)
        {
            Require(generator.Route==H5056HeatingGenerationRoute.CombinedBoiler&&generator.HasDhwStorage&&generator.SystemUnitCount==1&&aux.HasHydronicHeatingDistributionPump&&P(generator.NominalPowerPerSystemKilowatts)&&ratingInput.Kilowatts<=generator.NominalPowerPerSystemKilowatts,"pellet heating-service rating conflicts with shared physical generator");
            ratingKw=ratingInput.Kilowatts;
        }
        else ratingKw=ratingInput?.Resolve(generator,generator.NominalPowerPerSystemKilowatts,generator.SystemUnitCount,aux.HasHydronicHeatingDistributionPump);
        var network=ResolveNetwork(aux,t,input,zones,ratingKw,H5056DhwStorageType.IndirectPost1994);
        var loads=network.LocalLoads;
        var receipts=network.Components;
        var balances=network.Zones;
        var result=B.Calculate(ownership,buildingId,plantId,generatorId,climate,generator,aux,t,loads,receipts);
        foreach(var z in balances){var inlet=result.ZoneInlets.Single(i=>i.ZoneId==z.ZoneId);for(int m=0;m<12;m++)Require(Near(inlet.Heating[m],z.HeatingInlet[m])&&Near(inlet.Dhw[m],z.DhwInlet[m]),"coupled inlet conservation");}
        return new(result,network.DhwDiagnostics,network.GrossHeatingDistribution,network.ConditionedHeatingDistribution,
            network.DhwCirculationCredit,balances){ResolvedHeatingPumpHours=network.PumpHours};
    }

    public sealed record ServiceNetwork(IReadOnlyList<ZoneBalance> Zones,IReadOnlyList<B.ZoneLoad> LocalLoads,
        IReadOnlyList<B.CommonComponent> Components,H5056DhwLossDiagnostics DhwDiagnostics,
        MonthlyValues<EnergyKWh> GrossHeatingDistribution,MonthlyValues<EnergyKWh> ConditionedHeatingDistribution,
        MonthlyValues<EnergyKWh> DhwCirculationCredit,IReadOnlyList<double> PumpHours)
    {
        public H5056HeatingStorageDiagnostics? HeatingBufferDiagnostics {get;init;}
    }

    // Common Eq66–70 pipe operator: one physical circuit, its own area,
    // declared lengths, sink temperatures and operating calendar.
    internal static (MonthlyValues<EnergyKWh> Gross,MonthlyValues<EnergyKWh> Conditioned) ResolveHeatingPipeLosses(
        H5056HeatingDistributionInput h,double grossArea,double mainLength,double riserLength,B.Timebase t)
    {
        Require(h.SystemUnitCount==1&&!h.SharedTwoPipeDistribution&&(h.EmitterType is H5056EmitterType.RadiatorOrIndividualHeater or H5056EmitterType.SurfaceHeating)&&
            Location(h.DistributionLocation)&&Location(h.RiserLocation)&&P(grossArea)&&N(mainLength)&&N(riserLength)&&Text(h.Source),
            "resolved physical heating pipe boundary required");
        double Q(H5056PipeSection section,H5056PipeInsulationRatio insulation)=>H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(insulation,H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(grossArea,section));
        var qm=Q(H5056PipeSection.Distribution,h.DistributionInsulation);var qr=Q(H5056PipeSection.Riser,h.RiserInsulation);
        var fm=H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Distribution,h.DistributionInsulation,h.DistributionFittingsInsulated);var fr=H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Riser,h.RiserInsulation,h.RiserFittingsInsulated);
        double PipePower(int m,bool conditioned){var loc=conditioned?H5056PipeLocation.Conditioned:H5056PipeLocation.Unconditioned;var lm=h.DistributionLocation==loc?mainLength:0;var lr=h.RiserLocation==loc?riserLength:0;
            return conditioned?K.Eq67ConditionedHeatingPipeEquivalentPower(K.Eq69HeatingTemperatureDifferenceConditioned(t.CircuitMeanCelsius[m],t.ConditionedTemperatureCelsius),lm,qm,fm,lr,qr,fr,0,0,0):K.Eq68UnconditionedHeatingPipeEquivalentPower(K.Eq70HeatingTemperatureDifferenceUnconditioned(t.CircuitMeanCelsius[m],K.Eq1UnconditionedRoomTemperature(t.OutdoorCelsius[m],t.ConditionedTemperatureCelsius)),lm,qm,fm,lr,qr,fr);}
        var hc=V(m=>K.Eq66MonthlyHeatingDistributionLoss(PipePower(m,true),0,t.HeatingDays[m],t.DailyHeatingHours));var hg=V(m=>K.Eq66MonthlyHeatingDistributionLoss(PipePower(m,true),PipePower(m,false),t.HeatingDays[m],t.DailyHeatingHours));
        return (hg,hc);
    }

    // Independent of generation. Accounting shares and physical heat destinations
    // are intentionally separate. The coupled zone inlets already include losses.
    internal static ServiceNetwork ResolveNetwork(H5056AuxiliaryEnergyInput aux,B.Timebase t,PhysicalInput input,
        IReadOnlyList<ZoneThermal> zones,double? ratingKw,H5056DhwStorageType storageType)
    {
        Require(ratingKw.HasValue?input.HeatingPumpHours.Count==0&&P(ratingKw.Value):
            input.HeatingPumpHours.Count==12&&input.HeatingPumpRating is null,"unresolved heating pump operation");
        var h=input.HeatingNetwork;var d=input.DhwNetwork;
        Require(h.SystemUnitCount==1&&!h.SharedTwoPipeDistribution&&(h.EmitterType is H5056EmitterType.RadiatorOrIndividualHeater or H5056EmitterType.SurfaceHeating)&&Location(h.DistributionLocation)&&Location(h.RiserLocation)&&N(input.MainLengthMetres)&&N(input.RiserLengthMetres)&&Text(h.Source),"single separate hydronic network only");
        Require(d.SystemUnitCount==1&&d.LocalStorageUnitCount is null&&d.GrossFloorAreaPerSystemSquareMetres is null&&d.StorageType==storageType&&!d.StorageHasElectricImmersionHeater&&!d.StorageHasSolarRegister&&d.DistributionAndRiserApplicable&&Location(d.DistributionLocation)&&Location(d.RiserLocation)&&Location(d.StorageLocation)&&d.BranchLengthMetres==0&&d.StorageVolumeLitres is double litres&&P(litres)&&Near(litres,t.DhwStorageLitres)&&Text(d.Source),"single explicit indirect storage; local branches excluded");
        Require(new[]{d.DistributionLengthMetres,d.RiserLengthMetres,d.CirculationDistributionLengthMetres,d.CirculationRiserLengthMetres}.All(x=>x.HasValue&&N(x.Value)),"explicit common DHW lengths required");
        Require(aux.HasDhwCirculationPump==d.HasCirculation&&!aux.HasFanCoilEmission&&!aux.HasDhwHeatExchangerChargingPump,"incompatible common pump topology");
        var buffer=input.Buffer;
        Require(aux.HasHeatingStorageChargingPump==(buffer?.ChargingRatingKw is not null),"heating storage charging pump requires one declared buffer and rating");
        if(buffer is not null)
        {
            var storage=buffer.Storage;
            Require(storage.ExplicitVolumeLitres is double volume&&P(volume)&&
                Location(storage.Location)&&Enum.IsDefined(storage.AgeClass)&&Enum.IsDefined(storage.TemperatureRoute)&&
                !storage.HasElectricImmersionHeater&&!storage.HasSolarRegister&&Text(storage.Source)&&
                (buffer.ChargingRatingKw is null||P(buffer.ChargingRatingKw.Value)),
                "explicit heating buffer volume, temperature route and location required; active solar/immersion connections require their own physical postings");
        }
        Require(P(input.GrossFloorAreaSquareMetres)&&P(t.ReferenceAreaSquareMetres)&&input.GrossFloorAreaSquareMetres>=t.ReferenceAreaSquareMetres&&P(input.DhwDailyOperatingHours)&&input.DhwDailyOperatingHours<=24&&P(t.DailyHeatingHours)&&t.DailyHeatingHours<=24&&double.IsFinite(t.ConditionedTemperatureCelsius),"invalid building area or operation boundary");
        Require(new[]{t.HeatingDays,t.UsageDays,t.CircuitMeanCelsius,t.OutdoorCelsius,t.DhwPipeMeanCelsius}.All(x=>x.Count==12&&x.All(double.IsFinite)),"invalid monthly timebase");
        for(int m=0;m<12;m++)Require(N(t.HeatingDays[m])&&t.HeatingDays[m]<=Days[m]&&N(t.UsageDays[m])&&t.UsageDays[m]<=Days[m]&&(ratingKw.HasValue||(N(input.HeatingPumpHours[m])&&input.HeatingPumpHours[m]<=Days[m]*24&&(aux.HasHydronicHeatingDistributionPump||input.HeatingPumpHours[m]==0))),"invalid calendar/pump hours");
        var ids=zones.Select(z=>z.ZoneId).ToHashSet();Require(ids.Count>0&&ids.Count==zones.Count,"duplicate or missing thermal zone");
        foreach(var z in zones){Require(z.NumericalParameter.Count==12&&z.NumericalParameter.All(P),"invalid utilization parameter");
            Require(new[]{z.Transfer,z.Gains,z.HeatingEmission,z.LocalHeatingDistribution,z.LocalConditionedHeatingDistribution,z.UsefulDhw,z.DhwEmission,z.LocalDhwDistribution,z.LocalRecoverableDhw}.All(v=>v.ToArray().All(N)),"invalid thermal vector");
            for(int m=0;m<12;m++)Require(z.LocalConditionedHeatingDistribution[m]<=z.LocalHeatingDistribution[m]&&z.LocalRecoverableDhw[m]<=z.DhwEmission[m]+z.LocalDhwDistribution[m]&&(t.UsageDays[m]>0||z.UsefulDhw[m]==0),"incompatible local recovery/calendar");}
        var components=buffer is null?new[]{input.HeatingCircuit,input.DhwCircuit,input.DhwStorage}:
            new[]{input.HeatingCircuit,input.DhwCircuit,input.DhwStorage,buffer.Boundary};
        foreach(var c in components){Require(Text(c.Id)&&Text(c.Source)&&c.Shares.Count>0&&c.Shares.Select(s=>s.ZoneId).Distinct().Count()==c.Shares.Count&&c.Shares.All(s=>ids.Contains(s.ZoneId)&&N(s.Fraction))&&Near(c.Shares.Sum(s=>s.Fraction),1),"explicit conservative accounting shares required");Require(c.HeatRecipient is not ZoneId recipient||ids.Contains(recipient),"unknown physical heat recipient");}
        Require(components.Select(c=>c.Id).Distinct(StringComparer.Ordinal).Count()==components.Length,"duplicate equipment IDs");
        double F(Component c,ZoneId id)=>c.Shares.Where(s=>s.ZoneId==id).Sum(s=>s.Fraction);
        var (hg,hc)=ResolveHeatingPipeLosses(h,input.GrossFloorAreaSquareMetres,input.MainLengthMetres,input.RiserLengthMetres,t);
        // Existing diagnostics label only: CalculateCore does not resolve a row from it.
        var dd=H5056DhwLossCalculator.Calculate(H5056HeatingDhwPreset.EfhGasCombination70_55,d,input.GrossFloorAreaSquareMetres,t.ReferenceAreaSquareMetres,t.UsageDays,input.DhwDailyOperatingHours,t.OutdoorCelsius,t.ConditionedTemperatureCelsius);
        Require(Near(dd.StorageVolumePerSystemLitres,t.DhwStorageLitres)&&Near(dd.StorageMeanTemperatureCelsius,t.DhwStorageMeanCelsius)&&dd.MeanPipeTemperatureCelsius.ToArray().Select((x,m)=>Near(x,t.DhwPipeMeanCelsius[m])).All(x=>x),"competing DHW temperature/volume authority");
        // Whole-area emission estimate is replaced by the already resolved zone outlet sum only
        // for the explicit local-outlet lane. Common network and storage remain untouched.
        if(input.LocalDhwOutlets)dd=H5056SharedMonthlyDhwPreBalance.WithLocalEmission(dd,V(m=>zones.Sum(z=>z.DhwEmission[m])));
        // Eq71/72, Tables 29–34: use the same storage calculator as local
        // physical systems. Explicit volume makes generator sizing unnecessary here.
        var bd=buffer is null?null:H5056HeatingStorageCalculator.Calculate(buffer.Storage,0,
            t.CircuitMeanCelsius,t.HeatingDays,t.OutdoorCelsius,t.ConditionedTemperatureCelsius);
        var bg=bd?.TotalMonthlyLosses??MonthlyValues<EnergyKWh>.Zero;
        var bc=bd?.ConditionedMonthlyLosses??MonthlyValues<EnergyKWh>.Zero;
        Require(bg.ToArray().All(N)&&bc.ToArray().All(N)&&
            (bc.AnnualSum==0||buffer?.Boundary.HeatRecipient.HasValue==true),"conditioned buffer heat requires a physical zone recipient");
        var dhwc=dd.ConditionedDistributionLosses;var sc=dd.ConditionedStorageLosses;
        foreach(var pair in new[]{(input.HeatingCircuit,hc),(input.DhwCircuit,dhwc),(input.DhwStorage,sc)})Require(pair.Item2.AnnualSum==0||pair.Item1.HeatRecipient.HasValue,"conditioned heat requires physical zone recipient");
        var hp=aux.HasHydronicHeatingDistributionPump?K.Table56HydronicPumpPowerKilowatts(t.ReferenceAreaSquareMetres,h.DesignFlowTemperatureCelsius,h.DesignReturnTemperatureCelsius,h.EmitterType,null):0;
        var wa=V(m=>aux.HasDhwCirculationPump?K.Eq226DhwCirculationPumpAuxiliary(t.ReferenceAreaSquareMetres,Days[m]):0);
        var rating=K.Eq43DhwNominalPowerWithStorage(t.ReferenceAreaSquareMetres,t.DailyDhwWhPerSquareMetre);
        var sa=V(m=>aux.HasDhwStorageChargingPump?K.Eq227DhwStorageChargingPumpAuxiliary(t.ReferenceAreaSquareMetres,K.Eq228Or230DhwDailyChargingRuntime(zones.Sum(z=>z.UsefulDhw[m]),t.UsageDays[m],rating),t.UsageDays[m]):0);
        var credit=V(m=>0.5*wa[m]);var wn=V(m=>dd.DistributionLosses[m]-credit[m]);Require(wn.ToArray().All(N),"circulation credit exceeds common distribution loss; signed ledger unsupported");
        B.CommonComponent Receipt(Component c,B.Service service,MonthlyValues<EnergyKWh> loss,MonthlyValues<EnergyKWh> electricity)=>new(c.Id,c.Id,service,c.Source,loss,electricity,c.Shares.Select(s=>new B.ZoneComponentAllocation(s.ZoneId,V(m=>loss[m]*s.Fraction),V(m=>electricity[m]*s.Fraction))).ToArray());
        double Gain(Component c,MonthlyValues<EnergyKWh> q,ZoneId id,int m)=>c.HeatRecipient==id?q[m]:0;
        var balances=new List<ZoneBalance>();var loads=new List<B.ZoneLoad>();
        foreach(var z in zones){var rh=V(m=>K.Eq20RecoverableHeatingLosses(z.HeatingEmission[m],z.LocalConditionedHeatingDistribution[m]+Gain(input.HeatingCircuit,hc,z.ZoneId,m),buffer is null?0:Gain(buffer.Boundary,bc,z.ZoneId,m)));var rw=V(m=>K.Eq21RecoverableDhwLosses(z.LocalRecoverableDhw[m],Gain(input.DhwCircuit,dhwc,z.ZoneId,m),Gain(input.DhwStorage,sc,z.ZoneId,m),0));
            var service=Enumerable.Range(0,12).Select(m=>H5056PhysicalThermalOperation.ResolveServices(new(
                z.Transfer[m],z.Gains[m],z.NumericalParameter[m],z.HeatingEmission[m],
                z.LocalHeatingDistribution[m]+F(input.HeatingCircuit,z.ZoneId)*hg[m],
                buffer is null?0:F(buffer.Boundary,z.ZoneId)*bg[m],rh[m],rw[m]),new(z.UsefulDhw[m],z.DhwEmission[m],z.LocalDhwDistribution[m]+F(input.DhwCircuit,z.ZoneId)*dd.DistributionLosses[m],F(input.DhwStorage,z.ZoneId)*dd.StorageLosses[m],0,F(input.DhwCircuit,z.ZoneId)*wa[m]))).ToArray();
            var eta=service.Select(b=>b.Heating.Utilization).ToArray();
            var qh=V(m=>service[m].Heating.RequiredHeat);
            var qw=V(m=>service[m].RequiredWater);
            var localH=V(m=>qh[m]-F(input.HeatingCircuit,z.ZoneId)*hg[m]-(buffer is null?0:F(buffer.Boundary,z.ZoneId)*bg[m]));var localW=V(m=>qw[m]-F(input.DhwCircuit,z.ZoneId)*wn[m]-F(input.DhwStorage,z.ZoneId)*dd.StorageLosses[m]);
            Require(localH.ToArray().All(x=>x>=-1e-8)&&localW.ToArray().All(x=>x>=-1e-8),"net common allocation exceeds coupled inlet; REF9I nonnegative handoff unsupported");
            loads.Add(new(z.ZoneId,V(m=>Math.Max(0,localH[m])),V(m=>Math.Max(0,localW[m]))));balances.Add(new(z.ZoneId,rh,rw,Array.AsReadOnly(eta),qh,qw));}
        // Reuse the heating-only Eq.79 equivalent duration after the coupled service inlet is known.
        // Auxiliary recovery is excluded from utilization on this lane; the inlet is independent of pump electricity.
        // This is a declared rating-based operation mode, not a proof of statutory pump control.
        var pumpHours=ratingKw is double kw?Enumerable.Range(0,12).Select(m=>H5056HydronicOperatingTime.EquivalentHours(balances.Sum(z=>z.HeatingInlet[m]),kw)).ToArray():input.HeatingPumpHours.ToArray();
        Require(pumpHours.Select((h,m)=>N(h)&&h<=Days[m]*24).All(x=>x),"heating service equivalent duration exceeds calendar");
        var ha=V(m=>H5056HydronicOperatingTime.Declared(hp,pumpHours[m],Days[m]*24).ElectricityKilowattHours);
        var receipts=new List<B.CommonComponent>{Receipt(input.HeatingCircuit,B.Service.Heating,hg,ha),Receipt(input.DhwCircuit,B.Service.Dhw,wn,wa),Receipt(input.DhwStorage,B.Service.Dhw,dd.StorageLosses,sa)};
        if(buffer is not null)
        {
            var charging=buffer.ChargingRatingKw is double bufferRating?
                H5056AuxiliaryEnergyCalculator.SharedBufferDrive(balances.Select(z=>z.HeatingInlet).ToArray(),
                    bufferRating,t.ReferenceAreaSquareMetres,t.HeatingDays):MonthlyValues<EnergyKWh>.Zero;
            receipts.Add(Receipt(buffer.Boundary,B.Service.Heating,bg,charging));
        }
        return new(balances.AsReadOnly(),loads.AsReadOnly(),receipts.AsReadOnly(),dd,hg,hc,credit,Array.AsReadOnly(pumpHours))
            {HeatingBufferDiagnostics=bd};
    }
}
