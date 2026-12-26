param(
    [string] $OutputDirectory = (Join-Path $PSScriptRoot 'build')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$OutputDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
& (Join-Path $PSScriptRoot 'Build.ps1') -OutputDirectory $OutputDirectory | Out-Null

# Keep unrelated files such as local notes out of the release.
$files = [ordered]@{
    'DailyWorkEditor.exe' = Join-Path $OutputDirectory 'DailyWorkEditor.exe'
    'LICENSE'             = Join-Path $PSScriptRoot 'LICENSE'
    'README.md'           = Join-Path $PSScriptRoot 'README.md'
    'README.en.md'        = Join-Path $PSScriptRoot 'README.en.md'
    'examples/demo.en.md' = Join-Path $PSScriptRoot 'examples/demo.en.md'
    'examples/editor.en.png' = Join-Path $PSScriptRoot 'examples/editor.en.png'
    'examples/demo.md'    = Join-Path $PSScriptRoot 'examples/demo.md'
    'examples/editor.png' = Join-Path $PSScriptRoot 'examples/editor.png'
}

$zipPath = Join-Path $OutputDirectory 'DailyWorkEditor-windows.zip'
$temporaryZip = Join-Path $OutputDirectory ([IO.Path]::GetRandomFileName())
try {
    $archive = [IO.Compression.ZipFile]::Open($temporaryZip, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($name in $files.Keys) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $files[$name], $name)
        }
    } finally {
        $archive.Dispose()
    }
    Move-Item -LiteralPath $temporaryZip -Destination $zipPath -Force
} finally {
    if (Test-Path -LiteralPath $temporaryZip) {
        Remove-Item -LiteralPath $temporaryZip
    }
}

$sumsPath = Join-Path $OutputDirectory 'SHA256SUMS.txt'
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zipPath).Hash.ToLowerInvariant()
$line = "$hash  $([IO.Path]::GetFileName($zipPath))`n"
[IO.File]::WriteAllText($sumsPath, $line, [Text.Encoding]::ASCII)
Get-Item -LiteralPath $zipPath, $sumsPath
