using System.Runtime.CompilerServices;

namespace Cails.Platform.Abstractions.Validation;

/// <summary>
/// Shared argument validation guards used across abstraction value types and options.
/// </summary>
public static class Guard
{
    /// <summary>
    /// Throws an <see cref="ArgumentOutOfRangeException"/> when <paramref name="value"/> is less than or equal to zero.
    /// </summary>
    /// <param name="value">Value to validate.</param>
    /// <param name="message">Diagnostic error message.</param>
    /// <param name="paramName">Captured caller parameter name.</param>
    public static void ThrowIfNonPositive(
        int value,
        string message,
        [CallerArgumentExpression(nameof(value))] string? paramName = null)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(paramName, value, message);
        }
    }

    /// <summary>
    /// Throws an <see cref="ArgumentOutOfRangeException"/> when an optional value is present and less than or equal to zero.
    /// </summary>
    /// <param name="value">Optional value to validate.</param>
    /// <param name="message">Diagnostic error message.</param>
    /// <param name="paramName">Captured caller parameter name.</param>
    public static void ThrowIfNonPositive(
        int? value,
        string message,
        [CallerArgumentExpression(nameof(value))] string? paramName = null)
    {
        if (value is <= 0)
        {
            throw new ArgumentOutOfRangeException(paramName, value, message);
        }
    }

    /// <summary>
    /// Throws an <see cref="ArgumentOutOfRangeException"/> when <paramref name="max"/> is present and less than <paramref name="min"/>.
    /// </summary>
    /// <param name="min">Optional minimum bound.</param>
    /// <param name="max">Optional maximum bound.</param>
    /// <param name="message">Diagnostic error message.</param>
    /// <param name="paramName">Captured caller parameter name.</param>
    public static void ThrowIfMaxLessThanMin(
        int? min,
        int? max,
        string message,
        [CallerArgumentExpression(nameof(max))] string? paramName = null)
    {
        if (min.HasValue && max.HasValue && max.Value < min.Value)
        {
            throw new ArgumentOutOfRangeException(paramName, max, message);
        }
    }
}
