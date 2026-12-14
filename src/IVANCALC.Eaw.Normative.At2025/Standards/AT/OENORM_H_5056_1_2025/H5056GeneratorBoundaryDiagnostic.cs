namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Non-posting fixed-input diagnostics for H5056 §7, §8 and §13. No oracle values
/// enter either operator. These operators are not alternate national calculation policies.</summary>
public static class H5056GeneratorBoundaryDiagnostic
{
    public sealed record DistrictDhwMonth(double ReferenceAreaM2, double CalendarDays, double UsageDays,
        double UsefulDhwKWh, double EmissionKWh, double DistributionKWh, double StorageKWh,
        double HeatingComponentKWh, double HeatingAuxKWh);
    public sealed record DistrictDhwReceipt(double ExchangerPowerKW, double CirculationAuxKWh,
        double ExchangerRuntimeHours, double ExchangerAuxKWh, double AuxiliaryHeatCreditKWh,
        double RequiredDhwKWh, double GenerationLossKWh, double DhwComponentKWh, double HebKWh, bool Admitted);
    /// <summary>Secondary district heat only: 2% loss on DHW generator inlet; fixed space-heating boundary.
    /// Equation 230 uses a daily runtime; total runtime is explicitly retained.</summary>
    public static DistrictDhwReceipt DistrictDhw(DistrictDhwMonth x, double exchangerPowerKW)
    {
        if (!double.IsFinite(exchangerPowerKW) || exchangerPowerKW <= 0 || x.UsageDays < 0 || x.UsageDays > x.CalendarDays ||
            new[]{x.ReferenceAreaM2,x.CalendarDays,x.UsageDays,x.UsefulDhwKWh,x.EmissionKWh,x.DistributionKWh,x.StorageKWh,x.HeatingComponentKWh,x.HeatingAuxKWh}.Any(v=>!double.IsFinite(v)||v<0) ||
            x.ReferenceAreaM2<=0 || (x.UsefulDhwKWh>0&&x.UsageDays==0)) throw new ArgumentException("Invalid frozen district DHW month");
        var circ=H5056NormativeEquationKernel.Eq226DhwCirculationPumpAuxiliary(x.ReferenceAreaM2,x.CalendarDays);
        var runtime=H5056NormativeEquationKernel.Eq228Or230DhwDailyChargingRuntime(x.UsefulDhwKWh,x.UsageDays,exchangerPowerKW);
        var wt=H5056NormativeEquationKernel.Eq229DhwHeatExchangerPumpAuxiliary(x.ReferenceAreaM2,runtime,x.UsageDays);
        var inlet=H5056NormativeEquationKernel.Eq38RequiredDhwEnergy(x.UsefulDhwKWh,x.EmissionKWh,x.DistributionKWh,x.StorageKWh,0,0,circ,wt);
        var loss=H5056NormativeEquationKernel.Eq98Or121SecondaryHeatExchangerLoss(inlet);
        var dhw=H5056NormativeEquationKernel.Eq16MonthlyDhwHeatingEnergyDemand(x.UsefulDhwKWh,x.EmissionKWh+x.DistributionKWh+x.StorageKWh+loss,0,0,circ,wt);
        var heb=H5056NormativeEquationKernel.Eq14MonthlyHeatingEnergyDemand(x.HeatingComponentKWh,dhw,x.HeatingAuxKWh+circ+wt);
        return new(exchangerPowerKW,circ,runtime*x.UsageDays,wt,.5*(circ+wt),inlet,loss,dhw,heb,false);
    }
    public sealed record BoilerMonth(int Units,double NominalPowerPerUnitKW,double RequiredHeatingKWh,double RequiredDhwKWh,
        double AvailableHours,double HeatingCircuitC,double RoomC,double Eta100,double Eta30,double TestStandbyFraction,
        double HigherLowerRatio,double CyclingKWh,double FixedNonGenerationHebKWh);
    public sealed record BoilerReceipt(double DhwTemperatureC,double BoilerTemperatureC,double RuntimeHours,double AvailableHours,
        double StandbyHours,double LoadFactor,double StandbyFraction,double PrincipalLossKWh,double CyclingKWh,
        double HeatingLossKWh,double DhwLossKWh,double HebKWh,bool CapacityExceeded,bool Admitted);
    /// <summary>Eq. (107),(109),(114)-(118), fixed generator inlet and fixed non-generation ledger.
    /// Temperature is a declared sensitivity input, not a substitute for a missing storage temperature.</summary>
    public static BoilerReceipt Boiler(BoilerMonth x,double dhwTemperatureC,double availableHours,bool retainCycling=true)
    {
        if(x.Units<=0 || x.NominalPowerPerUnitKW<=0 || !double.IsFinite(dhwTemperatureC)|| !double.IsFinite(availableHours)||availableHours<0 ||
           new[]{x.NominalPowerPerUnitKW,x.RequiredHeatingKWh,x.RequiredDhwKWh,x.AvailableHours,x.Eta100,x.Eta30,x.TestStandbyFraction,x.HigherLowerRatio,x.CyclingKWh,x.FixedNonGenerationHebKWh}.Any(v=>!double.IsFinite(v)||v<0)) throw new ArgumentException("Invalid fixed boiler state");
        var required=x.RequiredHeatingKWh+x.RequiredDhwKWh;
        var share=required>0?x.RequiredDhwKWh/required:0;
        var mean=H5056NormativeEquationKernel.Eq114CombinedBoilerMeanTemperature(x.HeatingCircuitC,dhwTemperatureC,share);
        var qbb=H5056NormativeEquationKernel.Eq82Or83StandbyLossFraction(x.TestStandbyFraction,mean,x.RoomC);
        var runtime=H5056NormativeEquationKernel.Eq79Or107GeneratorRuntimeHours(required/x.Units,x.NominalPowerPerUnitKW);
        var load=H5056NormativeEquationKernel.Eq91Or117LoadFactor(required/x.Units,availableHours,x.NominalPowerPerUnitKW);
        var principal=x.Units*H5056NormativeEquationKernel.Eq87Or88ModulatingBoilerLoss(x.NominalPowerPerUnitKW,availableHours,load,x.HigherLowerRatio,x.Eta100,x.Eta30,qbb);
        var cycling=retainCycling?x.CyclingKWh:0;
        var alloc=H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(principal+cycling,x.RequiredHeatingKWh,x.RequiredDhwKWh);
        return new(dhwTemperatureC,mean,runtime,availableHours,Math.Max(0,availableHours-runtime),load,qbb,principal,cycling,
            alloc.HeatingAllocatedLossKilowattHours,alloc.DhwAllocatedLossKilowattHours,x.FixedNonGenerationHebKWh+principal+cycling,runtime>availableHours+1e-9,false);
    }
}
