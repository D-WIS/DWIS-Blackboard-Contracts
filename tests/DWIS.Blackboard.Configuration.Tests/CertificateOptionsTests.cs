using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using DWIS.Blackboard.Configuration.Security;

namespace DWIS.Blackboard.Configuration.Tests;

/// <summary>The deployment certificate's files (Appendix E.2, decision D-68), shared by both hosts since M6.3 (note 79).</summary>
public sealed class CertificateOptionsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dwis-cert-" + Guid.NewGuid().ToString("N"));

    public CertificateOptionsTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void The_deployment_certificate_loads_from_its_pem_pair()
    {
        using var made = MakeCertificate("rig-host");
        var options = WritePem(made, "deployment");

        using var loaded = options.Load();

        loaded.HasPrivateKey.Should().BeTrue();
        loaded.Thumbprint.Should().Be(made.Thumbprint);
    }

    [Fact]
    public void The_deployment_certificate_loads_from_an_encrypted_key_with_its_password_file()
    {
        using var made = MakeCertificate("rig-host");
        var certificateFile = Path.Combine(_folder, "enc.crt");
        var keyFile = Path.Combine(_folder, "enc.key");
        var passwordFile = Path.Combine(_folder, "enc.pass");
        File.WriteAllText(certificateFile, made.ExportCertificatePem());
        File.WriteAllText(keyFile, made.GetRSAPrivateKey()!.ExportEncryptedPkcs8PrivateKeyPem("key-secret", new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000)));
        File.WriteAllText(passwordFile, "key-secret\n");
        var options = new CertificateOptions { File = certificateFile, KeyFile = keyFile, KeyPasswordFile = passwordFile };

        using var loaded = options.Load();

        loaded.HasPrivateKey.Should().BeTrue();
        loaded.Thumbprint.Should().Be(made.Thumbprint);
    }

    [Fact]
    public void A_missing_certificate_is_refused_with_the_reason_and_the_hosts_section()
    {
        new CertificateOptions().Invoking(o => o.Load("RealTime:Certificate")).Should().Throw<InvalidOperationException>().WithMessage("*RealTime:Certificate:File*KeyFile*");
        new CertificateOptions().Invoking(o => o.Load("Semantic:Certificate")).Should().Throw<InvalidOperationException>().WithMessage("*Semantic:Certificate:File*");
        new CertificateOptions { File = Path.Combine(_folder, "no.crt"), KeyFile = Path.Combine(_folder, "no.key") }.Invoking(o => o.Load()).Should().Throw<InvalidOperationException>().WithMessage("*no.crt*does not exist*Certificate:File*");
        using var made = MakeCertificate("rig-host");
        using var other = MakeCertificate("rig-host");
        var mismatched = new CertificateOptions { File = WritePem(made, "a").File, KeyFile = WritePem(other, "b").KeyFile };
        mismatched.Invoking(o => o.Load()).Should().Throw<InvalidOperationException>().WithMessage("*could not be read*");
    }

    private CertificateOptions WritePem(X509Certificate2 certificate, string name)
    {
        var certificateFile = Path.Combine(_folder, name + ".crt");
        var keyFile = Path.Combine(_folder, name + ".key");
        File.WriteAllText(certificateFile, certificate.ExportCertificatePem());
        File.WriteAllText(keyFile, certificate.GetRSAPrivateKey()!.ExportPkcs8PrivateKeyPem());
        return new CertificateOptions { File = certificateFile, KeyFile = keyFile };
    }

    /// <summary>A self-signed RSA certificate as an install script would make one: the host name as a subject alternative name.</summary>
    private static X509Certificate2 MakeCertificate(string host)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=DWIS Blackboard test, O=D-WIS", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(host);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, critical: true));
        var start = DateTimeOffset.UtcNow.AddDays(-2);
        using var made = request.CreateSelfSigned(start, start.AddYears(1));
        return X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pkcs12), null, X509KeyStorageFlags.Exportable);
    }
}
