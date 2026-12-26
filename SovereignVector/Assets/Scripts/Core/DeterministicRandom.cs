using System;
using System.Text;

namespace SovereignVector.Core
{
    // Xorshift32: небольшой полностью воспроизводимый генератор без System.Random.
    // Состояние хранится в CampaignState.RngState как знаковый int для JsonUtility.
    internal sealed class DeterministicRandom
    {
        private uint _state;

        internal DeterministicRandom(int state)
        {
            _state = (uint)state;
            if (_state == 0)
                _state = 0x6D2B79F5u;
        }

        internal int State
        {
            get { return unchecked((int)_state); }
        }

        internal int Next(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
                return minInclusive;
            uint range = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt() % range);
        }

        internal double NextDouble()
        {
            return (NextUInt() >> 8) * (1.0 / 16777216.0);
        }

        private uint NextUInt()
        {
            uint value = _state;
            value ^= value << 13;
            value ^= value >> 17;
            value ^= value << 5;
            _state = value == 0 ? 0x6D2B79F5u : value;
            return _state;
        }

        internal static int RollForKey(int seed, string key, int minInclusive, int maxInclusive, string distribution)
        {
            if (maxInclusive <= minInclusive)
                return minInclusive;

            DeterministicRandom random = new DeterministicRandom(StableHash(seed, key));
            double sample = random.NextDouble();
            if (distribution == "triangular")
            {
                // Симметричная треугольная свёртка двух равномерных выборок.
                sample = (sample + random.NextDouble()) * 0.5;
            }

            int range = maxInclusive - minInclusive;
            int value = minInclusive + (int)Math.Floor(sample * (range + 1.0));
            return value > maxInclusive ? maxInclusive : value;
        }

        internal static int PercentRoll(int seed, string key)
        {
            DeterministicRandom random = new DeterministicRandom(StableHash(seed, key));
            return random.Next(1, 101);
        }

        private static int StableHash(int seed, string key)
        {
            // FNV-1a над UTF-8; стабильно между процессами и платформами.
            byte[] bytes = Encoding.UTF8.GetBytes(key ?? string.Empty);
            uint hash = 2166136261u ^ (uint)seed;
            for (int i = 0; i < bytes.Length; i++)
            {
                hash ^= bytes[i];
                hash *= 16777619u;
            }
            return unchecked((int)(hash == 0 ? 0x6D2B79F5u : hash));
        }
    }
}
