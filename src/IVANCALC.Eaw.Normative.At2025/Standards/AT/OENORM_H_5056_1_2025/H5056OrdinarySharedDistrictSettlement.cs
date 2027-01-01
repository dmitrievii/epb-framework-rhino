using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.TechnicalSystems;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056OrdinarySharedDistrictBoundary;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Scoped common district-heat settlement using physical heat destinations and
/// independently resolved monthly thermal states. Explicit physical evidence or the limited
/// symmetric equivalent-pipe comparative default; no as-built inference, national admission,
/// reference-plant sizing or fallback to exclusive-zone generation.</summary>
public static class H5056OrdinarySharedDistrictSettlement
{
    public sealed record HeatDestination(ZoneId ZoneId,double DhwFraction,double HeatingMainFraction,double HeatingRiserFraction);
    public sealed record PhysicalEvidence(string GeneratorId,string SourceId,IReadOnlyList<HeatDestination> Destinations,double HeatingExchangerRatingKw)
    {
        // Ephemeral comparative default, never a user-declared physical nameplate or as-built pipe path.
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool AutomaticSymmetricDefault {get;private init;}
        public bool AggregateCircuitOperation {get;private init;}
        public static PhysicalEvidence? MaterializeSymmetricDefault(EawProject project,IReadOnlyList<H5056HeatingDhwDefinition> definitions)
            => MaterializeDefault(project,definitions,out _);

        public static PhysicalEvidence? MaterializeDefault(EawProject project,IReadOnlyList<H5056HeatingDhwDefinition> definitions,out string? rejection)
        {
            rejection=null;
            var preset=project.RegulatoryContext.BuildingCategory switch {
                BuildingCategory.SingleFamilyHouse=>H5056HeatingDhwPreset.EfhDistrictHeating70_55,
                BuildingCategory.NonResidentialBuilding=>H5056HeatingDhwPreset.NwgDistrictHeating60_35,
                _=>(H5056HeatingDhwPreset?)null};
            if(preset is null||project.RegulatoryContext.AssessmentType!=AssessmentType.NewBuilding||definitions.Count<2)
            {
                rejection=$"Default district scope: category={project.RegulatoryContext.BuildingCategory}, assessment={project.RegulatoryContext.AssessmentType}, definitions={definitions.Count}.";
                return null;
            }
            var incompatible=definitions.FirstOrDefault(x=>x.Preset!=preset||x.GeneratorClassification?.NominalPowerKilowatts is not null||x.GeneratorClassification?.DistrictSupplyClass is not (null or H5056DistrictSupplyClass.NonRenewable));
            if(incompatible is not null)
            {
                rejection=$"Default district equipment: zone={incompatible.ZoneId.Value}, preset={incompatible.Preset}, required preset={preset}, rating={incompatible.GeneratorClassification?.NominalPowerKilowatts}, supply={incompatible.GeneratorClassification?.DistrictSupplyClass}.";
                return null;
            }
            B.Boundary b;
            try{b=B.Resolve(project,definitions);}
            catch(Exception ex) when(ex is InvalidOperationException or ArgumentException){rejection=ex.Message;return null;}
            // Deliberately limited to identical normative area/branch models: an equal
            // equivalent share is a symmetric default model, not an observed physical destination.
            // Existing Table 26 / DHW default lengths are used, not nine full common networks.
            var first=project.UseZones[0];
            var incompatibleUsage=project.UseZones.FirstOrDefault(z=>z.UsageProfileId!=first.UsageProfileId||z.ProfileOverrides is not null);
            if(incompatibleUsage is not null)
            {
                rejection=$"Common usage authority: zone={incompatibleUsage.Id.Value}, profile={incompatibleUsage.UsageProfileId}, first profile={first.UsageProfileId}, overrides={incompatibleUsage.ProfileOverrides is not null}.";
                return null;
            }
            var heterogeneous=b.Zones.Any(z=>!Near(z.ReferenceArea,b.Zones[0].ReferenceArea)||
                !Near(z.GrossArea,b.Zones[0].GrossArea)||!Near(z.HeatingBranch.LengthMetres,b.Zones[0].HeatingBranch.LengthMetres)||
                !Near(z.DhwBranchMetres,b.Zones[0].DhwBranchMetres))||
                project.UseZones.Any(z=>!Near(z.ConditionedGrossVolumeCubicMetres,first.ConditionedGrossVolumeCubicMetres)||
                    z.ConstructionMassClass!=first.ConstructionMassClass||z.EffectiveHeatCapacityKiloJoulesPerKelvin!=first.EffectiveHeatCapacityKiloJoulesPerKelvin);
            if(heterogeneous)
            {
                var equivalent=b.Zones.Select(z=>z.ReferenceArea/b.ReferenceArea)
                    .Zip(b.Zones,(share,z)=>new HeatDestination(z.ZoneId,share,share,share)).ToArray();
                return new(b.GeneratorId,"P05 comparative BF equivalent-length allocation; aggregate common circuit",Array.AsReadOnly(equivalent),0)
                    {AutomaticSymmetricDefault=true,AggregateCircuitOperation=true};
            }
            var shares=b.Zones.Select(z=>new HeatDestination(z.ZoneId,1.0/b.Zones.Count,1.0/b.Zones.Count,1.0/b.Zones.Count)).ToArray();
            return new(b.GeneratorId,"REF18D HF3: symmetric normative equivalent pipe model; no as-built destinations; Eq76 inherited design-equivalent pump sizing; comparative only",Array.AsReadOnly(shares),0){AutomaticSymmetricDefault=true};
        }
    }
    public sealed record Prepared(B.DhwReceipt Dhw,PhysicalEvidence Evidence,H5056DhwPreBalanceResult Transfer,ClimateBasis ClimateBasis,
        IReadOnlyList<double> Outdoor,double NormalOutdoor,double DailyHours,double RoomCelsius,double DailyDhwWh,IReadOnlyList<double> UsageDays);
    public sealed record ThermalInput(ZoneId ZoneId,double TransmissionWattsPerKelvin,MonthlyValues<ThermalConductanceWattsPerKelvin> Ventilation);
    public sealed record ZoneMonth(ZoneId ZoneId,int Month,double Emission,double LocalDistribution,double CommonDistribution,double HeatingRecovery,double DhwRecovery,double Utilization,double TransferTimesFraction,double BaseGainsTimesFraction,double RequiredHeating);
    public sealed record Month(int MonthNumber,double HeatingDays,double MeanCircuitCelsius,double MainLoss,double RiserLoss,double BranchLoss,double RequiredHeating,double RequiredDhw,double HeatingGenerationLoss,double DhwGenerationLoss,double HeatingPumpElectricity,double DhwExchangerElectricity,double PumpRecoveryReceipt,double HeatingEnergy,double DhwEnergy,double Heb);
    public sealed record Receipt(string GeneratorId,ClimateBasis ClimateBasis,IReadOnlyList<ZoneMonth> Zones,IReadOnlyList<Month> Months,H5056HeatingGenerationDiagnostics Generation,IReadOnlyList<H5056HydronicOperatingTimeReceipt> Pump)
    { public bool StatutoryAdmission=>false; }
    private static readonly int[] Days={31,28,31,30,31,30,31,31,30,31,30,31};
    private static void Need(bool b,string text){if(!b)throw new InvalidOperationException("REF18B-HF2-SETTLEMENT: "+text);}
    private static bool N(double v)=>double.IsFinite(v)&&v>=0;
    private static bool P(double v)=>N(v)&&v>0;
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-12*Math.Max(Math.Abs(a),Math.Abs(b));
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    public static Prepared Prepare(EawProject project,IReadOnlyList<H5056HeatingDhwDefinition> definitions,IUsageProfileService profiles,ClimateResult climate,PhysicalEvidence evidence)
    {
        var dw=B.PrepareDhw(project,definitions,profiles,climate.MonthlyOutdoorTemperatureCelsius.ToArray());
        var b=dw.Boundary;var d=evidence.Destinations.ToArray();
        if(evidence.AutomaticSymmetricDefault)
        {
            var resolved=PhysicalEvidence.MaterializeSymmetricDefault(project,definitions);
            Need(resolved is not null&&resolved.GeneratorId==evidence.GeneratorId&&resolved.SourceId==evidence.SourceId&&
                resolved.AggregateCircuitOperation==evidence.AggregateCircuitOperation&&evidence.HeatingExchangerRatingKw==0&&resolved.Destinations.SequenceEqual(d),"stale or invalid equivalent network model");
        }
        else Need(evidence.GeneratorId==b.GeneratorId&&!string.IsNullOrWhiteSpace(evidence.SourceId)&&P(evidence.HeatingExchangerRatingKw),"common physical owner, independently declared heating exchanger rating and destination evidence required");
        Need(d.Length==b.Zones.Count&&d.Select(x=>x.ZoneId).Distinct().Count()==d.Length&&d.Select(x=>x.ZoneId).ToHashSet().SetEquals(b.Zones.Select(z=>z.ZoneId))&&d.All(x=>N(x.DhwFraction)&&N(x.HeatingMainFraction)&&N(x.HeatingRiserFraction))&&Near(d.Sum(x=>x.DhwFraction),1)&&Near(d.Sum(x=>x.HeatingMainFraction),1)&&Near(d.Sum(x=>x.HeatingRiserFraction),1),"conservative physical destination roster required");
        Need((b.HeatingMain.Location==H5056PipeLocation.Conditioned || (b.CommonDefinition.Preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35&&b.HeatingMain.Location==H5056PipeLocation.Unconditioned&&evidence.AutomaticSymmetricDefault))&&b.HeatingRiser.Location==H5056PipeLocation.Conditioned&&b.Zones.All(z=>z.HeatingBranch.Location==H5056PipeLocation.Conditioned),"conditioned local circuits required; NWG unconditioned main allowed only for symmetric comparative component model");
        var p=project.UseZones[0].ResolveUsageProfile(profiles);var days=p.MonthlyUsageDays.ToArray();
        var w=b.CommonDefinition.DhwTopology!.LossInput;var hours=days.Sum()*p.DailyHeatingHours;
        double EqPower(double kwh)=>hours>0?kwh*1000/hours:0;
        var rows=dw.Local.Select(z=>{
            var local=b.Zones.Single(x=>x.ZoneId==z.ZoneId);var share=d.Single(x=>x.ZoneId==z.ZoneId);
            var network=V(m=>dw.CommonRecoveryRequiringDestination[m]*share.DhwFraction);
            var r=V(m=>K.Eq21RecoverableDhwLosses(z.Emission[m],z.Branch[m]+network[m],0,0));
            var ep=EqPower(z.Emission.AnnualSum);var bp=EqPower(z.Branch.AnnualSum);var cp=EqPower(network.AnnualSum);
            var breakdown=new H5056RecoverableDhwBreakdown(local.ReferenceArea,ep,bp,cp,0,ep+bp+cp,dw.Common.StorageMeanTemperatureCelsius,p.DailyHeatingHours,w.DistributionInsulation.ToString(),w.BranchMaterial.ToString(),dw.Common.BranchTemperatureChangeLossWattsPerMetre,dw.Common.DistributionPipeHeatEmissionWattsPerMetreKelvin,dw.Common.DistributionEquivalentLengthFactor){PipeSourceOwnership=evidence.SourceId+(evidence.AutomaticSymmetricDefault?"; modeled thermal destinations":"; physical heat destinations, not billing shares")};
            return new H5056ZonePreBalanceResult(z.ZoneId,project.UseZones.Single(x=>x.Id==z.ZoneId).ResolveUsageProfile(profiles).Id,b.CommonDefinition.Preset,local.GrossArea,local.ReferenceArea,z.Useful,r,breakdown,b.GeneratorId+"; "+evidence.SourceId);
        }).ToArray();
        for(int m=0;m<12;m++)Need(Near(rows.Sum(x=>x.RecoverableDhwLossesKilowattHours[m]),dw.Common.RecoverableLosses[m]),"DHW recovery transfer not conserved");
        return new(dw,evidence with{Destinations=Array.AsReadOnly(d)},new(Array.AsReadOnly(rows),Array.Empty<Diagnostic>()),climate.Basis,Array.AsReadOnly(climate.MonthlyOutdoorTemperatureCelsius.ToArray()),climate.NormalOutdoorTemperatureCelsius,p.DailyHeatingHours,p.HeatingSetpointCelsius,p.DailyDhwHeatDemandWhPerSquareMetre,Array.AsReadOnly(days));
    }
    public static Receipt Complete(Prepared p,H5056HeatingPeriodResult period,IReadOnlyList<ThermalInput> thermal)
    {
        var dw=p.Dhw;var b=dw.Boundary;var ids=b.Zones.Select(z=>z.ZoneId).ToHashSet();
        Need(period.ExecutableHeatingPeriodClosed&&period.Zones.Count==ids.Count&&period.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(ids)&&thermal.Count==ids.Count&&thermal.Select(z=>z.ZoneId).ToHashSet().SetEquals(ids),"complete exact thermal roster required");
        var dist=H5056ResolvedHeatingEquipment.Distribution(b.CommonDefinition);var emit=H5056ResolvedHeatingEquipment.Emission(b.CommonDefinition);
        Need(dist.CircuitControlMode==H5056HeatingCircuitControlMode.Sliding&&emit.EmitterType==dist.EmitterType&&emit.EmitterType==H5056EmitterType.RadiatorOrIndividualHeater&&b.Auxiliary.HasHydronicHeatingDistributionPump&&!b.Auxiliary.HasFanCoilEmission&&!b.Auxiliary.HasHeatingStorageChargingPump&&!b.Auxiliary.HasOilPump&&b.Auxiliary.BurnerFanType==H5056AuxiliaryBurnerFanType.None&&b.Auxiliary.BiomassFeedType==H5056AuxiliaryBiomassFeedType.None,"scoped sliding radiator district system only");
        var specific=H5056HeatingEmissionCatalog.SpecificLossWattsPerSquareMetre(emit.RoomControlType, emit.EmitterType, emit.HeatingCostAccountingType);
        var exponent=H5056HeatingDistributionCatalog.EmitterExponent(dist.EmitterType);
        var days=new double[12];var mean=new double[12];var main=new double[12];var riser=new double[12];var branches=new double[12];var rows=new List<ZoneMonth>();
        foreach(var z in b.Zones)Need(thermal.Single(x=>x.ZoneId==z.ZoneId).Ventilation.ToArray().All(N)&&N(thermal.Single(x=>x.ZoneId==z.ZoneId).TransmissionWattsPerKelvin),"invalid typed conductance");
        for(int m=0;m<12;m++)
        {
            double? commonDays=null,commonMean=null;
            var localOperation=new Dictionary<ZoneId,(double Days,double Mean)>();
            double conductance=0,capacityWhPerKelvin=0,gains=0,dhwRecovery=0,transfer=0;
            double CircuitMean(double tau,double baseGains,double recovery,double lossCoefficient)
            {
                var limit=K.Eq6HeatingLimitTemperature(p.RoomCelsius,tau,Math.Max(0,baseGains),recovery,lossCoefficient,Days[m]);
                var load=K.Eq5HeatingCircuitLoad(limit,p.Outdoor[m],p.NormalOutdoor);
                return K.Eq2MeanHeatingCircuitTemperature(K.Eq3Or4SlidingCircuitTemperature(load,exponent,dist.DesignFlowTemperatureCelsius,p.RoomCelsius,p.RoomCelsius),K.Eq3Or4SlidingCircuitTemperature(load,exponent,dist.DesignReturnTemperatureCelsius,p.RoomCelsius,p.RoomCelsius));
            }
            foreach(var z in b.Zones)
            {
                var zp=period.Zones.Single(x=>x.ZoneId==z.ZoneId);var t=zp.Months[m];var th=thermal.Single(x=>x.ZoneId==z.ZoneId);var pre=p.Transfer.Zones.Single(x=>x.ZoneId==z.ZoneId);
                Need(zp.ClimateBasis==p.ClimateBasis&&t.MonthNumber==m+1&&t.CalendarDays==Days[m]&&Near(t.MonthlyMeanOutdoorTemperatureCelsius,p.Outdoor[m])&&t.HeatingDays is double&&t.HeatingFraction is double&&N(t.HeatingDays!.Value)&&t.HeatingDays!.Value<=Days[m]&&N(t.HeatingFraction!.Value)&&t.HeatingFraction!.Value<=1&&P(t.NumericalParameterHeating??0)&&Near(t.RecoverableDhwLossesKilowattHours,pre.RecoverableDhwLossesKilowattHours[m]),"period did not consume this climate and DHW transfer");
                var coefficient=th.TransmissionWattsPerKelvin+th.Ventilation[m];
                var tm=CircuitMean(t.TimeConstantHeatingHours,t.BaseHeatGainsHeatingKilowattHours,t.RecoverableDhwLossesKilowattHours,coefficient);
                localOperation.Add(z.ZoneId,(t.HeatingDays!.Value,tm));
                if(p.Evidence.AggregateCircuitOperation)
                {
                    conductance+=coefficient;
                    capacityWhPerKelvin+=coefficient*t.TimeConstantHeatingHours;
                    gains+=t.BaseHeatGainsHeatingKilowattHours;
                    dhwRecovery+=t.RecoverableDhwLossesKilowattHours;
                    transfer+=t.HeatTransferHeatingKilowattHours;
                    continue;
                }
                Need(!commonDays.HasValue||Near(commonDays.Value,t.HeatingDays!.Value),"different zone operating calendars need a common circuit operation authority");
                Need(!commonMean.HasValue||Near(commonMean.Value,tm),"different sliding temperatures need a common circuit control authority");
                commonDays=t.HeatingDays!.Value;commonMean=tm;
            }
            if(p.Evidence.AggregateCircuitOperation)
            {
                Need(P(conductance),"positive equivalent circuit conductance required");
                var tau=capacityWhPerKelvin/conductance;
                commonMean=CircuitMean(tau,gains,dhwRecovery,conductance);
                // Eq.59 full-month convention uses the equivalent circuit's own
                // useful-heating month test. Its inputs are extensive physical sums.
                var gamma=transfer>0?(gains+dhwRecovery)/transfer:0;
                var useful=gamma>2||transfer<=0?0:transfer-
                    K.Eq17To18UtilizationFactor(Math.Max(0,gamma),1+tau/15)*(gains+dhwRecovery);
                commonDays=useful>0?Days[m]:0;
            }
            days[m]=commonDays!.Value;mean[m]=commonMean!.Value;
            var delta=K.Eq69HeatingTemperatureDifferenceConditioned(mean[m],p.RoomCelsius);
            double Loss(H5056ResolvedHeatingEquipment.Pipe pipe,double temperatureDifference,double operatingDays)=>K.Eq66MonthlyHeatingDistributionLoss(K.Eq67ConditionedHeatingPipeEquivalentPower(temperatureDifference,pipe.LengthMetres,pipe.LinearConductanceWattsPerMetreKelvin,pipe.EquivalentLengthFactor,0,0,0,0,0,0),0,operatingDays,p.DailyHours);
            // Existing Eq.68/70 for the NWG unconditioned main. Eq.20 excludes
            // this loss from thermal recovery; the equivalent allocation is energy only.
            var mainConditioned=b.HeatingMain.Location==H5056PipeLocation.Conditioned;
            main[m]=mainConditioned?Loss(b.HeatingMain,delta,days[m]):K.Eq66MonthlyHeatingDistributionLoss(0,
                K.Eq68UnconditionedHeatingPipeEquivalentPower(K.Eq70HeatingTemperatureDifferenceUnconditioned(mean[m],K.Eq1UnconditionedRoomTemperature(p.Outdoor[m],p.RoomCelsius)),b.HeatingMain.LengthMetres,b.HeatingMain.LinearConductanceWattsPerMetreKelvin,b.HeatingMain.EquivalentLengthFactor,0,0,0),days[m],p.DailyHours);
            riser[m]=Loss(b.HeatingRiser,delta,days[m]);
            foreach(var z in b.Zones)
            {
                var t=period.Zones.Single(x=>x.ZoneId==z.ZoneId).Months[m];var sh=p.Evidence.Destinations.Single(x=>x.ZoneId==z.ZoneId);
                var operation=localOperation[z.ZoneId];
                var local=Loss(z.HeatingBranch,K.Eq69HeatingTemperatureDifferenceConditioned(operation.Mean,p.RoomCelsius),operation.Days);
                branches[m]+=local;var common=main[m]*sh.HeatingMainFraction+riser[m]*sh.HeatingRiserFraction;
                var e=K.Eq64MonthlyHeatingEmissionLoss(specific,operation.Days,p.DailyHours,z.ReferenceArea);
                var rec=K.Eq20RecoverableHeatingLosses(e,local+(mainConditioned?common:riser[m]*sh.HeatingRiserFraction),0);var dhw=t.RecoverableDhwLossesKilowattHours;
                var ql=Math.Max(0,t.HeatTransferHeatingKilowattHours*t.HeatingFraction!.Value);var qg=Math.Max(0,t.BaseHeatGainsHeatingKilowattHours*t.HeatingFraction!.Value);
                var eta=K.EvaluateSystemGainUtilization(ql,qg,rec,dhw,0,0,t.NumericalParameterHeating!.Value).Eta;
                var required=K.Eq74RequiredHeatingEnergy(ql,e,local+common,0,0,0,eta,qg,rec,dhw);
                rows.Add(new(z.ZoneId,m+1,e,local,common,rec,dhw,eta,t.HeatTransferHeatingKilowattHours*t.HeatingFraction!.Value,t.BaseHeatGainsHeatingKilowattHours*t.HeatingFraction!.Value,required));
            }
            Need(Near(rows.Where(x=>x.Month==m+1).Sum(x=>x.CommonDistribution),main[m]+riser[m]),"common heating loss posting not conserved");
        }
        var waterRequired=V(m=>K.Eq38RequiredDhwEnergy(dw.Local.Sum(z=>z.Useful[m]),dw.Common.EmissionLosses[m],dw.Common.DistributionLosses[m],dw.Common.StorageLosses[m],0,0,dw.CirculationElectricity[m],dw.ExchangerElectricity[m]));
        var contributions=b.Zones.Select(z=>new EawMonthlyGeneratorInlets.Contribution(b.GeneratorId,EawTechnicalService.SpaceHeating,
            "zone:"+Uri.EscapeDataString(z.ZoneId.Value)+":Eq74",V(m=>rows.Single(x=>x.ZoneId==z.ZoneId&&x.Month==m+1).RequiredHeating)))
            .Append(new(b.GeneratorId,EawTechnicalService.DomesticHotWater,"building:Eq38",waterRequired));
        var inlet=EawMonthlyGeneratorInlets.Aggregate(new[]{b.GeneratorId},contributions).Single();
        var heat=inlet.For(EawTechnicalService.SpaceHeating);
        var water=inlet.For(EawTechnicalService.DomesticHotWater);
        var gen=H5056HeatingGenerationCalculator.Calculate(b.Generation,heat.ToArray(),water.ToArray(),heat.ToArray(),days,p.UsageDays,p.DailyHours,mean,p.Outdoor,b.ReferenceArea,p.DailyDhwWh,p.RoomCelsius,dw.Common.StorageMeanTemperatureCelsius,dw.Common.MeanPipeTemperatureCelsius.ToArray(),1,resolvedDhwStorageVolumePerSystemLitres:0);
        var pumpPower=K.Table56HydronicPumpPowerKilowatts(b.ReferenceArea,dist.DesignFlowTemperatureCelsius,dist.DesignReturnTemperatureCelsius,dist.EmitterType,null);
        // Match the existing H5056AuxiliaryEnergyCalculator fallback when no exchanger
        // nameplate is supplied: building Eq76 design-equivalent power, not a fictional rating.
        // Explicit Eq80 nameplates retain their previous numerical route unchanged.
        var automatic=p.Evidence.AutomaticSymmetricDefault;
        var rating=automatic?K.Eq76DefaultHeatingBoilerNominalPowerKilowatts(thermal.Sum(z=>z.TransmissionWattsPerKelvin),thermal.Sum(z=>z.Ventilation[0]),p.RoomCelsius,p.NormalOutdoor):p.Evidence.HeatingExchangerRatingKw;
        Need(P(rating),"positive common pump design-equivalent power required");
        var pumps=Enumerable.Range(0,12).Select(m=>automatic?H5056HydronicOperatingTime.RatedHeating(heat[m],rating,pumpPower,Days[m]*24,H5056HydronicRuntimeBasis.BuildingDesignEquivalentUnqualified):H5056DistrictReferenceHydraulics.Evaluate(heat[m],rating,pumpPower,Days[m]*24)).ToArray();
        var months=Enumerable.Range(0,12).Select(m=>{
            var gh=gen.HeatingGenerationLosses[m];var gw=gen.DhwGenerationLosses[m];var aux=pumps[m].ElectricityKilowattHours;var wa=dw.ExchangerElectricity[m];
            Need(Near(gh+gw,gen.Diagnostics.Months[m].CombinedGenerationLossBeforeAllocationKilowattHours),"single generator loss allocation not conserved");
            // Reuse the independent final Eq15/16 check of the validated shared building
            // balance; do not assume that a clipped Eq74 inlet is an exact final service.
            var localRows=rows.Where(z=>z.Month==m+1).ToArray();
            var transfer=localRows.Sum(z=>z.TransferTimesFraction);
            var losses=localRows.Sum(z=>z.Emission+z.LocalDistribution)+main[m]+riser[m];
            var utilized=localRows.Sum(z=>z.Utilization*(z.BaseGainsTimesFraction+z.HeatingRecovery+z.DhwRecovery));
            var h=K.Eq15MonthlyHeatingEnergyDemand(transfer,losses+gh,0,0,0,1,utilized,0,0,0,0);
            var unclipped = transfer + losses - utilized;
            // H 5056-1:2025-10 p. 32 Eq. (15) floors the final service at zero.
            // A zero-duty month is equivalent only if every zone independently
            // has zero inlet and a nonpositive net balance, without heat or
            // generation losses carried over from another zone or service.
            bool zeroDuty = heat[m] == 0 && gh == 0 && h == 0 && localRows.All(z =>
                z.RequiredHeating == 0 && z.TransferTimesFraction + z.Emission + z.LocalDistribution + z.CommonDistribution
                    <= z.Utilization * (z.BaseGainsTimesFraction + z.HeatingRecovery + z.DhwRecovery));
            Need(Near(unclipped,heat[m]) || zeroDuty,
                $"clipped heating inlet cannot establish Eq15 equivalence (month={m+1}, unclipped={unclipped:R}, inlet={heat[m]:R}, generation loss={gh:R})");
            var useful=dw.Local.Sum(z=>z.Useful[m]);var wLoss=dw.Common.EmissionLosses[m]+dw.Common.DistributionLosses[m]+dw.Common.StorageLosses[m];
            Need(Near(useful+wLoss-.5*(dw.CirculationElectricity[m]+wa),water[m]),"clipped DHW inlet cannot establish Eq16 equivalence");
            var w=K.Eq16MonthlyDhwHeatingEnergyDemand(useful,wLoss+gw,0,0,dw.CirculationElectricity[m],wa);
            Need(Near(h,heat[m]+gh)&&Near(w,water[m]+gw),"final service and generator inlet mismatch");
            return new Month(m+1,days[m],mean[m],main[m],riser[m],branches[m],heat[m],water[m],gh,gw,aux,wa,K.Eq22HeatingPumpRecoveredHeat(aux),h,w,K.Eq14MonthlyHeatingEnergyDemand(h,w,aux+wa));
        }).ToArray();
        return new(b.GeneratorId,p.ClimateBasis,rows.AsReadOnly(),Array.AsReadOnly(months),gen.Diagnostics,Array.AsReadOnly(pumps));
    }
}
