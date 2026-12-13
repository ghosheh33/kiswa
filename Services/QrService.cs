using QRCoder;

namespace Kiswa.Services;

public class QrService(IConfiguration config)
{
    /// <summary>Base URL printed into QR codes. Set PublicBaseUrl when phones reach the app through a tunnel or LAN IP.</summary>
    public string BaseUrl(HttpRequest req)
    {
        var configured = config["PublicBaseUrl"];
        return string.IsNullOrWhiteSpace(configured)
            ? $"{req.Scheme}://{req.Host}"
            : configured.TrimEnd('/');
    }

    public string DataUri(string text, int pixelsPerModule = 6)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(pixelsPerModule);
        return "data:image/png;base64," + Convert.ToBase64String(png);
    }
}
