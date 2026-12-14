using System.Reflection;
using IVANCALC.Epb.Core;

var root=Path.Combine(Path.GetTempPath(),"epb-evidence-probe-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
int pass=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine($"PASS {++pass}: {label}");}
void Reject<T>(Action a,string label) where T:Exception {try{a();}catch(T){Check(true,label);return;}throw new Exception("Expected rejection: "+label);}
try
{
    using var archive=new AcceptedEvidenceArchive(root);
    var path=archive.DirectoryPath;
    Reject<InvalidOperationException>(()=>new AcceptedReceiptBuffer<Row>(archive),"unstarted archive rejects writes");
    archive.Begin();
    Reject<InvalidOperationException>(archive.Begin,"archive single-use");
    var b=new AcceptedReceiptBuffer<Row>(archive);
    for(int i=0;i<128;i++)b.Add(new(i,[i,-0d,double.Epsilon,Math.PI,1e100]));
    b[37]=new(37,[9d,-0d,double.Epsilon,Math.PI,1e100]);
    var v=b.AsReadOnly();
    Check(v.Count==128&&v[127].Id==127&&v[0].Id==0&&v[37].Values[0]==9d&&v[36].Values[0]==36d,"nonsequential access and revision");
    Check(BitConverter.DoubleToInt64Bits(v[37].Values[1])==long.MinValue&&BitConverter.DoubleToInt64Bits(v[37].Values[2])==1&&v[37].Values[3]==Math.PI,"finite IEEE-754 edge values");
    var detached=v[37];detached.Values[0]=999;
    Check(v[37].Values[0]==9d,"detached read cannot mutate accepted record");
    Check(v.Select(x=>x.Id).SequenceEqual(Enumerable.Range(0,128)),"chronological enumeration");
    Reject<ArgumentOutOfRangeException>(()=>_=v[128],"out-of-range index");
    archive.Seal();
    Check(archive.IsSealed&&archive.BytesOnDisk>0,"sealed archive");
    Reject<InvalidOperationException>(()=>b.Add(new(129,[])),"sealed append rejected");
    Reject<InvalidOperationException>(()=>b[0]=new(0,[]),"sealed revision rejected");
    // Fault injection uses the private owned file handle, never a production API.
    var file=(FileStream)typeof(AcceptedReceiptBuffer<Row>).GetField("file",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(b)!;
    file.Position=32;int c=file.ReadByte();file.Position=32;file.WriteByte((byte)(c^1));file.Flush();
    Reject<InvalidDataException>(()=>_=v[0],"modified payload rejected by SHA-256");
    Check(v[127].Id==127,"unaffected indexed record remains readable");
    archive.Dispose();
    Check(!Directory.Exists(path),"dispose deletes archive");
    Reject<ObjectDisposedException>(()=>_=v[0],"disposed result invalidated");
    using var other=new AcceptedEvidenceArchive(root);other.Begin();
    var invalid=new AcceptedReceiptBuffer<Lossy>(other);
    Reject<InvalidDataException>(()=>invalid.Add(new Lossy(7)),"non-roundtrippable DTO rejected");
    Check(invalid.Count==0,"failed append does not publish index");
    var estimate=new EvidenceResourceAdmission.Estimate(100,200,20);
    Check(EvidenceResourceAdmission.Select(estimate,130,300,10,20).Choice==EvidenceStorageChoice.CompactRam,"RAM preferred when all estimated bytes fit");
    Check(EvidenceResourceAdmission.Select(estimate,100,300,10,20).Choice==EvidenceStorageChoice.BinaryDisk,"disk selected when receipts exceed RAM");
    Check(EvidenceResourceAdmission.Select(estimate,100,210,10,20).Choice==EvidenceStorageChoice.Hold,"insufficient scratch budget holds");
    Check(EvidenceResourceAdmission.Select(estimate,25,300,10,20).Choice==EvidenceStorageChoice.Hold,"working memory shortage holds even with disk");
    var budget=EvidenceResourceAdmission.Observe(root);
    Check(budget.RamBytes>=0&&budget.DiskBytes>0,"hardware budget observation");
    using var quota=new AcceptedEvidenceArchive(root,true,64);quota.Begin();var capped=new AcceptedReceiptBuffer<double>(quota,0,new DoubleCodec());
    capped.Add(-0d);long size=quota.BytesOnDisk;
    Check(BitConverter.DoubleToInt64Bits(capped[0])==long.MinValue,"typed binary signed zero");
    Reject<IOException>(()=>capped.Add(2d),"quota rejection before publishing index");
    Check(capped.Count==1&&quota.BytesOnDisk==size,"quota failure leaves existing index intact");
    using var reserve=new AcceptedEvidenceArchive(root,true,null,long.MaxValue);reserve.Begin();var reserved=new AcceptedReceiptBuffer<double>(reserve,0,new DoubleCodec());
    Reject<IOException>(()=>reserved.Add(1d),"disk free-space reserve rejects append");
    Check(reserved.Count==0&&reserve.BytesOnDisk==0,"free-space rejection leaves no record");
    Console.WriteLine($"E4E2C ARCHIVE CONTRACT {pass}/{pass} PASS");
}
finally{Directory.Delete(root,true);}
sealed record Row(int Id,double[] Values);
sealed class Lossy {public int Value{get;} public Lossy(){} public Lossy(int value){Value=value;}}

sealed class DoubleCodec : IAcceptedBinaryCodec<double>{public void Write(BinaryWriter w,double v)=>w.Write(v);public double Read(BinaryReader r)=>r.ReadDouble();}
