using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace Pelitar.CarShare.Infrastructure.Hosting;

public static class KestrelExtensions
{
    public const string CertFileName = "carshare-dev.pem";
    public const string KeyFileName = "carshare-dev-key.pem";

    /// <summary>
    /// In Development, configures Kestrel's default HTTPS certificate from the
    /// mkcert-generated PEM under <c>./local/certificates</c>. The directory is
    /// discovered by walking up from the content root, so it works whether the
    /// service is launched standalone or by the orchestrator (no machine-specific
    /// paths). If the cert is absent, the ASP.NET Core dev certificate is used.
    /// </summary>
    public static WebApplicationBuilder UseMkcertDevelopmentCertificate(this WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment())
            return builder;

        var certDir = FindCertificateDirectory(builder.Environment.ContentRootPath);
        if (certDir is null)
            return builder;

        var certPath = Path.Combine(certDir, CertFileName);
        var keyPath = Path.Combine(certDir, KeyFileName);
        if (!File.Exists(certPath) || !File.Exists(keyPath))
            return builder;

        // On Windows, a PEM-loaded cert must be round-tripped through PFX before
        // Kestrel can use it for TLS.
        using var pem = X509Certificate2.CreateFromPemFile(certPath, keyPath);
        var certificate = X509CertificateLoader.LoadPkcs12(pem.Export(X509ContentType.Pfx), password: null);

        builder.WebHost.ConfigureKestrel(options =>
            options.ConfigureHttpsDefaults(https => https.ServerCertificate = certificate));

        return builder;
    }

    private static string? FindCertificateDirectory(string startPath)
    {
        var dir = new DirectoryInfo(startPath);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "local", "certificates");
            if (Directory.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }
        return null;
    }
}
