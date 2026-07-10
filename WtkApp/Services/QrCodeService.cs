using Net.Codecrete.QrCodeGenerator;

namespace WtkApp.Services;

public class QrCodeService
{
    /// <summary>
    /// Generates a QR code as SVG string
    /// </summary>
    public string GenerateQRCodeSvg(string content, int moduleSize = 10, string? darkColor = null, string? lightColor = null)
    {
        try
        {
            var qrCode = QrCode.EncodeText(content, QrCode.Ecc.Medium);
            return qrCode.ToSvgString(moduleSize);
        }
        catch
        {
            return string.Empty;
        }
    }
}
