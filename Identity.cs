using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace LanDrop;

/// <summary>
/// O certificado deste PC, criado aqui mesmo. Ninguem de fora responde por ele: o app do celular so confia porque a
/// impressao dele vem com uma prova feita com a chave do QR code (ver /prova em Server.cs).
/// </summary>
public static class Identity
{
    public static X509Certificate2 Load(string folder)
    {
        var file = Path.Combine(folder, "certificado.pfx");
        if (File.Exists(file))
            try
            {
                var saved = X509CertificateLoader.LoadPkcs12FromFile(file, null);
                if (saved.NotAfter > DateTime.Now.AddDays(30)) return saved;
                saved.Dispose();
            }
            catch (CryptographicException) { } // estragado: faz outro

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=LanDrop", key, HashAlgorithmName.SHA256);
        using var fresh = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(20));
        File.WriteAllBytes(file, fresh.Export(X509ContentType.Pfx));
        return X509CertificateLoader.LoadPkcs12FromFile(file, null); // o Windows so usa em TLS uma chave carregada assim
    }
}
