using System.Security.Cryptography.X509Certificates;

namespace Pelitar.CarShare.Orchestrator;

/// <summary>
/// Self-contained mkcert dev-certificate loader (the orchestrator intentionally
/// does not reference the Infrastructure platform layer). Mirrors
/// Pelitar.CarShare.Infrastructure.Hosting.KestrelExtensions so the orchestrator
/// serves HTTPS with the same trusted ./local/certificates/carshare-dev.pem.
/// </summary>
public static class DevCertificate
{
    private const string CertFileName = "carshare-dev.pem";
    private const string KeyFileName = "carshare-dev-key.pem";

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

        // On Windows a PEM-loaded cert must be round-tripped through PFX for Kestrel.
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
