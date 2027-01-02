namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public enum H5056BivalentBoilerOwnershipHypothesis
{
    LegacyCombinedBackupShare,
    CombinedPlantServiceShare,
    HeatingSeasonOnly,
    AlternativeClassOnly
}

public sealed record H5056BivalentBoilerMonthInput(int Month,double CalendarHours,double HeatingHours,
    double AlternativeClassHours,double RequiredHeatingHeat,double RequiredDhwHeat,double BoilerUsefulHeatingHeat,
    double MeanHeatingCircuitTemperature);

public sealed record H5056BivalentBoilerMonthReceipt(int Month,double AvailableHours,double RuntimeHours,
    double StandbyHours,double MeanBoilerTemperature,double StandbyLoss,double OperatingLoss,double CyclingLoss,
    double HeatingLoss,double DhwLoss,double WoodHeating,double WoodDhw,double StorageBridgeMinutes,
    bool SourceClosed)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public double PhysicalGaseousHeating {get;init;}
}

/// <summary>Validation-only counterfactuals for T48. No reference outputs enter these operators.
/// The boiler supplies useful heating only; a nonzero DHW entry in combined modes is allocated loss,
/// not useful heat. Separate-heating hypotheses post every boiler loss to heating. Availability and
/// storage connection must be explicitly specified; no hypothesis grants normative admission.</summary>
public static class H5056BivalentBoilerOwnershipDiagnostic
{
    public static IReadOnlyList<H5056BivalentBoilerMonthReceipt> Calculate(
        IReadOnlyList<H5056BivalentBoilerMonthInput> months,H5056BivalentBoilerOwnershipHypothesis hypothesis,
        double nominalPower,double floorArea,double roomTemperature,double dhwTemperature,double connectedBufferLitres,H5056PhysicalSecondaryBoiler? secondary=null)
        => Settle(months,hypothesis,nominalPower,floorArea,roomTemperature,dhwTemperature,connectedBufferLitres,secondary);

    // H 5056-1:2025-10 pp. 51-53, Eqs. 79-93. Only a combined boiler
    // uses the DHW-weighted temperature of Eq. 114 (p. 57).
    internal static IReadOnlyList<H5056BivalentBoilerMonthReceipt> SettleHeatingBackup(
        IReadOnlyList<H5056BivalentBoilerMonthInput> months, double nominalPower, double floorArea,
        double roomTemperature, double connectedBufferLitres, H5056PhysicalSecondaryBoiler? secondary)
        => Settle(months, H5056BivalentBoilerOwnershipHypothesis.AlternativeClassOnly,
            nominalPower, floorArea, roomTemperature, null, connectedBufferLitres, secondary);

    private static IReadOnlyList<H5056BivalentBoilerMonthReceipt> Settle(
        IReadOnlyList<H5056BivalentBoilerMonthInput> months, H5056BivalentBoilerOwnershipHypothesis hypothesis,
        double nominalPower, double floorArea, double roomTemperature, double? dhwTemperature,
        double connectedBufferLitres, H5056PhysicalSecondaryBoiler? secondary)
    {
        if(!Enum.IsDefined(hypothesis)||months.Count!=12||!months.Select(x=>x.Month).SequenceEqual(Enumerable.Range(1,12))||
            !double.IsFinite(nominalPower)||nominalPower<=0||!double.IsFinite(floorArea)||floorArea<=0||
            !double.IsFinite(roomTemperature)||(dhwTemperature.HasValue && !double.IsFinite(dhwTemperature.Value))||!double.IsFinite(connectedBufferLitres)||connectedBufferLitres<0)
            throw new ArgumentException("B11H: complete finite boiler equipment and calendar required.");
        foreach(var m in months)
            if(new[]{m.CalendarHours,m.HeatingHours,m.AlternativeClassHours,m.RequiredHeatingHeat,m.RequiredDhwHeat,m.BoilerUsefulHeatingHeat}.Any(x=>!double.IsFinite(x)||x<0)||
                !double.IsFinite(m.MeanHeatingCircuitTemperature)||m.CalendarHours<=0||m.HeatingHours>m.CalendarHours+1e-8||
                m.AlternativeClassHours>m.HeatingHours+1e-8||m.BoilerUsefulHeatingHeat>m.RequiredHeatingHeat+1e-8)
                throw new ArgumentException("B11H: invalid calendar or service heat.");
        var combined=hypothesis is H5056BivalentBoilerOwnershipHypothesis.LegacyCombinedBackupShare or H5056BivalentBoilerOwnershipHypothesis.CombinedPlantServiceShare;
        if(combined&&connectedBufferLitres!=0) throw new ArgumentException("B11H: combined loss hypotheses retain legacy cycling basis; buffer connection requires separate heating hypothesis.");
        var annualHeat=months.Sum(x=>x.BoilerUsefulHeatingHeat);
        double ActiveHours(H5056BivalentBoilerMonthInput m)=>hypothesis==H5056BivalentBoilerOwnershipHypothesis.AlternativeClassOnly?m.AlternativeClassHours:m.HeatingHours;
        var annualActiveDays=months.Sum(ActiveHours)/24;
        var bridge=connectedBufferLitres>0?H5056NormativeEquationKernel.Eq53Or93StorageBridgeMinutes(connectedBufferLitres,nominalPower):0;
        var cyclingFactor=H5056NormativeEquationKernel.Table35HeatingCyclingFactor(floorArea,bridge);
        var eff=H5056NormativeEquationKernel.Eq325To327BoilerDefaults(nominalPower,65.3,7.7,0,0,5,1);
        var hv=H5056NormativeDefaults.HigherToLowerHeatingValueFactor(secondary?.Carrier??H5056EnergyCarrier.LogWood);
        var typed=secondary is null?null:H5056Section18BoilerDefaultCatalog.Resolve(secondary.Selector);
        if(secondary is not null && combined) throw new InvalidOperationException("REF7P secondary is heating-only.");
        var carrierFactor=secondary?.Carrier==H5056EnergyCarrier.NaturalGas ? .25 : .50;
        var result=new List<H5056BivalentBoilerMonthReceipt>();
        foreach(var m in months)
        {
            var available=combined?m.CalendarHours:ActiveHours(m);
            var runtime=H5056NormativeEquationKernel.Eq79Or107GeneratorRuntimeHours(m.BoilerUsefulHeatingHeat,nominalPower);
            if(runtime>available+1e-8) throw new InvalidOperationException("B11H: boiler runtime exceeds declared availability.");
            var hBasis=hypothesis==H5056BivalentBoilerOwnershipHypothesis.CombinedPlantServiceShare?m.RequiredHeatingHeat:m.BoilerUsefulHeatingHeat;
            var temperature = Math.Max(40, m.MeanHeatingCircuitTemperature);
            if (combined)
            {
                var shares = H5056NormativeEquationKernel.Eq9To12DemandShares(hBasis, m.RequiredDhwHeat);
                temperature = H5056NormativeEquationKernel.Eq114CombinedBoilerMeanTemperature(
                    m.MeanHeatingCircuitTemperature, dhwTemperature ?? throw new InvalidOperationException("Combined boiler requires DHW temperature."), shares.DhwShare);
            }
            var standby=Math.Max(0,available-runtime);
            var modulating=secondary?.Modulating==true&&available>0;
            var qbb=H5056NormativeEquationKernel.Eq82Or83StandbyLossFraction(typed?.StandbyLossFraction??eff.QbbPb,temperature,roomTemperature);
            var principal=H5056PhysicalThermalOperation.BoilerLoss(modulating,nominalPower,available,
                modulating?m.BoilerUsefulHeatingHeat/(nominalPower*available):0,runtime,standby,hv,
                typed?.EfficiencyAtFullLoad??eff.Eta100,modulating?typed!.EfficiencyAtThirtyPercent!.Value:0,qbb);
            var standbyLoss=principal.Standby;
            var operation=principal.Operating;
            var cycling=(combined?.6:1)*H5056NormativeEquationKernel.Eq92HeatingCyclingLoss(carrierFactor,secondary?.Modulating==true?.50:.70,cyclingFactor,ActiveHours(m)/24,annualActiveDays,annualHeat);
            var loss=standbyLoss+operation+cycling;
            var allocation=combined?H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(loss,hBasis,m.RequiredDhwHeat):null;
            var heatingLoss=allocation?.HeatingAllocatedLossKilowattHours??loss;
            var dhwLoss=allocation?.DhwAllocatedLossKilowattHours??0;
            if(Math.Abs(heatingLoss+dhwLoss-loss)>1e-8) throw new InvalidOperationException("B11H: unowned boiler loss.");
            var gaseous=secondary?.Carrier==H5056EnergyCarrier.NaturalGas;
            result.Add(new(m.Month,available,runtime,standby,temperature,standbyLoss,operation,cycling,heatingLoss,dhwLoss,gaseous?0:m.BoilerUsefulHeatingHeat+heatingLoss,dhwLoss,bridge,false){PhysicalGaseousHeating=gaseous?m.BoilerUsefulHeatingHeat+heatingLoss:0});
        }
        return result;
    }
}
