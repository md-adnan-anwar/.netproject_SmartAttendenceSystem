param(
    [string]$Ip
)

$ErrorActionPreference = "Stop"

$ProjectDir = Split-Path -Parent $PSScriptRoot
Push-Location $ProjectDir

try {
    if ([string]::IsNullOrWhiteSpace($Ip)) {
        # Detect active LAN IPv4 address (prefer Wi-Fi / Ethernet with a default gateway, ignore VirtualBox/loopback)
        $Ip = [System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() |
            Where-Object {
                $_.OperationalStatus -eq [System.Net.NetworkInformation.OperationalStatus]::Up -and
                $_.NetworkInterfaceType -ne [System.Net.NetworkInformation.NetworkInterfaceType]::Loopback -and
                $_.NetworkInterfaceType -ne [System.Net.NetworkInformation.NetworkInterfaceType]::Tunnel
            } |
            ForEach-Object {
                $props = $_.GetIPProperties()
                $hasGateway = $props.GatewayAddresses.Count -gt 0
                $isWifi = $_.NetworkInterfaceType -eq [System.Net.NetworkInformation.NetworkInterfaceType]::Wireless80211
                foreach ($ua in $props.UnicastAddresses) {
                    if ($ua.Address.AddressFamily -eq [System.Net.Sockets.AddressFamily]::InterNetwork -and
                        -not [System.Net.IPAddress]::IsLoopback($ua.Address) -and
                        $ua.Address.ToString() -notlike '169.254.*') {
                        [PSCustomObject]@{
                            Address = $ua.Address.ToString()
                            Score   = ($(if ($hasGateway) { 10 } else { 0 }) + $(if ($isWifi) { 5 } else { 0 }))
                        }
                    }
                }
            } |
            Sort-Object -Property Score -Descending |
            Select-Object -First 1 -ExpandProperty Address
    }

    if ([string]::IsNullOrWhiteSpace($Ip)) {
        throw "Could not auto-detect LAN IPv4 address. Pass it explicitly: .\scripts\setup-lan-https.ps1 -Ip 192.168.x.x"
    }

    Write-Host "Using LAN IPv4: $Ip" -ForegroundColor Cyan

    $CertDir = Join-Path $ProjectDir ".certs"
    if (-not (Test-Path $CertDir)) {
        New-Item -ItemType Directory -Path $CertDir | Out-Null
    }

    $PfxPath = Join-Path $CertDir "lan-dev.pfx"

    # Generate a random 24-character password for the PFX
    $bytes = New-Object byte[] 18
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $PasswordPlain = [Convert]::ToBase64String($bytes)
    $SecurePassword = ConvertTo-SecureString -String $PasswordPlain -Force -AsPlainText

    # Subject Alternative Names: DNS=localhost + IPAddress=127.0.0.1 + IPAddress=<LAN-IP>
    $sanExtension = "2.5.29.17={text}DNS=localhost&IPAddress=127.0.0.1&IPAddress=$Ip"

    $cert = New-SelfSignedCertificate `
        -Subject "CN=SmartAttendance-LAN-Dev" `
        -CertStoreLocation "Cert:\CurrentUser\My" `
        -KeyAlgorithm RSA `
        -KeyLength 2048 `
        -HashAlgorithm SHA256 `
        -KeyExportPolicy Exportable `
        -NotAfter (Get-Date).AddYears(1) `
        -TextExtension @($sanExtension, "2.5.29.37={text}1.3.6.1.5.5.7.3.1")

    Export-PfxCertificate -Cert $cert -FilePath $PfxPath -Password $SecurePassword | Out-Null

    # Remove from CurrentUser\My store after exporting to PFX (Kestrel reads directly from PFX)
    Remove-Item -Path $cert.PSPath -Force -ErrorAction SilentlyContinue

    # Initialize dotnet user-secrets if not already initialized
    $csprojContent = Get-Content (Join-Path $ProjectDir "SmartAttendance.csproj") -Raw
    if ($csprojContent -notmatch "<UserSecretsId>") {
        Write-Host "Initializing dotnet user-secrets (adds UserSecretsId to SmartAttendance.csproj)..." -ForegroundColor Yellow
        dotnet user-secrets init | Out-Null
    }

    dotnet user-secrets set "Kestrel:Certificates:Default:Path" "$PfxPath" | Out-Null
    dotnet user-secrets set "Kestrel:Certificates:Default:Password" "$PasswordPlain" | Out-Null

    Write-Host ""
    Write-Host "LAN HTTPS certificate created successfully!" -ForegroundColor Green
    Write-Host "  PFX Path : $PfxPath"
    Write-Host "  SANs     : DNS=localhost, IP=127.0.0.1, IP=$Ip"
    Write-Host "  Valid    : 1 year (development/testing only)"
    Write-Host ""
    Write-Host "Next steps:" -ForegroundColor Cyan
    Write-Host "  1. Run: dotnet run --launch-profile lan-https"
    Write-Host "  2. On your phone (same Wi-Fi), open: https://${Ip}:7254"
    Write-Host "  3. In Chrome, tap Advanced -> Proceed to $Ip (unsafe) for the self-signed cert."
}
finally {
    Pop-Location
}
