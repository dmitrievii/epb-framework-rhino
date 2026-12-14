using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Engineering operator-scope receipt for the regression-qualified NWG
/// direct-electric absorption, DX and unconditioned air-renewal combinations.
/// Does not select a solver, read a validation target, or authorize a statutory result.
/// Ref/Zul remain independently calculated comparative states, not admitted by this receipt.</summary>
internal static class H5050NwgActualPairAdmission
{
    private static readonly HashSet<string> KnownHolds = new(StringComparer.Ordinal)
    { "AUD-H5056-010", "H5056_RUNTIME_SOURCE_OPEN", "H5056_VALIDATION_ONLY_CONTEXT" };

    private static bool IsSharedPhysicalScope(EawCalculationRequest request)
    {
        if(!H5050InstalledAirServiceSelection.CanAutoBind(request)) return false;
        var z=request.Project.UseZones.Single();
        if(z.UsageProfileId.Value!="OFFICE") return false;
        var d=request.HeatingDhwDefinitions.Single();
        if(!H5056ActualReferenceMethod.IsCoupledNwgSecondary(d) || d.HeatingDistributionAuthoring is not {DistributionLengthMetres:null,RiserLengthMetres:null,BranchLengthMetres:null}) return false;
        // Match resolved physical rows, excluding source labels. The historical equal-diameter
        // row is an explicit input; neither a fixture identifier nor a numerical output.
        var emission=H5056ResolvedHeatingEquipment.Emission(d);
        var sourceEmission=H5056HeatingEmissionCatalog.Resolve(d.Preset);
        if((emission with {Source="",SourceTranscribed=false}) != (sourceEmission with {Source="",SourceTranscribed=false})) return false;
        var distribution=H5056ResolvedHeatingEquipment.Distribution(d);
        var sourceDistribution=H5056HeatingDistributionCatalog.Resolve(d.Preset) with {DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025};
        if((distribution with {Source="",SourceTranscribed=false}) != (sourceDistribution with {Source="",SourceTranscribed=false}))return false;
        var dhw=H5056DhwLossCatalog.Resolve(d.Preset) with {DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025};
        H5056DhwLossInput CanonDhw(H5056DhwLossInput x)=>x with {Source="",SourceTranscribed=false,ProjectDeclaredAndValidated=false};
        if(d.DhwTopology is not {} topology || CanonDhw(topology.LossInput)!=CanonDhw(dhw))return false;
        var l=request.LightingDefinitions.Single();
        return l.B8110RoomLoadFactor==1 && !l.DimmingAvailable && l.DaylightDeskModel is null && l.DimmingCurve is null && l.SwitchingGroups is null &&
            l.H5059 is {Method:H5059LightingMethod.Benchmark,AreaFraction:1,LuminaireType:H5059LuminaireType.RasterPrismatic,LampType:H5059LampType.LedUnspecified,
                OccupancyControl:H5059OccupancyControl.ManualOnOff,ConstantLightSystem:H5059ConstantLightSystem.NonDimmable,EmergencyLighting:false,
                SpecificConnectedLightingPowerWattsPerSquareMetre:null,DeclaredBelEbKilowattHoursPerSquareMetreYear:null,DetailedEvidence:null};
    }
    private static bool IsAbsorption(EawCalculationRequest request)
    {
        if(request.RltDefinitions.Count!=0 || request.CoolingDefinitions.Count!=1 ||
            request.Project.VentilationDefinitions.Single().Mode!=VentilationMode.Natural ||
            !request.Project.VentilationDefinitions.Single().NightVentilationAvailable) return false;
        var c=request.CoolingDefinitions.Single();
        if(c.NominalCoolingCapacityKilowatts<=0 || !double.IsFinite(c.NominalCoolingCapacityKilowatts) || c.StaticPumpCircuit is null)return false;
        var expected=new H5058CoolingDefinition(c.ZoneIds,H5058CoolingSystemKind.AbsorptionActivatedSlab,"",
            FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,
            CoolingWaterTemperatures:H5058CoolingWaterTemperaturePair.C27_33,ChilledWaterTemperatures:H5058ChilledWaterTemperaturePair.C14_8,
            PartLoadControlKind:H5058PartLoadControlKind.LibrAbsorptionVII,HeatRejectionKind:H5058HeatRejectionKind.EvaporativeClosed,
            CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,StaticCoolingSystem:H5058StaticCoolingSystemKind.ActivatedSlab18_20,
            NominalCoolingCapacityKilowatts:c.NominalCoolingCapacityKilowatts,CoolingWaterOperation:H5058CoolingWaterOperationKind.VariableEvaporative,
            BuildingUse:H5058BuildingUseKind.Office,AbsorptionHeatingMediumInletTemperature:H5058HeatingMediumInletTemperature.C80,
            StaticPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.None,SourceNote:""))
            {SourceNote="",CapacityResolutionSource=""};
        if((c with {SourceId="",SourceNote="",CapacityResolutionSource="",StaticPumpCircuit=c.StaticPumpCircuit with {SourceNote=""}})!=expected)return false;
        return true;
    }

    private static bool IsDx(EawCalculationRequest request)
    {
        var v=request.Project.VentilationDefinitions.Single();
        if(request.SiteDesignTemperature is null || request.RltDefinitions.Count!=0 || request.CoolingDefinitions.Count!=1 ||
            v.Mode!=VentilationMode.Natural || !v.NightVentilationAvailable || v.SummerBypassAvailable ||
            v.HeatRecoveryTemperatureEfficiency is not null || v.HeatRecoveryMoistureEfficiency is not null ||
            v.GroundHeatExchangerEfficiencyHeating!=0 || v.GroundHeatExchangerEfficiencyCooling!=0) return false;
        var c=request.CoolingDefinitions.Single();
        if(c.NominalCoolingCapacityKilowatts<=0 || !double.IsFinite(c.NominalCoolingCapacityKilowatts))return false;
        var expected=new H5058CoolingDefinition(c.ZoneIds,H5058CoolingSystemKind.AirCooledRoomCompression,"",
            FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,
            RoomUnitKind:H5058RoomUnitKind.MultiSplit,PartLoadControlKind:H5058PartLoadControlKind.OnOffSingleZoneD,
            RoomFanKind:H5058RoomFanKind.ChilledWaterFanCoil6C,CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,
            StaticCoolingSystem:H5058StaticCoolingSystemKind.DirectExpansion,NominalCoolingCapacityKilowatts:c.NominalCoolingCapacityKilowatts,
            BuildingUse:H5058BuildingUseKind.Office){SourceNote="",CapacityResolutionSource=""};
        return (c with {SourceId="",SourceNote="",CapacityResolutionSource=""})==expected;
    }

    private static bool IsAirRenewal(EawCalculationRequest request)
    {
        var v=request.Project.VentilationDefinitions.Single();
        if(request.SiteDesignTemperature is null || request.CoolingDefinitions.Count!=0 || request.RltDefinitions.Count!=1 ||
            v.Mode!=VentilationMode.Mechanical || v.NightVentilationAvailable || v.SummerBypassAvailable ||
            v.HeatRecoveryTemperatureEfficiency is not null || v.HeatRecoveryMoistureEfficiency is not null ||
            v.HeatRecoveryDuctCorrectionFactor!=1 || v.GroundHeatExchangerEfficiencyHeating!=0 || v.GroundHeatExchangerEfficiencyCooling!=0 ||
            v.MechanicalAirFlowCubicMetresPerHour is not double flow || !double.IsFinite(flow) || flow<=0)return false;
        var d=request.RltDefinitions.Single();
        if(d.HumidifierKind!=H5057HumidifierKind.None || d.HumidityRequirement!=H5057HumidityRequirement.None)return false;
        var expected=new H5057RltDefinition(v.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,"",
            SourceInputsClosed:true,SourceNote:"",SfpUsageClass:H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres,UseNormativeDefaultSfp:true);
        return (d with {SourceId="",SourceNote="",Humidifier=null})==expected;
    }

    private static bool IsProcessAirHeating(EawCalculationRequest request)
    {
        var v=request.Project.VentilationDefinitions.Single();
        if(request.SiteDesignTemperature is null || request.CoolingDefinitions.Count!=0 || request.RltDefinitions.Count!=1 ||
            v.Mode!=VentilationMode.Mechanical || !v.NightVentilationAvailable || v.SummerBypassAvailable ||
            v.HeatRecoveryTemperatureEfficiency!=0.5 || v.HeatRecoveryMoistureEfficiency!=0 || v.HeatRecoveryDuctCorrectionFactor!=1 ||
            v.GroundHeatExchangerEfficiencyHeating!=0.15 || v.GroundHeatExchangerEfficiencyCooling!=0 ||
            v.MechanicalAirFlowCubicMetresPerHour is not double flow || !double.IsFinite(flow) || flow<=0)return false;
        var d=request.RltDefinitions.Single();
        if(d.AirHeating is not {} air || d.Humidifier is not {} humid)return false;
        var expected=new H5057RltDefinition(v.Id,H5057SystemKind.ConstantVolumeProcess,H5057ConditioningKind.Heating,"",
            SourceInputsClosed:true,SourceNote:"",Humidifier:new(H5057HumidifierKind.Steam,H5057HumidityRequirement.WithTolerance,
                SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true,SourceNote:""),
            HeatRecoveryKind:H5057HeatRecoveryKind.Heat,HeatRecoveryFraction:0.5,MoistureRecoveryFraction:0,
            GroundHeatExchangerHeatingEfficiency:0.15,SfpUsageClass:H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres,UseNormativeDefaultSfp:true)
            {AirHeating=new(H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true,SourceNote:"")};
        return (d with {SourceId="",SourceNote="",AirHeating=air with {SourceNote=""},Humidifier=humid with {SourceNote=""}})==expected;
    }

    private static bool IsCooledProcessAir(EawCalculationRequest request, bool rltOnly)
    {
        var v=request.Project.VentilationDefinitions.Single();
        double recovery=rltOnly?0.73:0.67, moisture=rltOnly?0.5:0;
        if(request.SiteDesignTemperature is null || request.CoolingDefinitions.Count!=1 || request.RltDefinitions.Count!=1 ||
            v.Mode!=VentilationMode.Mechanical || v.NightVentilationAvailable!=rltOnly || v.SummerBypassAvailable ||
            v.HeatRecoveryTemperatureEfficiency!=recovery || v.HeatRecoveryMoistureEfficiency!=moisture || v.HeatRecoveryDuctCorrectionFactor!=1 ||
            v.GroundHeatExchangerEfficiencyHeating!=0 || v.GroundHeatExchangerEfficiencyCooling!=0 ||
            v.MechanicalAirFlowCubicMetresPerHour is not double flow || !double.IsFinite(flow) || flow<=0)return false;
        var d=request.RltDefinitions.Single();
        if(d.AirHeating is not {} air || d.Humidifier is not {} humid)return false;
        var expected=new H5057RltDefinition(v.Id,rltOnly?H5057SystemKind.VariableVolumeProcess:H5057SystemKind.ConstantVolumeProcess,H5057ConditioningKind.HeatingHumidificationCooling,"",
            MaximumVolumeFlowCubicMetresPerHour:rltOnly?flow:null,SourceInputsClosed:true,SourceNote:"",Humidifier:rltOnly?new(H5057HumidifierKind.Steam,H5057HumidityRequirement.WithTolerance,
                SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true,SourceNote:""):
                new(H5057HumidifierKind.Evaporative,H5057HumidityRequirement.WithTolerance,H5057EvaporativeHumidifierType.HighPressure,H5057EvaporativeControlKind.SpeedControlled,6.0,SourceInputsClosed:true,SourceNote:""),
            HeatRecoveryKind:rltOnly?H5057HeatRecoveryKind.HeatAndMoisture:H5057HeatRecoveryKind.Heat,HeatRecoveryFraction:recovery,MoistureRecoveryFraction:moisture,
            SfpUsageClass:H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres,UseNormativeDefaultSfp:true)
            {AirHeating=new(H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true,SourceNote:"")};
        if((d with {SourceId="",SourceNote="",AirHeating=air with {SourceNote=""},Humidifier=humid with {SourceNote=""}})!=expected)return false;
        var c=request.CoolingDefinitions.Single();
        if(!double.IsFinite(c.NominalCoolingCapacityKilowatts)||c.NominalCoolingCapacityKilowatts<=0 || c.RltPumpCircuit is null)return false;
        var expectedCooling=new H5058CoolingDefinition(c.ZoneIds,rltOnly?H5058CoolingSystemKind.WaterCooledCentralCompression:H5058CoolingSystemKind.RltPlusFanCoilCompression,"",
            FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,SourceNote:"",UseNormativeGenerationDefaults:true,
            Refrigerant:rltOnly?H5058Refrigerant.R717:H5058Refrigerant.R407C,CompressorKind:rltOnly?H5058CompressorKind.Screw:H5058CompressorKind.PistonScroll,
            CoolingWaterTemperatures:rltOnly?H5058CoolingWaterTemperaturePair.C27_33:H5058CoolingWaterTemperaturePair.C40_45,ChilledWaterTemperatures:H5058ChilledWaterTemperaturePair.C6_0,
            PartLoadControlKind:rltOnly?H5058PartLoadControlKind.ScrewSlideSingleStageV:H5058PartLoadControlKind.PistonScrollMultistageII,
            HeatRejectionKind:rltOnly?H5058HeatRejectionKind.EvaporativeClosed:H5058HeatRejectionKind.Dry,
            CoolingTopology:rltOnly?H5058CoolingTopology.RltOnly:H5058CoolingTopology.CombinedRltAndStatic,
            RltCoolingMedium:H5058RltCoolingMediumKind.ChilledWater6_12,RltHumidityRequirement:H5058HumidityRequirement.WithTolerance,
            StaticCoolingSystem:rltOnly?H5058StaticCoolingSystemKind.None:H5058StaticCoolingSystemKind.ChilledWater6_12,
            NominalCoolingCapacityKilowatts:c.NominalCoolingCapacityKilowatts,CoolingWaterOperation:rltOnly?H5058CoolingWaterOperationKind.VariableEvaporative:H5058CoolingWaterOperationKind.VariableDry,
            RltHeatRecoveryPresent:true,StaticPumpCircuit:rltOnly?null:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.CoolingCeilingOrConvector,SourceNote:""),
            RltPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,rltOnly?H5058PumpComponent.None:H5058PumpComponent.CentralAirCooler,SourceNote:"")) {CapacityResolutionSource=""};
        return (c with {SourceId="",SourceNote="",CapacityResolutionSource="",StaticPumpCircuit=c.StaticPumpCircuit is {} pump?pump with {SourceNote=""}:null,RltPumpCircuit=c.RltPumpCircuit with {SourceNote=""}})==expectedCooling;
    }

    internal static void Admit(EawCalculationRequest authored,EawOrchestrationResult run)
    {
        if(!IsSharedPhysicalScope(authored))return;
        var absorption=IsAbsorption(authored); var dx=IsDx(authored); var airRenewal=IsAirRenewal(authored); var processAir=IsProcessAirHeating(authored); var uncooled=airRenewal||processAir; var combined=IsCooledProcessAir(authored,false); var rltOnly=IsCooledProcessAir(authored,true);
        if(!(absorption || dx || uncooled || combined || rltOnly) || run.Exception is not null || run.ApEquivalentH5050Settlement is not {} receipt)return;
        var result=run.H5050FinalEnergy;
        if(result is null || !result.IsCalculated || result.SourceSurfaceClosed || result.H5050_2NumericallyAccepted ||
            result.ValidatedProduction is not null || result.BatchValidatedProduction is not null || result.ActualPairValidatedProduction is not null ||
            result.Scenarios.Any(s=>s.IsComplete) || result.Requirements.Count!=0)return;
        var pair=receipt.States.Where(s=>s.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate).OrderBy(s=>s.Scenario).ToArray();
        if(pair.Length!=2 || pair[0].Scenario!=H5050ScenarioKind.RealReferenceClimate || pair[1].Scenario!=H5050ScenarioKind.RealSiteClimate ||
            ReferenceEquals(pair[0].Ledger,pair[1].Ledger) || ReferenceEquals(pair[0].ComparativeHeating,pair[1].ComparativeHeating))return;
        var holds=new HashSet<string>(StringComparer.Ordinal);
        foreach(var s in pair)
        {
            var indicator=rltOnly?s.SettledEquipmentIndicators:s.ComparativeLedgerIndicators;
            if(indicator is null || indicator.IsComplete || (rltOnly ? s.ComparativeLedgerIndicators is not null || s.IndicatorHold!="Missing service closure: H5058 unallocated useful cooling remains visible; no complete cooling coverage claim." : s.SettledEquipmentIndicators is not null || s.IndicatorHold is not null) ||
                s.Ledger is not {} ledger || ledger.Flows.Count==0 || (rltOnly ? s.CoolingAllocation is not {UnallocatedKilowattHours:>1e-8} : uncooled ? s.CoolingAllocation is not null : s.CoolingAllocation is not {UnallocatedKilowattHours:<=1e-8}) ||
                s.CertificateThermalState is not {} thermal || thermal.Scenario!=s.Scenario ||
                s.ComparativeHeating is not {Zones.Count:1} heating || s.ActualServiceReport is not {} services ||
                (!result!.Scenarios.Any(x=>x.Scenario==s.Scenario && ReferenceEquals(x,indicator))) ||
                ledger.Flows.Any(f=>f.IsExport || (!uncooled && f.UncooledNwgFanOutsideCertificateScope) || f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0)) ||
                ledger.Flows.Any(f=>f.Use==H5050EnergyUse.Cooling)==uncooled || ledger.Flows.Any(f=>f.Use==H5050EnergyUse.Cooling && f.Carrier!=H5050EnergyCarrier.Electricity))return;
            var h=heating.Zones.Single();
            holds.UnionWith(h.Readiness.OpenFindings);
            // Process-air uses the existing source-open monthly heating-period mapping;
            // only its reconciled service balance has the separately validated active-month calendar.
            var mapping=(processAir||combined||rltOnly)?"AT2025_EQ59_63_DHEIZ_FH_CLOSED_THETA_BOUNDARY_OPEN":H5056ActualReferenceMethod.PeriodMapping;
            if(h.HeatingPeriod?.MappingState!=mapping || !holds.IsSubsetOf(KnownHolds))return;
            bool Equal(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&a>=0&&b>=0&&Math.Abs(a-b)<=1e-6;
            var scopedServices=services.Where(x=>x.Name!="technical_only_cooling_period_fan").ToArray();
            var scopedFlows=ledger.Flows.Where(x=>!x.UncooledNwgFanOutsideCertificateScope).ToArray();
            if((processAir||combined||rltOnly) && (s.HumidificationFinalEnergy is not {} humid || humid.AnnualSum<=0 ||
                ledger.Flows.Count(x=>x.Use==H5050EnergyUse.Humidification)!=1 ||
                ledger.Flows.Any(x=>x.Use==H5050EnergyUse.Humidification && x.Carrier!=H5050EnergyCarrier.Electricity) ||
                Enumerable.Range(0,12).Any(m=>!Equal(humid[m],ledger.Flows.Where(x=>x.Use==H5050EnergyUse.Humidification).Sum(x=>x.EnergyKilowattHours[m])))))return;
            if(uncooled && (ledger.Flows.Any(x=>x.UncooledNwgFanOutsideCertificateScope && (x.Use!=H5050EnergyUse.Ventilation || x.Carrier!=H5050EnergyCarrier.Electricity)) ||
                s.HeatingFan is null || s.CoolingFan is null))return;
            for(int m=0;m<12;m++)
                // H5050 Eq.78/81/83 excludes BefEB from EEB; primary/carbon still include it.
                if(!Equal(scopedServices.Where(x=>x.Name!="humidification").Sum(x=>x.Energy[m]),indicator.FinalEnergyDemand[m]) || !Equal(scopedFlows.Where(x=>x.Use!=H5050EnergyUse.Humidification).Sum(x=>x.EnergyKilowattHours[m]),indicator.FinalEnergyDemand[m]) ||
                    !Equal(scopedServices.Sum(x=>x.Converted.PrimaryTotal[m]),indicator.PrimaryEnergyDemand[m]) || !Equal(scopedServices.Sum(x=>x.Converted.PrimaryNonRenewable[m]),indicator.PrimaryEnergyNonRenewable[m]) ||
                    !Equal(scopedServices.Sum(x=>x.Converted.PrimaryRenewable[m]),indicator.PrimaryEnergyRenewable[m]) || !Equal(scopedServices.Sum(x=>x.Converted.CarbonDioxideEquivalentKilograms[m]),indicator.CarbonDioxideEquivalentKilograms[m]) ||
                    (uncooled && (!Equal(ledger.Flows.Where(x=>x.Use==H5050EnergyUse.Ventilation&&!x.UncooledNwgFanOutsideCertificateScope).Sum(x=>x.EnergyKilowattHours[m]),s.HeatingFan![m]) ||
                    !Equal(ledger.Flows.Where(x=>x.UncooledNwgFanOutsideCertificateScope).Sum(x=>x.EnergyKilowattHours[m]),s.CoolingFan![m]))))return;
        }
        holds.UnionWith(new[]{"AT25-X-001-IG_CALENDAR_GAIN_CONVENTION","H5050_REF_ZUL_ENERGY_STATES_OPEN","H5050_STRICT_SOURCE_CLOSURE_OPEN","H5058_COMPARATIVE_CALENDAR_GEOMETRY_AND_SLAB_SPREAD_OPEN","H5050_CERTIFICATE_GAIN_STATE_SOURCE_OPEN"});
        if(uncooled)holds.Add("H5050_UNCOOLED_NWG_FAN_CERTIFICATE_SCOPE_OPEN");
        if(processAir||combined||rltOnly)holds.Add("H5056_AP_PROCESS_AIR_RECOVERY_CALENDAR_SOURCE_OPEN");
        if(combined)holds.Add("H5057_AP_HUMIDIFIER_FULL_FLOW_SOURCE_OPEN");
        if(rltOnly)
        {
            holds.Add("H5058_RLT_ONLY_UNALLOCATED_COOLING");
            holds.Add("H5050_RLT_ONLY_STATUTORY_BOUNDARY_OPEN");
            var equipmentAdmission=new H5050ValidatedProductionReceipt("NWG variable-volume process air, RLT-only chilled water; installed equipment energy only, uncovered cooling preserved",
                "REF12H34 direct AP monthly H5058 and annual normative regression; REF12H35 engineering equipment-only admission",
                Array.AsReadOnly(pair.Select(x=>x.Scenario).ToArray()),Array.AsReadOnly(holds.OrderBy(x=>x,StringComparer.Ordinal).ToArray()));
            run.ApEquivalentH5050Settlement=receipt with {EquipmentOnlyActualAdmission=new(equipmentAdmission,Array.AsReadOnly(pair.Select(x=>new H5050ApEquivalentServiceSettlement.EquipmentOnlyActualState(x.Scenario,x.SettledEquipmentIndicators!,x.CoolingAllocation!)).ToArray()))};
            run.Diagnostics.Add(new Diagnostic("REF12H35_RLT_ONLY_EQUIPMENT_ACTUAL_ADMITTED",DiagnosticSeverity.Information,"Installed equipment Actual energy qualified; physical cooling shortfall preserved; no whole-building statutory result."));
            return;
        }
        var admission=combined?new H5050ValidatedProductionReceipt("NWG constant-volume indirect process-air heating; high-pressure speed-controlled humidifier; combined RLT and static cooling",
            "REF12H34 actual-pair operator regression; engineering scope only; independent Ref/Zul and statutory qualification withheld",
            Array.AsReadOnly(pair.Select(x=>x.Scenario).ToArray()),Array.AsReadOnly(holds.OrderBy(x=>x,StringComparer.Ordinal).ToArray())):processAir?new H5050ValidatedProductionReceipt("NWG office constant-volume process-air heating; indirect heater, electric steam humidification, sensible recovery, ground heat exchanger, night ventilation; no cooling plant",
            "REF12H33 actual-pair operator regression; engineering scope only; independent Ref/Zul and statutory qualification withheld",
            Array.AsReadOnly(pair.Select(x=>x.Scenario).ToArray()),Array.AsReadOnly(holds.OrderBy(x=>x,StringComparer.Ordinal).ToArray())):absorption?new H5050ValidatedProductionReceipt("NWG office natural ventilation; shared secondary district heating/DHW; manual radiator control and historical pipe rows; direct-electric absorption activated slab",
            "REF12H25 actual-pair operator regression; engineering scope only; independent Ref/Zul and statutory qualification withheld",
            Array.AsReadOnly(pair.Select(x=>x.Scenario).ToArray()),Array.AsReadOnly(holds.OrderBy(x=>x,StringComparer.Ordinal).ToArray())):
            new H5050ValidatedProductionReceipt(dx?"NWG office natural ventilation; shared secondary district heating/DHW; manual radiator control and historical pipe rows; DX multisplit cooling; declared site NAT":
                "NWG office mechanical air renewal without heat recovery or conditioning; shared secondary district heating/DHW; manual radiator control and historical pipe rows; declared site NAT",
                "REF12H29 actual-pair operator regression; engineering scope only; independent Ref/Zul and statutory qualification withheld",
                Array.AsReadOnly(pair.Select(x=>x.Scenario).ToArray()),Array.AsReadOnly(holds.OrderBy(x=>x,StringComparer.Ordinal).ToArray()));
        run.AttachFinalEnergyAdmission(result! with {ActualPairValidatedProduction=admission});
        run.Diagnostics.Add(new Diagnostic(combined?"REF12H35_COMBINED_RLT_ACTUAL_PAIR_VALIDATED_PRODUCTION":processAir?"REF12H34_PROCESS_AIR_ACTUAL_PAIR_VALIDATED_PRODUCTION":absorption?"REF12H26_ABSORPTION_ACTUAL_PAIR_VALIDATED_PRODUCTION":dx?"REF12H30_DX_ACTUAL_PAIR_VALIDATED_PRODUCTION":"REF12H30_AIR_RENEWAL_ACTUAL_PAIR_VALIDATED_PRODUCTION",DiagnosticSeverity.Information,
            absorption?"Previously regression-qualified absorption Actual RK/SK engineering operator executed; Ref/Zul and statutory admission remain open.":"Previously regression-qualified Actual RK/SK engineering operator executed; Ref/Zul and statutory admission remain open."));
    }
}
