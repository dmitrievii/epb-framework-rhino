using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Rhino.Geometry;

namespace IVANCALC.BuildingCreator.Rhino
{
    internal static class GeometryFingerprint
    {
        public static string ForGeometry(GeometryBase geometry, double toleranceModel)
        {
            if (geometry == null) return "NULL";
            uint crc = 0u;
            try { crc = geometry.DataCRC(crc); }
            catch { crc = unchecked((uint)geometry.GetHashCode()); }
            BoundingBox box = geometry.GetBoundingBox(true);
            var text = new StringBuilder();
            text.Append(geometry.ObjectType).Append('|').Append(crc).Append('|');
            if (box.IsValid)
            {
                Append(text, box.Min.X, toleranceModel);
                Append(text, box.Min.Y, toleranceModel);
                Append(text, box.Min.Z, toleranceModel);
                Append(text, box.Max.X, toleranceModel);
                Append(text, box.Max.Y, toleranceModel);
                Append(text, box.Max.Z, toleranceModel);
            }
            Brep? brep = geometry as Brep;
            if (brep != null)
            {
                text.Append('|').Append(brep.Faces.Count).Append('|').Append(brep.Edges.Count);
                AreaMassProperties? amp = SafeArea(brep);
                if (amp != null) Append(text, amp.Area, toleranceModel * toleranceModel);

                // VolumeMassProperties on an open one-face Brep is both meaningless
                // and can become disproportionately expensive in RhinoCommon. Only
                // closed solids contribute a volume term to the fingerprint.
                if (brep.IsSolid)
                {
                    VolumeMassProperties? vmp = SafeVolume(brep);
                    if (vmp != null) Append(text, Math.Abs(vmp.Volume), toleranceModel * toleranceModel * toleranceModel);
                }
            }
            return Hash(text.ToString(), 24);
        }

        public static string StableId(string prefix, params string[] parts)
        {
            string joined = string.Join("|", parts ?? Array.Empty<string>());
            return prefix + "_" + Hash(joined, 16);
        }

        public static string Hash(string text, int length)
        {
            using SHA256 sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? string.Empty));
            string value = string.Concat(hash.Select(x => x.ToString("x2", CultureInfo.InvariantCulture)));
            return value.Substring(0, Math.Max(4, Math.Min(length, value.Length))).ToUpperInvariant();
        }

        private static void Append(StringBuilder text, double value, double quantum)
        {
            double q = Math.Max(Math.Abs(quantum), 1.0e-12);
            long canonical = (long)Math.Round(value / q);
            text.Append('|').Append(canonical.ToString(CultureInfo.InvariantCulture));
        }

        private static AreaMassProperties? SafeArea(Brep brep)
        {
            try { return AreaMassProperties.Compute(brep); }
            catch { return null; }
        }

        private static VolumeMassProperties? SafeVolume(Brep brep)
        {
            try { return VolumeMassProperties.Compute(brep); }
            catch { return null; }
        }
    }
}
