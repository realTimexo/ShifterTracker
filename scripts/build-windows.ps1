$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $repo 'src\ShiftTracker\ShiftTracker.csproj'
$version = [regex]::Match((Get-Content $project -Raw), '<Version>([^<]+)</Version>').Groups[1].Value
if (-not $version) { throw 'Could not read the application version from the project file.' }

# Generate the exe icon from assets/icon.png (skipped if the file does not exist)
& (Join-Path $PSScriptRoot 'make-icon.ps1')

$artifacts = Join-Path $repo 'artifacts'
$staging = Join-Path $artifacts 'windows-x64'
$zip = Join-Path $artifacts "ShiftTracker-v$version-win-x64.zip"
$exe = Join-Path $artifacts "ShiftTracker-v$version-win-x64.exe"
New-Item -ItemType Directory -Path $artifacts -Force | Out-Null
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Path $staging -Force | Out-Null

Write-Host "Publishing ShiftTracker $version for Windows x64..."
& dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:PublishTrimmed=false `
    -p:UseAppHost=true `
    -o $staging
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

if (Test-Path $zip) { Remove-Item $zip -Force }
if (Test-Path $exe) { Remove-Item $exe -Force }
Copy-Item (Join-Path $staging 'ShiftTracker.exe') $exe
Copy-Item (Join-Path $repo 'README.md') $staging
Copy-Item (Join-Path $repo 'GETTING-STARTED.txt') $staging
Copy-Item (Join-Path $repo 'CHANGELOG.md') $staging
Copy-Item (Join-Path $repo 'LICENSE') $staging
Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zip -CompressionLevel Optimal

$exeHash = (Get-FileHash -Path $exe -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$exe.sha256" -Value "$exeHash  $(Split-Path $exe -Leaf)" -Encoding ascii
$zipHash = (Get-FileHash -Path $zip -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$zip.sha256" -Value "$zipHash  $(Split-Path $zip -Leaf)" -Encoding ascii
Write-Host "EXE: $exe"
Write-Host "ZIP: $zip"
Write-Host "EXE SHA-256: $exeHash"
Write-Host "ZIP SHA-256: $zipHash"
