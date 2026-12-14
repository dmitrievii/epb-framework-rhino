using System.Collections;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IVANCALC.Epb.Core;

/// <summary>Experimental, run-local, ephemeral accepted evidence. Caller owns this lease;
/// no durable restart guarantee. All result views become invalid on disposal.</summary>
public sealed class AcceptedEvidenceArchive : IDisposable
{
    private readonly List<IDisposable> files=new();
    // Native results are not caller-disposable: every read-only receipt view holds the
    // archive, and only the unreachable archive's cleanup token is finalizable.
    // This is a best-effort fallback for successful ephemeral GH results, not a
    // deterministic lifetime or crash-recovery guarantee. Explicit callers retain Dispose.
    private sealed class AbandonedLease(string path,List<IDisposable> files)
    {
        ~AbandonedLease()
        {
            foreach(var f in files)try{f.Dispose();}catch{ /* best effort on finalizer thread */ }
            try{if(Directory.Exists(path))Directory.Delete(path,true);}
            catch(Exception e){try{System.Diagnostics.Trace.TraceWarning("E5C: ephemeral archive cleanup failed: "+e.Message);}catch{}}
        }
        internal void Suppress()=>GC.SuppressFinalize(this);
    }
    private readonly AbandonedLease? abandonedLease;
    private bool started,sealedArchive,disposed;
    private readonly long? quota;
    private readonly long freeReserve;
    private readonly DriveInfo? volume;
    private long written;
    public bool BinaryReceipts {get;}
    public string DirectoryPath {get;}
    public bool IsSealed=>sealedArchive&&!disposed;
    public AcceptedEvidenceArchive(string existingRoot):this(existingRoot,false,null,0){}
    public AcceptedEvidenceArchive(string existingRoot,bool binaryReceipts,long? maximumBytes=null,long freeReserveBytes=0)
        :this(existingRoot,binaryReceipts,maximumBytes,freeReserveBytes,false){}
    public AcceptedEvidenceArchive(string existingRoot,bool binaryReceipts,long? maximumBytes,long freeReserveBytes,bool automaticCleanup)
    {
        if(maximumBytes is <=0||freeReserveBytes<0)throw new ArgumentOutOfRangeException(nameof(maximumBytes));
        BinaryReceipts=binaryReceipts;quota=maximumBytes;freeReserve=freeReserveBytes;
        ArgumentException.ThrowIfNullOrWhiteSpace(existingRoot);
        var root=Path.GetFullPath(existingRoot);
        if(!Directory.Exists(root))throw new DirectoryNotFoundException(root);
        if(freeReserve>0)volume=EvidenceResourceAdmission.ResolveVolume(root);
        DirectoryPath=Path.Combine(root,"epb-evidence-"+Guid.NewGuid().ToString("N"));
        if(OperatingSystem.IsWindows())Directory.CreateDirectory(DirectoryPath);
        else Directory.CreateDirectory(DirectoryPath,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
        if(automaticCleanup)abandonedLease=new AbandonedLease(DirectoryPath,files);
    }
    public void EnsureUnused()
    {CheckAlive();if(started)throw new InvalidOperationException("E4E2B: archive is single-use");}
    public void Begin()
    {EnsureUnused();started=true;}
    internal void CheckAlive(){ObjectDisposedException.ThrowIf(disposed,this);}
    internal void CheckWritable(){CheckAlive();if(!started||sealedArchive)throw new InvalidOperationException("E4E2B: archive not writable");}
    internal FileStream CreateTable()
    {
        CheckWritable();var file=new FileStream(Path.Combine(DirectoryPath,$"{files.Count:D3}.receipts"),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,64*1024,FileOptions.RandomAccess);
        files.Add(file);return file;
    }
    public long BytesOnDisk {get {CheckAlive();return files.Cast<FileStream>().Sum(f=>f.Length);}}
    internal void ReserveWrite(long bytes)
    {
        CheckWritable();
        if(quota.HasValue&&bytes>quota.Value-written)throw new IOException("E4E2C: evidence quota exceeded");
        if(volume is not null&&volume.AvailableFreeSpace-freeReserve<bytes)throw new IOException("E4E2C: scratch free-space reserve exceeded");
        written=checked(written+bytes);
    }
    public void Seal()
    {CheckWritable();foreach(var f in files.Cast<FileStream>())f.Flush();sealedArchive=true;}
    public void Dispose()
    {
        if(disposed)return;disposed=true;
        List<Exception> errors=[];
        foreach(var f in files)try{f.Dispose();}catch(Exception e){errors.Add(e);}
        try{Directory.Delete(DirectoryPath,true);}catch(Exception e){errors.Add(e);}
        if(errors.Count>0)throw new AggregateException("E4E2B: evidence archive cleanup failed",errors);
        abandonedLease?.Suppress();
    }
}

/// <summary>Append/index/revise accepted records. Disk mode retains only an offset/length
/// index without a retained record cache; the physical payload is independently checksummed.
/// In-memory mode retains the historical objects. Read-only views expose no writer.</summary>
public sealed class AcceptedReceiptBuffer<T> : IReadOnlyList<T>
{
    private static readonly JsonSerializerOptions Json=new(){NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};
    private const int MaximumRecordBytes=64*1024*1024;
    private readonly List<T>? memory;
    private readonly AcceptedEvidenceArchive? archive;
    private readonly FileStream? file;
    private readonly IAcceptedBinaryCodec<T>? codec;
    private readonly List<(long Offset,int Length)> index=[];
    private readonly object sync=new();
    // No cached row: random access always checks payload integrity and returns a detached value.
    private readonly IReadOnlyList<T> view;
    public AcceptedReceiptBuffer(AcceptedEvidenceArchive? archive=null,int capacity=0):this(archive,capacity,null){}
    public AcceptedReceiptBuffer(AcceptedEvidenceArchive? archive,int capacity,IAcceptedBinaryCodec<T>? binaryCodec)
    {this.archive=archive;if(archive is null)memory=new(capacity);else {file=archive.CreateTable();codec=archive.BinaryReceipts?binaryCodec:null;}view=new View(this);}
    public int Count {get {archive?.CheckAlive();return memory?.Count??index.Count;}}
    public T this[int i]
    {
        get
        {
            archive?.CheckAlive();if(memory is not null)return memory[i];
            try{lock(sync){var entry=index[i];var bytes=new byte[entry.Length];Span<byte> expected=stackalloc byte[32];file!.Position=entry.Offset;file.ReadExactly(expected);file.ReadExactly(bytes);
                Span<byte> actual=stackalloc byte[32];SHA256.HashData(bytes,actual);
                if(!CryptographicOperations.FixedTimeEquals(expected,actual))throw new InvalidDataException("E4E2B: accepted evidence checksum mismatch");
                return Decode(bytes);}}
            finally{GC.KeepAlive(archive);}
        }
        set
        {
            if(memory is not null){memory[i]=value;return;}
            archive!.CheckWritable();lock(sync){_ = index[i];index[i]=Write(value);}
        }
    }
    public void Add(T value)
    {if(memory is not null){memory.Add(value);return;}archive!.CheckWritable();lock(sync)index.Add(Write(value));}
    public void AddRange(IEnumerable<T> values){foreach(var v in values)Add(v);}
    public IReadOnlyList<T> AsReadOnly()=>memory is not null?memory.AsReadOnly():view;
    public IEnumerator<T> GetEnumerator()=>view.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    private byte[] Encode(T value)
    {
        if(codec is null)return JsonSerializer.SerializeToUtf8Bytes(value,Json);
        using var stream=new MemoryStream();using var writer=new BinaryWriter(stream,new System.Text.UTF8Encoding(false,true),true);
        writer.Write((byte)1);codec.Write(writer,value);writer.Flush();return stream.ToArray();
    }
    private T Decode(byte[] bytes)
    {
        if(codec is null)return JsonSerializer.Deserialize<T>(bytes,Json)??throw new InvalidDataException("E4E2B: null accepted evidence");
        using var stream=new MemoryStream(bytes,false);using var reader=new BinaryReader(stream,new System.Text.UTF8Encoding(false,true));
        if(reader.ReadByte()!=1)throw new InvalidDataException("E4E2C: binary receipt version");
        var value=codec.Read(reader);if(stream.Position!=stream.Length)throw new InvalidDataException("E4E2C: trailing receipt data");return value;
    }
    private (long,int) Write(T value)
    {
        var bytes=Encode(value);
        if(bytes.Length>MaximumRecordBytes)throw new InvalidDataException("E4E2B: accepted evidence record exceeds 64 MiB");
        // Refuse lossy/unsupported DTOs before exposing any accepted evidence.
        var reconstructed=Decode(bytes);
        if(!bytes.AsSpan().SequenceEqual(Encode(reconstructed)))throw new InvalidDataException("E4E2B: non-lossless accepted evidence round trip: "+typeof(T).FullName);
        archive!.ReserveWrite(checked(bytes.Length+32L));
        try{var offset=file!.Length;file.Position=offset;Span<byte> digest=stackalloc byte[32];SHA256.HashData(bytes,digest);file.Write(digest);file.Write(bytes);return(offset,bytes.Length);}finally{GC.KeepAlive(archive);}
    }
    private sealed class View(AcceptedReceiptBuffer<T> owner):IReadOnlyList<T>
    {
        public int Count=>owner.Count;
        public T this[int i]=>owner[i];
        public IEnumerator<T> GetEnumerator(){for(int i=0;i<Count;i++)yield return this[i];}
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }
}
