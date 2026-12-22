$ErrorActionPreference = 'SilentlyContinue'
Remove-Item 'HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.ocularorifice.host' -Recurse -Force
Remove-Item 'HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\com.ocularorifice.host' -Recurse -Force
Remove-Item 'HKCU:\Software\Classes\ocularorifice' -Recurse -Force
Write-Host 'Ocular Orifice browser bridge je uklonjen.' -ForegroundColor Green
