namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public enum H5056DistrictDhwPumpTopology { None, StorageOnly, ExchangerOnly, SeparatePumps }

/// <summary>Eq.80 explicitly uses the space-heating exchanger rating PH,WT, not the
/// §8.5.7 combined loss-calculation rating PTW,WT. The declared value is a separate
/// candidate until reference sizing is established. This operator does not size equipment.</summary>
public static class H5056DistrictReferenceHydraulics
{
    public static H5056HydronicOperatingTimeReceipt Evaluate(double requiredHeatingKwh,double heatingExchangerRatingKw,double pumpPowerKw,double calendarHours)
    {
        if(!double.IsFinite(requiredHeatingKwh)||requiredHeatingKwh<0||!double.IsFinite(heatingExchangerRatingKw)||heatingExchangerRatingKw<=0||!double.IsFinite(pumpPowerKw)||pumpPowerKw<0)
            throw new ArgumentOutOfRangeException(nameof(heatingExchangerRatingKw),"REF6F requires finite nonnegative load and pump power and positive independent PH,WT.");
        return H5056HydronicOperatingTime.RatedHeating(requiredHeatingKwh,heatingExchangerRatingKw,pumpPowerKw,calendarHours,H5056HydronicRuntimeBasis.ExchangerEq80IndependentRatingConditional);
    }
    public static (bool Storage,bool Exchanger) ResolveChargingTopology(H5056DistrictDhwPumpTopology topology) => topology switch
    {
        H5056DistrictDhwPumpTopology.StorageOnly => (true,false),
        H5056DistrictDhwPumpTopology.ExchangerOnly => (false,true),
        H5056DistrictDhwPumpTopology.SeparatePumps => (true,true),
        _ => throw new ArgumentOutOfRangeException(nameof(topology))
    };
}
