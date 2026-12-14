namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Validation-only source-boundary audit, not a normative dispatch operator.
/// H5056-1:2025 p18 identifies Qel,H and Qel,TW as HP electricity; Eqs74/38
/// subtract it as well as environmental yield. Eq149 then multiplies QH* by p again.
/// Preserve both literal and conserved quantities; never post the literal shortfall as energy.</summary>
public sealed record H5056BivalentSourceBoundaryMonth(
    int Month, double HeatingDays, double UsageDays, double CalendarHours,
    double RequiredHeatingBeforeHp, double RequiredDhwBeforeHp,
    double HpHeatingElectricity, double HpDhwElectricity, double HpHeatingEnvironmental, double HpDhwEnvironmental,
    double HpHeatingRuntime, double HpDhwRuntime,
    double RawDegreeDays, double RoundedDegreeDays, double RoundedColdDegreeDays, double ExactClassDegreeDays,
    double StrictColdHours, double InclusiveColdHours, double MeanHeatingTemperature,
    double LegacyHeatingLoss, double LegacyDhwLoss, double LegacyHeatingAux, double LegacyDhwAux,
    double LegacyHydronicRuntimePower);

public sealed record H5056BivalentSourceBoundaryEquipment(
    double HpRatingKw, double BoilerCombinedRatingKw, double ReferenceFloorArea,
    double IndoorCelsius, double DhwStorageCelsius, double HeatingBufferLitres, double DhwStorageLitres);

public static class H5056BivalentSourceBoundaryAudit
{
    public const string Profile="B11K_LITERAL_EQ149_VS_CONSERVED_RESIDUAL_NO_ADMISSION";
    public static double ResidualAfterHeatPump(double requiredBeforeHp,double environmentalYield,double hpElectricity) =>
        H5056NormativeEquationKernel.Eq74Or38ResidualAfterHeatPump(requiredBeforeHp,environmentalYield,hpElectricity);
    public static double LiteralEq149(double residual,double additionalShare)
    {
        if(!double.IsFinite(residual)||residual<0||!double.IsFinite(additionalShare)||additionalShare<0)
            throw new InvalidOperationException("B11K: invalid literal Eq149 operands");
        // Deliberately do not clamp printed HGT ratio; separate violation evidence is retained.
        return residual*additionalShare;
    }

    public static IReadOnlyList<H5056BivalentSourceBoundaryReceipt> Calculate(
        IReadOnlyList<H5056BivalentSourceBoundaryMonth> months,H5056BivalentSourceBoundaryEquipment equipment)
    {
        if(months.Count!=12||!months.Select(x=>x.Month).SequenceEqual(Enumerable.Range(1,12))||
            new[]{equipment.HpRatingKw,equipment.BoilerCombinedRatingKw,equipment.ReferenceFloorArea}.Any(x=>!double.IsFinite(x)||x<=0)||
            new[]{equipment.IndoorCelsius,equipment.DhwStorageCelsius}.Any(x=>!double.IsFinite(x))||
            new[]{equipment.HeatingBufferLitres,equipment.DhwStorageLitres}.Any(x=>!double.IsFinite(x)||x<0))
            throw new InvalidOperationException("B11K: complete calendar and separate equipment ratings required");
        foreach(var m in months)
        {
            if(new[]{m.HeatingDays,m.UsageDays,m.CalendarHours,m.RequiredHeatingBeforeHp,m.RequiredDhwBeforeHp,
                m.HpHeatingElectricity,m.HpDhwElectricity,m.HpHeatingEnvironmental,m.HpDhwEnvironmental,m.HpHeatingRuntime,m.HpDhwRuntime,
                m.RoundedDegreeDays,m.RoundedColdDegreeDays,m.ExactClassDegreeDays,m.StrictColdHours,m.InclusiveColdHours,
                m.LegacyHeatingLoss,m.LegacyDhwLoss,m.LegacyHeatingAux,m.LegacyDhwAux,m.LegacyHydronicRuntimePower}.Any(x=>!double.IsFinite(x)||x<0)||
                !double.IsFinite(m.RawDegreeDays)||!double.IsFinite(m.MeanHeatingTemperature)||m.CalendarHours<=0||
                m.HeatingDays*24>m.CalendarHours+1e-8||m.UsageDays*24>m.CalendarHours+1e-8||
                m.InclusiveColdHours>m.HeatingDays*24+1e-8||m.StrictColdHours>m.InclusiveColdHours+1e-8||
                m.HpHeatingRuntime+m.HpDhwRuntime>m.CalendarHours+1e-8||
                m.RoundedColdDegreeDays+m.ExactClassDegreeDays>m.RoundedDegreeDays+1e-8||
                (m.RequiredHeatingBeforeHp>0&&(m.RawDegreeDays<=0||m.RoundedDegreeDays<=0)))
                throw new InvalidOperationException("B11K: invalid source-boundary month");
        }
        var ph=equipment.HpRatingKw;var pb=equipment.BoilerCombinedRatingKw;var bf=equipment.ReferenceFloorArea;
        var eff=H5056NormativeEquationKernel.Eq325To327BoilerDefaults(pb,65.3,7.7,0,0,5,1);
        var hv=H5056NormativeDefaults.HigherToLowerHeatingValueFactor(H5056EnergyCarrier.LogWood);
        var residualH=months.Select(m=>ResidualAfterHeatPump(m.RequiredHeatingBeforeHp,m.HpHeatingEnvironmental,m.HpHeatingElectricity)).ToArray();
        var residualW=months.Select(m=>ResidualAfterHeatPump(m.RequiredDhwBeforeHp,m.HpDhwEnvironmental,m.HpDhwElectricity)).ToArray();
        var totalHeatingDays=months.Sum(m=>m.HeatingDays);var totalColdDays=months.Sum(m=>m.StrictColdHours)/24;
        // Declared HP-only storage connection: no boiler credit from either storage volume.
        var heatingCyclingFactor=H5056NormativeEquationKernel.Table35HeatingCyclingFactor(bf,0);
        var dhwCyclingFactor=H5056NormativeEquationKernel.Table19DhwCyclingFactor(bf,0);
        var pump=H5056NormativeEquationKernel.Table56HydronicPumpPowerKilowatts(bf,40,30,false);
        var storePump=.001*(44+.076*bf);
        return months.Select((m,i)=>{
            var h=residualH[i];var w=residualW[i];
            if(w>1e-8)throw new InvalidOperationException("B11K: T48 HP-only DHW receipt required; alternate topology must be separately declared");
            var pNormalized=m.RoundedDegreeDays>0?m.RoundedColdDegreeDays/m.RoundedDegreeDays:0;
            var pRawStrict=m.RawDegreeDays>0?m.RoundedColdDegreeDays/m.RawDegreeDays:0;
            var pRawInclusive=m.RawDegreeDays>0?(m.RoundedColdDegreeDays+m.ExactClassDegreeDays)/m.RawDegreeDays:0;
            var hpHeat=m.HpHeatingEnvironmental+m.HpHeatingElectricity;
            if(Math.Abs(m.RequiredHeatingBeforeHp*pNormalized-h)>1e-7)
                throw new InvalidOperationException("B11K: frozen HP-inclusive class allocation mismatch");
            var lit=LiteralEq149(h,pNormalized);var litStrict=LiteralEq149(h,pRawStrict);var litInclusive=LiteralEq149(h,pRawInclusive);
            // Legacy mixes boiler H and pre-HP DHW in loss shares, but includes only boiler H in runtime.
            var legacyBasis=H5056NormativeEquationKernel.Eq101CombinedRequiredHeat(h,m.RequiredDhwBeforeHp);
            var legacyRuntime=H5056NormativeEquationKernel.Eq79Or107GeneratorRuntimeHours(h,pb);
            var mixedRuntime=H5056NormativeEquationKernel.Eq79Or107GeneratorRuntimeHours(legacyBasis,pb);
            var ownedRuntime=H5056NormativeEquationKernel.Eq79Or107GeneratorRuntimeHours(H5056NormativeEquationKernel.Eq101CombinedRequiredHeat(h,w),pb);
            var shares=H5056NormativeEquationKernel.Eq9To12DemandShares(h,w);
            var combinedTemp=H5056NormativeEquationKernel.Eq114CombinedBoilerMeanTemperature(m.MeanHeatingTemperature,equipment.DhwStorageCelsius,shares.DhwShare);
            var readyCombined=H5056NormativeEquationKernel.Eq109CombinedStandbyHours(m.UsageDays,m.HeatingDays,ownedRuntime);
            var qbbCombined=H5056NormativeEquationKernel.Eq82Or83StandbyLossFraction(eff.QbbPb,combinedTemp,equipment.IndoorCelsius);
            var combinedStandby=H5056NormativeEquationKernel.Eq78HeatingBoilerStandbyLoss(pb,qbbCombined,readyCombined);
            var op=H5056NormativeEquationKernel.Eq105CombinedBoilerOperatingLoss(pb,hv,eff.Eta100,ownedRuntime);
            var cycleH=H5056NormativeEquationKernel.Eq92HeatingCyclingLoss(.5,.7,heatingCyclingFactor,m.HeatingDays,totalHeatingDays,residualH.Sum());
            var cycleW=H5056NormativeEquationKernel.Eq52DhwCyclingLoss(.5,.7,dhwCyclingFactor,w);
            var combinedLoss=combinedStandby+op+.6*(cycleH+cycleW);
            var unallocated=shares.HeatingShare+shares.DhwShare==0?combinedLoss:0;
            // Explicit separate heating-only counterfactual, availability restricted to strict cold classes.
            // Cold-period substitution in Eq81/92 is a named diagnostic interpretation, not a source correction.
            if(ownedRuntime>m.StrictColdHours+1e-8)throw new InvalidOperationException("B11K: cold-class boiler capacity exceeded");
            var coldReady=H5056NormativeEquationKernel.Eq81HeatingStandbyHours(m.StrictColdHours/24,24,ownedRuntime);
            var coldTemp=Math.Max(40,m.MeanHeatingTemperature);
            var coldStandby=H5056NormativeEquationKernel.Eq78HeatingBoilerStandbyLoss(pb,H5056NormativeEquationKernel.Eq82Or83StandbyLossFraction(eff.QbbPb,coldTemp,equipment.IndoorCelsius),coldReady);
            var coldCycle=H5056NormativeEquationKernel.Eq92HeatingCyclingLoss(.5,.7,heatingCyclingFactor,m.StrictColdHours/24,totalColdDays,residualH.Sum());
            var separateHeatingWood=h+op+coldStandby+coldCycle;
            // Each pump owns a declared circuit. Neither the HP DHW runtime nor a whole-plant
            // mixed service demand is assigned to an independent heating buffer.
            var boilerCirculation=H5056NormativeEquationKernel.Eq243HydronicHeatingPumpAuxiliary(pump,ownedRuntime);
            var hpCirculation=H5056NormativeEquationKernel.Eq243HydronicHeatingPumpAuxiliary(pump,m.HpHeatingRuntime);
            var hpBufferActual=H5056NormativeEquationKernel.Eq245HeatingStoragePumpAuxiliary(bf,m.HpHeatingRuntime);
            var hpBufferRated=H5056NormativeEquationKernel.Eq245HeatingStoragePumpAuxiliary(bf,H5056NormativeEquationKernel.Eq246HeatingStorageRuntime(hpHeat,ph));
            var auxKnownActual=boilerCirculation+hpCirculation+hpBufferActual;
            var auxKnownRated=boilerCirculation+hpCirculation+hpBufferRated;
            return new H5056BivalentSourceBoundaryReceipt(m.Month,h,w,pNormalized,pRawStrict,pRawInclusive,lit,litStrict,litInclusive,h-lit,h-litStrict,h-litInclusive,
                legacyBasis,legacyRuntime,mixedRuntime,mixedRuntime-legacyRuntime,ownedRuntime,readyCombined,combinedTemp,combinedStandby,op,cycleH,cycleW,combinedLoss,
                combinedLoss*shares.HeatingShare,combinedLoss*shares.DhwShare,unallocated,coldReady,coldStandby,coldCycle,separateHeatingWood,
                pump,storePump,boilerCirculation,hpCirculation,hpBufferActual,hpBufferRated,auxKnownActual,auxKnownRated,false);
        }).ToArray();
    }
}

public sealed record H5056BivalentSourceBoundaryReceipt(int Month,double Eq74ResidualHeating,double Eq38ResidualDhw,
    double ExclusiveNormalizedShare,double ExclusiveRawShare,double InclusiveRawShare,double Literal149Normalized,double Literal149RawExclusive,double Literal149RawInclusive,
    double UncoveredNormalized,double UncoveredRawExclusive,double UncoveredRawInclusive,
    double LegacyMixedEq101Basis,double LegacyBoilerRuntime,double Eq107IfMixedBasis,double RuntimeMismatch,double OwnedEq107Runtime,
    double CombinedStandbyHours,double CombinedMeanTemperature,double CombinedStandbyLoss,double OperatingLoss,double HeatingCyclingLoss,double DhwCyclingLoss,
    double CombinedLoss,double CombinedAllocatedHeatingLoss,double CombinedAllocatedDhwLoss,double CombinedUnallocatedLoss,
    double ColdClassStandbyHours,double ColdClassStandbyLoss,double ColdClassCyclingLoss,double SeparateColdHeatingWood,
    double HydronicPumpPowerKw,double BufferPumpPowerKw,double BoilerCirculationAux,double HpCirculationAux,double HpBufferActualRuntimeAux,double HpBufferRatedRuntimeAux,
    double KnownHeatingAuxActual,double KnownHeatingAuxRated,bool StatutoryAdmission);
