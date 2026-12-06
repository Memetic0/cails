namespace Cails.Generators.Models;

internal static class HashCombiner
{
    public static int Combine(object? a, object? b)
    {
        unchecked
        {
            var hash = 17;
            hash = (hash * 31) + (a?.GetHashCode() ?? 0);
            hash = (hash * 31) + (b?.GetHashCode() ?? 0);
            return hash;
        }
    }

    public static int Combine(object? a, object? b, object? c)
        => Combine(Combine(a, b), c);

    public static int Combine(object? a, object? b, object? c, object? d)
        => Combine(Combine(a, b, c), d);

    public static int Combine(object? a, object? b, object? c, object? d, object? e)
        => Combine(Combine(a, b, c, d), e);

    public static int Combine(object? a, object? b, object? c, object? d, object? e, object? f)
        => Combine(Combine(a, b, c, d, e), f);

    public static int Combine(object? a, object? b, object? c, object? d, object? e, object? f, object? g)
        => Combine(Combine(a, b, c, d, e, f), g);
}
