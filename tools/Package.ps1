param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^(0|[1-9][0-9]*)[.](0|[1-9][0-9]*)[.](0|[1-9][0-9]*)$') {
    throw 'Expected a three-part version.'
}
Push-Location (Split-Path $PSScriptRoot)
try {
    function Invoke-DotnetTool {
        & dotnet @args
        if ($LASTEXITCODE) { throw "dotnet failed with exit code $LASTEXITCODE" }
    }
    $publish = "artifacts/publish/$Version"
    $release = "artifacts/releases/$Version"
    if (Test-Path $publish) { throw "Use a clean publish folder for version $Version." }
    Invoke-DotnetTool tool restore
    Invoke-DotnetTool publish src/RE4RSaveManager/RE4RSaveManager.csproj -c Release -r win-x64 --self-contained false '-p:PublishSingleFile=true' '-p:RestoreLockedMode=true' '-p:DebugType=None' "-p:Version=$Version" -o $publish
    if (Get-ChildItem $publish -File | Where-Object Name -ne 'RE4RSaveManager.exe') { throw 'Unexpected publish contents' }
    $notices = @('LICENSE', 'THIRD-PARTY-NOTICES.txt')
    Copy-Item -LiteralPath $notices -Destination $publish
    Invoke-DotnetTool vpk pack --packId RE4RSaveManager --packTitle RE4RSaveManager --runtime win-x64 --packVersion $Version --packDir $publish --mainExe RE4RSaveManager.exe --icon src/RE4RSaveManager/Assets/Icons/App.ico --outputDir $release --noInst
    $assets = (Get-Content "$release/releases.win.json" -Raw | ConvertFrom-Json).Assets
    $package = "RE4RSaveManager-$Version-full.nupkg"
    if ($assets.Count -ne 1 -or $assets[0].PackageId -cne 'RE4RSaveManager' -or
        $assets[0].Version -cne $Version -or $assets[0].Type -cne 'Full' -or
        $assets[0].FileName -cne $package -or $assets[0].Size -ne (Get-Item "$release/$package").Length -or
        $assets[0].SHA256 -ne (Get-FileHash "$release/$package").Hash) {
        throw 'Release index does not match the full package.'
    }

    function Test-PackageContents($file, $expected, $executable) {
        $zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $file).Path)
        try {
            if (Compare-Object $expected $zip.Entries.FullName -CaseSensitive) {
                throw "Unexpected contents in $file"
            }
            foreach ($notice in $notices) {
                $entry = $executable.Replace('RE4RSaveManager.exe', $notice)
                $stream = $zip.GetEntry($entry).Open()
                try {
                    if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $notice).Hash) {
                        throw "Notice mismatch in $file for $notice"
                    }
                } finally { $stream.Dispose() }
            }
            $stream = $zip.GetEntry($executable).Open()
            try {
                if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash "$publish/RE4RSaveManager.exe").Hash) {
                    throw "Application mismatch in $file"
                }
            } finally { $stream.Dispose() }
        } finally { $zip.Dispose() }
    }
    Test-PackageContents "$release/RE4RSaveManager-win-Portable.zip" @(
        '.portable','RE4RSaveManager.exe','Update.exe','current/RE4RSaveManager.exe','current/sq.version',
        'current/LICENSE','current/THIRD-PARTY-NOTICES.txt'
    ) 'current/RE4RSaveManager.exe'
    Test-PackageContents "$release/$package" @(
        '[Content_Types].xml','RE4RSaveManager.nuspec','setup.ico','_rels/.rels',
        'lib/app/RE4RSaveManager_ExecutionStub.exe','lib/app/RE4RSaveManager.exe',
        'lib/app/sq.version','lib/app/Squirrel.exe',
        'lib/app/LICENSE','lib/app/THIRD-PARTY-NOTICES.txt'
    ) 'lib/app/RE4RSaveManager.exe'
    Write-Host "Verified $Version portable ZIP, full package and release index."
} finally { Pop-Location }
