namespace Cails.Assets.Providers;

/// <summary>
/// NativeAOT-safe static registry populated by generated <c>CailsEmbeddedAssets</c> module initializers.
/// </summary>
public static class EmbeddedAssetRegistry
{
    private static Func<IAssetProvider>? s_factory;

    /// <summary>Gets a value indicating whether an embedded asset provider factory has been registered.</summary>
    public static bool HasProvider => Volatile.Read(ref s_factory) is not null;

    /// <summary>Registers the compile-time embedded asset provider factory for the entry assembly.</summary>
    public static void Register(Func<IAssetProvider> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        Volatile.Write(ref s_factory, factory);
    }

    /// <summary>Attempts to create the registered embedded <see cref="IAssetProvider"/>, or returns <see langword="null"/>.</summary>
    public static IAssetProvider? TryCreate()
    {
        var factory = Volatile.Read(ref s_factory);
        return factory?.Invoke();
    }

    /// <summary>Clears the registered factory. Intended for deterministic unit testing.</summary>
    public static void Reset() => Volatile.Write(ref s_factory, null);
}
