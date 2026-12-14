using System.Buffers.Binary;
using System.Text;

namespace IVANCALC.Eaw.NormDataCompiler.LegacyBiff8;

internal sealed record LocationSourceRow(int Number,string Name,string FederalState,int ElevationMinimum,int ElevationMaximum,double Value,string ClimateRegion);

/// <summary>
/// Purpose-limited BIFF8 reader for the public OIB NAT and NAT-T13 workbooks.
/// Reads the nine federal-state data worksheets directly and deliberately ignores the
/// selection-dependent XXX worksheet. Supports NUMBER, RK, MULRK and LABELSST cells.
/// </summary>
internal static class Biff8LocationWorkbookReader
{
    public static IReadOnlyList<LocationSourceRow> ReadFederalStateSheet(string path,string worksheetName,string password)
    {
        var workbook=LegacyRc4Biff8Decryptor.Decrypt(OleCompoundDocument.ReadStream(path,"Workbook"),password);
        var records=ReadRecords(workbook);
        var sharedStrings=ReadSharedStrings(records);
        var bounds=records.Where(x=>x.Id==0x0085).Select(x=>ReadBoundSheet(workbook,x)).ToArray();
        var targetIndex=Array.FindIndex(bounds,x=>string.Equals(x.Name,worksheetName,StringComparison.Ordinal));
        if (targetIndex<0) throw new KeyNotFoundException($"Worksheet '{worksheetName}' was not found.");
        var start=checked((int)bounds[targetIndex].Offset);
        var end=targetIndex+1<bounds.Length?checked((int)bounds[targetIndex+1].Offset):workbook.Length;
        var cells=new Dictionary<(int Row,int Col),object?>();
        foreach (var record in ReadRecords(workbook,start,end))
        {
            var p=workbook.AsSpan(record.PayloadOffset,record.Length);
            switch(record.Id)
            {
                case 0x0203 when p.Length>=14: // NUMBER
                    cells[(U16(p,0),U16(p,2))]=BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(p.Slice(6,8))); break;
                case 0x027E when p.Length>=10: // RK
                    cells[(U16(p,0),U16(p,2))]=DecodeRk(BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(6,4))); break;
                case 0x00BD when p.Length>=12: // MULRK
                    ReadMulRk(p,cells); break;
                case 0x00FD when p.Length>=10: // LABELSST
                    var index=checked((int)BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(6,4)));
                    cells[(U16(p,0),U16(p,2))]=sharedStrings[index]; break;
            }
            if (record.Id==0x000A) break;
        }
        if (cells.Count==0) throw new InvalidDataException($"Worksheet '{worksheetName}' contains no readable cells.");
        var maxRow=cells.Keys.Max(x=>x.Row);
        var rows=new List<LocationSourceRow>();
        for (var row=1;row<=maxRow;row++)
        {
            if (!cells.TryGetValue((row,0),out var numberValue)) continue;
            string StringCell(int col) => Convert.ToString(cells[(row,col)],System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            rows.Add(new LocationSourceRow(
                Convert.ToInt32(numberValue,System.Globalization.CultureInfo.InvariantCulture),
                StringCell(1),
                StringCell(2),
                Convert.ToInt32(cells[(row,3)],System.Globalization.CultureInfo.InvariantCulture),
                Convert.ToInt32(cells[(row,4)],System.Globalization.CultureInfo.InvariantCulture),
                Convert.ToDouble(cells[(row,5)],System.Globalization.CultureInfo.InvariantCulture),
                StringCell(6)));
        }
        if (rows.Any(x=>!string.Equals(x.FederalState,worksheetName,StringComparison.Ordinal)))
            throw new InvalidDataException($"Worksheet '{worksheetName}' contains a mismatching federal-state code.");
        return rows;
    }

    private static void ReadMulRk(ReadOnlySpan<byte> p,Dictionary<(int Row,int Col),object?> cells)
    {
        var row=U16(p,0); var firstColumn=U16(p,2); var lastColumn=U16(p,p.Length-2);
        var count=lastColumn-firstColumn+1;
        if (6+6*count!=p.Length) throw new InvalidDataException("Unexpected BIFF8 MULRK record length.");
        var offset=4;
        for (var i=0;i<count;i++)
        {
            // ixfe occupies two bytes and is intentionally ignored by this value-only reader.
            var rk=BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(offset+2,4));
            cells[(row,firstColumn+i)]=DecodeRk(rk);
            offset+=6;
        }
    }

    private static IReadOnlyList<string> ReadSharedStrings(IReadOnlyList<Record> records)
    {
        var index=records.ToList().FindIndex(x=>x.Id==0x00FC);
        if (index<0) return Array.Empty<string>();
        var segments=new List<byte[]> { records[index].Payload };
        for (var i=index+1;i<records.Count && records[i].Id==0x003C;i++) segments.Add(records[i].Payload);
        var reader=new SegmentedReader(segments);
        _=reader.ReadUInt32(); var unique=reader.ReadUInt32();
        var result=new List<string>(checked((int)unique));
        for (var i=0;i<unique;i++)
        {
            var characters=reader.ReadUInt16(); var flags=reader.ReadByte();
            var high=(flags&1)!=0; var extended=(flags&4)!=0; var rich=(flags&8)!=0;
            var runs=rich?reader.ReadUInt16():0; var extBytes=extended?reader.ReadUInt32():0;
            result.Add(reader.ReadCharacters(characters,high));
            if (runs>0) reader.Skip(checked(runs*4));
            if (extBytes>0) reader.Skip(checked((int)extBytes));
        }
        return result;
    }

    private static BoundSheet ReadBoundSheet(byte[] workbook,Record record)
    {
        var p=workbook.AsSpan(record.PayloadOffset,record.Length);
        var offset=BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(0,4));
        var count=p[6]; var high=(p[7]&1)!=0;
        var name=(high?Encoding.Unicode:Encoding.Latin1).GetString(p.Slice(8,count*(high?2:1)));
        return new BoundSheet(offset,name);
    }
    private static IReadOnlyList<Record> ReadRecords(byte[] bytes,int start=0,int? end=null)
    {
        var result=new List<Record>(); var offset=start; var limit=end??bytes.Length;
        while(offset+4<=limit)
        {
            var id=BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset,2));
            var length=BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset+2,2));
            if(offset+4+length>limit) break;
            result.Add(new Record(id,offset+4,length,bytes.AsSpan(offset+4,length).ToArray())); offset+=4+length;
        }
        return result;
    }
    private static double DecodeRk(uint value)
    {
        var divide=(value&1)!=0; var integer=(value&2)!=0; double result;
        if(integer) result=((int)(value&0xFFFFFFFC))>>2;
        else result=BitConverter.Int64BitsToDouble((long)(value&0xFFFFFFFC)<<32);
        return divide?result/100.0:result;
    }
    private static ushort U16(ReadOnlySpan<byte> p,int o)=>BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(o,2));
    private readonly record struct Record(ushort Id,int PayloadOffset,int Length,byte[] Payload);
    private readonly record struct BoundSheet(uint Offset,string Name);

    private sealed class SegmentedReader
    {
        private readonly IReadOnlyList<byte[]> _segments; private int _segment; private int _position;
        public SegmentedReader(IReadOnlyList<byte[]> segments)=>_segments=segments;
        public byte ReadByte()=>ReadRaw(1)[0];
        public ushort ReadUInt16()=>BinaryPrimitives.ReadUInt16LittleEndian(ReadRaw(2));
        public uint ReadUInt32()=>BinaryPrimitives.ReadUInt32LittleEndian(ReadRaw(4));
        public void Skip(int count)=>_ = ReadRaw(count);
        public string ReadCharacters(int count,bool high)
        {
            var result=new StringBuilder(); var remaining=count; var currentHigh=high;
            while(remaining>0)
            {
                EnsureSegment(); var available=_segments[_segment].Length-_position; var bytesPerCharacter=currentHigh?2:1;
                var characters=Math.Min(remaining,available/bytesPerCharacter);
                if(characters>0)
                {
                    var raw=_segments[_segment].AsSpan(_position,characters*bytesPerCharacter);
                    result.Append((currentHigh?Encoding.Unicode:Encoding.Latin1).GetString(raw));
                    _position+=characters*bytesPerCharacter; remaining-=characters;
                }
                if(remaining>0) { Advance(); currentHigh=(ReadByte()&1)!=0; }
            }
            return result.ToString();
        }
        private ReadOnlySpan<byte> ReadRaw(int count)
        {
            var result=new byte[count]; var written=0;
            while(written<count)
            {
                EnsureSegment(); var available=_segments[_segment].Length-_position;
                if(available==0) { Advance(); continue; }
                var take=Math.Min(count-written,available);
                _segments[_segment].AsSpan(_position,take).CopyTo(result.AsSpan(written,take));
                _position+=take; written+=take;
            }
            return result;
        }
        private void EnsureSegment(){ if(_segment>=_segments.Count) throw new EndOfStreamException(); }
        private void Advance(){ _segment++; _position=0; EnsureSegment(); }
    }
}
