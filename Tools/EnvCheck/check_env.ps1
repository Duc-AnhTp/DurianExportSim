$ErrorActionPreference = 'Stop'
$sdks = & dotnet --list-sdks 2>&1
if ($LASTEXITCODE -ne 0 -or -not ($sdks -match '^8\.0\.')) {
    Write-Output ("MISSING_DOTNET8: Can .NET SDK 8.0.x. Hien co: " + ($sdks -join '; '))
    exit 1
}
$dg = Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard -ErrorAction SilentlyContinue
Write-Output ("WDAC_UMCI=" + $dg.UsermodeCodeIntegrityPolicyEnforcementStatus + ";WDAC_CI=" + $dg.CodeIntegrityPolicyEnforcementStatus)
$out = & dotnet run -c Release --project Tools/Tests 2>&1 | Out-String
Write-Output $out
if ($out -match '0x800711C7|Application Control') {
    Write-Output 'WDAC_BLOCKED: Windows Application Control chan chay binary .NET 8. Khong tat bao ve; chuyen sang runner/ky so hop le.'
    exit 2
}
if ($LASTEXITCODE -ne 0 -or ($out -notmatch 'ALL \d+ TESTS PASSED!')) {
    Write-Output ("TESTS_FAILED: exit=" + $LASTEXITCODE)
    exit 1
}
exit 0
