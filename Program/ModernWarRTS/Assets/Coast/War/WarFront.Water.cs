using System;
using System.IO;
using System.IO.Compression;

namespace Coast
{
    // One bit per 4-unit chart sample, row-major, shore <= -5. Unity's map
    // check compares every bit to the terrain. The dedicated server consumes
    // the same snapshot without a Unity noise implementation or asset loader.
    internal static class WarWater
    {
        internal const int Step=4,Side=WarFront.MapSize/Step+1;
        internal static readonly byte[] Cells=Read();
        internal static bool IsSea(int x,int y)
        {
            int i=y*Side+x;
            return (Cells[i>>3]&(1<<(i&7)))!=0;
        }
        static byte[] Read()
        {
            using var input=new MemoryStream(Convert.FromBase64String(Packed));
            using var inflater=new DeflateStream(input,CompressionMode.Decompress);
            using var reader=new BinaryReader(inflater);
            return reader.ReadBytes((Side*Side+7)/8);
        }
        const string Packed=
            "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";
    }
}
