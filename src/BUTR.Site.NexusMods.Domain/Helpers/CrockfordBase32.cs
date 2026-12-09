using System;

namespace BUTR.Site.NexusMods.Domain.Helpers;

// Douglas Crockford's base32: 0-9 A-Z minus I, L, O, U (avoids look-alike/ambiguous chars).
// Case-insensitive and URL-safe, so it suits human-facing tokens in links.
public static class CrockfordBase32
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    // Uppercase, no padding, most-significant bit first. 5 bits per output char, so N bytes give ceil(N*8/5) chars.
    public static string Encode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return string.Empty;

        return string.Create((bytes.Length * 8 + 4) / 5, bytes, static (output, source) =>
        {
            ReadOnlySpan<char> alphabet = Alphabet;
            int accumulator = 0, bits = 0, index = 0;
            foreach (ref readonly var b in source)
            {
                accumulator = (accumulator << 8) | b;
                bits += 8;
                while (bits >= 5)
                {
                    bits -= 5;
                    output[index++] = alphabet[(accumulator >> bits) & 0x1F];
                }
                accumulator &= (1 << bits) - 1; // drop consumed high bits so the accumulator can't overflow
            }
            if (bits > 0)
                output[index] = alphabet[(accumulator << (5 - bits)) & 0x1F];
        });
    }

    // Fixed 64-bit fast path (equivalent to Encode of the 8 big-endian bytes): 13 chars, MSB first,
    // final group holds the last bit low-padded. Direct index math, no accumulator loop.
    public static string Encode(ulong value) => string.Create(13, value, static (output, v) =>
    {
        for (var i = 0; i < 12; i++)
            output[i] = Alphabet[(int) ((v >> (59 - 5 * i)) & 0x1F)];
        output[12] = Alphabet[(int) ((v << 1) & 0x1F)];
    });
}