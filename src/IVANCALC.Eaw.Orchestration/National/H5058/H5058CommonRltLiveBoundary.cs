using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Consumes one actual calculated state. Master must bind to Scope.ForCalculatedState before posting.</summary>
public static class H5058CommonRltLiveBoundary
{
    private static void Need(bool condition,string detail)
    { if(!condition)throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: "+detail); }
    private static bool Same(MonthlyValues<EnergyKWh>? a,MonthlyValues<EnergyKWh> b)=>
        a is not null&&a.ToArray().SequenceEqual(b.ToArray());
    /// <summary>Bind the already validated WP04 physical passport to the existing H5058
    /// monthly pump-owner contract. The original component circuit is moved, not copied
    /// into a second settlement route. Call before calculating or fingerprinting the request.
    /// The caller must extract the unique passport from the same materialized physical model
    /// after ValidateDeclaredCommonNetworks (including its no-branch-pump check).
    /// This structural binding does not establish normative source closure.</summary>
    public static H5058CoolingDefinition BindAuthoredCommonPump(EawTechnicalSystemModel graph,
        H5058CoolingDefinition definition,string generatorId,string plantId,string pumpId)
    {
        Need(!string.IsNullOrWhiteSpace(generatorId)&&!string.IsNullOrWhiteSpace(plantId)&&
            !string.IsNullOrWhiteSpace(pumpId)&&generatorId!=pumpId&&plantId!=pumpId&&
            definition.GeneratorMachines is {Count:1} machines&&machines[0].Id==generatorId&&
            definition.CoolingTopology==H5058CoolingTopology.RltOnly&&definition.RltPumpCircuit is not null&&
            definition.StaticPumpCircuit is null&&definition.IndependentPumps is null&&
            definition.RltCoolingPumpEnergyRatio==0&&definition.StaticCoolingPumpEnergyRatio==0,
            "unique authored common cooling circuit and passport identity required");
        Need(graph.GeneratorUnits.Count(g=>g.Id==generatorId&&g.Services.HasFlag(EawTechnicalService.AirCooling))==1&&
            graph.Plants.Count(p=>p.Id==plantId&&p.GeneratorUnitIds.SequenceEqual(new[]{generatorId})&&
                p.Services.HasFlag(EawTechnicalService.AirCooling))==1&&
            graph.Plants.Count(p=>p.GeneratorUnitIds.Contains(generatorId))==1&&
            !graph.GeneratorUnits.Any(g=>g.Id==pumpId)&&!graph.Circuits.Any(c=>c.Id==pumpId)&&
            !graph.Plants.Any(p=>p.Id==pumpId)&&!graph.StorageUnits.Any(s=>s.Id==pumpId)&&
            !graph.Emissions.Any(e=>e.Id==pumpId),
            "passport does not identify a unique canonical cooling plant or pump identity collides");
        var bound=definition with {RltPumpCircuit=null,IndependentPumps=[new(pumpId,null,definition.RltPumpCircuit!)]};
        _=H5058CoolingCalculator.ResolveCommonRltPump(bound);
        return bound;
    }

    public static H5058CoolingCalculator.CommonRltSourceReceipt Calculate(EawOrchestrationResult state)
        =>CalculateCore(state,false);

    /// <summary>Native common monthly component calculation. Only the exact
    /// calculated H5056 receipt and independently recomputed local DHW may
    /// enter this boundary. It cannot authorize H5050 carrier publication.</summary>
    internal static H5058CoolingCalculator.CommonRltSourceReceipt CalculateNativeComponent(EawOrchestrationResult state)
        =>CalculateCore(state,true);

    private static H5058CoolingCalculator.CommonRltSourceReceipt CalculateCore(EawOrchestrationResult state,bool nativeComponent)
    {
        var request=state.Request;
        Need(state.Exception is null&&state.H5050FinalEnergy is null&&state.H5058Cooling is null&&
            request is not null&&request.ClimateOverride is null&&request.MonthlyEnergyNeedOverride is null&&
            !request.EnableApEquivalentRltCoolingComparison&&!request.EnableApEquivalentH5050Settlement,
            "competing or nonnormative calculated state");
        var graph=request!.GroupedCanonicalGraph??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: no canonical graph");
        var climate=state.Climate??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: no actual climate");
        var demand=state.MonthlyDemand??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: no calculated B8110 demand");
        var rlt=state.H5057Rlt??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: no actual H5057 result");
        var heat=state.H5056HeatingDhw??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: no actual H5056 result");
        var air=state.AhuMonthlyHandoff??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: no actual AHU owner handoff");
        Need(state.EffectiveProject is not null&&climate.Basis==request.ClimateBasis&&demand.ClimateBasis==climate.Basis&&
            air.Climate==climate.Basis&&air.Owners.Count>0&&air.Owners.All(o=>o.Branches.Count>0&&o.SourceClosed)&&air.SourceClosed,
            "climate mismatch or open common AHU owners");
        Need(request.CoolingDefinitions.Count==1&&request.CoolingDefinitions[0].GeneratorMachines is {Count:1}&&
            !graph.ZoneEmissionAssignments.Any(a=>a.Service==EawTechnicalService.SpaceCooling),
            "one actual common RLT-only generator and no static cooling required");
        var definition=request.CoolingDefinitions[0];
        var machine=definition.GeneratorMachines![0];
        var generator=graph.GeneratorUnits.Single(g=>g.Id==machine.Id);
        Need(generator.Services.HasFlag(EawTechnicalService.AirCooling)&&
            generator.Capabilities.Count(c=>c.Services.HasFlag(EawTechnicalService.AirCooling))==1&&
            generator.Capabilities.Single(c=>c.Services.HasFlag(EawTechnicalService.AirCooling)).NominalOutputKilowatts==machine.NominalCoolingCapacityKilowatts,
            "actual canonical chiller nameplate disagrees with H5058");
        var links=H505xMonthlyGeneratorRequests.ResolveGraphConnections(graph,new[]{EawTechnicalService.AirCooling});
        var branches=air.Owners.SelectMany(o=>o.Branches.Select(b=>(Owner:o,Branch:b))).ToArray();
        Need(links.Count==branches.Length&&branches.Length==rlt.Zones.Count&&
            branches.Select(x=>x.Branch.ZoneId).Distinct(StringComparer.Ordinal).Count()==branches.Length&&
            branches.Select(x=>x.Branch.VentilationId).Distinct(StringComparer.Ordinal).Count()==branches.Length&&
            air.Owners.All(o=>o.CoolingGeneratorId==machine.Id)&&links.All(l=>l.Link.GeneratorId==machine.Id&&
                branches.Count(b=>b.Owner.AhuId==l.Link.OwnerId&&b.Branch.ZoneId==l.Path.ZoneId.Value)==1),
            "canonical generator/AHU/zone ownership mismatch");
        var boundDefinitions=H5057OwnerMonthlyHandoff.DefinitionsForCalculatedState(state);
        foreach(var b in branches)
        {
            var row=rlt.Zones.Single(z=>z.ZoneId.Value==b.Branch.ZoneId&&z.VentilationId.Value==b.Branch.VentilationId);
            var physical=boundDefinitions.Single(d=>d.VentilationId==row.VentilationId);
            Need(b.Branch.SourceClosed&&b.Branch.Blockers.Count==0&&physical.SourceInputsClosed&&
                physical.SystemKind==H5057SystemKind.ConstantVolumeProcess&&
                (physical.HeatRecoveryKind!=H5057HeatRecoveryKind.None)==(machine.RltHeatRecoveryPresent??definition.RltHeatRecoveryPresent)&&
                Same(b.Branch.UsefulCooling,row.UsefulCoolingConditioning)&&Same(b.Branch.CoolingFan,row.FanFinalEnergyCooling)&&
                Same(b.Branch.HeatingFan,row.FanFinalEnergyHeating)&&
                Same(b.Branch.HeatingFan,heat.Zones.Single(z=>z.ZoneId==row.ZoneId).Ledger.VentilationFanAuxiliaryElectricity),
                "actual closed air characteristic/fan or heat recovery mismatch: "+b.Branch.ZoneId);
        }
        var calculator=new H5058CoolingCalculator();
        if(!nativeComponent)
            return calculator.CalculateCommonRltSource(state.EffectiveProject!,definition,demand,rlt,heat);
        var source=request.CommonMonthlyHeatingSource??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: missing native common heating source");
        var generators=state.CommonMonthlyHeatingGeneration;
        Need(state.CommonMonthlyCoolingGeneration is null&&state.VerifiedSynchronizedSteamSource is not null&&
            generators is {Count:1}&&generators[0].GeneratorId==source.GeneratorId&&
            generators[0].CombinedInlets is not null&&!generators[0].HasIndependentServicePartition&&
            generators[0].CapacityCompatible&&air.Owners.All(o=>o.HeatingGeneratorId==source.GeneratorId),
            "actual combined heating component receipt and exact common AHU heat owner required");
        var boiler=generators![0];
        Need(boiler.CombinedInlets!.Count==heat.Zones.Count&&heat.Zones.All(h=>
            h.NativeGeneratorIdentity?.GeneratorId==source.GeneratorId&&boiler.CombinedInlets!.Count(x=>
                x.Owner.ZoneId==h.ZoneId&&Same(x.PreparedCombined,h.RequiredHeatingGeneratorInletKilowattHours!)&&
                Same(x.IndirectAirReference,h.AirHeating!.IndirectSupply))==1)&&
            Enumerable.Range(0,12).All(m=>Close(boiler.GasFuel[m],heat.Zones.Sum(h=>h.Ledger.GenerationFinalEnergyGaseousHeating[m]))),
            "combined heating component ledger no longer matches calculated state");
        var profiles=new IVANCALC.Eaw.Normative.At2025.UsageProfiles.At2025UsageProfileService(
            new IVANCALC.Eaw.Normative.At2025.Climate.At2025ClimateDataRepository());
        var local=state.EffectiveProject!.UseZones.Select(z=>{
            var hd=request.HeatingDhwDefinitions.Single(x=>x.ZoneId==z.Id);
            var pre=heat.PreBalance.Zones.Single(x=>x.ZoneId==z.Id);
            var dhw=hd.DhwTopology??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: missing local DHW topology");
            var id=dhw.GeneratorPhysicalId??throw new InvalidOperationException("H5058-LIVE-OWNER-HOLD: missing local DHW identity");
            var circuit=graph.Circuits.Single(x=>x.Services==EawTechnicalService.DomesticHotWater&&
                x.ScopeReferenceId==id&&x.DetailedModelId==z.Id.Value);
            return new H5056LocalElectricDhw.Input(z,z.ResolveUsageProfile(profiles),hd,pre.ReferenceFloorAreaSquareMetres,
                new H5056LocalElectricDhw.Device(z.Id,id,circuit.Id,dhw.SourceId));
        }).ToArray();
        return calculator.CalculateCommonRltSourceWithLocalElectricDhw(state.EffectiveProject!,definition,demand,rlt,heat,
            graph,local,climate.MonthlyOutdoorTemperatureCelsius.ToArray());
    }

    /// <summary>Explicit R2 Actual fixture boundary. Do not copy these physical selectors to Ref/Zul.
    /// Normative steam and DHW source closure must still be established by H5057/H5056.</summary>
    public static H5058CoolingCalculator.CommonRltSourceReceipt CalculateR2Actual(EawOrchestrationResult state)
    {
        var request=state.Request;
        Need(request.CoolingDefinitions.Count==1,"R2 requires one cooling definition");
        ValidateR2CoolingDefinition(request.CoolingDefinitions[0]);
        var receipt=Calculate(state);
        var air=state.AhuMonthlyHandoff!;
        var heat=state.H5056HeatingDhw!;
        Need(air.Owners.Count==2&&air.Owners.All(o=>o.Branches.Count==2&&
            o.Branches.Sum(b=>b.UsefulSteam?.AnnualSum??0)>0),"R2 two installed steam owners and positive actual steam required");
        var dhwIds=new HashSet<string>(StringComparer.Ordinal);
        var boundDefinitions=H5057OwnerMonthlyHandoff.DefinitionsForCalculatedState(state);
        foreach(var b in air.Owners.SelectMany(o=>o.Branches))
        {
            var def=boundDefinitions.Single(d=>d.VentilationId.Value==b.VentilationId);
            Need(def.Humidifier is {Kind:H5057HumidifierKind.Steam,Requirement:H5057HumidityRequirement.WithTolerance,
                SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true}&&
                def.HeatRecoveryKind==H5057HeatRecoveryKind.Heat&&def.HeatRecoveryFraction is double phi&&Math.Abs(phi-0.50)<=1e-9,
                "R2 actual steam WithTolerance and sensible recovery required: "+b.VentilationId);
            var h=heat.Zones.Single(z=>z.ZoneId.Value==b.ZoneId);
            var hd=request.HeatingDhwDefinitions.Single(x=>x.ZoneId==h.ZoneId);
            var tw=hd.DhwTopology;
            Need(tw is {GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric}&&
                !string.IsNullOrWhiteSpace(tw.GeneratorPhysicalId)&&dhwIds.Add(tw.GeneratorPhysicalId)&&
                tw.LossInput is {ProjectDeclaredAndValidated:true,StorageType:H5056DhwStorageType.None,HasCirculation:false,
                    DistributionLengthMetres:0,RiserLengthMetres:0,BranchLengthMetres:0,
                    CirculationDistributionLengthMetres:0,CirculationRiserLengthMetres:0}&&
                h.UsefulDhwHeatDemandKilowattHours.AnnualSum>0&&h.Ledger.GenerationFinalEnergyElectricityDhw.AnnualSum>0&&
                h.Ledger.GenerationFinalEnergyGaseousDhw.AnnualSum==0&&h.Ledger.GenerationFinalEnergySolidBiogenicDhw.AnnualSum==0&&
                h.Ledger.GenerationFinalEnergyLiquidFossilDhw.AnnualSum==0&&h.Ledger.GenerationFinalEnergyHydrogenDhw.AnnualSum==0,
                "R2 actual independent point-of-use electric DHW source required: "+b.ZoneId);
        }
        Need(heat.Zones.Sum(z=>z.Ledger.HumidificationFinalEnergyElectricity.AnnualSum)>0&&
            heat.Zones.All(z=>z.Ledger.HumidificationFinalEnergyGaseousFossil.AnnualSum==0&&
            z.Ledger.HumidificationFinalEnergyLiquidFossil.AnnualSum==0&&z.Ledger.HumidificationFinalEnergyDistrictSteam.AnnualSum==0),
            "R2 electric steam settlement required");
        return receipt;
    }

    /// <summary>Verify the explicitly approved actual fixture selectors, without setting source-closure flags.</summary>
    public static void ValidateR2CoolingDefinition(H5058CoolingDefinition d)
    {
        Need(d.ZoneIds.Count==4&&d.ZoneIds.Distinct().Count()==4&&d.SystemKind==H5058CoolingSystemKind.WaterCooledCentralCompression&&
            d.CoolingTopology==H5058CoolingTopology.RltOnly&&d.StaticCoolingSystem==H5058StaticCoolingSystemKind.None&&
            d.NominalCoolingCapacityKilowatts==20&&d.RltHumidityRequirement==H5058HumidityRequirement.WithTolerance&&
            d.HeatRejectionKind==H5058HeatRejectionKind.Dry&&d.CoolingOperatingTimeKind==H5058CoolingOperatingTimeKind.YearRound&&
            d.UseNormativeGenerationDefaults&&d.DeclaredMonthlyRatedEer is null&&d.GeneratorMachines is {Count:1},
            "R2 physical chiller, humidity and authored Table15 choice required");
        var g=d.GeneratorMachines![0];
        Need(g.UseNormativeDefaults&&g.NominalCoolingCapacityKilowatts==20&&g.DeclaredEnergyEfficiencyRatio is null&&
            g.Refrigerant==H5058Refrigerant.R407C&&g.CompressorKind==H5058CompressorKind.PistonScroll&&
            g.CoolingWaterTemperatures==H5058CoolingWaterTemperaturePair.C40_45&&g.ChilledWaterTemperatures==H5058ChilledWaterTemperaturePair.C6_0&&
            g.PartLoadControlKind==H5058PartLoadControlKind.PistonScrollMultistageII&&
            g.CoolingWaterOperation==H5058CoolingWaterOperationKind.ConstantDry&&g.RltHeatRecoveryPresent==true,
            "R2 exact Table7/9 machine selectors required");
        var p=H5058CoolingCalculator.ResolveCommonRltPump(d).Circuit;
        Need(p.GeneratorHeatExchanger==H5058PumpComponent.PlateEvaporator&&p.ControlValve==H5058PumpValveKind.ThrottleOnOff&&
            p.ConsumerHeatExchanger==H5058PumpComponent.CentralAirCooler&&p.DeclaredNominalElectricalPowerKilowatts is null&&
            p.DeclaredDesignPressurePascal is null&&p.DeclaredDesignVolumeFlowCubicMetresPerSecond is null,
            "R2 common pump uses normative component sizing, not a measured override");
    }

    private static bool Close(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);

    /// <summary>Pure once-only admission check for the already settled heating-period H5056 carrier rows.
    /// It cannot promote diagnostic cooling or produce posting rows.</summary>
    public static void VerifyPriorCarrierRows(IReadOnlyList<H5050MonthlyEnergyFlow> rows,MonthlyValues<EnergyKWh> heatingFans)
    {
        Need(!rows.Any(r=>r.Use==H5050EnergyUse.Cooling),"competing cooling carrier row");
        var fans=rows.Where(r=>r.Use==H5050EnergyUse.Ventilation).ToArray();
        Need(fans.All(r=>r.Carrier==H5050EnergyCarrier.Electricity&&!r.IsExport&&
            r.NativeAuxiliaryComponents.All(c=>!c.SourceComponentPath.EndsWith("/COOLING_AIR_TRANSPORT",StringComparison.Ordinal)))&&
            Enumerable.Range(0,12).All(m=>Close(fans.Sum(r=>r.EnergyKilowattHours[m]),heatingFans[m])),
            "existing ventilation rows must equal H5056 heating-period fan only");
    }

    public sealed record CarrierContribution(H5058CoolingCalculator.CommonRltSourceReceipt Cooling,
        IReadOnlyList<H5050MonthlyEnergyFlow> Flows);

    /// <summary>Produce one canonical carrier contribution for the actual calculated state, after H5056.
    /// Master owns exact scenario/model/climate scope and commits the complete ledger once.
    /// Re-running against already appended rows is rejected; no aggregate H5057 row is added.</summary>
    public static CarrierContribution CalculateCarrierContribution(EawOrchestrationResult state,
        IReadOnlyList<H5050MonthlyEnergyFlow> priorRows,bool requireR2Actual=false)
    {
        var c=requireR2Actual?CalculateR2Actual(state):Calculate(state);
        return AppendCarrierContribution(state,priorRows,c);
    }

    // For the calculated native component chain only: form a candidate
    // carrier ledger without granting statutory or six-state admission.
    internal static CarrierContribution AppendNativeComponentContribution(EawOrchestrationResult state,
        IReadOnlyList<H5050MonthlyEnergyFlow> priorRows)
    {
        var c=state.CommonMonthlyCoolingGeneration??throw new InvalidOperationException("Missing native common cooling receipt");
        Need(state.Exception is null&&state.H5050FinalEnergy is null&&state.VerifiedSynchronizedSteamSource is not null&&
            state.CommonMonthlyHeatingGeneration is {Count:1}&&state.AhuMonthlyHandoff is {SourceClosed:true}&&
            !c.StatutoryAdmission&&state.Request.CommonMonthlyHeatingSource is not null,
            "native component accounting only; exact calculated state required");
        return AppendCarrierContribution(state,priorRows,c);
    }

    private static CarrierContribution AppendCarrierContribution(EawOrchestrationResult state,
        IReadOnlyList<H5050MonthlyEnergyFlow> priorRows,H5058CoolingCalculator.CommonRltSourceReceipt c)
    {
        Need(c.SourceInputsClosed,"live H5058 source closure required");
        var rlt=state.H5057Rlt!;
        VerifyPriorCarrierRows(priorRows,rlt.FanFinalEnergyHeating);
        var f=c.Final;
        var rows=priorRows.ToList();
        string owner=Uri.EscapeDataString(c.GeneratorId);
        void Add(H5050EnergyUse use,MonthlyValues<EnergyKWh> energy,string id,IReadOnlyList<H5050NativeAuxiliaryComponent>? parts=null)
        {
            if(energy.AnnualSum>0)rows.Add(new(use,H5050EnergyCarrier.Electricity,energy,id)
                {NativeAuxiliaryComponents=parts??Array.Empty<H5050NativeAuxiliaryComponent>()});
        }
        Add(H5050EnergyUse.Cooling,f.MonthlyCompressionMachineElectricity,"H5058:"+owner+":COMPRESSION");
        Add(H5050EnergyUse.Cooling,f.MonthlyHeatRejectionElectricity,"H5058:"+owner+":HEAT_REJECTION",
            H5050NativeAuxiliaryProvenance.SingleAggregate("H5058",owner,"HEAT_REJECTION","DISTRIBUTION",f.MonthlyHeatRejectionElectricity,"Common Eq26–30 heat rejection"));
        Add(H5050EnergyUse.Cooling,f.MonthlyRltPumpElectricity,"H5058:"+Uri.EscapeDataString(c.PumpId)+":RLT_PUMP",
            H5050NativeAuxiliaryProvenance.SingleAggregate("H5058",Uri.EscapeDataString(c.PumpId),"RLT_PUMP","DISTRIBUTION",f.MonthlyRltPumpElectricity,"Common Eq32–60 physical pump"));
        foreach(var z in rlt.Zones)
            Add(H5050EnergyUse.Ventilation,z.FanFinalEnergyCooling,"H5058:"+Uri.EscapeDataString(z.VentilationId.Value)+":COOLING_AIR_TRANSPORT",
                H5050NativeAuxiliaryProvenance.SingleAggregate("H5057",z.ZoneId.Value,"COOLING_AIR_TRANSPORT","VENTILATION",
                    z.FanFinalEnergyCooling,"H5057 cooling-period fan transferred through common H5058 Eq61"));
        var added=rows.Skip(priorRows.Count).ToArray();
        var split=c.ServiceEnergy;
        Need(Enumerable.Range(0,12).All(m=>Close(added.Where(r=>r.Use==H5050EnergyUse.Cooling).Sum(r=>r.EnergyKilowattHours[m]),split.CoolingElectricity[m])&&
            Close(added.Where(r=>r.Use==H5050EnergyUse.Ventilation).Sum(r=>r.EnergyKilowattHours[m]),split.VentilationElectricity[m])),
            "H5050 once-only cooling/fan transfer does not conserve Eq61");
        return new(c,rows.AsReadOnly());
    }
}
