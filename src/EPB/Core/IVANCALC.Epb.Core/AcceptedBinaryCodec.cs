using System.Text.Json;
using System.Text.Json.Serialization;
namespace IVANCALC.Epb.Core;

/// <summary>Explicit versioned codec for a closed receipt DTO. No reflection or CLR object serialization.</summary>
public interface IAcceptedBinaryCodec<T>
{
    void Write(BinaryWriter writer,T value);
    T Read(BinaryReader reader);
}
public static class AcceptedBinaryFields
{
    private static readonly JsonSerializerOptions Json=new(){NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};
    public static int Count(BinaryReader r)
    {
        int n=r.ReadInt32();if(n<0||n>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException("E4E2C: invalid collection length");return n;
    }
    public static void Map(BinaryWriter w,IReadOnlyDictionary<string,double> m){w.Write(m.Count);foreach(var x in m){w.Write(x.Key);w.Write(x.Value);}}
    public static IReadOnlyDictionary<string,double> Map(BinaryReader r){var m=new Dictionary<string,double>(StringComparer.Ordinal);int n=Count(r);for(int i=0;i<n;i++)m.Add(r.ReadString(),r.ReadDouble());return m;}
    public static void OptionalMap(BinaryWriter w,IReadOnlyDictionary<string,double>? m){w.Write(m is not null);if(m is not null)Map(w,m);}
    public static IReadOnlyDictionary<string,double>? OptionalMap(BinaryReader r)=>r.ReadBoolean()?Map(r):null;
    public static void OptionalString(BinaryWriter w,string? s){w.Write(s is not null);if(s is not null)w.Write(s);}
    public static string? OptionalString(BinaryReader r)=>r.ReadBoolean()?r.ReadString():null;
    // Complex, evolving DTOs retain the validated JSON contract inside the binary frame.
    public static void JsonField<T>(BinaryWriter w,T x){var bytes=JsonSerializer.SerializeToUtf8Bytes(x,Json);w.Write(bytes.Length);w.Write(bytes);}
    public static T? JsonField<T>(BinaryReader r){int n=Count(r);var bytes=r.ReadBytes(n);if(bytes.Length!=n)throw new EndOfStreamException();return JsonSerializer.Deserialize<T>(bytes,Json);}
}
public enum EvidenceStorageChoice { CompactRam, BinaryDisk, Hold }
public static class EvidenceResourceAdmission
{
    public sealed record Estimate(long RamBytes,long DiskBytes,long WorkingBytes);
    public sealed record Decision(EvidenceStorageChoice Choice,string Reason);
    public sealed record Budget(long RamBytes,long DiskBytes);
    // Advisory GC/OS snapshots, not a reservation and not a measured maximum resident set.
    public static Budget Observe(string existingRoot)
    {
        var path=Path.GetFullPath(existingRoot);if(!Directory.Exists(path))throw new DirectoryNotFoundException(path);
        var gc=GC.GetGCMemoryInfo();using var process=System.Diagnostics.Process.GetCurrentProcess();
        long ram=Math.Max(0,gc.TotalAvailableMemoryBytes-process.WorkingSet64);
        if(gc.HighMemoryLoadThresholdBytes>0&&gc.MemoryLoadBytes>0)ram=Math.Min(ram,Math.Max(0,gc.HighMemoryLoadThresholdBytes-gc.MemoryLoadBytes));
        return new(ram,AvailableDisk(path));
    }
    internal static long AvailableDisk(string path)=>ResolveVolume(path).AvailableFreeSpace;
    internal static DriveInfo ResolveVolume(string path)
    {
        // Resolve the longest mounted root containing the scratch path.
        var comparison=OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
        string full=Path.GetFullPath(path);var drive=DriveInfo.GetDrives().Where(d=>full.Equals(Path.TrimEndingDirectorySeparator(d.RootDirectory.FullName),comparison)||full.StartsWith(Path.EndsInDirectorySeparator(d.RootDirectory.FullName)?d.RootDirectory.FullName:d.RootDirectory.FullName+Path.DirectorySeparatorChar,comparison)).OrderByDescending(d=>d.RootDirectory.FullName.Length).FirstOrDefault();
        return drive??throw new IOException("E4E2C: cannot resolve scratch volume");
    }
    // Caller-supplied estimates, not a guarantee of future free resources. No allocation or hidden mode switch.
    public static Decision Select(Estimate estimate,long availableRamBytes,long availableDiskBytes,long ramReserveBytes,long diskReserveBytes)
    {
        if(estimate.RamBytes<0||estimate.DiskBytes<=0||estimate.WorkingBytes<0||availableRamBytes<0||availableDiskBytes<0||ramReserveBytes<0||diskReserveBytes<0)throw new ArgumentOutOfRangeException(nameof(estimate));
        long ram=Math.Max(0,availableRamBytes-ramReserveBytes),disk=Math.Max(0,availableDiskBytes-diskReserveBytes);
        if(estimate.WorkingBytes>ram)return new(EvidenceStorageChoice.Hold,"Working memory exceeds available budget");
        if(estimate.RamBytes<=ram-estimate.WorkingBytes)return new(EvidenceStorageChoice.CompactRam,"Compact receipts fit estimated memory budget");
        if(estimate.DiskBytes<=disk)return new(EvidenceStorageChoice.BinaryDisk,"Receipt memory exceeds RAM budget; estimated disk fits");
        return new(EvidenceStorageChoice.Hold,"Insufficient estimated evidence storage");
    }
}
