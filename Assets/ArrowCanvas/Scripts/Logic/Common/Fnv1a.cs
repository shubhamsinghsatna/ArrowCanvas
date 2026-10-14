using System.Text;

namespace ArrowCanvas.Common
{
    /// <summary>Stable FNV-1a hashes over UTF-8 bytes. Unlike string.GetHashCode these never vary between runs or devices.</summary>
    public static class Fnv1a
    {
        private const uint Offset32 = 2166136261u;
        private const uint Prime32 = 16777619u;
        private const ulong Offset64 = 14695981039346656037UL;
        private const ulong Prime64 = 1099511628211UL;

        public static uint Hash32(string text)
        {
            uint hash = Offset32;
            foreach (byte b in Encoding.UTF8.GetBytes(text ?? string.Empty))
            {
                hash ^= b;
                hash = unchecked(hash * Prime32);
            }
            return hash;
        }

        public static ulong Hash64(string text)
        {
            ulong hash = Offset64;
            foreach (byte b in Encoding.UTF8.GetBytes(text ?? string.Empty))
            {
                hash ^= b;
                hash = unchecked(hash * Prime64);
            }
            return hash;
        }

        public static string Hex64(string text) => Hash64(text).ToString("x16");
    }
}
