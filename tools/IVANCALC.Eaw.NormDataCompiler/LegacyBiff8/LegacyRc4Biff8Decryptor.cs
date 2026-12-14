using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace IVANCALC.Eaw.NormDataCompiler.LegacyBiff8;

internal static class LegacyRc4Biff8Decryptor
{
    private static readonly HashSet<ushort> UnencryptedRecordIds = new() { 0x0809,0x002F,0x0194,0x0195,0x00E1,0x0196,0x0138 };

    public static byte[] Decrypt(byte[] workbook, string password)
    {
        var filePass = EnumerateRecords(workbook).FirstOrDefault(x => x.Id == 0x002F);
        if (filePass.PayloadOffset == 0 && filePass.Length == 0) return workbook.ToArray();
        var payload=workbook.AsSpan(filePass.PayloadOffset,filePass.Length);
        if (payload.Length < 54 || BinaryPrimitives.ReadUInt16LittleEndian(payload) != 1 ||
            BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(2,2)) != 1 ||
            BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(4,2)) != 1)
            throw new NotSupportedException("Only the legacy BIFF8 RC4 1.1 FilePass variant is supported.");
        var salt=payload.Slice(6,16).ToArray();
        var encryptedVerifier=payload.Slice(22,16).ToArray();
        var encryptedVerifierHash=payload.Slice(38,16).ToArray();
        var baseHash=BaseHash(password,salt);
        var key0=BlockKey(baseHash,0);
        var verifyEncrypted=encryptedVerifier.Concat(encryptedVerifierHash).ToArray();
        var verifyPlain=XorWithRc4(verifyEncrypted,key0,0);
        var expected=MD5.HashData(verifyPlain.AsSpan(0,16));
        if (!expected.SequenceEqual(verifyPlain.AsSpan(16,16).ToArray())) throw new InvalidDataException("Legacy workbook password verification failed.");

        var output=workbook.ToArray();
        var blockStreams = new Dictionary<int, byte[]>();
        var afterFilePass=false;
        foreach (var record in EnumerateRecords(workbook))
        {
            if (afterFilePass && !UnencryptedRecordIds.Contains(record.Id))
            {
                var start = record.Id == 0x0085 ? 4 : 0; // BoundSheet lbPlyPos remains plaintext.
                for (var i=start;i<record.Length;i++)
                {
                    var absolute=record.PayloadOffset+i;
                    var block=absolute/1024;
                    var index=absolute%1024;
                    if (!blockStreams.TryGetValue(block, out var stream))
                    {
                        stream = Rc4Bytes(BlockKey(baseHash, block), 1024);
                        blockStreams.Add(block, stream);
                    }
                    output[absolute] ^= stream[index];
                }
            }
            if (record.Id == 0x002F) afterFilePass=true;
        }
        return output;
    }

    private static byte[] BaseHash(string password,byte[] salt)
    {
        var h0=MD5.HashData(Encoding.Unicode.GetBytes(password));
        var seed=new byte[16*21];
        for (var i=0;i<16;i++)
        {
            Buffer.BlockCopy(h0,0,seed,i*21,5);
            Buffer.BlockCopy(salt,0,seed,i*21+5,16);
        }
        return MD5.HashData(seed);
    }
    private static byte[] BlockKey(byte[] baseHash,int block)
    {
        var bytes=new byte[9];
        Buffer.BlockCopy(baseHash,0,bytes,0,5);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(5,4),block);
        return MD5.HashData(bytes);
    }
    private static byte[] XorWithRc4(byte[] input,byte[] key,int offset)
    {
        var stream=Rc4Bytes(key,offset+input.Length);
        return input.Select((b,i)=>(byte)(b^stream[offset+i])).ToArray();
    }
    private static byte[] Rc4Bytes(byte[] key,int count)
    {
        var s=Enumerable.Range(0,256).Select(x=>(byte)x).ToArray();
        var j=0;
        for (var i=0;i<256;i++) { j=(j+s[i]+key[i%key.Length])&255; (s[i],s[j])=(s[j],s[i]); }
        var ii=0; j=0; var result=new byte[count];
        for (var z=0;z<count;z++) { ii=(ii+1)&255; j=(j+s[ii])&255; (s[ii],s[j])=(s[j],s[ii]); result[z]=s[(s[ii]+s[j])&255]; }
        return result;
    }
    private static IEnumerable<Record> EnumerateRecords(byte[] bytes)
    {
        var offset=0;
        while (offset+4<=bytes.Length)
        {
            var id=BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset,2));
            var length=BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset+2,2));
            if (offset+4+length>bytes.Length) yield break;
            yield return new Record(id,offset+4,length);
            offset+=4+length;
        }
    }
    private readonly record struct Record(ushort Id,int PayloadOffset,int Length);
}
