using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

public sealed partial class H5058CoolingCalculator
{
    public sealed record RltServiceSplit(MonthlyValues<EnergyKWh> CoolingElectricity,
        MonthlyValues<EnergyKWh> VentilationElectricity);

    /// <summary>Separate source calculation receipt; cannot be constructed from a diagnostic receipt.
    /// H5050 state admission and exclusive owner registration remain with the orchestrator.</summary>
    public sealed class CommonRltSourceReceipt
    {
        internal CommonRltSourceReceipt(string generatorId,string pumpId,IReadOnlyList<H5058SharedCoolingBranch> branches,
            H5058Eq19To25GenerationLedger generation,H5058Eq26To31AuxiliaryLedger rejection,
            H5058Eq32To60PumpLedger pumps,H5058Eq61To64FinalLedger final,
            H5058OperatingTimeBoundary.Receipt calendar,IReadOnlyList<Diagnostic> diagnostics)
        { GeneratorId=generatorId;PumpId=pumpId;Branches=branches;Generation=generation;HeatRejection=rejection;
          Pumps=pumps;Final=final;Calendar=calendar;Diagnostics=diagnostics; }
        public string GeneratorId {get;}
        public string PumpId {get;}
        public IReadOnlyList<H5058SharedCoolingBranch> Branches {get;}
        public H5058Eq19To25GenerationLedger Generation {get;}
        public H5058Eq26To31AuxiliaryLedger HeatRejection {get;}
        public H5058Eq32To60PumpLedger Pumps {get;}
        public H5058Eq61To64FinalLedger Final {get;}
        public H5058OperatingTimeBoundary.Receipt Calendar {get;}
        public IReadOnlyList<Diagnostic> Diagnostics {get;}
        public bool SourceInputsClosed=>!string.IsNullOrWhiteSpace(PumpId)&&Branches.Count>1&&Branches.All(x=>x.Ledger.SourceInputsClosed)&&
            Generation.SourceInputsClosed&&HeatRejection.SourceInputsClosed&&Pumps.SourceInputsClosed&&Final.SourceInputsClosed&&
            Diagnostics.All(x=>x.Severity!=DiagnosticSeverity.Error);
        public bool StatutoryAdmission=>false;
        public RltServiceSplit ServiceEnergy=>SplitRltOnly(Final);
        // Reconciled demand, not an assertion that the equipment meets comfort.
        public H5058CoolingAllocationReceipt Coverage=>H5058CoolingAllocationReceipt.VerifyCommonRltOnly(Branches);
    }

    private static void CommonNeed(bool ok,string detail)
    { if(!ok)throw new InvalidOperationException("H5058-COMMON-RLT-SOURCE-HOLD: "+detail); }
    private static bool CommonValid(MonthlyValues<EnergyKWh> v)=>v.ToArray().All(x=>double.IsFinite(x)&&x>=0);
    private static bool CommonNear(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
    private static MonthlyValues<EnergyKWh> CommonVector(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));

    /// <summary>Arithmetic only: may inspect a diagnostic ledger but does not authorize posting.</summary>
    public static RltServiceSplit SplitRltOnly(H5058Eq61To64FinalLedger final)
    {
        var vectors=new[]{final.MonthlyCompressionMachineElectricity,final.MonthlyHeatRejectionElectricity,
            final.MonthlyRltPumpElectricity,final.MonthlyAirTransportCoolingElectricity,final.MonthlyCoolingEnergyDemand,
            final.MonthlyStaticPumpElectricity,final.MonthlyRoomFanElectricity,final.MonthlyAbsorptionMachineHeat,
            final.MonthlyDistrictCoolingEnergy,final.MonthlyNonNormativeAuxiliaryEnergyExcluded};
        CommonNeed(vectors.All(CommonValid)&&vectors.Skip(5).All(v=>v.AnnualSum==0),"non-RLT or invalid Eq61 component");
        var cooling=CommonVector(m=>vectors[0][m]+vectors[1][m]+vectors[2][m]);
        var fan=vectors[3];
        CommonNeed(Enumerable.Range(0,12).All(m=>CommonNear(cooling[m]+fan[m],vectors[4][m]))&&
            CommonNear(cooling.AnnualSum+fan.AnnualSum,final.AnnualCoolingEnergyDemandKilowattHours),
            "Eq61 / H5050 service decomposition does not conserve energy");
        return new(cooling,fan);
    }

    // A real, typed component-based circuit can use the existing normative Eq41/44/60
    // sizing path. No fabricated pressure, flow, power or partial declared triplet.
    private static bool CommonPumpInputsValid(H5058PumpCircuitDefinition c)=>
        (c.GeneratorHeatExchanger is H5058PumpComponent.PlateEvaporator or H5058PumpComponent.TubeEvaporator)&&
        c.ConsumerHeatExchanger==H5058PumpComponent.CentralAirCooler&&
        c.ControlValve!=H5058PumpValveKind.None&&Enum.IsDefined(c.ControlValve)&&
        Enum.IsDefined(c.PumpControl)&&Enum.IsDefined(c.Adaptation)&&
        c.OverflowLoadFactor is null&&c.MinimumFlowCubicMetresPerSecond is null&&
        (ValidPhysicalPump(c)||(c.DeclaredNominalElectricalPowerKilowatts is null&&
            c.DeclaredDesignPressurePascal is null&&c.DeclaredDesignVolumeFlowCubicMetresPerSecond is null));

    /// <summary>Resolve the one physical common pump from the existing typed owner roster.
    /// No generator-ID-derived pump, duplicate AHU pumps, or unowned aggregate pump is accepted.</summary>
    public static H5058IndependentPumpDefinition ResolveCommonRltPump(H5058CoolingDefinition definition)
    {
        if(definition.IndependentPumps is not {Count:1} roster)
            throw new InvalidOperationException("H5058-COMMON-RLT-SOURCE-HOLD: exactly one physical common RLT pump ID is required");
        var p=roster[0];
        CommonNeed(p.ZoneId is null&&!string.IsNullOrWhiteSpace(p.Id)&&
            definition.RltPumpCircuit is null&&definition.StaticPumpCircuit is null&&
            definition.GeneratorMachines is {Count:1} machines&&machines[0].Id!=p.Id&&CommonPumpInputsValid(p.Circuit),
            "common RLT pump ownership, physical components or duplicate circuit mismatch");
        return p;
    }

    /// <summary>Live central RLT-only compressor and one common pump.
    /// Only explicitly authored YearRound is currently supported; durations cannot establish a seasonal union.</summary>
    public CommonRltSourceReceipt CalculateCommonRltSource(EawProject project,H5058CoolingDefinition d,
        MonthlyDemandResult demand,H5057RltResult rlt,H5056HeatingDhwResult heatingDhw)
        =>CalculateCommonRltSourceCore(project,d,demand,rlt,heatingDhw,false);

    /// <summary>Eq8 depends on independently verified local DHW gains, not
    /// on the statutory admission of the space-heating generator. Recompute
    /// the actual local-device source against the canonical graph. This is
    /// a component calculation only; the original strict H5056 admission
    /// remains mandatory for the H5050 posting entry point.</summary>
    public CommonRltSourceReceipt CalculateCommonRltSourceWithLocalElectricDhw(EawProject project,H5058CoolingDefinition d,
        MonthlyDemandResult demand,H5057RltResult rlt,H5056HeatingDhwResult heatingDhw,
        EawTechnicalSystemModel graph,IReadOnlyList<H5056LocalElectricDhw.Input> localDhw,IReadOnlyList<double> outdoor)
    {
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        CommonNeed(localDhw.Count==project.UseZones.Count&&
            localDhw.Select(x=>x.Zone.Id).ToHashSet().SetEquals(project.UseZones.Select(x=>x.Id))&&
            localDhw.All(x=>{
                var z=project.UseZones.Single(y=>y.Id==x.Zone.Id);
                var p=z.ResolveUsageProfile(profiles);
                return ReferenceEquals(x.Zone,z)&&x.Profile.Id==p.Id&&x.Profile.Group==p.Group&&
                    CommonNear(x.Profile.DailyDhwHeatDemandWhPerSquareMetre,p.DailyDhwHeatDemandWhPerSquareMetre)&&
                    CommonNear(x.Profile.DailyHeatingHours,p.DailyHeatingHours)&&
                    CommonNear(x.Profile.HeatingSetpointCelsius,p.HeatingSetpointCelsius)&&
                    x.Profile.MonthlyUsageDays.ToArray().SequenceEqual(p.MonthlyUsageDays.ToArray());
            }),
            "local DHW source must belong to this exact project and usage profile");
        var water=H5056LocalElectricDhw.Calculate(graph,localDhw,outdoor);
        CommonNeed(heatingDhw.PreBalance.IsCalculated&&heatingDhw.PreBalance.Zones.Count==water.Count&&
            heatingDhw.Zones.Count==water.Count&&water.All(w=>w.SourceInputsClosed&&w.CapacityCompatible),
            "complete verified local electric DHW roster required");
        foreach(var w in water)
        {
            var pre=heatingDhw.PreBalance.Zones.Single(z=>z.ZoneId==w.Physical.ZoneId);
            var h=heatingDhw.Zones.Single(z=>z.ZoneId==w.Physical.ZoneId);
            CommonNeed(Enumerable.Range(0,12).All(m=>
                CommonNear(pre.UsefulDhwHeatDemandKilowattHours[m],w.PreBalance.UsefulDhwHeatDemandKilowattHours[m])&&
                CommonNear(pre.RecoverableDhwLossesKilowattHours[m],w.PreBalance.RecoverableDhwLossesKilowattHours[m])&&
                CommonNear(h.UsefulDhwHeatDemandKilowattHours[m],w.PreBalance.UsefulDhwHeatDemandKilowattHours[m])&&
                CommonNear(h.RecoverableDhwLossesKilowattHours[m],w.PreBalance.RecoverableDhwLossesKilowattHours[m])&&
                CommonNear(h.Ledger.GenerationFinalEnergyElectricityDhw[m],w.Electricity[m])),
                "actual Eq8 DHW recovery and electric-device calculation disagree: "+w.Physical.ZoneId.Value);
        }
        return CalculateCommonRltSourceCore(project,d,demand,rlt,heatingDhw,true);
    }

    /// <summary>OIB RL6 section 8: equipment not independently specified
    /// in the reference equipment rules retains the planned characteristics.
    /// Independently recalculate the same physical RLT compressor and pump
    /// against reference thermal, air and DHW recovery quantities. An annual
    /// Eq82 limit is not a monthly cooling load or carrier contribution.
    /// Unsupported air characteristic rows remain source-open.</summary>
    public CommonRltSourceReceipt CalculateCommonRltReferenceEquipment(EawProject project,H5058CoolingDefinition definition,
        MonthlyDemandResult demand,H5057RltResult rlt,H5056DhwPreBalanceResult recovery,
        H5056DhwLossDiagnostics referenceDhw,CommonRltSourceReceipt installed)
    {
        ArgumentNullException.ThrowIfNull(installed);
        var pump=ResolveCommonRltPump(definition);
        CommonNeed(installed.SourceInputsClosed&&definition.SourceInputsClosed&&
            definition.GeneratorMachines is {Count:1} machines&&machines[0].Id==installed.GeneratorId&&
            pump.Id==installed.PumpId&&referenceDhw.SystemUnitCount==1&&
            referenceDhw.ConditionedStorageLosses.AnnualSum==0&&recovery.IsCalculated&&
            recovery.Zones.Count==project.UseZones.Count&&
            recovery.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(project.UseZones.Select(z=>z.Id))&&
            Enumerable.Range(0,12).All(m=>CommonNear(referenceDhw.RecoverableLosses[m],
                H5056NormativeEquationKernel.Eq21RecoverableDhwLosses(referenceDhw.EmissionLosses[m],
                    referenceDhw.ConditionedDistributionLosses[m],0,referenceDhw.BranchTemperatureChangeLosses[m]))&&
                CommonNear(referenceDhw.RecoverableLosses[m],recovery.Zones.Sum(z=>z.RecoverableDhwLossesKilowattHours[m]))),
            "inherited reference cooling equipment and independently reconciled Eq21 recovery required");
        // Fresh, not copied from the installed generator's energy vector.
        return CalculateCommonRltSourceCore(project,definition,demand,rlt,null,false,recovery);
    }

    private CommonRltSourceReceipt CalculateCommonRltSourceCore(EawProject project,H5058CoolingDefinition d,
        MonthlyDemandResult demand,H5057RltResult rlt,H5056HeatingDhwResult? heatingDhw,bool verifiedLocalDhw,
        H5056DhwPreBalanceResult? referenceRecovery=null)
    {
        var reference=referenceRecovery is not null;
        var recovery=referenceRecovery??heatingDhw?.PreBalance??throw new InvalidOperationException("Missing calculated DHW recovery.");
        var requireSourceClosure=!reference||rlt.Zones.All(z=>z.SynchronizedTreatmentEquationsVerified);
        var ids=demand.Zones.Select(z=>z.ZoneId).ToHashSet();
        CommonNeed(ids.Count>1&&ids.Count==demand.Zones.Count&&d.ZoneIds.Count==ids.Count&&
            d.ZoneIds.ToHashSet().SetEquals(ids)&&project.UseZones.Count==ids.Count&&
            project.UseZones.Select(z=>z.Id).ToHashSet().SetEquals(ids)&&
            demand.Zones.All(z=>z.ClimateBasis==demand.ClimateBasis&&CommonValid(z.CoolingDemand)),
            "incomplete or duplicate thermal/physical roster");
        CommonNeed(rlt.IsCalculated&&(reference||rlt.SourceSurfaceClosed)&&rlt.Zones.Count==ids.Count&&
            rlt.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(ids)&&rlt.Zones.All(z=>
            (reference?(z.CoolingCharacteristicReceipts.Count==12&&
                (z.SynchronizedTreatmentEquationsVerified||
                    z.CoolingCharacteristicReceipts.Any(x=>x is {SourceSupported:false})&&
                    z.CoolingCharacteristicReceipts.Where(x=>x is {SourceSupported:false}).All(x=>
                        x!.RawCharacteristic<0&&double.IsFinite(x.RawCharacteristic)&&x.CandidateEnergy==0))):z.SourceInputsClosed)&&
            z.SystemKind==H5057SystemKind.ConstantVolumeProcess&&!z.ResidentialAnnualFanCalculated&&
            z.MonthlyFanReceipts.Count==12&&z.EffectiveAirVolumeCubicMetres>0&&
            CommonValid(z.UsefulCoolingConditioning)&&CommonValid(z.FanFinalEnergyCooling)),
            "exact calculated CAV cooling/period/fan receipts required");
        CommonNeed(recovery.IsCalculated&&recovery.Zones.Count==ids.Count&&
            recovery.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(ids)&&
            (reference||(heatingDhw is not null&&(heatingDhw.NormativelyClosed||verifiedLocalDhw)&&
                heatingDhw.CompleteHeatingEnergyDemandCalculated&&
                heatingDhw.Diagnostics.All(x=>x.Severity!=DiagnosticSeverity.Error)&&
                heatingDhw.Zones.Count==ids.Count&&heatingDhw.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(ids))),
            "exact H5056 and independently verified DHW recovery required");
        CommonNeed(d.SourceInputsClosed&&d.CoolingTopology==H5058CoolingTopology.RltOnly&&
            d.SystemKind==H5058CoolingSystemKind.WaterCooledCentralCompression&&
            d.StaticCoolingSystem==H5058StaticCoolingSystemKind.None&&d.RoomFanKind==H5058RoomFanKind.None&&
            d.StaticPumpCircuit is null&&d.StaticCoolingPumpEnergyRatio==0&&d.RltCoolingPumpEnergyRatio==0&&
            d.RltPumpCircuit is null&&d.IndependentPumps is {Count:1}&&
            d.HeatRejectionKind!=H5058HeatRejectionKind.None&&d.FinalEnergyCarrier==H5050EnergyCarrier.Electricity&&
            d.AnnexBSharedHeatGeneratorId is null&&d.UseNormativeGenerationDefaults&&d.DeclaredMonthlyRatedEer is null&&
            d.CapacityResolutionMode==H5058CoolingCapacityResolutionMode.Declared&&
            d.RltCoolingMedium is not (H5058RltCoolingMediumKind.None or H5058RltCoolingMediumKind.DirectExpansion or H5058RltCoolingMediumKind.FreeCoolingTower),
            "closed physical RLT-only electric compressor, rejection and common pump required");
        CommonNeed(d.CoolingOperatingTimeKind==H5058CoolingOperatingTimeKind.YearRound,
            "actual common Table15 operating-calendar union unresolved; no YearRound substitution");
        if(d.GeneratorMachines is not {Count:1})throw new InvalidOperationException("H5058-COMMON-RLT-SOURCE-HOLD: one actual machine required");
        var machine=d.GeneratorMachines[0];
        CommonNeed(!string.IsNullOrWhiteSpace(machine.Id)&&machine.UseNormativeDefaults&&
            machine.DeclaredEnergyEfficiencyRatio is null&&(machine.SystemKind is null||machine.SystemKind==d.SystemKind)&&
            double.IsFinite(d.NominalCoolingCapacityKilowatts)&&d.NominalCoolingCapacityKilowatts>0&&
            machine.NominalCoolingCapacityKilowatts==d.NominalCoolingCapacityKilowatts&&
            (machine.Refrigerant!=H5058Refrigerant.Unspecified||d.Refrigerant!=H5058Refrigerant.Unspecified)&&
            (machine.CompressorKind!=H5058CompressorKind.Unspecified||d.CompressorKind!=H5058CompressorKind.Unspecified)&&
            (machine.CoolingWaterTemperatures!=H5058CoolingWaterTemperaturePair.Unspecified||d.CoolingWaterTemperatures!=H5058CoolingWaterTemperaturePair.Unspecified)&&
            (machine.ChilledWaterTemperatures!=H5058ChilledWaterTemperaturePair.Unspecified||d.ChilledWaterTemperatures!=H5058ChilledWaterTemperaturePair.Unspecified)&&
            (machine.PartLoadControlKind!=H5058PartLoadControlKind.Unspecified||d.PartLoadControlKind!=H5058PartLoadControlKind.Unspecified)&&
            (machine.CoolingWaterOperation!=H5058CoolingWaterOperationKind.Unspecified||d.CoolingWaterOperation!=H5058CoolingWaterOperationKind.Unspecified),
            "complete normative Table7/9 selectors and physical nameplate required");
        var pumpSource=ResolveCommonRltPump(d);
        // Keep the explicit owner separately and execute Eq32–60 once on its physical
        // circuit. This is a new live calculation, not conversion of IndependentPumpSettlement.
        d=d with {RltPumpCircuit=pumpSource.Circuit,IndependentPumps=null};
        var days=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
        CommonNeed(rlt.OperatingPeriods.Count==ids.Count&&rlt.OperatingPeriods.Select(p=>p.ZoneId).ToHashSet().SetEquals(ids)&&
            rlt.OperatingPeriods.All(p=>p.SourceInputsClosed&&p.Months.Count==12),
            "actual H5056/H5057 operating-period authority required");
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        foreach(var z in project.UseZones)
        {
            var profile=z.ResolveUsageProfile(profiles);
            var air=rlt.Zones.Single(x=>x.ZoneId==z.Id);
            var pre=recovery.Zones.Single(x=>x.ZoneId==z.Id);
            var heat=heatingDhw?.Zones.Single(x=>x.ZoneId==z.Id);
            var daily=profile.DailyRltHours??profile.DailyCoolingHours??profile.DailyUsageHours;
            var periods=rlt.OperatingPeriods.Single(p=>p.ZoneId==z.Id);
            CommonNeed(air.DailyRltRuntimeHours.Count==12&&air.MonthlyUsageDays.Count==12&&
                CommonValid(pre.UsefulDhwHeatDemandKilowattHours)&&CommonValid(pre.RecoverableDhwLossesKilowattHours)&&
                (reference||(heat is not null&&CommonValid(heat.RecoverableDhwLossesKilowattHours)&&CommonValid(heat.UsefulDhwHeatDemandKilowattHours)))&&
                Enumerable.Range(0,12).All(m=>CommonNear(air.DailyRltRuntimeHours[m],daily)&&
                    CommonNear(air.MonthlyUsageDays[m],profile.MonthlyUsageDays[m])&&
                    CommonNear(periods.Months[m].CalendarDays,days[m])&&CommonNear(periods.Months[m].UsageDays,profile.MonthlyUsageDays[m])&&
                    periods.Months[m].UsageDaysHeating is double uh&&periods.Months[m].UsageDaysCooling is double uc&&
                    uh>=0&&uc>=0&&CommonNear(uh+uc,profile.MonthlyUsageDays[m])&&
                    CommonNear(pre.UsefulDhwHeatDemandKilowattHours[m],H5056NormativeEquationKernel.Eq8MonthlyUsefulDhw(
                        profile.DailyDhwHeatDemandWhPerSquareMetre,z.ConditionedGrossFloorAreaSquareMetres,profile.MonthlyUsageDays[m]))&&
                    (reference||(heat is not null&&CommonNear(pre.UsefulDhwHeatDemandKilowattHours[m],heat.UsefulDhwHeatDemandKilowattHours[m])&&
                    CommonNear(pre.RecoverableDhwLossesKilowattHours[m],heat.RecoverableDhwLossesKilowattHours[m])))),
                "actual normative usage calendar/DHW recovery disagreement: "+z.Id.Value);
            if(profile.Id.Value=="OFFICE")CommonNeed(d.RltHumidityRequirement==H5058HumidityRequirement.WithTolerance,
                "OFFICE humidity requirement cannot be replaced by absence of humidifier");
        }

        // Calculate from live sources using the same qualified branch operator, without diagnostic overrides.
        var rows=new List<H5058SharedCoolingBranch>();
        var partial=CalculateCore(project,new[]{d},demand,rlt,heatingDhw,H5058ExecutionProfileKind.ReconciledProduction,
            false,referenceRecovery,sharedAllocation:rows,verifiedReferenceRecovery:reference);
        // H5058-1:2025 §§5.2.1, 5.2.3 and 5.4 distinguish an air-only
        // system from a combined system. Eq2/3 determine the static share
        // only for combined systems; a residual B8110 demand is not an
        // instruction to invent an absent static system. Eq9 explicitly
        // makes the RLT room contribution zero outside the Eq4–8 period.
        // Preserve both residual and original H5057 site vector in the
        // component ledger; do not infer thermal coverage or H5050 admission.
        // The pre-existing strict posting route remains unchanged.
        var allocationClosed=rows.Count==ids.Count&&rows.Select(x=>x.ZoneId).ToHashSet().SetEquals(ids)&&
            partial.Diagnostics.All(x=>x.Severity!=DiagnosticSeverity.Error)&&
            rows.All(x=>(!requireSourceClosure||x.Ledger.SourceInputsClosed)&&Enumerable.Range(0,12).All(m=>{
                var l=x.Ledger;
                var upstream=rlt.Zones.Single(z=>z.ZoneId==x.ZoneId).UsefulCoolingConditioning[m];
                return CommonNear(l.RltCoolingAtSite[m],upstream)&&
                    CommonNear(l.RltRoomCooling[m],H5058EquationKernel.Eq9To10RltRoomCooling(upstream,l.CoolingDays[m]))&&
                    CommonNear(l.StaticUsefulCooling[m],0)&&
                    CommonNear(l.UnallocatedCorrectedCooling[m],Math.Max(0,l.CorrectedCoolingDemand[m]-l.RltRoomCooling[m]))&&
                    // An absent static system and a normative zero-period month
                    // cannot create a generator load. In-period deficits are
                    // retained separately in Coverage and assessed by H5050.
                    double.IsFinite(l.UnallocatedCorrectedCooling[m]);
            }));
        if(!allocationClosed)
        {
            var details=new List<string>();
            details.Add($"climate={demand.ClimateBasis}; rows={rows.Count}/{ids.Count}");
            details.AddRange(partial.Diagnostics.Select(x=>x.Code+":"+x.Message));
            foreach(var row in rows)
            {
                var l=row.Ledger;
                details.Add(FormattableString.Invariant($"zone={row.ZoneId.Value}; sourceClosed={l.SourceInputsClosed}; annualUnallocated={l.UnallocatedCorrectedCooling.AnnualSum:R} kWh"));
                for(int m=0;m<12;m++)
                {
                    if(l.UnallocatedCorrectedCooling[m]<=0&&
                       (l.CoolingDays[m]>1e-12||(l.CorrectedCoolingDemand[m]<=1e-8&&l.RltCoolingAtSite[m]<=1e-8))&&l.SourceInputsClosed) continue;
                    details.Add(FormattableString.Invariant($"zone={row.ZoneId.Value}; month={m+1}; dK={l.CoolingDays[m]:R}; corrected={l.CorrectedCoolingDemand[m]:R}; RLTsite={l.RltCoolingAtSite[m]:R}; RLTroom={l.RltRoomCooling[m]:R}; static={l.StaticUsefulCooling[m]:R}; unallocated={l.UnallocatedCorrectedCooling[m]:R} kWh"));
                }
            }
            CommonNeed(false,"Eq1–18 source, cooling allocation or normative period unresolved: "+string.Join(" | ",details));
        }
        MonthlyValues<EnergyKWh> Sum(Func<H5058Eq1To18MonthlyLedger,MonthlyValues<EnergyKWh>> selector)=>
            CommonVector(m=>rows.Sum(r=>selector(r.Ledger)[m]));
        var diagnostics=partial.Diagnostics.ToList();
        var total=Sum(x=>x.TotalGeneratorUsefulCooling);
        var generation=BuildEq19To25GenerationLedger(d,Sum(x=>x.RltGeneratorUsefulCooling),
            Sum(x=>x.StaticGeneratorUsefulCooling),total,rows.All(x=>x.Ledger.SourceInputsClosed),diagnostics,rows[0].ZoneId);
        CommonNeed((!requireSourceClosure||generation.SourceInputsClosed)&&generation.Machines.Count==1&&generation.Machines[0].Id==machine.Id,
            "common normative generation selector failed");
        var runtime=H5058OperatingTimeBoundary.Resolve(d,project.UseZones[0].ResolveUsageProfile(profiles),days,
            rows.Single(x=>x.ZoneId==project.UseZones[0].Id).Ledger,rlt.Zones.Single(x=>x.ZoneId==project.UseZones[0].Id));
        CommonNeed(Enumerable.Range(0,12).All(m=>CommonNear(runtime.OperatingHours[m],24*days[m])&&
            total[m]<=machine.NominalCoolingCapacityKilowatts*runtime.OperatingHours[m]+1e-8),
            "common physical calendar or monthly capacity failed");
        var aggregate=rows[0].Ledger with{RltGeneratorUsefulCooling=Sum(x=>x.RltGeneratorUsefulCooling),
            StaticGeneratorUsefulCooling=Sum(x=>x.StaticGeneratorUsefulCooling),TotalGeneratorUsefulCooling=total};
        var area=project.UseZones.Sum(z=>z.ConditionedGrossFloorAreaSquareMetres);
        var zoneId=rows[0].ZoneId;
        var aux=BuildEq26To31AuxiliaryLedger(d,aggregate,generation,project.UseZones[0].ResolveUsageProfile(profiles),runtime,diagnostics,zoneId);
        var pumps=BuildEq32To60PumpLedger(d,aggregate,generation,runtime,area,H5058StaticCoolingSystemKind.None,d.RltCoolingMedium,diagnostics,zoneId);
        var fan=CommonVector(m=>rlt.Zones.Sum(z=>z.FanFinalEnergyCooling[m]));
        var final=BuildEq61To64FinalLedger(d,generation,aux,pumps,fan,MonthlyValues<EnergyKWh>.Zero,area,diagnostics,zoneId);
        CommonNeed((!requireSourceClosure||aux.SourceInputsClosed&&pumps.SourceInputsClosed&&final.SourceInputsClosed)&&
            diagnostics.All(x=>x.Severity!=DiagnosticSeverity.Error)&&
            Enumerable.Range(0,12).All(m=>CommonNear(total[m],generation.Machines[0].MonthlyAllocatedGeneratorUsefulCooling[m])&&
                CommonNear(final.MonthlyAirTransportCoolingElectricity[m],fan[m])),
            "common equipment or fan ledger not closed");
        var pump=pumps.RltCircuit;
        CommonNeed(pump.Enabled&&double.IsFinite(pump.DesignPressurePascal)&&pump.DesignPressurePascal>0&&
            (total.AnnualSum==0||(pump.DesignVolumeFlowCubicMetresPerSecond>0&&pump.HydraulicPowerKilowatts>0&&
                pump.PumpEfficiencyFactor>0))&&
            CommonValid(pump.MonthlyPumpElectricity)&&Enumerable.Range(0,12).All(m=>
                CommonNear(pump.MonthlyOperatingHours[m],runtime.OperatingHours[m])&&
                CommonNear(aux.MonthlyCoolingOperatingHours[m],runtime.OperatingHours[m])),
            "physical common pump and heat-rejection calendar mismatch");
        _=SplitRltOnly(final);
        var result=new CommonRltSourceReceipt(machine.Id,pumpSource.Id,rows.AsReadOnly(),generation,aux,pumps,final,runtime,diagnostics.AsReadOnly());
        CommonNeed(result.SourceInputsClosed==requireSourceClosure,"inherited air equation source state differs from common cooling receipt");
        _=result.Coverage; // verify the actual monthly period and allocation before returning
        return result;
    }
}
