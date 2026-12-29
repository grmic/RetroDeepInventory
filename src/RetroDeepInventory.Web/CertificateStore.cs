using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Web;

namespace RetroDeepInventory.Web;

/// <summary>Certificat du serveur, dans un dossier que seul l'utilisateur peut lire. Sans certificat personnel, il en crée un.</summary>
internal sealed class CertificateStore(ServerFolder folder, TimeProvider clock, IAuditLog audit) : ICertificateManager
{
    /// <summary>Les appareils Apple refusent un certificat valable plus de 825 jours.</summary>
    private const int ValidDays = 800;
    private const int RenewDays = 30;
    private const int MaxFileSize = 1024 * 1024;
    private const string ServerAuthentication = "1.3.6.1.5.5.7.3.1";

    private string PersonalPath => Path.Combine(folder.Path, "certificat-personnel.pfx");

    private string OwnPath => Path.Combine(folder.Path, "certificat.pfx");

    /// <returns>Le certificat du serveur, et ceux de l'autorité qui l'a signé.</returns>
    /// <exception cref="WebServerException">Le certificat personnel est illisible.</exception>
    public (X509Certificate2 Certificate, X509Certificate2Collection Chain) Load()
    {
        if (!File.Exists(PersonalPath))
        {
            return (TryLoadOwn() ?? Create(), []);
        }

        try
        {
            var all = X509CertificateLoader.LoadPkcs12CollectionFromFile(PersonalPath, null);
            var certificate = all.First(candidate => candidate.HasPrivateKey);
            all.Remove(certificate);
            return (certificate, all);
        }
        catch (Exception exception) when (exception is CryptographicException or InvalidOperationException)
        {
            throw new WebServerException(WebServerProblem.InvalidCertificate, exception);
        }
    }

    public CertificateInfo? Find()
    {
        var isPersonal = File.Exists(PersonalPath);
        if (!isPersonal && !File.Exists(OwnPath))
        {
            return null;
        }

        try
        {
            using var certificate = isPersonal ? Load().Certificate : X509CertificateLoader.LoadPkcs12FromFile(OwnPath, null);
            return new CertificateInfo(
                isPersonal, certificate.GetNameInfo(X509NameType.DnsName, forIssuer: false), DateOnly.FromDateTime(certificate.NotAfter));
        }
        catch (Exception exception) when (exception is CryptographicException or WebServerException)
        {
            return null;
        }
    }

    public CertificateProblem? Install(string path, string? password)
    {
        ArgumentNullException.ThrowIfNull(path);
        X509Certificate2Collection all;
        try
        {
            all = new FileInfo(path).Length > MaxFileSize ? [] : Read(path, string.IsNullOrEmpty(password) ? null : password);
        }
        catch (Exception exception) when (exception is CryptographicException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return CertificateProblem.Unreadable;
        }

        if (all.Count == 0)
        {
            return CertificateProblem.Unreadable;
        }

        if (all.FirstOrDefault(candidate => candidate.HasPrivateKey) is not { } certificate)
        {
            return CertificateProblem.NoPrivateKey;
        }

        if (certificate.NotAfter.ToUniversalTime() <= clock.GetUtcNow().UtcDateTime)
        {
            return CertificateProblem.Expired;
        }

        WritePrivate(PersonalPath, all.Export(X509ContentType.Pfx)!);
        audit.Write(AuditAction.CertificateInstalled);
        return null;
    }

    public void RemovePersonal()
    {
        File.Delete(PersonalPath);
        audit.Write(AuditAction.CertificateRemoved);
    }

    private static X509Certificate2Collection Read(string path, string? password)
    {
        if (Path.GetExtension(path).ToUpperInvariant() is ".PFX" or ".P12")
        {
            return X509CertificateLoader.LoadPkcs12CollectionFromFile(path, password, X509KeyStorageFlags.Exportable);
        }

        // Un fichier PEM contient le certificat, ceux de l'autorité et la clé, l'un après l'autre.
        var text = File.ReadAllText(path);
        var all = new X509Certificate2Collection();
        all.ImportFromPem(text);
        if (all.Count > 0 && text.Contains("PRIVATE KEY-----", StringComparison.Ordinal))
        {
            all[0] = password is null ? X509Certificate2.CreateFromPem(text, text) : X509Certificate2.CreateFromEncryptedPem(text, text, password);
        }

        return all;
    }

    /// <summary>Noms et adresses de cet ordinateur sur le réseau local.</summary>
    public static IReadOnlyList<string> HostNames()
    {
        var name = Dns.GetHostName().ToLowerInvariant();
        var addresses = NetworkInterface.GetAllNetworkInterfaces()
            .Where(card => card.OperationalStatus == OperationalStatus.Up && card.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(card => card.GetIPProperties().UnicastAddresses)
            .Select(address => address.Address)
            .Where(address => address.AddressFamily == AddressFamily.InterNetwork)
            .Select(address => address.ToString());
        return [.. new[] { name }.Where(text => Uri.CheckHostName(text) == UriHostNameType.Dns), .. addresses];
    }

    private X509Certificate2? TryLoadOwn()
    {
        try
        {
            var known = File.Exists(OwnPath) ? X509CertificateLoader.LoadPkcs12FromFile(OwnPath, null) : null;
            if (known is not null && known.NotAfter.ToUniversalTime() > clock.GetUtcNow().UtcDateTime.AddDays(RenewDays))
            {
                return known;
            }

            known?.Dispose();
            return null;
        }
        catch (CryptographicException)
        {
            // Fichier abîmé : un nouveau certificat le remplace.
            return null;
        }
    }

    private X509Certificate2 Create()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=RetroDeepInventory", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        names.AddIpAddress(IPAddress.Loopback);
        foreach (var host in HostNames())
        {
            if (IPAddress.TryParse(host, out var address))
            {
                names.AddIpAddress(address);
            }
            else
            {
                names.AddDnsName(host);
                if (!host.Contains('.', StringComparison.Ordinal))
                {
                    names.AddDnsName(host + ".local");
                }
            }
        }

        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(ServerAuthentication)], false));
        var now = clock.GetUtcNow();
        using var created = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(ValidDays));
        WritePrivate(OwnPath, created.Export(X509ContentType.Pfx));
        return X509CertificateLoader.LoadPkcs12FromFile(OwnPath, null);
    }

    private void WritePrivate(string path, byte[] content)
    {
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder.Path);
        }
        else
        {
            Directory.CreateDirectory(folder.Path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using var file = new FileStream(path, options);
        file.Write(content);
    }
}
