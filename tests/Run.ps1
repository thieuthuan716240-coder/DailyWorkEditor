param([string] $OutputDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'build'))
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
[void][IO.Directory]::CreateDirectory($OutputDirectory)
$exe = Join-Path ([IO.Path]::GetFullPath($OutputDirectory)) 'EditorChecks.exe'
$files = 'Program.cs', 'EditorForm.cs', 'DailyWorkDocument.cs', 'DailyWorkStore.cs',
    'Ui.cs', 'BackupHistory.cs', 'DuplicateLinks.cs', 'LinkChecker.cs', 'EditorTools.cs',
    'tests\Checks.cs', 'tests\BackupChecks.cs', 'tests\EditorToolChecks.cs', 'tests\LinkChecks.cs' |
    ForEach-Object { Join-Path $root $_ }
$options = @('/nologo', '/target:exe', '/main:EditorChecks', '/warnaserror+', '/codepage:65001',
    "/out:$exe", '/reference:System.Windows.Forms.dll', '/reference:System.Drawing.dll',
    '/reference:Microsoft.CSharp.dll', "/resource:$root\examples\demo.md,DailyWorkEditor.demo.md",
    "/resource:$root\examples\demo.en.md,DailyWorkEditor.demo.en.md")
& $compiler @options @files
if ($LASTEXITCODE) { throw 'Check compilation failed' }
& $exe
if ($LASTEXITCODE) { throw 'A check failed' }
