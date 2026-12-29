using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Web;

namespace RetroDeepInventory.Web;

/// <summary>Certificat du serveur, dans un dossier que seul l'utilisateur peut lire. Sans certificat personnel, il en crée un.</summary>
internal sealed class CertificateStore(ServerFolder folder, TimeProvider clock)
{
    /// <summary>Les appareils Apple refusent un certificat valable plus de 825 jours.</summary>
    private const int ValidDays = 800;
    private const int RenewDays = 30;
    private const string ServerAuthentication = "1.3.6.1.5.5.7.3.1";

    private string PersonalPath => Path.Combine(folder.Path, "certificat-personnel.pfx");

    private string OwnPath => Path.Combine(folder.Path, "certificat.pfx");

    /// <exception cref="WebServerException">Le certificat personnel est illisible.</exception>
    public X509Certificate2 Load()
    {
        if (File.Exists(PersonalPath))
        {
            try
            {
                return X509CertificateLoader.LoadPkcs12FromFile(PersonalPath, null);
            }
            catch (CryptographicException exception)
            {
                throw new WebServerException(WebServerProblem.InvalidCertificate, exception);
            }
        }

        return TryLoadOwn() ?? Create();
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
