using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Http;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.Web;

/// <summary>Page montrée à la place d'une réponse vide : une page blanche fait croire que le serveur est arrêté.</summary>
internal static class ProblemPage
{
    public static Task WriteAsync(HttpContext context)
    {
        Site.Protect(context.Response.Headers);
        context.Response.ContentType = "text/html; charset=utf-8";
        var title = WebUtility.HtmlEncode(Texts.Get("Web_ProblemTitle"));
        var reason = WebUtility.HtmlEncode(Texts.Get(context.Response.StatusCode switch
        {
            StatusCodes.Status400BadRequest => "Web_ProblemExpired",
            StatusCodes.Status403Forbidden => "Web_ProblemForbidden",
            StatusCodes.Status404NotFound => "Web_ProblemMissing",
            StatusCodes.Status413PayloadTooLarge => "Web_ProblemTooLarge",
            StatusCodes.Status429TooManyRequests => "Web_ProblemTooMany",
            _ => "Web_ProblemUnknown",
        }));
        return context.Response.WriteAsync($"""
            <!DOCTYPE html>
            <html lang="{CultureInfo.CurrentUICulture.TwoLetterISOLanguageName}">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1" />
              <meta name="color-scheme" content="light dark" />
              <link rel="stylesheet" href="/habillage/site.css?v={Site.AssetVersion}" />
              <title>{title}</title>
            </head>
            <body>
              <main>
                <h1>{title}</h1>
                <p>{reason}</p>
                <p><a href="/">{WebUtility.HtmlEncode(Texts.Get("Web_Back"))}</a></p>
              </main>
            </body>
            </html>
            """, context.RequestAborted);
    }
}
