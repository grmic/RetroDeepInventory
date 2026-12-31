using System.Globalization;
using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Web.Ai;
using RetroDeepInventory.Web.Components;
using ContentDispositionHeaderValue = Microsoft.Net.Http.Headers.ContentDispositionHeaderValue;

namespace RetroDeepInventory.Web;

/// <summary>Pages et règles de sécurité du site. Tout demande un compte, sauf la connexion et les fichiers d'habillage.</summary>
internal static class Site
{
    public const string SignInPath = "/connexion";
    public const string PasswordPath = "/mot-de-passe";
    public const string FailedKey = "refus";
    public const string ReturnKey = "retour";
    public const string SavedKey = "enregistre";
    public const string FileKey = "fichier";

    /// <summary>Une longue fiche, sans ses photos ni ses documents.</summary>
    public const long MaxFormSize = 8 * 1024 * 1024;
    public const long MaxUploadSize = 200L * 1024 * 1024;
    private const string LanguageCookie = "__Host-langue";
    internal const string DatesCookie = "__Host-dates";
    internal const string DatesPath = "/dates";
    private const int ThumbnailSide = 320;
    private const int PhotoSide = 1600;
    private const int SignInsPerMinute = 10;

    // Rien ne vient d'un autre site, et aucun autre site ne peut afficher ces pages.
    private const string ContentPolicy =
        "default-src 'none'; style-src 'self'; img-src 'self'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'";

    private const string PdfType = "application/pdf";
    private const string PdfPolicy = "base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

    private static readonly Dictionary<string, (string Type, byte[] Content)> Assets = new()
    {
        ["site.css"] = ("text/css; charset=utf-8", ReadAsset("site.css")),
        ["icone.png"] = ("image/png", ReadAsset("icone.png")),
    };

    /// <summary>Change avec l'habillage, pour que le navigateur n'utilise pas une ancienne copie.</summary>
    public static string AssetVersion { get; } = Convert.ToHexStringLower(SHA256.HashData(Assets["site.css"].Content))[..12];

    public static void AddServices(IServiceCollection services)
    {
        var defaultLanguage = AppLanguage.IsEnglish ? AppLanguage.English : AppLanguage.French;
        services.AddRouting();
        services.Configure<FormOptions>(options =>
        {
            // Une fiche peut avoir des centaines de lignes. La taille de chaque demande reste limitée par sa page.
            options.ValueCountLimit = 20_000;
            options.MultipartBodyLengthLimit = MaxUploadSize;
        });
        services.AddRazorComponents();
        services.AddCascadingAuthenticationState();

        // Les clés restent en mémoire : un arrêt du serveur ferme toutes les connexions.
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddAntiforgery(options =>
        {
            options.Cookie.Name = "__Host-formulaire";
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.HttpOnly = true;
        });
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Cookie.Name = "__Host-session";
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;

            // « Strict » : Safari n'envoie pas la connexion quand la page s'ouvre depuis un code QR ou un onglet restauré.
            // Un autre site ne peut toujours rien modifier : chaque formulaire demande son jeton.
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.HttpOnly = true;
            options.Cookie.Path = "/";
            options.ExpireTimeSpan = TimeSpan.FromHours(12);
            options.SlidingExpiration = true;
            options.LoginPath = SignInPath;
            options.ReturnUrlParameter = ReturnKey;
            options.Events.OnValidatePrincipal = Session.ValidateAsync;
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });
        Session.AddPolicies(
            services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build()));
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                HttpMethods.IsPost(context.Request.Method) && context.Request.Path.StartsWithSegments(SignInPath)
                    ? RateLimitPartition.GetFixedWindowLimiter(
                        context.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = SignInsPerMinute, Window = TimeSpan.FromMinutes(1) })
                    : RateLimitPartition.GetNoLimiter(string.Empty));
        });
        services.Configure<RequestLocalizationOptions>(options =>
        {
            options.SetDefaultCulture(defaultLanguage).AddSupportedCultures([.. AppLanguage.All]).AddSupportedUICultures([.. AppLanguage.All]);
            options.RequestCultureProviders =
            [
                new CookieRequestCultureProvider { CookieName = LanguageCookie },
                new AcceptLanguageHeaderRequestCultureProvider(),
            ];
        });
    }

    public static void Map(WebApplication site)
    {
        site.Use(AccessJournal.WriteAsync);
        site.Use(ProtectAsync);
        site.UseRequestLocalization();
        site.UseStatusCodePages(context => ProblemPage.WriteAsync(context.HttpContext));
        site.UseExceptionHandler(error => error.Run(context =>
        {
            // Le détail d'une erreur reste dans le journal, jamais dans la page.
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            return Task.CompletedTask;
        }));
        site.Use((context, next) =>
        {
            var chosen = DateFormats.Known(context.Request.Cookies[DatesCookie]) ?? context.RequestServices.GetRequiredService<AppSettings>().DateFormat;
            CultureInfo.CurrentCulture = DateFormats.In(CultureInfo.CurrentCulture, chosen);
            return next(context);
        });
        site.UseRouting();
        site.UseRateLimiter();
        site.UseAuthentication();
        site.Use((context, next) =>
        {
            AuditActor.Current = ActorOf(context, Session.Current(context));
            return next(context);
        });
        site.UseAuthorization();
        site.UseAntiforgery();
        site.Use(RequireNewPasswordAsync);

        site.MapGet("/habillage/{name}", (string name, HttpContext context) =>
        {
            if (!Assets.TryGetValue(name, out var asset))
            {
                return Results.NotFound();
            }

            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return Results.Bytes(asset.Content, asset.Type);
        }).AllowAnonymous();
        site.MapPost(SignInPath, SignInAsync).AllowAnonymous();
        site.MapPost("/langue", ChooseLanguage).AllowAnonymous();
        site.MapPost(DatesPath, ChooseDates);
        site.MapPost(ListView.Path, (IFormCollection form, HttpContext context) =>
        {
            ListView.Keep(context, form);
            return Results.LocalRedirect(SafeReturn(form["retour"]));
        });
        site.MapPost("/deconnexion", async (HttpContext context, IAuditLog audit, [FromForm] string? _) =>
        {
            await context.SignOutAsync();
            audit.Write(AuditAction.SignedOut);
            return Results.LocalRedirect(SignInPath);
        });
        site.MapPost(PasswordPath, ChangePasswordAsync);
        site.MapGet("/fiche/{id:guid}/photo/{photo:guid}", async (
            Guid id, Guid photo, bool? mini, ICollectionReader reader, HttpContext context, CancellationToken cancellationToken) =>
        {
            if (await reader.ReadPhotoAsync(id, photo, mini == true ? ThumbnailSide : PhotoSide, Session.Current(context)!.SeesPersonalData, cancellationToken) is not { } content)
            {
                return Results.NotFound();
            }

            context.Response.Headers.CacheControl = "private, max-age=3600";
            return Results.Bytes(content, "image/jpeg");
        });
        site.MapGet("/fiche/{id:guid}/document/{document:guid}", OpenDocumentAsync);
        site.MapPost("/fiche/{id:guid}/photos", (Guid id, IFormFileCollection photos, IHardwareService hardware, CancellationToken cancellationToken) =>
                AddFilesAsync(id, AttachmentKind.Photo, photos, hardware, cancellationToken))
            .RequireAuthorization(nameof(AccountRights.Edit)).WithMetadata(new RequestSizeLimitAttribute(MaxUploadSize));
        site.MapPost("/fiche/{id:guid}/documents", (Guid id, IFormFileCollection documents, IHardwareService hardware, CancellationToken cancellationToken) =>
                AddFilesAsync(id, AttachmentKind.Document, documents, hardware, cancellationToken))
            .RequireAuthorization(nameof(AccountRights.Edit)).WithMetadata(new RequestSizeLimitAttribute(MaxUploadSize));
        site.MapPost("/fiche/{id:guid}/supprimer", async (
            Guid id, [FromForm] string? _, IHardwareService hardware, CancellationToken cancellationToken) =>
        {
            await hardware.DeleteAsync(id, cancellationToken);
            return Results.LocalRedirect("/");
        }).RequireAuthorization(nameof(AccountRights.Delete));
        ExportPages.Map(site);
        LabelPages.Map(site);
        SavedQueryPages.Map(site);
        AiPages.Map(site);
        site.MapRazorComponents<App>();
    }

    private static AuditActor ActorOf(HttpContext context, Account? account) =>
        new(AuditOrigin.Browser, account?.Name, AccessJournal.DeviceOf(context));

    /// <summary>Un compte ne peut mener qu'à une page de ce site.</summary>
    public static string SafeReturn(string? address) =>
        address is ['/', ..] && !address.StartsWith("//", StringComparison.Ordinal) && !address.StartsWith("/\\", StringComparison.Ordinal)
        && !address.Any(char.IsControl)
            ? address
            : "/";

    /// <summary>Un PDF ou une image s'ouvre dans le navigateur. Les autres documents se téléchargent, sans que ce site annonce leur type.</summary>
    private static async Task<IResult> OpenDocumentAsync(
        Guid id, Guid document, ICollectionReader reader, HttpContext context, CancellationToken cancellationToken)
    {
        if (await reader.FindDocumentAsync(id, document, Session.Current(context)!.SeesPersonalData, cancellationToken) is not { } file)
        {
            return Results.NotFound();
        }

        // L'extension vient du nom interne, choisi par l'application dans la liste autorisée.
        var type = Path.GetExtension(file.Path) switch
        {
            ".pdf" => PdfType,
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => null,
        };
        var disposition = new ContentDispositionHeaderValue(type is not null ? "inline" : "attachment");
        disposition.SetHttpFileName(file.FileName);
        context.Response.Headers.ContentDisposition = disposition.ToString();
        if (type == PdfType)
        {
            // La règle des pages empêche certains navigateurs d'afficher un PDF.
            context.Response.Headers.ContentSecurityPolicy = PdfPolicy;
        }

        return Results.File(Path.GetFullPath(file.Path), type ?? "application/octet-stream", enableRangeProcessing: true);
    }

    private static async Task<IResult> AddFilesAsync(
        Guid id, AttachmentKind kind, IFormFileCollection files, IHardwareService hardware, CancellationToken cancellationToken)
    {
        if (await hardware.GetAsync(id, cancellationToken) is not { } draft)
        {
            return Results.NotFound();
        }

        // Un formulaire envoyé sans fichier contient parfois un fichier sans nom.
        var added = files.Where(file => file.FileName.Length > 0).Select(file => new AttachmentDraft(
            Guid.NewGuid(), kind, Path.GetFileName(file.FileName), IsMain: false, Caption: null,
            new AttachmentSource(Path.GetFileName(file.FileName), () => Task.FromResult(file.OpenReadStream())))).ToList();
        if (kind == AttachmentKind.Photo && added.Count > 0 && !draft.Attachments.Any(file => file is { Kind: AttachmentKind.Photo, IsMain: true }))
        {
            added[0] = added[0] with { IsMain = true };
        }

        // Un fichier ajouté ne peut rien effacer : la version n'est pas comparée.
        var result = await hardware.SaveAsync(
            draft with { Attachments = [.. draft.Attachments, .. added], Version = null }, createMissingEntries: false, cancellationToken);
        var answer = result switch
        {
            { Id: not null } => QueryString.Create(SavedKey, "1"),
            { RejectedFile: { } file } => QueryString.Create(FailedKey, file.Problem.ToString()).Add(FileKey, file.FileName),
            _ => QueryString.Create(FailedKey, "1"),
        };
        return Results.LocalRedirect($"/fiche/{id}{answer}");
    }

    private static Task ProtectAsync(HttpContext context, RequestDelegate next)
    {
        Protect(context.Response.Headers);
        return next(context);
    }

    /// <summary>Une erreur efface les en-têtes de la réponse : sa page les remet.</summary>
    public static void Protect(IHeaderDictionary headers)
    {
        headers.ContentSecurityPolicy = ContentPolicy;
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "same-origin";
        headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        headers.CacheControl = "no-cache, no-store";
    }

    private static Task RequireNewPasswordAsync(HttpContext context, RequestDelegate next)
    {
        var isAllowed = Session.Current(context) is not { MustChangePassword: true }
            || context.Request.Path.Value is PasswordPath or "/deconnexion" or "/langue"
            || context.Request.Path.StartsWithSegments("/habillage");
        if (isAllowed)
        {
            return next(context);
        }

        context.Response.Redirect(PasswordPath);
        return Task.CompletedTask;
    }

    private static async Task<IResult> SignInAsync(
        [FromForm] string? name, [FromForm] string? password, [FromForm] string? retour, IAccountService accounts, IAuditLog audit, HttpContext context,
        CancellationToken cancellationToken)
    {
        // Attente et mot de passe faux donnent la même réponse : elle ne révèle pas quels comptes existent.
        var result = await accounts.SignInAsync(name, password, cancellationToken);
        if (result is not { Outcome: SignInOutcome.Success, Account: { } account })
        {
            return Results.LocalRedirect(SignInPath + QueryString.Create(FailedKey, "1").Add(ReturnKey, SafeReturn(retour)));
        }

        await context.SignInAsync(Session.Create(account));
        AuditActor.Current = ActorOf(context, account);
        audit.Write(AuditAction.SignedIn);
        return Results.LocalRedirect(SafeReturn(retour));
    }

    private static async Task<IResult> ChangePasswordAsync(
        [FromForm] string? current, [FromForm] string? password, [FromForm] string? again, IAccountService accounts, HttpContext context,
        CancellationToken cancellationToken)
    {
        var account = Session.Current(context)!;
        string Refuse(string reason) => $"{PasswordPath}?{FailedKey}={reason}";
        if (password != again)
        {
            return Results.LocalRedirect(Refuse("Different"));
        }

        if ((await accounts.SignInAsync(account.Name, current, cancellationToken)).Outcome != SignInOutcome.Success)
        {
            return Results.LocalRedirect(Refuse("Current"));
        }

        if (await accounts.SetPasswordAsync(account.Id, password, isTemporary: false, cancellationToken) is { } problem)
        {
            return Results.LocalRedirect(Refuse(problem.ToString()));
        }

        // Le changement ferme toutes les connexions de ce compte, puis rouvre celle-ci.
        await context.SignInAsync(Session.Create((await accounts.FindAsync(account.Id, cancellationToken))!));
        return Results.LocalRedirect("/");
    }

    private static IResult ChooseLanguage([FromForm] string? language, [FromForm] string? retour, HttpContext context)
    {
        if (AppLanguage.All.Contains(language))
        {
            context.Response.Cookies.Append(
                LanguageCookie,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(CultureInfo.GetCultureInfo(language!))),
                new CookieOptions { Secure = true, HttpOnly = true, SameSite = SameSiteMode.Strict, Path = "/", MaxAge = TimeSpan.FromDays(365) });
        }

        return Results.LocalRedirect(SafeReturn(retour));
    }

    private static IResult ChooseDates([FromForm] string? format, HttpContext context)
    {
        var options = new CookieOptions { Secure = true, HttpOnly = true, SameSite = SameSiteMode.Strict, Path = "/", MaxAge = TimeSpan.FromDays(365) };
        if (DateFormats.Known(format) is { } known)
        {
            context.Response.Cookies.Append(DatesCookie, known, options);
        }
        else
        {
            context.Response.Cookies.Delete(DatesCookie, options);
        }

        return Results.LocalRedirect(PasswordPath);
    }

    private static byte[] ReadAsset(string name)
    {
        using var source = typeof(Site).Assembly.GetManifestResourceStream(name)!;
        using var content = new MemoryStream();
        source.CopyTo(content);
        return content.ToArray();
    }
}
