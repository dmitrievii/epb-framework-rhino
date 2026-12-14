namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>Once-through injection: all pumped liquid evaporates, no drain/recirculation.
/// Pressure work thermalizes in the liquid/nozzle; motor loss is rejected outside the conditioned envelope.</summary>
public static class HighPressureHumidifierPump
{
    public sealed record Specification(double PressurePa,double Efficiency,double WaterDensityKgM3)
    {
        public void Validate()
        {
            if(!double.IsFinite(PressurePa)||PressurePa<=0||!double.IsFinite(Efficiency)||Efficiency<=0||Efficiency>1||!double.IsFinite(WaterDensityKgM3)||WaterDensityKgM3<=0)
                throw new InvalidOperationException("HF2B-HF4-HOLD: invalid atomization pump specification");
        }
        public double NozzleFeedCelsius(double feed)
        {
            Validate(); var result=feed+PressurePa/(WaterDensityKgM3*4186d);
            if(!double.IsFinite(feed)||feed<0||feed>100||!double.IsFinite(result)||result>100)throw new InvalidOperationException("HF2B-HF4-HOLD: invalid liquid nozzle enthalpy");
            return result;
        }
        public Receipt Execute(double feed,double waterKg)
        {
            var nozzle=NozzleFeedCelsius(feed);
            if(!double.IsFinite(waterKg)||waterKg<0)throw new InvalidOperationException("HF2B-HF4-HOLD: invalid injected water mass");
            var fluid=waterKg/WaterDensityKgM3*PressurePa/3600000d;var electric=fluid/Efficiency;
            if(!double.IsFinite(electric))throw new InvalidOperationException("HF2B-HF4-HOLD: invalid pump electricity");
            return new(waterKg,feed,nozzle,electric,fluid,electric-fluid);
        }
    }
    public sealed record Receipt(double WaterKg,double FeedCelsius,double NozzleCelsius,double ElectricKwh,double FluidKwh,double ExternalMotorLossKwh);
}
