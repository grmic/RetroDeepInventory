using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Exchange.Tables;

namespace RetroDeepInventory.Pdf;

/// <summary>Fiches en PDF, dessinées avec Skia, déjà fourni avec Avalonia.</summary>
public static class PdfModule
{
    public static IServiceCollection AddPdfModule(this IServiceCollection services) =>
        services.AddSingleton<IRecordPdf, SkiaRecordPdf>();
}
