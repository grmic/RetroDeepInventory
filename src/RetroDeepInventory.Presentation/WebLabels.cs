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

    public static string Describe(CertificateProblem problem) => Texts.Get(problem switch
    {
        CertificateProblem.NoPrivateKey => "Web_CertificateWithoutKey",
        CertificateProblem.Expired => "Web_CertificateExpired",
        _ => "Web_CertificateUnreadable",
    });
}
