using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace SovereignVector.Orbital
{
    // Независимые keyed rolls: SHA-256 над каноническими length-prefixed полями.
    public static class OrbitalKeyedRoll
    {
        public static double Roll(string rulesetVersion, int seed, int tick, string phase,
            string factionId, string entityId, string rollKind, int rollIndex)
        {
            byte[] hash;
            using (SHA256 sha = SHA256.Create())
                hash = sha.ComputeHash(BuildCanonicalInput(rulesetVersion, seed, tick, phase, factionId, entityId, rollKind, rollIndex));

            ulong value = 0;
            for (int i = 0; i < 8; i++) value = (value << 8) | hash[i];
            return value / 18446744073709551616.0;
        }

        public static string RulesetHash(string rulesetVersion)
        {
            byte[] bytes;
            using (SHA256 sha = SHA256.Create())
                bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(rulesetVersion ?? string.Empty));
            StringBuilder result = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++) result.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
            return result.ToString();
        }

        public static string JournalKey(int tick, string phase, string factionId, string entityId, string rollKind, int rollIndex)
        {
            return tick.ToString(CultureInfo.InvariantCulture) + "/" + (phase ?? string.Empty) + "/" +
                (factionId ?? string.Empty) + "/" + (entityId ?? string.Empty) + "/" +
                (rollKind ?? string.Empty) + "/" + rollIndex.ToString(CultureInfo.InvariantCulture);
        }

        public static string Number(double value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static byte[] BuildCanonicalInput(string rulesetVersion, int seed, int tick, string phase,
            string factionId, string entityId, string rollKind, int rollIndex)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                WriteString(stream, rulesetVersion);
                WriteInt32(stream, seed);
                WriteInt32(stream, tick);
                WriteString(stream, phase);
                WriteString(stream, factionId);
                WriteString(stream, entityId);
                WriteString(stream, rollKind);
                WriteInt32(stream, rollIndex);
                return stream.ToArray();
            }
        }

        private static void WriteString(Stream stream, string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value ?? string.Empty);
            WriteInt32(stream, bytes.Length);
            stream.Write(bytes, 0, bytes.Length);
        }

        private static void WriteInt32(Stream stream, int value)
        {
            unchecked
            {
                stream.WriteByte((byte)((uint)value >> 24));
                stream.WriteByte((byte)((uint)value >> 16));
                stream.WriteByte((byte)((uint)value >> 8));
                stream.WriteByte((byte)(uint)value);
            }
        }
    }
}
