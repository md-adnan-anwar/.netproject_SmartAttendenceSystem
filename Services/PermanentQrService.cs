using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.Extensions.Options;
using QRCoder;
using SmartAttendance.Models;

namespace SmartAttendance.Services
{
    public class PermanentQrService
    {
        private readonly AppSettings _appSettings;

        public PermanentQrService(IOptions<AppSettings> appSettings)
        {
            _appSettings = appSettings.Value;
        }

        /// <summary>
        /// Resolves the base URL for QR codes in priority order:
        /// 1. Explicit override passed by caller (if valid http/https absolute URI)
        /// 2. Configured AppSettings:PublicBaseUrl (recommended for production HTTPS)
        /// 3. Detected LAN IPv4 address if current request is localhost (helps mobile testing)
        /// 4. Current HTTP request scheme + host
        /// </summary>
        public string ResolveBaseUrl(HttpRequest request, string? customBaseUrl = null)
        {
            if (TryNormalizeBaseUrl(customBaseUrl, out var normalizedCustom))
            {
                return normalizedCustom;
            }

            if (TryNormalizeBaseUrl(_appSettings.PublicBaseUrl, out var normalizedConfigured) &&
                !IsLoopbackHost(new Uri(normalizedConfigured).Host))
            {
                return normalizedConfigured;
            }

            string hostName = request.Host.Host;
            if (IsLoopbackHost(hostName))
            {
                string? lanIp = GetActiveLanIpv4();
                if (!string.IsNullOrEmpty(lanIp))
                {
                    string portSuffix = request.Host.Port.HasValue ? $":{request.Host.Port.Value}" : string.Empty;
                    return $"{request.Scheme}://{lanIp}{portSuffix}";
                }
            }

            return $"{request.Scheme}://{request.Host}";
        }

        public string? GetStaleIpWarning()
        {
            if (!TryNormalizeBaseUrl(_appSettings.PublicBaseUrl, out var normalized))
            {
                return null;
            }

            string configuredHost = new Uri(normalized).Host;
            if (!IPAddress.TryParse(configuredHost, out _))
            {
                return null;
            }

            string? currentLanIp = GetActiveLanIpv4();
            if (!string.IsNullOrEmpty(currentLanIp) &&
                !string.Equals(configuredHost, currentLanIp, StringComparison.OrdinalIgnoreCase))
            {
                return $"AppSettings:PublicBaseUrl is set to {configuredHost}, but this PC's current Wi-Fi IP is {currentLanIp}.";
            }

            return null;
        }

        private static bool IsLoopbackHost(string hostName)
        {
            return string.Equals(hostName, "localhost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(hostName, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(hostName, "::1", StringComparison.OrdinalIgnoreCase);
        }

        public byte[] GeneratePng(string url, int pixelsPerModule = 10)
        {
            using var qrGenerator = new QRCodeGenerator();
            using var qrCodeData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
            var qrCode = new PngByteQRCode(qrCodeData);
            return qrCode.GetGraphic(pixelsPerModule);
        }

        public string GenerateBase64Png(string url, int pixelsPerModule = 10)
        {
            byte[] pngBytes = GeneratePng(url, pixelsPerModule);
            return Convert.ToBase64String(pngBytes);
        }

        private static bool TryNormalizeBaseUrl(string? raw, out string normalized)
        {
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            if (Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                normalized = uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
                return true;
            }

            return false;
        }

        private static string? GetActiveLanIpv4()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces()
                    .Where(ni =>
                        ni.OperationalStatus == OperationalStatus.Up &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                    .Select(ni => new { Interface = ni, Props = ni.GetIPProperties() })
                    .OrderByDescending(x => x.Props.GatewayAddresses.Any())
                    .ThenByDescending(x => x.Interface.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                    .SelectMany(x => x.Props.UnicastAddresses)
                    .Where(ua => ua.Address.AddressFamily == AddressFamily.InterNetwork &&
                                 !IPAddress.IsLoopback(ua.Address))
                    .Select(ua => ua.Address.ToString())
                    .FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }
    }
}
