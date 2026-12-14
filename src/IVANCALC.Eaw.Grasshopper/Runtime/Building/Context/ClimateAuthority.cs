using System.Globalization;
using System.Security.Cryptography;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Explicit independently sourced common-year temperature chronology, aggregated to the existing
/// lower-edge comparison contract. No synthetic weather, interpolation, clipping, or statutory admission.</summary>
public static class ClimateAuthority
{
    public enum Format { HistoricalClassCounts, HourlyStandardTime }
    public static H5056ComparisonClimateClasses Read(string path,string source,ClimateBasis basis,Format format)
    {
        if(!Enum.IsDefined(format)||!Enum.IsDefined(basis)||string.IsNullOrWhiteSpace(source)||string.IsNullOrWhiteSpace(path))throw new ArgumentException("Independent climate source, file, format and basis required.");
        if(format==Format.HistoricalClassCounts)return LocalPlantDraft.ReadClasses(path,source,basis);
        var bytes=File.ReadAllBytes(path);
        using var reader=new StreamReader(new MemoryStream(bytes));
        if(reader.ReadLine()!="month;day;hour;temperature_C")throw new ArgumentException("Hourly CSV header must be month;day;hour;temperature_C (standard time, hours 0–23).");
        var rows=Enumerable.Range(1,12).Select(_=>new double[66]).ToArray();
        for(int month=1;month<=12;month++)for(int day=1;day<=DateTime.DaysInMonth(2025,month);day++)for(int hour=0;hour<24;hour++){
            var line=reader.ReadLine();var p=line?.Split(';');
            if(p is not {Length:4}||!int.TryParse(p[0],NumberStyles.None,CultureInfo.InvariantCulture,out var m)||m!=month||!int.TryParse(p[1],NumberStyles.None,CultureInfo.InvariantCulture,out var d)||d!=day||!int.TryParse(p[2],NumberStyles.None,CultureInfo.InvariantCulture,out var h)||h!=hour||!double.TryParse(p[3],NumberStyles.Float,CultureInfo.InvariantCulture,out var t)||!double.IsFinite(t)||t< -30||t>=36)throw new ArgumentException($"Missing, reordered, invalid or out-of-range {basis} hour: {month}/{day} {hour}:00. No clipping or missing-hour synthesis.");
            rows[month-1][(int)Math.Floor(t)+30]++;
        }
        if(reader.ReadLine()!=null)throw new ArgumentException("Common year must have exactly 8760 hourly records; extra or leap records not admitted.");
        var result=new H5056ComparisonClimateClasses(source+"; hourly lower-edge floor; SHA256="+Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),rows,basis);
        _=result.CopyHours();return result;
    }
    public static void RequireIndependent(H5056ComparisonClimateClasses rk,H5056ComparisonClimateClasses sk)
    {
        rk.RequireBasis(ClimateBasis.Reference);sk.RequireBasis(ClimateBasis.Site);_=rk.CopyHours();_=sk.CopyHours();
        if(rk.SourceId==sk.SourceId)throw new ArgumentException("Declare independent RK and SK sources, not a single reused authority.");
        const string marker="; hourly lower-edge floor; SHA256=";
        var ri=rk.SourceId.IndexOf(marker,StringComparison.Ordinal);var si=sk.SourceId.IndexOf(marker,StringComparison.Ordinal);
        if(ri>=0&&si>=0&&rk.SourceId[(ri+marker.Length)..]==sk.SourceId[(si+marker.Length)..])throw new ArgumentException("The same hourly source file cannot be used for both RK and SK.");
    }
}
