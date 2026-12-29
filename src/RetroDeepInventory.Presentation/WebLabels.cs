using RetroDeepInventory.Application.Web;

namespace RetroDeepInventory.Presentation;

public static class WebLabels
{
    public static string Describe(WebServerProblem problem) => Texts.Get(problem switch
    {
        WebServerProblem.NoAdministrator => "Web_NoAdministrator",
        WebServerProblem.PortInUse => "Web_PortInUse",
        WebServerProblem.PortDenied => "Web_PortDenied",
        _ => "Web_InvalidCertificate",
    });
}
