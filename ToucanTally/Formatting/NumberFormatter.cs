using System;
using System.Globalization;

namespace ToucanTally.Formatting;

internal static class NumberFormatter
{
    public static string Format(uint amount, NumberFormat format, string prefix = "", string suffix = "")
    {
        Span<char> buffer = stackalloc char[32];
        int written;
        if (format == NumberFormat.Full || amount < 1000)
        {
            if (!amount.TryFormat(buffer, out written, "N0", CultureInfo.InvariantCulture))
                throw new InvalidOperationException("Number buffer too small.");
        }
        else
        {
            var value = amount < 1_000_000 ? amount / 1000f : amount / 1_000_000f;
            if (!value.TryFormat(buffer, out written, value < 10 ? "F1" : "F0", CultureInfo.InvariantCulture))
                throw new InvalidOperationException("Number buffer too small.");
            buffer[written++] = amount < 1_000_000 ? 'k' : 'm';
        }
        return string.Concat(prefix.AsSpan(), buffer[..written], suffix.AsSpan());
    }
}
