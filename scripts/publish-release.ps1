$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$version = [regex]::Match((Get-Content source/Core.cs -Raw), 'Version="([0-9.]+)"').Groups[1].Value
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version' }
$repo = $env:GITHUB_REPOSITORY
if ($repo -ne 'Anumaki/Ocular-Orifice') { throw 'Publishing is restricted to the application repository' }
$setupName = "Ocular-Orifice-$version-Setup.exe"
$setup = Join-Path $root "dist/release/$setupName"
$portable = Join-Path $root "dist/Ocular-Orifice-$version-portable-win64.zip"
$hash = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
# Never advertise a stale build after a concurrent main-branch change.
git fetch origin main
if ($LASTEXITCODE -ne 0) { throw 'Could not fetch release branch' }
if ((git rev-parse origin/main).Trim() -ne $env:GITHUB_SHA) { throw 'Main changed during the build; release stopped' }
$releaseList = & gh release list --repo $repo --limit 100 --json tagName,isDraft
if ($LASTEXITCODE -ne 0) { throw 'Could not list existing releases' }
$existing = @($releaseList | ConvertFrom-Json | Where-Object { $_.tagName -eq $version })
if ($existing.Count -gt 0) {
    if (!$existing[0].isDraft) { throw 'This version is already published; bump the version before publishing again' }
} else {
    & gh release create $version --repo $repo --target $env:GITHUB_SHA --draft --title "Ocular Orifice $version" --notes-file RELEASE-NOTES.md
    if ($LASTEXITCODE -ne 0) { throw 'Draft release creation failed' }
}
& gh release upload $version $setup $portable --repo $repo --clobber
if ($LASTEXITCODE -ne 0) { throw 'Release upload failed' }
$verify = Join-Path $env:RUNNER_TEMP ('ocular-release-'+$env:GITHUB_RUN_ID)
New-Item $verify -ItemType Directory -Force | Out-Null
& gh release download $version --repo $repo --pattern $setupName --dir $verify --clobber
if ($LASTEXITCODE -ne 0) { throw 'Uploaded installer download check failed' }
if ((Get-FileHash (Join-Path $verify $setupName) -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) { throw 'Uploaded installer hash mismatch' }
& gh release edit $version --repo $repo --draft=false --latest
if ($LASTEXITCODE -ne 0) { throw 'Release publication failed' }
$url = "https://github.com/$repo/releases/download/$version/$setupName"
$publicCheck = Join-Path $verify 'public-installer.exe'
Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $publicCheck
if ((Get-FileHash $publicCheck -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) { throw 'Public installer verification failed; update manifest remains unchanged' }
$manifest = [ordered]@{
    version = $version
    setup_url = $url
    sha256 = $hash
    notes = 'Improved video quality selection, low-resolution warning, checked format locking, and safer daily component updates. After installation, update components and retry using Best.'
}
$json = $manifest | ConvertTo-Json
[IO.File]::WriteAllText((Join-Path $root 'latest.json'), $json + "`n", (New-Object Text.UTF8Encoding($false)))
git config user.name 'github-actions[bot]'
git config user.email '41898282+github-actions[bot]@users.noreply.github.com'
git add latest.json
git commit -m "Publish in-app update $version"
if ($LASTEXITCODE -ne 0) { throw 'Manifest commit failed' }
git push origin HEAD:main
if ($LASTEXITCODE -ne 0) { throw 'Manifest push failed; release exists but in-app update is not activated' }
Write-Host "Published $url and activated in-app update $version"
