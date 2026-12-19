namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>One storage loss operating point and its thermal recipient partition.
/// A caller supplies the physical service calendar and resolved product data.
/// Conditioned losses are eligible for recovery, not automatically recovered heat.</summary>
public static class H5056PhysicalStorageOperation
{
    public enum Service { Heating, DomesticHotWater }
    public readonly record struct Loss(double Total,double Conditioned,double Unconditioned);
    public static Loss Calculate(Service service,double dailyTestLoss,double connectionLoss,
        double storageTemperature,double ambientTemperature,double activeDays,bool conditioned)
    {
        var loss=service switch
        {
            Service.Heating=>H5056NormativeEquationKernel.Eq71MonthlyHeatingStorageLoss(dailyTestLoss,connectionLoss,
                H5056NormativeEquationKernel.Eq72HeatingStorageTemperatureDifference(storageTemperature,ambientTemperature),activeDays),
            Service.DomesticHotWater=>H5056NormativeEquationKernel.Eq35MonthlyDhwStorageLoss(dailyTestLoss,connectionLoss,
                H5056NormativeEquationKernel.Eq36DhwStorageTemperatureDifference(storageTemperature,ambientTemperature),activeDays),
            _=>throw new ArgumentOutOfRangeException(nameof(service))
        };
        return new(loss,conditioned?loss:0,conditioned?0:loss);
    }
}
