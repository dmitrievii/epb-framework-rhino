namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Validation-only pump ownership alternatives, not a normative topology inference.</summary>
public enum H5056B12GAuxiliaryPolicy { Inherited, LocalStorageOnly, CentralStorageOnly, CentralExchangerOnly, CentralExchangerAndCirculation, CentralCirculationRetainBothChargingPumps, CentralExchangerRetainStorage, CentralCirculationAndExchangerRetainStorage, LocalRetainBothChargingPumps, CentralStorageWholeAreaRating, CentralExchangerWholeAreaRating, CentralBothChargingWholeAreaRating }

internal static class H5056B12GSharedAuxiliary
{
    internal static (double Circulation,double Storage,double Exchanger) Evaluate(H5056B12GAuxiliaryPolicy policy,int units,double areaPerUnit,double nominalPerUnit,double usefulDhw,double usageDays,double calendarDays,bool circulation)
    {
        if (units<=0 || !double.IsFinite(areaPerUnit) || areaPerUnit<=0 || !double.IsFinite(nominalPerUnit) || nominalPerUnit<=0 || !Enum.IsDefined(policy) || policy==H5056B12GAuxiliaryPolicy.Inherited)
            throw new ArgumentException("B12G: invalid ownership or area/rating");
        var area=areaPerUnit*units;
        // One central device uses the sum of the same installed per-unit thermal ratings.
        // It is a counterfactual, not a separately established design load.
        // Eq43 power scales with BF^0.7. Recompute once for the whole area in these
        // counterfactual central-device cases rather than summing 36 independent ratings.
        var wholeAreaRating=policy is H5056B12GAuxiliaryPolicy.CentralStorageWholeAreaRating or H5056B12GAuxiliaryPolicy.CentralExchangerWholeAreaRating or H5056B12GAuxiliaryPolicy.CentralBothChargingWholeAreaRating;
        var t=H5056NormativeEquationKernel.Eq228Or230DhwDailyChargingRuntime(usefulDhw,usageDays,nominalPerUnit*(wholeAreaRating?Math.Pow(units,0.7):units));
        if(t>24) throw new InvalidOperationException("B12G: charging duration exceeds day");
        var centralCirculation=policy is H5056B12GAuxiliaryPolicy.CentralExchangerAndCirculation or H5056B12GAuxiliaryPolicy.CentralCirculationRetainBothChargingPumps or H5056B12GAuxiliaryPolicy.CentralCirculationAndExchangerRetainStorage;
        var wv=circulation?(centralCirculation?H5056NormativeEquationKernel.Eq226DhwCirculationPumpAuxiliary(area,calendarDays):units*H5056NormativeEquationKernel.Eq226DhwCirculationPumpAuxiliary(areaPerUnit,calendarDays)):0;
        var ws=policy switch { H5056B12GAuxiliaryPolicy.LocalStorageOnly or H5056B12GAuxiliaryPolicy.LocalRetainBothChargingPumps or H5056B12GAuxiliaryPolicy.CentralCirculationRetainBothChargingPumps or H5056B12GAuxiliaryPolicy.CentralExchangerRetainStorage or H5056B12GAuxiliaryPolicy.CentralCirculationAndExchangerRetainStorage=>units*H5056NormativeEquationKernel.Eq227DhwStorageChargingPumpAuxiliary(areaPerUnit,t,usageDays), H5056B12GAuxiliaryPolicy.CentralStorageOnly or H5056B12GAuxiliaryPolicy.CentralStorageWholeAreaRating or H5056B12GAuxiliaryPolicy.CentralBothChargingWholeAreaRating=>H5056NormativeEquationKernel.Eq227DhwStorageChargingPumpAuxiliary(area,t,usageDays),_=>0};
        var wt=policy is H5056B12GAuxiliaryPolicy.CentralExchangerWholeAreaRating or H5056B12GAuxiliaryPolicy.CentralBothChargingWholeAreaRating or H5056B12GAuxiliaryPolicy.CentralExchangerOnly or H5056B12GAuxiliaryPolicy.CentralExchangerAndCirculation or H5056B12GAuxiliaryPolicy.CentralExchangerRetainStorage or H5056B12GAuxiliaryPolicy.CentralCirculationAndExchangerRetainStorage?H5056NormativeEquationKernel.Eq229DhwHeatExchangerPumpAuxiliary(area,t,usageDays):policy is H5056B12GAuxiliaryPolicy.CentralCirculationRetainBothChargingPumps or H5056B12GAuxiliaryPolicy.LocalRetainBothChargingPumps?units*H5056NormativeEquationKernel.Eq229DhwHeatExchangerPumpAuxiliary(areaPerUnit,t,usageDays):0;
        return(wv,ws,wt);
    }
}
