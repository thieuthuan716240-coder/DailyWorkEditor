param(
    [string] $OutputDirectory = (Join-Path $PSScriptRoot 'build')
)

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The .NET Framework C# compiler is unavailable.'
}

[void][IO.Directory]::CreateDirectory($OutputDirectory)
$output = Join-Path $OutputDirectory 'DailyWorkEditor.exe'
$sources = 'Program.cs', 'EditorForm.cs', 'DailyWorkDocument.cs', 'DailyWorkStore.cs',
    'Ui.cs', 'BackupHistory.cs', 'DuplicateLinks.cs', 'LinkChecker.cs', 'EditorTools.cs' |
    ForEach-Object { Join-Path $PSScriptRoot $_ }
$compilerOptions = @(
    '/nologo', '/target:winexe', '/platform:anycpu', '/codepage:65001', '/optimize+', '/warn:4',
    "/out:$output", '/reference:System.Windows.Forms.dll', '/reference:System.Drawing.dll',
    '/reference:Microsoft.CSharp.dll', "/resource:$PSScriptRoot\examples\demo.md,DailyWorkEditor.demo.md",
    "/resource:$PSScriptRoot\examples\demo.en.md,DailyWorkEditor.demo.en.md"
)
& $compiler @compilerOptions @sources
if ($LASTEXITCODE -ne 0) { throw 'Daily Work editor compilation failed.' }
Get-Item -LiteralPath $output
