<#
.SYNOPSIS
  One command from Windows to an unsigned iPhone build, ready for Sideloadly.

.DESCRIPTION
  1. Exports the Xcode project from the open Unity Editor (unless -SkipExport).
  2. Zips it and uploads it as a GitHub prerelease asset (keeps the 2 newest, deletes older ones).
  3. Starts the "iOS unsigned build" workflow on a GitHub macOS runner and waits for it.
  4. Downloads Ricoseu-unsigned.ipa into Builds/ipa/.
  Then sign and install it with Sideloadly (Docs/IOS_SIDELOAD.md).

  Needs: the Unity CLI (`unity`), the GitHub CLI (`gh`, signed in), and a GitHub remote with
  .github/workflows/ios-unsigned.yml pushed. Exports through the open Unity Editor if there is
  one, otherwise in batch mode (the project must not be open in another Editor then).

.EXAMPLE
  ./tools/ios-cloud-build.ps1
  ./tools/ios-cloud-build.ps1 -Development   # development build: Unity logs, profiler
  ./tools/ios-cloud-build.ps1 -SkipExport    # reuse Builds/iOS-Xcode as it is
#>
param(
    [switch]$Development,
    [switch]$SkipExport
)

$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$xcodeDir = Join-Path $project 'Builds/iOS-Xcode'
$ipaDir = Join-Path $project 'Builds/ipa'
$workflow = 'ios-unsigned.yml'
$tagPrefix = 'xcode-build-'
$env:Path = [Environment]::GetEnvironmentVariable('Path', 'User') + ';' + $env:Path

function Step($text) { Write-Host "`n== $text" -ForegroundColor Cyan }

Push-Location $project
try {
    $repo = gh repo view --json nameWithOwner --jq .nameWithOwner 2>$null
    if (-not $repo) { throw 'No GitHub repository found for this folder. See Docs/IOS_SIDELOAD.md, "One-time setup".' }
    Write-Host "Repository: $repo"

    if (-not $SkipExport) {
        unity status --project-path $project --format json 2>$null | Out-Null
        if ($LASTEXITCODE -eq 0) {
            Step 'Exporting the Xcode project from the open Unity Editor'
            $dev = if ($Development) { 'true' } else { 'false' }
            $code = "if (UnityEditor.EditorUtility.scriptCompilationFailed) return ""COMPILE FAILED""; return Ricoseu.EditorTools.XcodeExport.Export($dev);"
            $result = unity command script eval --caller plugin --skill unity-pipeline --project-path $project --timeout 1800 -- --code $code --timeout 1800000 2>&1 | Out-String
            Write-Host $result.Trim()
            if ($result -notmatch 'exported to') { throw 'Xcode export failed in the open Editor.' }
        }
        else {
            Step 'Exporting the Xcode project in Unity batch mode (no Editor open)'
            $log = Join-Path ([IO.Path]::GetTempPath()) 'ricoseu-xcode-export.log'
            $extra = if ($Development) { @('-development') } else { @() }
            unity run $project --timeout 3000 -- -executeMethod Ricoseu.EditorTools.XcodeExport.ExportBatch @extra -logFile $log
            if ($LASTEXITCODE -ne 0) { throw "Xcode export failed. Log: $log" }
        }
    }
    if (-not (Test-Path (Join-Path $xcodeDir 'Unity-iPhone.xcodeproj'))) { throw "No Xcode project in $xcodeDir" }

    Step 'Zipping the Xcode project'
    $zip = Join-Path ([IO.Path]::GetTempPath()) 'xcode-project.zip'
    if (Test-Path $zip) { Remove-Item $zip }
    & "$env:SystemRoot\System32\tar.exe" -a -c -f $zip -C $xcodeDir .
    if ($LASTEXITCODE -ne 0) { throw 'Zipping failed' }
    Write-Host ('{0:N0} MB' -f ((Get-Item $zip).Length / 1MB))

    Step 'Uploading it as a GitHub prerelease'
    $tag = $tagPrefix + (Get-Date -Format 'yyyyMMdd-HHmmss')
    gh release create $tag $zip --repo $repo --prerelease --title "Xcode project $tag" `
        --notes 'Temporary input for the iOS unsigned build workflow. Safe to delete.'
    if ($LASTEXITCODE -ne 0) { throw 'Release upload failed' }

    Step 'Starting the macOS build on GitHub Actions'
    $started = (Get-Date).ToUniversalTime()
    gh workflow run $workflow --repo $repo -f release_tag=$tag
    if ($LASTEXITCODE -ne 0) { throw "Could not start the workflow. Is .github/workflows/$workflow pushed to the default branch?" }

    $runId = $null
    for ($i = 0; $i -lt 30 -and -not $runId; $i++) {
        Start-Sleep -Seconds 3
        $runs = gh run list --repo $repo --workflow $workflow --event workflow_dispatch --limit 5 --json databaseId,createdAt | ConvertFrom-Json
        $runId = ($runs | Where-Object { ([datetime]$_.createdAt).ToUniversalTime() -ge $started.AddSeconds(-5) } | Select-Object -First 1).databaseId
    }
    if (-not $runId) { throw 'The workflow run did not appear. Check the Actions tab on GitHub.' }
    Write-Host "Run: https://github.com/$repo/actions/runs/$runId"

    gh run watch $runId --repo $repo --exit-status --interval 15
    if ($LASTEXITCODE -ne 0) { throw "The macOS build failed. Log: gh run view $runId --repo $repo --log-failed" }

    Step 'Downloading the .ipa'
    if (Test-Path $ipaDir) { Remove-Item $ipaDir -Recurse -Force }
    gh run download $runId --repo $repo --name ios-unsigned-ipa --dir $ipaDir
    if ($LASTEXITCODE -ne 0) { throw 'Download failed' }
    $ipa = Get-ChildItem $ipaDir -Filter *.ipa | Select-Object -First 1

    Step 'Removing older Xcode-project prereleases (keeping the newest 2)'
    $old = gh release list --repo $repo --limit 100 --json tagName,createdAt | ConvertFrom-Json |
        Where-Object { $_.tagName.StartsWith($tagPrefix) } |
        Sort-Object { [datetime]$_.createdAt } -Descending | Select-Object -Skip 2
    foreach ($r in $old) { gh release delete $r.tagName --repo $repo --yes --cleanup-tag | Out-Null; Write-Host "deleted $($r.tagName)" }

    Write-Host "`nDone: $($ipa.FullName)" -ForegroundColor Green
    Write-Host 'Install it with Sideloadly: see Docs/IOS_SIDELOAD.md, "Install on your iPhone".'
}
finally {
    Pop-Location
}
