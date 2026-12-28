param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version)
$ErrorActionPreference = 'Stop'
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
    Invoke-DotnetTool vpk pack --packId RE4RSaveManager --packTitle RE4RSaveManager --runtime win-x64 --packVersion $Version --packDir $publish --mainExe RE4RSaveManager.exe --icon src/RE4RSaveManager/Assets/Icons/App.ico --outputDir $release --noInst
} finally { Pop-Location }
