param(
    [string]$LanIp = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($LanIp)) {
    $LanIp = [System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() |
        Where-Object {
            $_.OperationalStatus -eq 'Up' -and
            $_.NetworkInterfaceType -ne 'Loopback' -and
            $_.NetworkInterfaceType -ne 'Tunnel' -and
            $_.Description -notmatch 'VirtualBox|Hyper-V|WSL|VMware|Loopback'
        } |
        ForEach-Object {
            $props = $_.GetIPProperties()
            $hasGw = $props.GatewayAddresses.Count -gt 0
            $props.UnicastAddresses |
                Where-Object { $_.Address.AddressFamily -eq 'InterNetwork' -and -not [System.Net.IPAddress]::IsLoopback($_.Address) } |
                Select-Object @{n='Ip';e={$_.Address.ToString()}}, @{n='HasGw';e={$hasGw}}
        } |
        Sort-Object -Property HasGw -Descending |
        Select-Object -First 1 -ExpandProperty Ip
}

$baseUrl = "http://${LanIp}:5254"
Write-Host "=== Diagnosing Page Load on $baseUrl ===" -ForegroundColor Cyan

function Measure-Url {
    param([string]$Url, [Microsoft.PowerShell.Commands.WebRequestSession]$WebSession = $null)
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $status = 0
    $location = ""
    $content = ""
    $ttfbMs = 0
    try {
        $req = [System.Net.HttpWebRequest]::Create($Url)
        $req.AllowAutoRedirect = $false
        $req.Timeout = 10000
        if ($WebSession) { $req.CookieContainer = $WebSession.Cookies }
        $resp = [System.Net.HttpWebResponse]$req.GetResponse()
        $ttfbMs = $sw.ElapsedMilliseconds
        $status = [int]$resp.StatusCode
        $location = $resp.Headers["Location"]
        $sr = New-Object System.IO.StreamReader($resp.GetResponseStream())
        $content = $sr.ReadToEnd()
        $sr.Close()
        $resp.Close()
    } catch [System.Net.WebException] {
        $ttfbMs = $sw.ElapsedMilliseconds
        $r = $_.Exception.Response
        if ($r) {
            $httpResp = [System.Net.HttpWebResponse]$r
            $status = [int]$httpResp.StatusCode
            $location = $httpResp.Headers["Location"]
            $httpResp.Close()
        }
    } finally {
        $sw.Stop()
    }
    return [pscustomobject]@{
        Url = $Url
        Status = $status
        Location = $location
        TtfbMs = $ttfbMs
        TotalMs = $sw.ElapsedMilliseconds
        Content = $content
    }
}

$targets = @("/Account/StudentLogin", "/css/site.css", "/")
foreach ($t in $targets) {
    $res = Measure-Url -Url "$baseUrl$t"
    Write-Host ("{0,-28} Status={1} TTFB={2}ms Total={3}ms Location={4}" -f $t, $res.Status, $res.TtfbMs, $res.TotalMs, $res.Location)
}

Write-Host ""
Write-Host "--- Resources referenced in /Account/StudentLogin HTML ---" -ForegroundColor Yellow
$loginRes = Measure-Url -Url "$baseUrl/Account/StudentLogin"
$html = $loginRes.Content

$matches = [regex]::Matches($html, '(?:href|src)="([^"]+)"')
$seen = @{}
foreach ($m in $matches) {
    $raw = $m.Groups[1].Value
    if ($raw.StartsWith("#") -or $raw.StartsWith("javascript:") -or $seen.ContainsKey($raw)) { continue }
    $seen[$raw] = $true

    $isExternal = $raw -match '^https?://' -and ($raw -notmatch [regex]::Escape($LanIp))
    $hasBadHost = $raw -match 'localhost|127\.0\.0\.1|https://|:7254'

    if ($raw -match '\.(css|js|ico|png|jpg|woff2?|ttf)(\?|$)' -or $isExternal) {
        $fullUrl = if ($raw.StartsWith("http")) { $raw } elseif ($raw.StartsWith("/")) { "$baseUrl$raw" } else { "$baseUrl/$raw" }
        $r = Measure-Url -Url $fullUrl
        Write-Host ("  {0,-50} Status={1} Total={2}ms External={3} BadHost={4}" -f $raw, $r.Status, $r.TotalMs, $isExternal, $hasBadHost)
    }
}
