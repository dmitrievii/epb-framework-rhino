using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>REF9O: independently materialized reference network and stored gas/pellet boiler.
/// Numerical kernels are the existing B9/REF7 comparison operators. No statutory admission.</summary>
public static class H5056SharedReferenceEquipment
{
    /// <summary>Runtime-only thermal handoff from the independently executed
    /// water benchmark. Its physical recovery is the only water recovery
    /// supplied to the selected space-heating benchmark. No final energy or
    /// unselected cylinder losses are transferred.</summary>
    public sealed class OwnedWaterRecovery
    {
        private OwnedWaterRecovery(ZoneId zone,ClimateResult climate,string owner,string tank,MonthlyValues<EnergyKWh> values)
        { Zone=zone; Climate=climate; Owner=owner; Tank=tank; Values=values; }
        public ZoneId Zone {get;}
        private ClimateResult Climate {get;}
        public string Owner {get;}
        public string Tank {get;}
        public MonthlyValues<EnergyKWh> Values {get;}
        public static OwnedWaterRecovery Capture(EawProject project,ClimateResult climate,H5056ZoneHeatingDhwSystemResult water)
        {
            if(project.UseZones.Count!=1||project.UseZones.Single().Id!=water.ZoneId||
               water.RuntimeSourceEvidence?.ConnectedInlets is not {WaterOwner:string owner,TankId:string tank,UnitWeight:1}||
               water.ReferenceHeatPumpCrossClassCells is not {Count:>0}||
               water.GeneratorClassification is not {GeneratorKind:H5056GeneratorKind.HeatPump,Fuel:H5056EnergyCarrier.Electricity,
                   HeatPumpSourceSinkFamily:H5056HeatPumpSourceSinkFamily.OutdoorAirToWater}||
               project.ExternalBalanceTransfers.ZoneTransfers.Count!=1||
               project.ExternalBalanceTransfers.ZoneTransfers.Single().ZoneId!=water.ZoneId)
                throw new InvalidOperationException("Selected water recovery needs its own executed reference generator and thermal state.");
            var applied=project.ExternalBalanceTransfers.ZoneTransfers.Single().RecoverableDomesticHotWaterLosses;
            if(Enumerable.Range(0,12).Any(m=>!double.IsFinite(applied[m])||applied[m]<0||
                !double.IsFinite(water.RecoverableDhwLossesKilowattHours[m])||
                Math.Abs(applied[m]-water.RecoverableDhwLossesKilowattHours[m])>1e-6))
                throw new InvalidOperationException("Selected water recovery is not converged.");
            return new(water.ZoneId,climate,owner,tank,new MonthlyValues<EnergyKWh>(applied.ToArray()));
        }
        public H5056HeatingDhwDefinition Bind(H5056HeatingDhwDefinition space,ClimateResult climate)
        {
            RequireOwner(space,climate);
            if(space.SelectedWaterRecovery is not null)
                throw new InvalidOperationException("Competing selected water recovery owner.");
            return space with {SelectedWaterRecovery=this};
        }
        internal void RequireOwner(H5056HeatingDhwDefinition space,ClimateResult climate)
        {
            if(!ReferenceEquals(Climate,climate)||space.ZoneId!=Zone||
               !space.SourceId.Contains(".SPACE",StringComparison.Ordinal)||
               space.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,
                   GeneratorPhysicalId:string generator}||generator==Owner||
               space.NativeGeneratorIdentity is not null||space.PhysicalHeatPumpServices is not null||
               space.AnnexCProjectPlant is not null||space.SolarStorageLossOwnership is not null||
               (H5056ResolvedHeatingEquipment.Services(space)&(H5056SystemFeature.SolarThermal|H5056SystemFeature.Photovoltaics|H5056SystemFeature.Chp))!=0)
                throw new InvalidOperationException("Selected water recovery cannot enter a foreign, installed or competing thermal service.");
        }
    }

    public const string Source="REF9O: REF7/B9 gas reference equipment, H5056 Tables 4-17, 25-28, 56-57; comparative only";
    private static readonly double[] Days={31,28,31,30,31,30,31,31,30,31,30,31};
    public sealed record Rows(H5056HeatingDistributionInput Heating,H5056DhwLossInput Dhw,H5056AuxiliaryEnergyInput Auxiliary,
        double HeatingMainMetres,double HeatingRiserMetres,double HeatingBranchMetres)
    { public H5056HeatingStorageInput? HeatingBuffer {get;init;} }
    public sealed record PipeLoss(double Main,double Riser,double Branch)
    { public double Total=>Main+Riser+Branch; public double Conditioned=>Riser+Branch; }
    public sealed record Energy(MonthlyValues<EnergyKWh> HeatingFuel,MonthlyValues<EnergyKWh> DhwFuel,
        MonthlyValues<EnergyKWh> HeatingPump,MonthlyValues<EnergyKWh> CirculationPump,MonthlyValues<EnergyKWh> StoragePump,
        MonthlyValues<EnergyKWh> Burner,H5056HeatingGenerationDiagnostics Generation)
    {
        public H5056HeatingStorageDiagnostics? HeatingBuffer {get;init;}
        public MonthlyValues<EnergyKWh> HeatingBufferPump {get;init;}=MonthlyValues<EnergyKWh>.Zero;
        public MonthlyValues<EnergyKWh> BiomassBlower {get;init;}=MonthlyValues<EnergyKWh>.Zero;
        public MonthlyValues<EnergyKWh> Auxiliary=>V(m=>HeatingPump[m]+CirculationPump[m]+StoragePump[m]+Burner[m]+HeatingBufferPump[m]+BiomassBlower[m]);
        public MonthlyValues<EnergyKWh> Heb=>V(m=>K.Eq14MonthlyHeatingEnergyDemand(HeatingFuel[m],DhwFuel[m],Auxiliary[m]));
    }
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    private static void Require(bool ok,string s){if(!ok)throw new InvalidOperationException("REF9O-HOLD: "+s);}
    // One physical reference network, projected either into numerical rows or
    // into the editable local H5056 definition. Dimensions and operation
    // policy remain independently resolved by the corresponding assessment.
    public static H5056HeatingDistributionInput MaterializeHeatingNetwork(double flow,double ret,
        H5056EmitterType emitter,string source)
        =>new(flow,ret,H5056HeatingCircuitControlMode.Sliding,emitter,
            H5056PipeLocation.Unconditioned,H5056PipeInsulationRatio.EqualDiameterPre2025,true,
            H5056PipeLocation.Conditioned,H5056PipeInsulationRatio.EqualDiameterPre2025,true,
            H5056PipeInsulationRatio.OneThird,true,1,false,false,source);

    public static H5056HeatingDistributionAuthoringDefinition MaterializeHeatingAuthoring(double flow,double ret,string source)
    {
        var row=MaterializeHeatingNetwork(flow,ret,H5056EmitterType.RadiatorOrIndividualHeater,source);
        // Keep the existing local circuit-control inheritance: this projection
        // does not change the local reference method's runtime policy.
        return new(row.DistributionLocation,row.RiserLocation,row.DistributionInsulation,row.RiserInsulation,
            row.BranchInsulation,row.DistributionFittingsInsulated,row.RiserFittingsInsulated,row.BranchFittingsInsulated,
            SharedTwoPipeDistribution:row.SharedTwoPipeDistribution,SourceId:source,
            DesignFlowTemperatureCelsius:row.DesignFlowTemperatureCelsius,DesignReturnTemperatureCelsius:row.DesignReturnTemperatureCelsius);
    }

    public static H5056DhwLossInput MaterializeStoredDhw(bool efh,bool circulation,
        H5056DhwAccountingType accounting,H5056DhwUsageCategory usage,string source)
        =>new(H5056DhwFittingType.TwoHandle,accounting,
            H5056PipeLocation.Unconditioned,H5056PipeInsulationRatio.EqualDiameterPre2025,true,
            H5056PipeLocation.Conditioned,H5056PipeInsulationRatio.EqualDiameterPre2025,true,
            circulation,H5056DhwBranchMaterial.Plastic,usage,H5056DhwStorageType.IndirectPost1994,
            false,false,true,H5056PipeLocation.Unconditioned,1,null,efh,false,source);

    // Explicit reference policy may retain the existing category-specific
    // accounting, usage and dimension convention, not its actual heat source.
    public static H5056DhwLossInput MaterializeLocalStoredDhw(H5056DhwLossInput basis,bool efh,bool circulation,string source)
        =>MaterializeStoredDhw(efh,circulation,basis.AccountingType,basis.UsageCategory,source) with {
            DistributionLengthMetres=basis.DistributionLengthMetres,RiserLengthMetres=basis.RiserLengthMetres,
            BranchLengthMetres=basis.BranchLengthMetres,CirculationDistributionLengthMetres=basis.CirculationDistributionLengthMetres,
            CirculationRiserLengthMetres=basis.CirculationRiserLengthMetres,StorageVolumeLitres=basis.StorageVolumeLitres,
            LocalStorageUnitCount=basis.LocalStorageUnitCount};

    internal static H5056AuxiliaryEnergyInput StoredBoilerAuxiliary(bool pellet,bool circulation,string source)
    {
        // Existing reference family auxiliary row (Table19), with B9 category circulation and charging overrides.
        var aux=H5056AuxiliaryEnergyCatalog.Resolve(pellet?H5056HeatingDhwPreset.EfhPelletLowTemperature70_55:H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999) with
            {HasDhwCirculationPump=circulation,HasDhwStorageChargingPump=true,SourceTranscribed=false,Source=source};
        // Existing B9/REF7I modern reference pellet branch: distinct unconditioned heating buffer, blower, charging pump.
        if(pellet)aux=aux with{ComponentAge=H5056AuxiliaryComponentAge.From2004,HasHeatingStorageChargingPump=true,BiomassFeedType=H5056AuxiliaryBiomassFeedType.Blower,Source="REF9P: B9 reference pellet auxiliary, comparison only"};
        return aux;
    }

    public static Rows Materialize(bool efh,double bf,double flow,double ret,double hm,double hr,double hb,double wm,double wr,double wb,double wc,double wcr,double litres,bool pellet=false)
    {
        Require(new[]{bf,flow,ret,litres,hm,hr,hb,wm,wr,wb,wc,wcr}.All(x=>double.IsFinite(x)&&x>=0)&&bf>0&&flow>ret&&ret>0&&litres>0&&hb>0&&wb>0&&(!efh||wc+wcr==0),"invalid reference dimensions");
        var source=pellet?"REF9P: REF7/B9 pellet reference equipment; comparative only":Source;
        // B9 reference projection: individual accounting from the physical reference rows;
        // fixed reference control, insulation, location and category circulation. No Actual rows.
        var h=MaterializeHeatingNetwork(flow,ret,H5056EmitterType.RadiatorOrIndividualHeater,source);
        var w=MaterializeStoredDhw(efh,!efh,H5056DhwAccountingType.Individual,H5056DhwUsageCategory.ResidentialHospitalityHospitalCare,source) with
            {DistributionLengthMetres=wm,RiserLengthMetres=wr,BranchLengthMetres=wb,CirculationDistributionLengthMetres=wc,CirculationRiserLengthMetres=wcr,StorageVolumeLitres=litres};
        var aux=StoredBoilerAuxiliary(pellet,!efh,source);
        var buffer=pellet?new H5056HeatingStorageInput(H5056HeatingStorageAgeClass.From1994,H5056HeatingStorageSizingRoute.OtherHeatingSystem,H5056HeatingStorageTemperatureRoute.HeatingBoiler,H5056PipeLocation.Unconditioned,true,false,true,false,true,null,null,false,"B9 OIB §8.2.4 load-balancing buffer; location hypothesis"):null;
        return new(h,w,aux,hm,hr,hb){HeatingBuffer=buffer};
    }
    public static Rows MaterializeDistrict(Rows rows,bool nwg=false)
    {
        Require(rows.HeatingBuffer is null&&(nwg?!rows.Dhw.SingleFamilyHouse&&rows.Dhw.HasCirculation:rows.Dhw.SingleFamilyHouse&&!rows.Dhw.HasCirculation),"district reference EFH stored noncirculating or NWG stored circulating scope");
        var source=nwg?"REF18D HF5: B9 NWG stored circulating district reference; common reference network; comparative":"REF18B HF4: B9 district reference single charge loop; common reference network; comparative";
        return rows with{Heating=rows.Heating with{Source=source},Dhw=rows.Dhw with{Source=source},
            Auxiliary=H5056AuxiliaryEnergyCatalog.Resolve(nwg?H5056HeatingDhwPreset.NwgDistrictHeating60_35:H5056HeatingDhwPreset.EfhDistrictHeating70_55) with{
                HasDhwCirculationPump=nwg,HasDhwStorageChargingPump=true,HasDhwHeatExchangerChargingPump=false,SourceTranscribed=false,Source=source}};
    }
    public static Energy SettleDistrict(Rows rows,H5056HeatingGenerationInput generator,H5056DhwLossDiagnostics dhw,double bf,double dailyDhwWh,double room,double dailyHours,
        IReadOnlyList<double> usageDays,IReadOnlyList<double> heatingDays,IReadOnlyList<double> outdoor,IReadOnlyList<double> mean,
        MonthlyValues<EnergyKWh> requiredHeating,MonthlyValues<EnergyKWh> usefulDhw)
    {
        Require(new[]{usageDays,heatingDays,outdoor,mean}.All(x=>x.Count==12&&x.All(double.IsFinite))&&requiredHeating.ToArray().All(x=>double.IsFinite(x)&&x>=0)&&usefulDhw.ToArray().All(x=>double.IsFinite(x)&&x>=0),"invalid district reference operation boundary");
        var rating=generator.NominalPowerPerSystemKilowatts;
        Require(double.IsFinite(rating)&&rating>0&&generator.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary&&generator.HasDhwStorage&&generator.SystemUnitCount==1&&rows.HeatingBuffer is null&&rows.Auxiliary.HasHydronicHeatingDistributionPump&&rows.Auxiliary.HasDhwStorageChargingPump&&rows.Auxiliary.HasDhwCirculationPump==rows.Dhw.HasCirculation&&!rows.Auxiliary.HasDhwHeatExchangerChargingPump&&!rows.Auxiliary.HasHeatingStorageChargingPump&&rows.Auxiliary.BurnerFanType==H5056AuxiliaryBurnerFanType.None&&rows.Auxiliary.BiomassFeedType==H5056AuxiliaryBiomassFeedType.None,"one district exchanger and one storage charging loop required");
        var circulation=V(m=>rows.Auxiliary.HasDhwCirculationPump?K.Eq226DhwCirculationPumpAuxiliary(bf,Days[m]):0);
        var charging=V(m=>K.Eq227DhwStorageChargingPumpAuxiliary(bf,K.Eq228Or230DhwDailyChargingRuntime(usefulDhw[m],usageDays[m],rating),usageDays[m]));
        var water=V(m=>K.Eq38RequiredDhwEnergy(usefulDhw[m],dhw.EmissionLosses[m],dhw.DistributionLosses[m],dhw.StorageLosses[m],0,0,circulation[m]));
        var gen=H5056HeatingGenerationCalculator.Calculate(generator,requiredHeating.ToArray(),water.ToArray(),requiredHeating.ToArray(),heatingDays,usageDays,dailyHours,mean,outdoor,bf,dailyDhwWh,room,dhw.StorageMeanTemperatureCelsius,dhw.MeanPipeTemperatureCelsius.ToArray(),1,resolvedDhwStorageVolumePerSystemLitres:dhw.StorageVolumePerSystemLitres,singleFamilyHouse:rows.Dhw.SingleFamilyHouse,diagnosticMaximumReferenceCombinedRuntime:true);
        var power=K.Table56HydronicPumpPowerKilowatts(bf,rows.Heating.DesignFlowTemperatureCelsius,rows.Heating.DesignReturnTemperatureCelsius,rows.Heating.EmitterType,rating);
        var runtime=Enumerable.Range(0,12).Select(m=>K.Eq79Or107GeneratorRuntimeHours(requiredHeating[m]+water[m],rating)).ToArray();
        Require(runtime.Select((x,m)=>double.IsFinite(x)&&x>=0&&x<=Days[m]*24).All(x=>x),"district combined reference runtime exceeds calendar");
        var pump=V(m=>K.Eq243HydronicHeatingPumpAuxiliary(power,runtime[m]));
        var heat=V(m=>requiredHeating[m]+gen.HeatingGenerationLosses[m]);
        var dhwEnergy=V(m=>K.Eq16MonthlyDhwHeatingEnergyDemand(usefulDhw[m],dhw.EmissionLosses[m]+dhw.DistributionLosses[m]+dhw.StorageLosses[m]+gen.DhwGenerationLosses[m],0,0,circulation[m],0));
        Require(new[]{heat,dhwEnergy,pump,charging,circulation}.All(v=>v.ToArray().All(x=>double.IsFinite(x)&&x>=0)),"invalid district reference energy ledger");
        Require(Enumerable.Range(0,12).All(m=>Math.Abs(gen.HeatingGenerationLosses[m]+gen.DhwGenerationLosses[m]-K.Eq98Or121SecondaryHeatExchangerLoss(requiredHeating[m]+water[m]))<=1e-8),"district reference generator loss allocation mismatch");
        return new(heat,dhwEnergy,pump,circulation,charging,MonthlyValues<EnergyKWh>.Zero,gen.Diagnostics);
    }
    public static H5056DhwLossDiagnostics Dhw(Rows rows,double bgf,double bf,IReadOnlyList<double> usageDays,double dailyHours,IReadOnlyList<double> outdoor,double room)
        =>H5056DhwLossCalculator.Calculate(rows.Auxiliary.HasDhwStorageChargingPump&&!rows.Auxiliary.HasDhwHeatExchangerChargingPump&&rows.Auxiliary.BurnerFanType==H5056AuxiliaryBurnerFanType.None?H5056HeatingDhwPreset.EfhDistrictHeating70_55:H5056HeatingDhwPreset.EfhGasCombination70_55,rows.Dhw,bgf,bf,usageDays,dailyHours,outdoor,room);
    public static PipeLoss HeatingLoss(Rows rows,double bgf,double mean,double outdoor,double room,double heatingDays,double dailyHours)
    {
        var h=rows.Heating;
        double Q(H5056PipeSection section,H5056PipeInsulationRatio ins)=>H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(ins,H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(bgf,section));
        double F(H5056PipeSection section,H5056PipeInsulationRatio ins,bool fit)=>H5056HeatingDistributionCatalog.EquivalentLengthFactor(section,ins,fit);
        var qm=Q(H5056PipeSection.Distribution,h.DistributionInsulation);var qr=Q(H5056PipeSection.Riser,h.RiserInsulation);var qb=Q(H5056PipeSection.Branch,h.BranchInsulation);
        var fm=F(H5056PipeSection.Distribution,h.DistributionInsulation,h.DistributionFittingsInsulated);var fr=F(H5056PipeSection.Riser,h.RiserInsulation,h.RiserFittingsInsulated);var fb=F(H5056PipeSection.Branch,h.BranchInsulation,h.BranchFittingsInsulated);
        var deltaC=K.Eq69HeatingTemperatureDifferenceConditioned(mean,room);var deltaU=K.Eq70HeatingTemperatureDifferenceUnconditioned(mean,K.Eq1UnconditionedRoomTemperature(outdoor,room));
        var main=K.Eq68UnconditionedHeatingPipeEquivalentPower(deltaU,rows.HeatingMainMetres,qm,fm,0,qr,fr);
        var riser=K.Eq67ConditionedHeatingPipeEquivalentPower(deltaC,0,qm,fm,rows.HeatingRiserMetres,qr,fr,0,qb,fb);
        var branch=K.Eq67ConditionedHeatingPipeEquivalentPower(deltaC,0,qm,fm,0,qr,fr,rows.HeatingBranchMetres,qb,fb);
        return new(K.Eq66MonthlyHeatingDistributionLoss(0,main,heatingDays,dailyHours),K.Eq66MonthlyHeatingDistributionLoss(riser,0,heatingDays,dailyHours),K.Eq66MonthlyHeatingDistributionLoss(branch,0,heatingDays,dailyHours));
    }
    /// <summary>Independent reconstruction of the existing uniform joint-calendar sizing policy.
    /// This proves numerical feasibility and the selected engineering rating, not a statutory
    /// sizing prescription or equivalence of a new equipment configuration to the historical oracle.</summary>
    public sealed record ReferenceHeatPumpMonthlyCapacity(int Month,double JointMinimumKw,double HeatingDutyMinimumKw)
    {
        public double RequiredMinimumKw=>Math.Max(JointMinimumKw,HeatingDutyMinimumKw);
    }
    public sealed record ReferenceHeatPumpSizingEvidence(double DesignCandidateKw,double MinimumRequiredKw,
        double ExecutedNominalKw,IReadOnlyList<ReferenceHeatPumpMonthlyCapacity> Months)
    {
        public bool HourlyComparison {get;internal init;}
        public bool UsesCapacityExtension=>ExecutedNominalKw>DesignCandidateKw;
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public double? PairedRatingFloorKw {get;init;}
        public string Policy=>"Historical Eq43/76/103 comparative design candidate; H5056 section 9/Table43 temperature-class capacity and joint service timebase; independently verified engineering sizing";
    }
    public sealed record HeatPumpEnergy(MonthlyValues<EnergyKWh> RequiredHeating,MonthlyValues<EnergyKWh> RequiredDhw,
        MonthlyValues<EnergyKWh> HeatingDrive,MonthlyValues<EnergyKWh> DhwDrive,
        MonthlyValues<EnergyKWh> HeatingEnvironmentalHeat,MonthlyValues<EnergyKWh> DhwEnvironmentalHeat,
        MonthlyValues<EnergyKWh> HeatingPump,MonthlyValues<EnergyKWh> CirculationPump,MonthlyValues<EnergyKWh> StoragePump,
        IReadOnlyList<H5056CrossClassReceipt> Intervals,double DesignRatingKw,double MinimumJointRatingKw,double ExecutedRatingKw)
    {
        public MonthlyValues<EnergyKWh> DhwAuxiliary=>V(m=>CirculationPump[m]+StoragePump[m]);
        public bool StatutoryAdmission=>false;
        // Independently checked reference component quantities; this does not
        // close the rating, mixed-service allocation or whole H5050 state.
        public bool StorageAndAuxiliaryVerified {get;internal init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public ReferenceHeatPumpSizingEvidence? SizingEvidence {get;internal init;}
        public string Source=>"H5056 Eq38, Eq123–145, Tables43–45, Eq226–228, Eq243; shared nonmodulating A/W joint daily/hourly capacity-sized comparison (Eq103 design retained); "+
            (StorageAndAuxiliaryVerified?"Table12/13 indirectly heated HP storage, Tables14–16 and Eq35/36 verified; Eq43 charging and Eq226–228 use common auxiliary operator; reference A/W COP model has no separate Table58 water/brine pump.":"Storage and applicable auxiliary source evidence incomplete.");
    }

    /// <summary>Reconstruct the monthly bounds and each cell from the delivered heat,
    /// native daily/hourly calendar and Table43/44. In particular, never infer a verified
    /// sizing policy merely from executed rating >= design candidate.</summary>
    // Table 43 needs the flow in the operating class. This comparison
    // convention uses the validated emitter curve on the physical daily bins.
    // It does not change the monthly pipe-loss or building temperature basis.
    public sealed record IntervalCircuit(IReadOnlyList<H5056HeatingCircuitMonthDiagnostics> Months,
        double DesignFlow,H5056EmitterType Emitter)
    {
        public bool HourlyComparison {get;init;}
        internal double Sink(int month,int temperature,double room)
        {
            if(Months.Count!=12 || Months[month].MonthNumber!=month+1 ||
               !double.IsFinite(DesignFlow) || DesignFlow<=room)
                throw new InvalidOperationException("Invalid interval circuit calendar or design flow.");
            var c=Months[month];
            if(c.CircuitControlMode=="Constant") return DesignFlow;
            if(c.HeatingLimitTemperatureCelsius is not double limit)
                throw new InvalidOperationException("Missing sliding circuit heating limit.");
            return H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(
                H5056NormativeEquationKernel.Eq5HeatingCircuitLoad(limit,temperature,c.NormalOutdoorTemperatureCelsius),
                H5056HeatingDistributionCatalog.EmitterExponent(Emitter),DesignFlow,room,room);
        }
    }

    private static ReferenceHeatPumpSizingEvidence VerifyReferenceHeatPumpSizing(
        double candidate,double minimum,double rating,double room,double hours,double dhwSink,
        IReadOnlyList<double> heatingDays,IReadOnlyList<double> flow,MonthlyValues<EnergyKWh> requiredHeating,
        MonthlyValues<EnergyKWh> requiredDhw,IReadOnlyList<H5056CrossClassReceipt> intervals,double? pairedRatingFloor=null,double? cylinderLitres=null,IntervalCircuit? circuit=null)
    {
        bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
        Require(double.IsFinite(candidate)&&candidate>0&&candidate<=400&&double.IsFinite(rating)&&rating>0&&rating<=400&&
            double.IsFinite(minimum)&&minimum>=0&&double.IsFinite(hours)&&hours>0&&hours<=24&&
            heatingDays.Count==12&&flow.Count==12&&intervals.Count>0&&intervals.All(c=>c.Month>=1&&c.Month<=12),
            "H5056 section 9.1 reference heat-pump rating or calendar outside calculation domain");
        double Source(int k)=>circuit?.HourlyComparison==true?k+0.5:k;
        double Cap(double nominal,double sink,int source)=>H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(
            H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,nominal,sink,Source(source));
        var bounds=new List<ReferenceHeatPumpMonthlyCapacity>(12);
        for(int m=0;m<12;m++)
        {
            var cells=intervals.Where(c=>c.Month==m+1).ToArray();
            Require(cells.Length>0&&cells.Select(c=>(c.DailyClass,c.HourlyClass)).Distinct().Count()==cells.Length&&
                cells.All(c=>double.IsFinite(c.CalendarHours)&&c.CalendarHours>0&&c.CalendarHours==Math.Floor(c.CalendarHours))&&
                Near(cells.Sum(c=>c.CalendarHours),Days[m]*24)&&
                double.IsFinite(heatingDays[m])&&heatingDays[m]>=0&&heatingDays[m]<=Days[m]&&
                double.IsFinite(requiredHeating[m])&&requiredHeating[m]>=0&&double.IsFinite(requiredDhw[m])&&requiredDhw[m]>=0,
                "reference HP unique complete monthly temperature-class calendar "+(m+1));
            var rows=cells.GroupBy(c=>c.DailyClass).ToDictionary(g=>g.Key,g=>g.Sum(c=>c.CalendarHours));
            var columns=cells.GroupBy(c=>c.HourlyClass).ToDictionary(g=>g.Key,g=>g.Sum(c=>c.CalendarHours));
            var daysByClass=rows.ToDictionary(x=>x.Key,x=>x.Value/24*heatingDays[m]/Days[m]);
            var weights=daysByClass.ToDictionary(x=>x.Key,x=>Math.Max(0,room-x.Key)*x.Value);
            var weightSum=weights.Values.Sum();
            Require(requiredHeating[m]==0||weightSum>0,"reference HP positive heat without heating degree days");
            var heatByClass=weights.ToDictionary(x=>x.Key,x=>requiredHeating[m]==0?0:requiredHeating[m]*x.Value/weightSum);
            var waterByClass=columns.ToDictionary(x=>x.Key,x=>requiredDhw[m]*x.Value/(Days[m]*24));
            double Sink(int temperature)=>circuit?.Sink(m,temperature,room)??flow[m];
            var heatRuntime=heatByClass.ToDictionary(x=>x.Key,x=>x.Value==0?0:x.Value/Cap(1,Sink(x.Key),x.Key));
            var waterRuntime=waterByClass.ToDictionary(x=>x.Key,x=>x.Value==0?0:x.Value/Cap(1,dhwSink,x.Key));
            var rowOccupancy=rows.ToDictionary(x=>x.Key,x=>heatRuntime[x.Key]/x.Value);
            var columnHeating=cells.GroupBy(c=>c.HourlyClass).ToDictionary(g=>g.Key,g=>g.Sum(c=>c.CalendarHours*rowOccupancy[c.DailyClass]));
            var joint=Math.Max(rowOccupancy.Values.Max(),columns.Max(x=>(columnHeating[x.Key]+waterRuntime[x.Key])/x.Value));
            var duty=heatRuntime.Where(x=>x.Value>0).Select(x=>x.Value/(daysByClass[x.Key]*hours)).DefaultIfEmpty(0).Max();
            Require(double.IsFinite(joint)&&double.IsFinite(duty)&&rating>joint&&rating>duty&&
                cells.All(c=>Near(c.MinimumUniformRatingKw,joint)),
                "independent reference HP joint / heating duty capacity bound "+(m+1));
            foreach(var cell in cells)
            {
                var h=cell.CalendarHours*rowOccupancy[cell.DailyClass]/rating;
                var available=columns[cell.HourlyClass]-columnHeating[cell.HourlyClass]/rating;
                Require(available>0,"reference HP shared compressor has no remaining hourly-class time");
                var w=(cell.CalendarHours-h)*waterRuntime[cell.HourlyClass]/rating/available;
                var fraction=(h+w)/cell.CalendarHours;
                Require(h>=0&&w>=0&&fraction>=0&&fraction<=1&&Near(cell.HeatingHours,h)&&Near(cell.DhwHours,w)&&
                    Near(cell.Occupancy,fraction),"reference HP cell occupancy differs from joint schedule");
                var part=H5056HeatPumpIntervalEquations.Table44PartLoadFactor(true,fraction,0,rating);
                var qh=h>0?h*Cap(rating,Sink(cell.DailyClass),cell.DailyClass):0;
                var qw=w>0?w*Cap(rating,dhwSink,cell.HourlyClass):0;
                var eh=qh>0?H5056HeatPumpIntervalEquations.CalculateEnergy(qh,.36,Sink(cell.DailyClass),Source(cell.DailyClass),part,1).DriveEnergyKilowattHours:0;
                var waterPart=cylinderLitres is double volume
                    ? H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,fraction,volume,rating) : part;
                if(cylinderLitres.HasValue)
                    Require(cell.PhysicalDhwPartLoad is double recorded && Near(recorded,waterPart),
                        "reference HP cylinder Table44 factor differs from owned volume");
                var ew=qw>0?H5056HeatPumpIntervalEquations.CalculateEnergy(qw,.36,dhwSink,Source(cell.HourlyClass),waterPart,1).DriveEnergyKilowattHours:0;
                if(circuit is not null && qh>0)
                    Require(cell.CrossClassHeatingSinkCelsius is double sink && Near(sink,Sink(cell.DailyClass)),
                        "reference HP heating class sink does not match the circuit");
                Require(Near(cell.PartLoad,part)&&Near(cell.Heat,qh)&&Near(cell.Dhw,qw)&&
                    Near(cell.HeatingDrive,eh)&&Near(cell.DhwDrive,ew),
                    "reference HP cell Table43/44 and COP settlement differs");
            }
            Require(Near(cells.Sum(c=>c.Heat),requiredHeating[m])&&Near(cells.Sum(c=>c.Dhw),requiredDhw[m])&&
                cells.GroupBy(c=>c.DailyClass).All(g=>Near(g.Sum(c=>c.Heat),heatByClass[g.Key]))&&
                cells.GroupBy(c=>c.HourlyClass).All(g=>Near(g.Sum(c=>c.Dhw),waterByClass[g.Key])),
                "reference HP heat degree-day / DHW hour-class service allocation");
            bounds.Add(new(m+1,joint,duty));
        }
        var reconstructed=bounds.Max(b=>b.RequiredMinimumKw);
        // Same deterministic strict numerical margin as the existing joint
        // interval solver; it is not an equipment safety factor.
        Require(Near(minimum,reconstructed)&&Near(rating,Math.Max(Math.Max(candidate,pairedRatingFloor??0),circuit?.HourlyComparison==true?reconstructed*(1+1e-9)+1e-9:reconstructed*(1+1e-8)+1e-9)),
            "reference HP nominal capacity differs from independently reconstructed engineering policy");
        return new(candidate,reconstructed,rating,bounds.AsReadOnly()){PairedRatingFloorKw=pairedRatingFloor,HourlyComparison=circuit?.HourlyComparison==true};
    }

    /// <summary>One capacity design on resolved generator inlets. No building
    /// demand, pipe losses, fixture identity or external ledger is substituted.
    /// This is a conditional equipment design, not a posted energy result.</summary>
    public sealed record ReferenceHeatPumpCapacityDesign(ReferenceHeatPumpSizingEvidence Sizing,
        IReadOnlyList<H5056CrossClassReceipt> Intervals);
    // Runtime-only design authority: the independently materialized generator,
    // not an installed rating or a stored numerical result, owns the capacity.
    public sealed class ReferenceHeatPumpRating
    {
        internal bool SeparateChargingDesign {get;}
        private ReferenceHeatPumpRating(H5056HeatingDhwDefinition definition,ReferenceHeatPumpSizingEvidence sizing,bool separateChargingDesign)
        { SeparateChargingDesign=separateChargingDesign; Zone=definition.ZoneId; Source=definition.SourceId; HourlyComparison=sizing.HourlyComparison; CandidateKw=sizing.DesignCandidateKw; NominalKw=sizing.ExecutedNominalKw; }
        private ZoneId Zone {get;}
        private string Source {get;}
        internal bool HourlyComparison {get;}
        public double CandidateKw {get;}
        public double NominalKw {get;}
        public static H5056HeatingDhwDefinition Bind(H5056HeatingDhwDefinition definition,ReferenceHeatPumpCapacityDesign design,bool separateChargingDesign=false)
        {
            ArgumentNullException.ThrowIfNull(design);
            var sizing=design.Sizing;
            if(definition.ReferenceCapacityRating is not null||
               definition.GeneratorClassification is not {IndependentProductionGenerator:true,GeneratorKind:H5056GeneratorKind.HeatPump,
                   HeatPumpSourceSinkFamily:H5056HeatPumpSourceSinkFamily.OutdoorAirToWater} generator||
               definition.Overrides is not {} overrides||overrides.NominalHeatingPowerKilowatts!=sizing.DesignCandidateKw||
               !double.IsFinite(sizing.ExecutedNominalKw)||sizing.ExecutedNominalKw<sizing.DesignCandidateKw||
               sizing.ExecutedNominalKw<=sizing.MinimumRequiredKw||sizing.ExecutedNominalKw>400||sizing.Months.Count!=12)
                throw new InvalidOperationException("Reference HP capacity does not belong to the independently sized design.");
            var bound=definition with {Overrides=overrides with {NominalHeatingPowerKilowatts=sizing.ExecutedNominalKw},
                GeneratorClassification=generator with {NominalPowerKilowatts=sizing.ExecutedNominalKw}};
            return bound with {ReferenceCapacityRating=new ReferenceHeatPumpRating(bound,sizing,separateChargingDesign)};
        }
        internal void RequireOwner(H5056HeatingDhwDefinition definition)
        {
            if(definition.ZoneId!=Zone||definition.SourceId!=Source||
               definition.Overrides?.NominalHeatingPowerKilowatts!=NominalKw||
               definition.GeneratorClassification?.NominalPowerKilowatts!=NominalKw||
               definition.PhysicalHeatPumpServices is not null||definition.NativeGeneratorIdentity is not null||
               definition.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,
                   LossInput:{StorageType:H5056DhwStorageType.IndirectHeatPumpPost1994,SystemUnitCount:1}}||
               definition.HeatingEmissionAuthoring?.EmitterType!=H5056EmitterType.SurfaceHeating||
               definition.HeatingStorageAuthoring is not null)
                throw new InvalidOperationException("Reference HP rating lost physical owner or topology.");
        }
    }

    public static ReferenceHeatPumpCapacityDesign ResolveReferenceHeatPumpCapacity(EawProject project,ClimateResult climate,
        double nominal,double room,double hours,double dhwSink,IReadOnlyList<double> heatingDays,IReadOnlyList<double> flow,
        MonthlyValues<EnergyKWh> requiredHeating,MonthlyValues<EnergyKWh> requiredDhw,double? pairedRatingFloor=null,double? cylinderLitres=null,IntervalCircuit? circuit=null)
        =>ResolveReferenceHeatPumpCapacity(climate,H5056HeatingDhwCalculator.ResolveHeatPumpTemperatureFrequency(project,climate),
            nominal,room,hours,dhwSink,heatingDays,flow,requiredHeating,requiredDhw,pairedRatingFloor,cylinderLitres,circuit);

    internal static ReferenceHeatPumpCapacityDesign ResolveReferenceHeatPumpCapacity(ClimateResult climate,
        H5056HeatPumpTemperatureFrequencyInput frequency,double nominal,double room,double hours,double dhwSink,
        IReadOnlyList<double> heatingDays,IReadOnlyList<double> flow,MonthlyValues<EnergyKWh> requiredHeating,
        MonthlyValues<EnergyKWh> requiredDhw,double? pairedRatingFloor=null,double? cylinderLitres=null,IntervalCircuit? circuit=null)
    {
        if(cylinderLitres is double storage && (!double.IsFinite(storage)||storage<=0))
            throw new InvalidOperationException("Invalid independent reference DHW cylinder volume.");
        var execution=H5056HeatPumpGenerationCalculator.CalculateSharedReferenceIntervals(climate,frequency,heatingDays,hours,
            room,nominal,dhwSink,flow,requiredHeating.ToArray(),requiredDhw.ToArray(),pairedRatingFloor,cylinderLitres,circuit);
        var sizing=VerifyReferenceHeatPumpSizing(execution.DesignRatingKw,execution.MinimumJointRatingKw,execution.ExecutedRatingKw,
            room,hours,dhwSink,heatingDays,flow,requiredHeating,requiredDhw,execution.Intervals,pairedRatingFloor,cylinderLitres,circuit);
        return new(sizing,execution.Intervals);
    }

    public static HeatPumpEnergy SettleReferenceHeatPump(EawProject project,ClimateResult climate,H5056HeatingDistributionInput heating,
        H5056DhwLossDiagnostics dhw,double bf,double nominal,double dhwRating,double room,double hours,
        IReadOnlyList<double> usageDays,IReadOnlyList<double> heatingDays,IReadOnlyList<double> flow,
        MonthlyValues<EnergyKWh> requiredHeating,MonthlyValues<EnergyKWh> usefulDhw,
        H5056DhwLossInput? referenceDhwTopology=null,double? dailyDhwWh=null,double? pairedRatingFloor=null)
    {
        Require(heating is {EmitterType:H5056EmitterType.SurfaceHeating,DesignFlowTemperatureCelsius:40,DesignReturnTemperatureCelsius:30}&&
            bf>0&&nominal>0&&dhwRating>0&&dhwRating<=nominal&&dhw.StorageVolumePerSystemLitres>0&&
            dhw.ConditionedStorageLosses.AnnualSum==0&&dhw.SystemUnitCount==1&&usageDays.Count==12,
            "independent combined A/W reference service boundary");
        // A supplied physical reference topology owns circulation. Preserve
        // the historical circulating comparison when no topology is supplied.
        var hasCirculation=referenceDhwTopology?.HasCirculation??true;
        var circulation=V(m=>hasCirculation?H5056AuxiliaryEnergyCalculator.DhwCirculationEnergy(bf,Days[m],1):0);
        var charging=V(m=>H5056AuxiliaryEnergyCalculator.DhwStorageChargingEnergy(bf,usefulDhw[m],usageDays[m],dhwRating,1));
        bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
        // OIB §8.3 default indirect A/W plant. No externally declared
        // water/brine source circuit and no separate auxiliary allowance
        // in Table58 for the air-to-water reference COP model.
        var storageAndAuxiliary=referenceDhwTopology is {
                StorageType:H5056DhwStorageType.IndirectHeatPumpPost1994,SystemUnitCount:1,
                LocalStorageUnitCount:null,StorageHasElectricImmersionHeater:false,StorageHasSolarRegister:false}&&
            dailyDhwWh is double daily&&double.IsFinite(daily)&&daily>=0&&
            Near(dhw.TotalReferenceFloorAreaSquareMetres,bf)&&
            Near(dhwRating,K.Eq43DhwNominalPowerWithStorage(bf,daily))&&
            H5056DhwLossCalculator.VerifyStorageLosses(referenceDhwTopology,dhw,climate.MonthlyOutdoorTemperatureCelsius.ToArray(),room,true)&&
            Enumerable.Range(0,12).All(m=>Near(circulation[m],hasCirculation?K.Eq226DhwCirculationPumpAuxiliary(bf,Days[m]):0)&&
                Near(charging[m],K.Eq227DhwStorageChargingPumpAuxiliary(bf,
                    K.Eq228Or230DhwDailyChargingRuntime(usefulDhw[m],usageDays[m],dhwRating),usageDays[m])));
        var requiredDhw=V(m=>K.Eq38RequiredDhwEnergy(usefulDhw[m],dhw.EmissionLosses[m],dhw.DistributionLosses[m],dhw.StorageLosses[m],0,0,circulation[m]));
        var design=ResolveReferenceHeatPumpCapacity(project,climate,nominal,room,hours,dhw.StorageMeanTemperatureCelsius,
            heatingDays,flow,requiredHeating,requiredDhw,pairedRatingFloor);
        var intervals=design.Intervals;
        var execution=design.Sizing;
        var eh=V(m=>intervals.Where(i=>i.Month==m+1).Sum(i=>i.HeatingDrive));
        var ew=V(m=>intervals.Where(i=>i.Month==m+1).Sum(i=>i.DhwDrive));
        var envH=V(m=>requiredHeating[m]-eh[m]);var envW=V(m=>requiredDhw[m]-ew[m]);
        var pumpPower=K.Table56HydronicPumpPowerKilowatts(bf,40,30,H5056EmitterType.SurfaceHeating,execution.ExecutedNominalKw);
        var pump=V(m=>K.Eq243HydronicHeatingPumpAuxiliary(pumpPower,intervals.Where(i=>i.Month==m+1).Sum(i=>i.HeatingHours)));
        Require(Enumerable.Range(0,12).All(m=>
            Math.Abs(intervals.Where(i=>i.Month==m+1).Sum(i=>i.Heat)-requiredHeating[m])<=1e-7&&
            Math.Abs(intervals.Where(i=>i.Month==m+1).Sum(i=>i.Dhw)-requiredDhw[m])<=1e-7&&
            new[]{eh[m],ew[m],envH[m],envW[m],pump[m],circulation[m],charging[m]}.All(v=>double.IsFinite(v)&&v>=0)),
            "independent reference HP monthly heat/drive/environmental energy closure");
        Require(intervals.All(i=>i.HeatingHours>=0&&i.DhwHours>=0&&i.HeatingHours+i.DhwHours<=i.CalendarHours+1e-8)&&
            execution.ExecutedNominalKw>=execution.DesignCandidateKw&&execution.ExecutedNominalKw>execution.MinimumRequiredKw,
            "reference joint compressor capacity and rating closure");
        return new(requiredHeating,requiredDhw,eh,ew,envH,envW,pump,circulation,charging,intervals,
            execution.DesignCandidateKw,execution.MinimumRequiredKw,execution.ExecutedNominalKw)
            {StorageAndAuxiliaryVerified=storageAndAuxiliary,SizingEvidence=execution};
    }

    public static Energy Settle(Rows rows,H5056HeatingGenerationInput generator,H5056DhwLossDiagnostics dhw,double bf,double dailyDhwWh,double room,double dailyHours,
        IReadOnlyList<double> usageDays,IReadOnlyList<double> heatingDays,IReadOnlyList<double> outdoor,IReadOnlyList<double> mean,
        MonthlyValues<EnergyKWh> requiredHeating,MonthlyValues<EnergyKWh> usefulDhw)
    {
        Require(new[]{usageDays,heatingDays,outdoor,mean}.All(x=>x.Count==12&&x.All(double.IsFinite))&&requiredHeating.ToArray().All(x=>double.IsFinite(x)&&x>=0)&&usefulDhw.ToArray().All(x=>double.IsFinite(x)&&x>=0),"invalid reference operation boundary");
        var rating=generator.NominalPowerPerSystemKilowatts;
        var pellet=generator.Fuel==H5056BoilerFuel.Solid;
        Require(rating>0&&generator.Modulating&&generator.Route==H5056HeatingGenerationRoute.CombinedBoiler&&(generator.Fuel is H5056BoilerFuel.Gas or H5056BoilerFuel.Solid)&&generator.HasDhwStorage&&generator.SystemUnitCount==1&&pellet==(rows.HeatingBuffer is not null)&&pellet==rows.Auxiliary.HasHeatingStorageChargingPump,"reference combined gas/pellet boiler and compatible buffer required");
        var circulation=V(m=>rows.Auxiliary.HasDhwCirculationPump?K.Eq226DhwCirculationPumpAuxiliary(bf,Days[m]):0);
        // B9 combined-rating charging runtime, not the Actual Eq43 storage-pump rating.
        var charging=V(m=>K.Eq227DhwStorageChargingPumpAuxiliary(bf,K.Eq228Or230DhwDailyChargingRuntime(usefulDhw[m],usageDays[m],rating),usageDays[m]));
        var requiredDhw=V(m=>K.Eq38RequiredDhwEnergy(usefulDhw[m],dhw.EmissionLosses[m],dhw.DistributionLosses[m],dhw.StorageLosses[m],0,0,circulation[m]));
        var gen=H5056HeatingGenerationCalculator.Calculate(generator,requiredHeating.ToArray(),requiredDhw.ToArray(),requiredHeating.ToArray(),heatingDays,usageDays,dailyHours,mean,outdoor,bf,dailyDhwWh,room,dhw.StorageMeanTemperatureCelsius,dhw.MeanPipeTemperatureCelsius.ToArray(),H5056NormativeDefaults.HigherToLowerHeatingValueFactor(pellet?H5056EnergyCarrier.Biomass:H5056EnergyCarrier.NaturalGas),resolvedDhwStorageVolumePerSystemLitres:dhw.StorageVolumePerSystemLitres,singleFamilyHouse:rows.Dhw.SingleFamilyHouse,diagnosticMaximumReferenceCombinedRuntime:true);
        var power=K.Table56HydronicPumpPowerKilowatts(bf,rows.Heating.DesignFlowTemperatureCelsius,rows.Heating.DesignReturnTemperatureCelsius,rows.Heating.EmitterType,rating);
        var burnerPower=K.Table57HeatingBurnerFanPowerKilowatts(rating,rows.Auxiliary.ComponentAge==H5056AuxiliaryComponentAge.From2004,pellet,rows.Auxiliary.BurnerFanType!=H5056AuxiliaryBurnerFanType.None);
        var runtime=Enumerable.Range(0,12).Select(m=>K.Eq79Or107GeneratorRuntimeHours(requiredHeating[m]+requiredDhw[m],rating)).ToArray();
        Require(runtime.Select((x,m)=>double.IsFinite(x)&&x>=0&&x<=Days[m]*24).All(x=>x),"combined reference runtime exceeds calendar");
        var pump=V(m=>K.Eq243HydronicHeatingPumpAuxiliary(power,runtime[m]));
        var burner=V(m=>H5056AuxiliaryEnergyCalculator.CombinedBoilerDrive(burnerPower,runtime[m],1,true,true,usageDays[m],heatingDays[m]));
        var bufferPump=V(m=>pellet?K.Eq245HeatingStoragePumpAuxiliary(bf,K.Eq246HeatingStorageRuntime(requiredHeating[m]+requiredDhw[m],rating)):0);
        var blowerPower=pellet?K.Table57BiomassFeedPowerKilowatts(rating,true,false):0;
        var blower=V(m=>pellet?K.Eq253HeatingBiomassBlowerAuxiliary(blowerPower,heatingDays[m],usageDays[m],true):0);
        var heat=V(m=>requiredHeating[m]+gen.HeatingGenerationLosses[m]);
        var water=V(m=>K.Eq16MonthlyDhwHeatingEnergyDemand(usefulDhw[m],dhw.EmissionLosses[m]+dhw.DistributionLosses[m]+dhw.StorageLosses[m]+gen.DhwGenerationLosses[m],0,0,circulation[m],0));
        Require(new[]{heat,water,pump,circulation,charging,burner,bufferPump,blower}.All(v=>v.ToArray().All(x=>double.IsFinite(x)&&x>=0)),"invalid reference energy ledger");
        return new(heat,water,pump,circulation,charging,burner,gen.Diagnostics){HeatingBufferPump=bufferPump,BiomassBlower=blower};
    }
}
