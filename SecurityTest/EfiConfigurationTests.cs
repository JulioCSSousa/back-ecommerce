using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace SecurityTest;

public class EfiConfigurationTests
{
    [Fact]
    public void MissingCertificateConfigurationReportsRequiredKeys()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();

        var error = Xunit.Assert.Throws<InvalidOperationException>(() => EfiAuthService.LoadCertificate(configuration));

        Xunit.Assert.Contains("Efi:CertPath", error.Message);
        Xunit.Assert.Contains("Efi:KeyPath", error.Message);
    }

    [Fact]
    public void CertificatePathsAreReadFromConfiguration()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=integration-test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
        var certificatePath = Path.GetTempFileName();
        var keyPath = Path.GetTempFileName();

        try
        {
            File.WriteAllText(certificatePath, certificate.ExportCertificatePem());
            File.WriteAllText(keyPath, key.ExportPkcs8PrivateKeyPem());
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Efi:CertPath"] = certificatePath,
                ["Efi:KeyPath"] = keyPath
            }).Build();

            using var loaded = EfiAuthService.LoadCertificate(configuration);

            Xunit.Assert.Equal(certificate.Thumbprint, loaded.Thumbprint);
            Xunit.Assert.True(loaded.HasPrivateKey);
        }
        finally
        {
            File.Delete(certificatePath);
            File.Delete(keyPath);
        }
    }
}
