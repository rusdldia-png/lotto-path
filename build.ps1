param([switch]$Verify)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) {
        $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    }
    New-Item -ItemType Directory -Path build -Force | Out-Null
    $sources = @(Get-ChildItem -LiteralPath src -Filter '*.cs' -File | ForEach-Object { $_.FullName })
    & $compiler /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 /warnaserror+ /out:build\LottoPath.exe /win32icon:src\lotto.ico /resource:data\draws.json,OfficialDraws.json /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll $sources
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    if ($Verify) {
        $proof = Join-Path $PSScriptRoot 'build\verification.txt'
        $process = Start-Process -FilePath 'build\LottoPath.exe' -WorkingDirectory $PSScriptRoot -ArgumentList @('--verify',('"'+$proof+'"')) -WindowStyle Hidden -PassThru -Wait
        if ($process.ExitCode -ne 0) { throw (Get-Content -LiteralPath $proof -Raw -Encoding UTF8) }
        Get-Content -LiteralPath $proof -Encoding UTF8
    }
} finally { Pop-Location }
