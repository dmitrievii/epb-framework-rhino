using System.Buffers.Binary;

namespace IVANCALC.Eaw.NormDataCompiler.LegacyBiff8;

internal static class OleCompoundDocument
{
    private const uint FreeSector = 0xFFFFFFFF;
    private const uint EndOfChain = 0xFFFFFFFE;

    public static byte[] ReadStream(string path, string targetName)
    {
        var data = File.ReadAllBytes(path);
        if (data.Length < 512 || !data.AsSpan(0,8).SequenceEqual(new byte[] { 0xD0,0xCF,0x11,0xE0,0xA1,0xB1,0x1A,0xE1 }))
            throw new InvalidDataException("Input is not an OLE compound document.");
        var sectorSize = 1 << ReadUInt16(data,0x1E);
        var miniSectorSize = 1 << ReadUInt16(data,0x20);
        var fatSectorCount = checked((int)ReadUInt32(data,0x2C));
        var firstDirectorySector = ReadUInt32(data,0x30);
        var miniCutoff = ReadUInt32(data,0x38);
        var firstMiniFatSector = ReadUInt32(data,0x3C);
        var miniFatSectorCount = checked((int)ReadUInt32(data,0x40));
        var firstDifatSector = ReadUInt32(data,0x44);
        var difatSectorCount = checked((int)ReadUInt32(data,0x48));

        ReadOnlySpan<byte> Sector(uint id)
        {
            var offset = checked(512 + (int)id * sectorSize);
            if (offset < 0 || offset + sectorSize > data.Length) throw new InvalidDataException("OLE sector outside file.");
            return data.AsSpan(offset, sectorSize);
        }

        var difat = new List<uint>(109 + difatSectorCount * (sectorSize / 4 - 1));
        for (var i=0;i<109;i++) difat.Add(ReadUInt32(data,0x4C+i*4));
        var difatId = firstDifatSector;
        for (var i=0;i<difatSectorCount;i++)
        {
            var sector = Sector(difatId);
            for (var j=0;j<sectorSize/4-1;j++) difat.Add(BinaryPrimitives.ReadUInt32LittleEndian(sector.Slice(j*4,4)));
            difatId = BinaryPrimitives.ReadUInt32LittleEndian(sector.Slice(sectorSize-4,4));
        }
        var fatSectorIds = difat.Where(x => x != FreeSector && x != EndOfChain).Take(fatSectorCount).ToArray();
        var fat = new List<uint>(fatSectorIds.Length * sectorSize / 4);
        foreach (var id in fatSectorIds)
        {
            var sector = Sector(id);
            for (var i=0;i<sectorSize/4;i++) fat.Add(BinaryPrimitives.ReadUInt32LittleEndian(sector.Slice(i*4,4)));
        }

        List<uint> Chain(uint start, IReadOnlyList<uint> table)
        {
            var result = new List<uint>();
            var seen = new HashSet<uint>();
            var id = start;
            while (id != EndOfChain && id != FreeSector && id < table.Count && seen.Add(id))
            {
                result.Add(id);
                id = table[(int)id];
                if (result.Count > 1_000_000) throw new InvalidDataException("OLE sector chain is unreasonably long.");
            }
            return result;
        }

        byte[] ReadRegularChain(uint start, long size)
        {
            using var ms = new MemoryStream();
            foreach (var id in Chain(start,fat)) ms.Write(Sector(id));
            if (size > ms.Length) throw new InvalidDataException("OLE stream size exceeds chain length.");
            return ms.ToArray().AsSpan(0,checked((int)size)).ToArray();
        }

        var directoryBytes = ReadRegularChain(firstDirectorySector, Chain(firstDirectorySector,fat).Count * (long)sectorSize);
        var entries = new List<DirectoryEntry>();
        for (var offset=0;offset+128<=directoryBytes.Length;offset+=128)
        {
            var nameLength = ReadUInt16(directoryBytes,offset+64);
            var name = nameLength >= 2 ? System.Text.Encoding.Unicode.GetString(directoryBytes,offset,Math.Max(0,nameLength-2)) : string.Empty;
            entries.Add(new DirectoryEntry(name,directoryBytes[offset+66],ReadUInt32(directoryBytes,offset+116),ReadUInt64(directoryBytes,offset+120)));
        }
        var root = entries.Single(x => x.Type == 5);
        var rootBytes = ReadRegularChain(root.StartSector,checked((long)root.Size));
        var miniFat = new List<uint>();
        if (miniFatSectorCount > 0 && firstMiniFatSector != EndOfChain && firstMiniFatSector != FreeSector)
        {
            foreach (var id in Chain(firstMiniFatSector,fat))
            {
                var sector=Sector(id);
                for (var i=0;i<sectorSize/4;i++) miniFat.Add(BinaryPrimitives.ReadUInt32LittleEndian(sector.Slice(i*4,4)));
            }
        }
        var target = entries.SingleOrDefault(x => string.Equals(x.Name,targetName,StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"OLE stream '{targetName}' was not found.");
        if (target.Size < miniCutoff)
        {
            using var ms=new MemoryStream();
            foreach (var id in Chain(target.StartSector,miniFat))
            {
                var offset=checked((int)id*miniSectorSize);
                ms.Write(rootBytes,offset,miniSectorSize);
            }
            return ms.ToArray().AsSpan(0,checked((int)target.Size)).ToArray();
        }
        return ReadRegularChain(target.StartSector,checked((long)target.Size));
    }

    private sealed record DirectoryEntry(string Name, byte Type, uint StartSector, ulong Size);
    private static ushort ReadUInt16(byte[] data,int offset) => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset,2));
    private static uint ReadUInt32(byte[] data,int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset,4));
    private static ulong ReadUInt64(byte[] data,int offset) => BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(offset,8));
}
