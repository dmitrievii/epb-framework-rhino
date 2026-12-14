using IVANCALC.Epb.Iso52016;
namespace IVANCALC.Eaw.BuildingIntegration;
// Exact already prepared natural ventilation boundary; no claim of EN7 measurements.
internal sealed class FrozenNaturalAirflow(EawIso52016HourlyMaterialization mat) : IIso52016IterativeMultizoneHourSource
{
    int next; Iso52016MultizoneHourPreview? pending;
    public Iso52016CoupledHourSettings CoupledSettings {get;}=new();
    public Iso52016MultizoneHourPreview Preview(int hour,IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        if(hour!=next||pending is not null)throw new InvalidOperationException("REF15B2-AIR-HOLD: invalid natural airflow preview sequence");
        return pending=new(hour,mat.InputsByZoneId.ToDictionary(p=>p.Key,p=>new Iso52016MultizoneZoneSource(
            p.Value.Boundary.VentilationHeatTransferCoefficientWattsPerKelvin[hour],p.Value.Boundary.SupplyAirTemperatureCelsius[hour],0,0,
            "MODEL:REF15B2:ORDINARY_FROZEN_NATURAL_AIRFLOW"),StringComparer.Ordinal));
    }
    public Iso52016MultizoneHourPreview PreviewCandidate(int hour,IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,IReadOnlyDictionary<string,double> provisionalAirCelsius,IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius,int iteration)
        => hour==next&&pending is not null?pending:throw new InvalidOperationException("REF15B2-AIR-HOLD: no pending natural airflow preview");
    public void CommitAcceptedHour(int hour,IReadOnlyDictionary<string,double> previousAirCelsius,Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    { if(hour!=next||pending is null)throw new InvalidOperationException("REF15B2-AIR-HOLD: invalid natural airflow commit");next++;pending=null; }
}
