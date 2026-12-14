using IVANCALC.Eaw.Grasshopper.Goo;

using IVANCALC.Eaw.Grasshopper.Runtime;
using Hour = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part4BoilerPhysicalRuntime.Hour;
using Plant = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part4BoilerPhysicalRuntime.Plant;
using Result = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316Part4BoilerPhysicalRuntime.Result;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>EN 15316-4-1:2017 selected physically closed boiler route.
/// Generator-specific read-only physical ledger; no H505x carrier or room re-posting.
/// Eqs (37)-(39) interpolate explicit CORRECTED loss powers, (55)-(57) auxiliaries,
/// (34) fuel energy, (49)-(53) recoverability accounting. Firing cycles are unresolved
/// without measured or authored ON/OFF/standby schedules and therefore never inferred.</summary>
public static class En15316BoilerPhysicalCalculator
{
    public const string Boundary="EN15316_4_1_BOILER_FUEL_AND_AUXILIARY_PHYSICAL_AUDIT_ONLY_NO_NATIONAL_POSTING";




    public static double InterpolatedPower(double loadFraction,double intermediateFraction,
        double atZero,double atIntermediate,double atFull)
    {
        if(!double.IsFinite(loadFraction)||loadFraction<0||loadFraction>1 ||
           !double.IsFinite(intermediateFraction)||intermediateFraction<=0||intermediateFraction>=1 ||
           new[]{atZero,atIntermediate,atFull}.Any(x=>!double.IsFinite(x)||x<0))
            throw new InvalidOperationException("EN4-6A2-010: invalid fraction/endpoint for interpolation");
        return loadFraction<=intermediateFraction
            ?atZero+loadFraction/intermediateFraction*(atIntermediate-atZero)
            :atIntermediate+(loadFraction-intermediateFraction)/(1-intermediateFraction)*(atFull-atIntermediate);
    }

    public static Hour Step(EawEn15316Part4FrozenBoiler boiler,int index,double outputKwh,double durationHours,
        double? minimumContinuousModulationFraction)
    {
        En15316Part4BoilerContractRuntime.ValidateNumerical(boiler.Numerical ??
            throw new InvalidOperationException("EN4-6A2-001: missing authored numeric boiler characteristics"));
        var p=boiler.Numerical!;
        if(!double.IsFinite(outputKwh)||outputKwh<0 || !double.IsFinite(durationHours)||durationHours<=0)
            throw new InvalidOperationException("EN4-6A2-002: invalid hour energy or duration");
        if(!double.IsFinite(boiler.RatedThermalPowerKilowatts)||boiler.RatedThermalPowerKilowatts<=0)
            throw new InvalidOperationException("EN4-6A2-003: missing actual boiler nominal power");
        var beta=outputKwh/(durationHours*boiler.RatedThermalPowerKilowatts);
        if(beta>1+1e-8)throw new InvalidOperationException("EN4-6A2-004: generator output exceeds nominal boiler rating");
        if(beta<1e-12)
            return new(boiler.GeneratorId,index,"HOLD_OFF_TIME_AND_STANDBY_UNKNOWN",outputKwh,durationHours,
                beta,null,null,null,null,null,null,p.SourceReference);
        if(minimumContinuousModulationFraction is not { } min || !double.IsFinite(min) || min<=0 || min>1)
            return new(boiler.GeneratorId,index,"HOLD_MINIMUM_MODULATION_UNRESOLVED",outputKwh,durationHours,
                beta,null,null,null,null,null,null,p.SourceReference);
        if(beta+1e-10<min)
            return new(boiler.GeneratorId,index,"HOLD_BURNER_CYCLING_TIME_UNKNOWN",outputKwh,durationHours,
                beta,null,null,null,null,null,null,p.SourceReference);
        var lossPower=InterpolatedPower(Math.Min(1,beta),p.IntermediateLoadFraction,
            p.CorrectedLossPowerAtZeroKilowatts,p.CorrectedLossPowerAtIntermediateKilowatts,
            p.CorrectedLossPowerAtFullKilowatts);
        var auxPower=InterpolatedPower(Math.Min(1,beta),p.IntermediateLoadFraction,
            p.AuxiliaryPowerAtZeroKilowatts,p.AuxiliaryPowerAtIntermediateKilowatts,
            p.AuxiliaryPowerAtFullKilowatts);
        var losses=lossPower*durationHours;
        var electricity=auxPower*durationHours;
        var toMedium=electricity*p.AuxiliaryToMediumFraction;
        // EN 15316-4-1 Formula (34); renewable boiler input is not assigned by an arbitrary default.
        // This opt-in fossil/biomass combustion route has no separate non-fuel renewable input.
        var fuel=outputKwh+losses-toMedium;
        if(fuel< -1e-9) throw new InvalidOperationException("EN4-6A2-005: negative fuel from physically impossible boiler+auxiliary inputs");
        if(fuel<0)fuel=0;
        var auxToRoom=electricity*p.AuxiliaryToConditionedRoomFraction;
        var recoverable=losses*p.ThermalLossRecoverableToConditionedRoomFraction+auxToRoom;
        // Auxiliary electricity that is not credited to the heating medium is thermally
        // dissipated into the room or external environment. Never credit the same kWh twice.
        var waste=losses+electricity-toMedium;
        var residual=fuel+electricity-outputKwh-waste;
        if(Math.Abs(residual)>1e-8*Math.Max(1,fuel+electricity))
            throw new InvalidOperationException("EN4-6A2-006: first-law energy closure failed");
        if(recoverable>waste+1e-9)
            throw new InvalidOperationException("EN4-6A2-007: recoverable heat exceeds physical loss plus auxiliary waste");
        return new(boiler.GeneratorId,index,"CALCULATED_CONTINUOUS_MODULATION",outputKwh,durationHours,
            beta,losses,electricity,toMedium,recoverable,fuel,residual,p.SourceReference);
    }

    /// <summary>Explicit ON/OFF generator first-law closure. The ON load factor is
    /// derived from useful demand + change in internal boiler energy + OFF losses,
    /// NOT the total-hour generator demand. This removes the false assumption that
    /// a burner cycles at the hourly mean load. Zero-burner hours draw NO fuel;
    /// standby losses deplete independently authored stored boiler heat.</summary>
    public static Hour StepExplicit(EawEn15316Part4FrozenBoiler boiler,int index,
        double outputKwh,double durationHours,double? minModulationFraction,
        EawEn15316Part4BoilerOperationHour op)
    {
        var p=boiler.Numerical ?? throw new InvalidOperationException("EN4-6A3-001: missing frozen numeric boiler data");
        // Frozen schedule was validated once by ValidateFrozen prior to the annual loop.
        // Never scan all 8760 authored hours again for each hourly calculation.
        if(p.FiringOperationMode!="EXPLICIT_ON_OFF_WITH_STORAGE" || p.OffState is not { } off)
            throw new InvalidOperationException("EN4-6A3-002: ON/OFF calculation lacks explicit OFF characteristics");
        if(op.HourIndex!=index || !double.IsFinite(durationHours) || durationHours<=0 ||
           !double.IsFinite(outputKwh) || outputKwh<0 ||
           !double.IsFinite(boiler.RatedThermalPowerKilowatts) || boiler.RatedThermalPowerKilowatts<=0 ||
           !double.IsFinite(op.BurnerOnHours) || op.BurnerOnHours<0 ||
           !double.IsFinite(op.BurnerOffHours) || op.BurnerOffHours<0 ||
           !double.IsFinite(op.StoredHeatAtStartKilowattHours) || op.StoredHeatAtStartKilowattHours<0 ||
           !double.IsFinite(op.StoredHeatAtEndKilowattHours) || op.StoredHeatAtEndKilowattHours<0 ||
           string.IsNullOrWhiteSpace(op.SourceReference) ||
           Math.Abs(op.BurnerOnHours+op.BurnerOffHours-durationHours)>1e-8*Math.Max(1,durationHours))
            throw new InvalidOperationException("EN4-6A3-003: actual ON+OFF hours must equal the committed clock interval");
        var dU=op.StoredHeatAtEndKilowattHours-op.StoredHeatAtStartKilowattHours;
        var offLoss=off.ThermalLossPowerKilowatts*op.BurnerOffHours;
        var offAux=off.AuxiliaryElectricPowerKilowatts*op.BurnerOffHours;
        var offMedium=offAux*off.AuxiliaryHeatToMediumFraction;
        // During the ON fraction the burner must also replenish the heat lost and
        // stored/withdrawn by the boiler during the OFF fraction of the same hour.
        var onUseful=outputKwh+dU+offLoss-offMedium;
        if(onUseful < -1e-8)
            throw new InvalidOperationException("EN4-6A3-004: impossible ON-side boiler heat; check storage/standby boundary");
        if(op.BurnerOnHours<1e-12)
        {
            if(outputKwh>1e-9 || Math.Abs(onUseful)>1e-8)
                throw new InvalidOperationException("EN4-6A3-005: burner OFF cannot produce heat; storage closure is missing");
            var recoveredOff=offLoss*off.ThermalLossRecoverableToConditionedRoomFraction+
                offAux*off.AuxiliaryHeatToConditionedRoomFraction;
            var residualOff=offAux-outputKwh-offLoss-(offAux-offMedium)-dU;
            if(Math.Abs(residualOff)>1e-8)
                throw new InvalidOperationException("EN4-6A3-006: fuel-free OFF hour must obey stored-energy first law");
            return new(boiler.GeneratorId,index,"CALCULATED_EXPLICIT_OFF_STATE",outputKwh,durationHours,
                0,offLoss,offAux,offMedium,recoveredOff,0,residualOff,op.SourceReference)
                {BurnerOffHours=op.BurnerOffHours,BoilerInternalEnergyChangeKilowattHours=dU,
                 OffThermalLossKilowattHours=offLoss,OffAuxiliaryElectricityKilowattHours=offAux};
        }
        if(minModulationFraction is not { } min || !double.IsFinite(min) || min<=0 || min>1)
            return new(boiler.GeneratorId,index,"HOLD_MINIMUM_MODULATION_UNRESOLVED",outputKwh,durationHours,
                0,null,null,null,null,null,null,op.SourceReference);
        var beta=onUseful/(op.BurnerOnHours*boiler.RatedThermalPowerKilowatts);
        if(beta<min-1e-8 || beta>1+1e-8 || !double.IsFinite(beta))
            throw new InvalidOperationException("EN4-6A3-007: explicit burner hours conflict with rated/minimum continuous heat output");
        var onLoss=InterpolatedPower(Math.Clamp(beta,0,1),p.IntermediateLoadFraction,
            p.CorrectedLossPowerAtZeroKilowatts,p.CorrectedLossPowerAtIntermediateKilowatts,
            p.CorrectedLossPowerAtFullKilowatts)*op.BurnerOnHours;
        var onAux=InterpolatedPower(Math.Clamp(beta,0,1),p.IntermediateLoadFraction,
            p.AuxiliaryPowerAtZeroKilowatts,p.AuxiliaryPowerAtIntermediateKilowatts,
            p.AuxiliaryPowerAtFullKilowatts)*op.BurnerOnHours;
        var onMedium=onAux*p.AuxiliaryToMediumFraction;
        var fuel=onUseful+onLoss-onMedium;
        if(fuel< -1e-8)throw new InvalidOperationException("EN4-6A3-008: negative fuel input is impossible");
        var losses=onLoss+offLoss;
        var electricity=onAux+offAux;
        var toMedium=onMedium+offMedium;
        var recovered=onLoss*p.ThermalLossRecoverableToConditionedRoomFraction+
            offLoss*off.ThermalLossRecoverableToConditionedRoomFraction+
            onAux*p.AuxiliaryToConditionedRoomFraction+
            offAux*off.AuxiliaryHeatToConditionedRoomFraction;
        var residual=fuel+electricity-outputKwh-losses-(electricity-toMedium)-dU;
        if(Math.Abs(residual)>1e-8*Math.Max(1,fuel+electricity))
            throw new InvalidOperationException("EN4-6A3-009: boiler ON/OFF first-law closure failed");
        if(recovered>losses+electricity-toMedium+1e-8)
            throw new InvalidOperationException("EN4-6A3-010: recoverable room heat double claimed");
        return new(boiler.GeneratorId,index,"CALCULATED_EXPLICIT_ON_OFF_WITH_STORAGE",outputKwh,durationHours,
            beta,losses,electricity,toMedium,recovered,Math.Max(0,fuel),residual,op.SourceReference)
            {BurnerOnHours=op.BurnerOnHours,BurnerOffHours=op.BurnerOffHours,
             BoilerInternalEnergyChangeKilowattHours=dU,OffThermalLossKilowattHours=offLoss,
             OffAuxiliaryElectricityKilowattHours=offAux};
    }

    /// <summary>Maps the already committed hourly generator outputs to the SAME frozen
    /// equipment. Does not dispatch heat or alter national balances. Initialization hours
    /// are explicitly supplied from the ISO materialization boundary.</summary>
    public static Result Audit(EawBuildingSystems? systems,
        HourlyGenerationProductionRuntime.Projection projection,
        IReadOnlyList<HourlyGenerationProductionRuntime.WeatherStep> weather,
        int initializationHours)
    {
        ArgumentNullException.ThrowIfNull(projection);
        ArgumentNullException.ThrowIfNull(weather);
        if(systems is null)return new("NO_SYSTEMS",Array.Empty<Plant>(),0,0,Boundary);
        var plants=new List<Plant>();
        for(var i=0;i<systems.Heating.Count;i++)
        {
            var data=systems.Heating[i].Data;
            var frozen=data?.ResolvedGenerationPlant;
            if(frozen is null)continue;
            var run=projection.Plants.SingleOrDefault(x=>x.SystemId==$"HeatingSystem-{i+1}");
            foreach(var generator in frozen.Generators)
            {
                var boiler=generator.En15316Part4Boiler;
                if(boiler?.Numerical is null)continue;
                En15316Part4BoilerContractRuntime.ValidateFrozen(generator);
                if(run is null){plants.Add(new($"HeatingSystem-{i+1}",generator.Id,
                    "HOLD_NO_HOURLY_GENERATION",Array.Empty<Hour>(),0,0,0,boiler.EvidenceReference));continue;}
                if(initializationHours<0 || weather.Count!=run.Hours.Count+initializationHours)
                    throw new InvalidOperationException("EN4-6A2-020: materialization weather/dispatch timebase mismatch");
                var hours=new Hour[run.Hours.Count];
                var numeric=boiler.Numerical;
                var explicitDuty=numeric!.FiringOperationMode=="EXPLICIT_ON_OFF_WITH_STORAGE";
                if(explicitDuty && numeric.OperationHours.Count!=hours.Length)
                    throw new InvalidOperationException("EN4-6A3-020: Zone Manager frozen operation-hour count differs from the committed generator series");
                for(var h=0;h<hours.Length;h++)
                {
                    var generated=run.Hours[h].ByGenerator.SingleOrDefault(x=>x.GeneratorId==generator.Id);
                    if(generated is null)throw new InvalidOperationException("EN4-6A2-021: canonical generator missing from hourly output");
                    var output=generated.HeatingHeatKilowattHours+generated.DhwHeatKilowattHours;
                    hours[h]=explicitDuty
                        ? StepExplicit(boiler,h,output,weather[h+initializationHours].DurationHours,
                            generator.MinimumModulationFraction,numeric.OperationHours[h])
                        : Step(boiler,h,output,weather[h+initializationHours].DurationHours,
                            generator.MinimumModulationFraction);
                }
                // Every hour is reconciled with the independently frozen boiler-state boundary;
                // no silently dropped transient hours or implicit initial-state reset.
                if(explicitDuty && hours.Length>0 &&
                   Math.Abs(hours.Sum(x=>x.BoilerInternalEnergyChangeKilowattHours)-
                      (numeric.OperationHours[^1].StoredHeatAtEndKilowattHours-
                       numeric.OperationHours[0].StoredHeatAtStartKilowattHours))>1e-8)
                    throw new InvalidOperationException("EN4-6A3-021: annual stored-energy telescoping closure failed");
                var count=hours.Count(x=>x.Status.StartsWith("HOLD_",StringComparison.Ordinal));
                plants.Add(new(run.SystemId,generator.Id,count==0?"ALL_COMMITTED_HOURS_CALCULATED":"PARTIAL_HOLD_NO_POSTING",
                    Array.AsReadOnly(hours),hours.Sum(x=>x.FuelInputKilowattHours??0),
                    hours.Sum(x=>x.AuxiliaryElectricityKilowattHours??0),count,boiler.EvidenceReference));
            }
        }
        var held=plants.Sum(p=>p.HeldHours);
        var calculated=plants.Sum(p=>p.Hours.Count-p.HeldHours);
        return new(plants.Count==0?"NO_EN4_NUMERICAL_ACTIVATION":held>0 || plants.Any(p=>p.Status.StartsWith("HOLD_"))
            ?"PARTIAL_HOLD_NO_POSTING":"PHYSICAL_LEDGER_VERIFIED_NO_POSTING",plants.AsReadOnly(),calculated,held,Boundary);
    }
}
