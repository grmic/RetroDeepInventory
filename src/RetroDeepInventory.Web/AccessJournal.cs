using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Web;

/// <summary>Journal d'accès : une ligne par demande, si l'administrateur l'a activé.</summary>
internal static class AccessJournal
{
    private const int MaxText = 200;

    public static async Task WriteAsync(HttpContext context, RequestDelegate next)
    {
        var settings = context.RequestServices.GetRequiredService<AppSettings>();
        var start = TimeProvider.System.GetTimestamp();
        try
        {
            await next(context);
        }
        finally
        {
            if (settings.LogsAccess)
            {
                // Sans la fin de l'adresse : les mots cherchés peuvent être personnels.
                context.RequestServices.GetRequiredService<IJournalFiles>().Append(JournalKind.Access, string.Create(
                    CultureInfo.InvariantCulture,
                    $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz} {DeviceOf(context)} {Quoted(Session.Current(context)?.Name)} {Quoted($"{context.Request.Method} {context.Request.Path.Value}")} {context.Response.StatusCode} {TimeProvider.System.GetElapsedTime(start).TotalMilliseconds:0}ms {Quoted(context.Request.Headers.UserAgent.ToString())}"));
            }
        }
    }

    public static string? DeviceOf(HttpContext context) => context.Connection.RemoteIpAddress is { } address
        ? (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString()
        : null;

    private static string Quoted(string? text) =>
        string.IsNullOrEmpty(text) ? "-" : $"\"{(text.Length > MaxText ? text[..MaxText] : text).Replace('"', '\'')}\"";
}
