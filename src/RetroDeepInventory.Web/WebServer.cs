using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Overview;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Web.Ai;

namespace RetroDeepInventory.Web;

internal sealed class WebServer(
    IAccountService accounts, ICollectionReader reader, IOverviewReader overview, ITableExchange tables, IHardwareService hardware, ISavedQueries savedQueries, IReferenceListService<Condition> conditions, CertificateStore certificates, AiDesk desk, SettingsDesk settingsDesk, AppSettings settings, IAuditLog audit, IJournalFiles journals, ILoggerFactory logging) : IWebServer, IAsyncDisposable, IDisposable
{
    /// <summary>Seules les pages de modification acceptent davantage.</summary>
    private const long MaxRequestSize = 64 * 1024;

    private readonly SemaphoreSlim _single = new(1);
    private WebApplication? _running;
    private WakeLock? _wake;

    public bool IsRunning => _running is not null;

    public IReadOnlyList<Uri> Addresses { get; private set; } = [];

    public async Task StartAsync(int port, bool onlyThisComputer, CancellationToken cancellationToken)
    {
        await _single.WaitAsync(cancellationToken);
        try
        {
            if (_running is not null)
            {
                return;
            }

            if (!await accounts.HasAdministratorAsync(cancellationToken))
            {
                throw new WebServerException(WebServerProblem.NoAdministrator);
            }

            // Sans configuration extérieure : ni variable d'environnement ni fichier ne peut ouvrir un port sans HTTPS.
            var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions
            {
                ApplicationName = typeof(WebServer).Assembly.GetName().Name,
                ContentRootPath = AppContext.BaseDirectory,
            });
            var (certificate, chain) = certificates.Load();
            builder.WebHost.UseKestrelCore().UseKestrelHttpsConfiguration().ConfigureKestrel(options =>
            {
                options.AddServerHeader = false;
                options.Limits.MaxRequestBodySize = MaxRequestSize;
                options.Limits.MaxConcurrentConnections = 200;
                options.Listen(onlyThisComputer ? IPAddress.Loopback : IPAddress.Any, port, listen =>
                {
                    listen.Protocols = HttpProtocols.Http1AndHttp2;
                    listen.UseHttps(certificate, https => https.ServerCertificateChain = chain);
                });
            });
            builder.Services.AddSingleton(logging);
            builder.Services.AddSingleton(accounts);
            builder.Services.AddSingleton(reader);
            builder.Services.AddSingleton(overview);
            builder.Services.AddSingleton(tables);
            builder.Services.AddSingleton(hardware);
            builder.Services.AddSingleton(savedQueries);
            builder.Services.AddSingleton(conditions);
            builder.Services.AddSingleton(desk);
            builder.Services.AddSingleton(settingsDesk);
            builder.Services.AddSingleton(settings);
            builder.Services.AddSingleton(audit);
            builder.Services.AddSingleton(journals);
            Site.AddServices(builder.Services);
            var application = builder.Build();
            Site.Map(application);
            try
            {
                await application.StartAsync(cancellationToken);
            }
            catch (Exception exception)
            {
                await application.DisposeAsync();
                throw FindSocketError(exception) switch
                {
                    SocketError.AddressAlreadyInUse => new WebServerException(WebServerProblem.PortInUse, exception),
                    SocketError.AccessDenied => new WebServerException(WebServerProblem.PortDenied, exception),
                    _ => exception,
                };
            }

            // Le port 0 laisse le système choisir : l'adresse réelle vient du serveur.
            var actual = new Uri(application.Urls.First().Replace("0.0.0.0", "localhost", StringComparison.Ordinal)).Port;
            Addresses = [.. (onlyThisComputer ? [] : CertificateStore.HostNames()).Prepend("localhost").Select(host => new Uri($"https://{host}:{actual}/"))];
            _running = application;
            _wake = settings.KeepsAwake ? WakeLock.TryTake() : null;
            audit.Write(AuditAction.ServerStarted, null, actual.ToString(CultureInfo.InvariantCulture));
        }
        finally
        {
            _single.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _single.WaitAsync(cancellationToken);
        try
        {
            if (_running is { } application)
            {
                _running = null;
                Addresses = [];
                _wake?.Dispose();
                _wake = null;
                await desk.CloseAsync();
                await application.StopAsync(cancellationToken);
                await application.DisposeAsync();
                audit.Write(AuditAction.ServerStopped);
            }
        }
        finally
        {
            _single.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync(CancellationToken.None);
        _single.Dispose();
    }

    public void Dispose() => Task.Run(async () => await DisposeAsync()).GetAwaiter().GetResult();

    private static SocketError? FindSocketError(Exception? exception) => exception switch
    {
        null => null,
        SocketException socket => socket.SocketErrorCode,
        _ => FindSocketError(exception.InnerException),
    };
}
