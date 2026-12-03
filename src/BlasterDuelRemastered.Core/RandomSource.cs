namespace BlasterDuelRemastered.Core;

internal sealed class RandomSource(uint seed)
{
    // v1: SplitMix64, with the upper 32 bits used for each legacy modulo draw.
    private ulong _state = seed;

    internal uint Next()
    {
        unchecked
        {
            var value = _state += 0x9E3779B97F4A7C15UL;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return (uint)((value ^ (value >> 31)) >> 32);
        }
    }
}
