# Compile the official Lua source with the runner's Visual C++ tools.
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $cache = Join-Path $PWD '.local/cache/lua-5.4.8'
    $lua = Join-Path $cache 'src/lua.exe'
    if (!(Test-Path $lua)) {
        New-Item .local/cache -ItemType Directory -Force | Out-Null
        $archive = Join-Path $PWD '.local/cache/lua-5.4.8.tar.gz'
        Invoke-WebRequest https://www.lua.org/ftp/lua-5.4.8.tar.gz -OutFile $archive
        if ((Get-FileHash $archive).Hash -ne '4f18ddae154e793e46eeab727c59ef1c0c0c2b744e7b94219710d76f530629ae') {
            throw 'Unexpected Lua archive checksum'
        }
        tar -xzf $archive -C .local/cache
        if ($LASTEXITCODE) { throw 'Lua extraction failed' }
        $vs = & "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer/vswhere.exe" -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
        if (!$vs) { throw 'Visual C++ x64 tools required' }
        Push-Location "$cache/src"
        try {
            $sources = (Get-ChildItem *.c -Exclude luac.c).Name -join ' '
            cmd.exe /d /c "call `"$vs\VC\Auxiliary\Build\vcvars64.bat`" && cl /nologo /O2 /Felua.exe $sources"
            if ($LASTEXITCODE) { throw 'Lua build failed' }
        } finally { Pop-Location }
    }
    & $lua tests/ObserverLayouts.lua
    if ($LASTEXITCODE) { throw 'Observer checks failed' }
} finally { Pop-Location }
