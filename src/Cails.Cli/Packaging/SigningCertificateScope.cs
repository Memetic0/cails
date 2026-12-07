using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Cails.Cli.Packaging;

/// <summary>
/// Temporarily installs a PKCS#12 code-signing certificate into <see cref="StoreLocation.CurrentUser"/>
/// so <c>signtool</c> can sign by SHA-1 thumbprint without passing a password on the command line.
/// </summary>
internal sealed class SigningCertificateScope : IDisposable
{
    private readonly X509Certificate2 _certificate;
    private readonly bool _installedInStore;
    private bool _disposed;

    private SigningCertificateScope(X509Certificate2 certificate, bool installedInStore)
    {
        _certificate = certificate;
        _installedInStore = installedInStore;
        Thumbprint = certificate.Thumbprint;
    }

    /// <summary>Gets the uppercase SHA-1 thumbprint of the loaded certificate.</summary>
    public string Thumbprint { get; }

    /// <summary>Loads a PFX certificate from base64 or a file path and installs it temporarily in <c>CurrentUser\My</c>.</summary>
    public static SigningCertificateScope Acquire(string? certBase64, string? certPath, string? password)
    {
        byte[]? rawBytes = null;
        X509Certificate2? cert = null;
        try
        {
            var flags = X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.PersistKeySet;
            if (!string.IsNullOrWhiteSpace(certBase64))
            {
                rawBytes = Convert.FromBase64String(certBase64.Trim());
                cert = X509CertificateLoader.LoadPkcs12(rawBytes, password, flags);
            }
            else if (!string.IsNullOrWhiteSpace(certPath))
            {
                if (!File.Exists(certPath))
                {
                    throw new FileNotFoundException($"Signing certificate file not found at '{certPath}'.", certPath);
                }

                cert = X509CertificateLoader.LoadPkcs12FromFile(certPath, password, flags);
            }
            else
            {
                throw new InvalidOperationException("No Windows signing certificate source was provided.");
            }

            using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadWrite);
            var alreadyPresent = store.Certificates.Find(X509FindType.FindByThumbprint, cert.Thumbprint, validOnly: false).Count > 0;
            if (!alreadyPresent)
            {
                store.Add(cert);
            }

            var scope = new SigningCertificateScope(cert, installedInStore: !alreadyPresent);
            cert = null;
            return scope;
        }
        finally
        {
            cert?.Dispose();
            if (rawBytes is not null)
            {
                CryptographicOperations.ZeroMemory(rawBytes);
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) { return; }
        _disposed = true;

        if (_installedInStore)
        {
            try
            {
                using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
                store.Open(OpenFlags.ReadWrite);
                var matches = store.Certificates.Find(X509FindType.FindByThumbprint, Thumbprint, validOnly: false);
                foreach (var match in matches)
                {
                    store.Remove(match);
                    match.Dispose();
                }
            }
            catch (CryptographicException)
            {
            }
        }

        _certificate.Dispose();
    }
}
