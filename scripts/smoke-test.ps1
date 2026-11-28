param(
    [string]$HttpBaseUrl = "http://127.0.0.1:5254",
    [string]$HttpsBaseUrl = "https://127.0.0.1:7254",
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

if (-not [string]::IsNullOrWhiteSpace($LanIp)) {
    $HttpBaseUrl = "http://${LanIp}:5254"
    $HttpsBaseUrl = "https://${LanIp}:7254"
}

Write-Host "=== SmartAttendance Smoke Test ===" -ForegroundColor Cyan
Write-Host "HTTP  Base: $HttpBaseUrl"
Write-Host "HTTPS Base: $HttpsBaseUrl"

# Allow self-signed LAN dev certificate in this PowerShell session
Add-Type @"
using System.Net;
using System.Security.Cryptography.X509Certificates;
public class TrustAllCertsPolicy : ICertificatePolicy {
    public bool CheckValidationResult(ServicePoint srvPoint, X509Certificate certificate, WebRequest request, int certificateProblem) {
        return true;
    }
}
"@
[System.Net.ServicePointManager]::CertificatePolicy = New-Object TrustAllCertsPolicy

$passed = 0
$failed = 0

function Assert-Check {
    param([string]$Name, [bool]$Condition, [string]$Detail = "")
    if ($Condition) {
        Write-Host "[PASS] $Name" -ForegroundColor Green
        $script:passed++
    } else {
        Write-Host "[FAIL] $Name $Detail" -ForegroundColor Red
        $script:failed++
    }
}

function Get-CsrfToken {
    param([string]$Html)
    if ($Html -match 'name="__RequestVerificationToken"[^>]*value="([^"]+)"') {
        return $Matches[1]
    }
    return $null
}

# 1. Anonymous redirects for protected endpoints
foreach ($path in @("/Admin", "/Faculty", "/Student", "/Student/VerifyAttendance?token=TEST")) {
    $resp = Invoke-WebRequest -Uri "$HttpBaseUrl$path" -UseBasicParsing
    $landed = $resp.BaseResponse.ResponseUri.AbsolutePath
    Assert-Check "Anonymous redirect $path" ($resp.StatusCode -eq 200 -and $landed -match "/Account/Login") "Landed=$landed"
}

# 2. Security headers check on /Account/Login
$loginPage = Invoke-WebRequest -Uri "$HttpBaseUrl/Account/Login" -UseBasicParsing
Assert-Check "Security header X-Content-Type-Options" ($loginPage.Headers["X-Content-Type-Options"] -eq "nosniff")
Assert-Check "Security header X-Frame-Options" ($loginPage.Headers["X-Frame-Options"] -eq "SAMEORIGIN")
Assert-Check "Security header Referrer-Policy" ($loginPage.Headers["Referrer-Policy"] -eq "strict-origin-when-cross-origin")

# 3. HTTPS endpoint check
try {
    $httpsLogin = Invoke-WebRequest -Uri "$HttpsBaseUrl/Account/Login" -UseBasicParsing
    Assert-Check "HTTPS endpoint reachable ($HttpsBaseUrl)" ($httpsLogin.StatusCode -eq 200)
} catch {
    Assert-Check "HTTPS endpoint reachable ($HttpsBaseUrl)" $false $_.Exception.Message
}

# 4. Register temporary zz_test_ student, log in, test student pages & negative checks
$testEmail = "zz_test_student_$([DateTimeOffset]::UtcNow.ToUnixTimeSeconds())@example.com"
$testPass = "TestPass@123!"

$regSession = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$regGet = Invoke-WebRequest -Uri "$HttpBaseUrl/Account/Register" -WebSession $regSession -UseBasicParsing
$regToken = Get-CsrfToken $regGet.Content

$regPost = Invoke-WebRequest -Uri "$HttpBaseUrl/Account/Register" -Method Post -WebSession $regSession -UseBasicParsing -Body @{
    __RequestVerificationToken = $regToken
    fullName = "zz_test_Student"
    email = $testEmail
    password = $testPass
    confirmPassword = $testPass
}
Assert-Check "Register zz_test_ student" ($regPost.StatusCode -eq 200)

# Log in as zz_test_ student
$stuSession = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$stuLoginGet = Invoke-WebRequest -Uri "$HttpBaseUrl/Account/Login" -WebSession $stuSession -UseBasicParsing
$stuLoginToken = Get-CsrfToken $stuLoginGet.Content

$stuLoginPost = Invoke-WebRequest -Uri "$HttpBaseUrl/Account/Login" -Method Post -WebSession $stuSession -UseBasicParsing -Body @{
    __RequestVerificationToken = $stuLoginToken
    email = $testEmail
    password = $testPass
}
Assert-Check "Student login succeeds" ($stuLoginPost.BaseResponse.ResponseUri.AbsolutePath -match "/Student")

# Student pages
foreach ($spath in @("/Student/Index", "/Student/Scan", "/Student/History", "/Student/Profile", "/Student/Waiting")) {
    $p = Invoke-WebRequest -Uri "$HttpBaseUrl$spath" -WebSession $stuSession -UseBasicParsing
    Assert-Check "Student page $spath loads" ($p.StatusCode -eq 200)
}

# Role isolation: Student accessing /Admin or /Faculty must be denied (AccessDenied)
foreach ($forbiddenPath in @("/Admin", "/Faculty")) {
    $f = Invoke-WebRequest -Uri "$HttpBaseUrl$forbiddenPath" -WebSession $stuSession -UseBasicParsing
    Assert-Check "Student blocked from $forbiddenPath" ($f.BaseResponse.ResponseUri.AbsolutePath -match "/Account/AccessDenied") "Landed on $($f.BaseResponse.ResponseUri.AbsolutePath)"
}

# Negative QR check: invalid token via VerifyAttendance
$badQr = Invoke-WebRequest -Uri "$HttpBaseUrl/Student/VerifyAttendance?token=zz_test_invalid_token" -WebSession $stuSession -UseBasicParsing
Assert-Check "Invalid QR token rejected cleanly" ($badQr.Content -match "Invalid QR code")

# Negative QR check: SubmitScan JSON endpoint with invalid token + CSRF
$scanPage = Invoke-WebRequest -Uri "$HttpBaseUrl/Student/Scan" -WebSession $stuSession -UseBasicParsing
$scanCsrf = ""
if ($scanPage.Content -match "const csrfToken = '([^']+)'") { $scanCsrf = $Matches[1] }
try {
    Invoke-WebRequest -Uri "$HttpBaseUrl/Student/SubmitScan" -Method Post -WebSession $stuSession -UseBasicParsing -ContentType "application/json" -Headers @{ "RequestVerificationToken" = $scanCsrf } -Body '{"token":"zz_test_bad"}' | Out-Null
    Assert-Check "SubmitScan invalid token returns 400" $false "Returned 200"
} catch {
    $code = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
    Assert-Check "SubmitScan invalid token returns 400" ($code -eq 400) "Got $code"
}

Write-Host ""
Write-Host "Smoke Test Summary: $passed passed, $failed failed." -ForegroundColor $(if ($failed -eq 0) { "Green" } else { "Red" })
Write-Host "NOTE: Clean up temporary user $testEmail if needed." -ForegroundColor Yellow
if ($failed -gt 0) { exit 1 }
