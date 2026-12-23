<#
Xyron PC Optimizer build script.
  .\build.ps1                 tests + release exe + preview exe
  .\build.ps1 -SkipTests      only the two exe files
  .\build.ps1 -TestsOnly      only the tests
Needs a .NET SDK (only its C# compiler is used). The result runs on the .NET Framework 4.8 that ships with Windows 10/11.
Exit codes: 0 ok, 1 compile error, 2 test failure, 3 compiler not found.
#>
param([switch]$SkipTests, [switch]$TestsOnly, [string]$SdkRoot)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'

function Find-Compiler {
    $roots = @($SdkRoot, (Join-Path $env:USERPROFILE '.dotnet-sdk'), $env:DOTNET_ROOT, (Join-Path $env:ProgramFiles 'dotnet')) | Where-Object { $_ }
    foreach ($r in $roots) {
        $csc = Get-ChildItem (Join-Path $r 'sdk\*\Roslyn\bincore\csc.dll') -ErrorAction SilentlyContinue | Sort-Object FullName | Select-Object -Last 1
        $dotnet = Join-Path $r 'dotnet.exe'
        if ($csc -and (Test-Path $dotnet)) { return @{ Dotnet = $dotnet; Csc = $csc.FullName } }
    }
    return $null
}

$compiler = Find-Compiler
if (-not $compiler) { Write-Host 'C# compiler not found. Pass -SdkRoot <folder of the .NET SDK>.'; exit 3 }

$refs = @('mscorlib.dll', 'System.dll', 'System.Core.dll', 'System.Web.Extensions.dll', 'System.ServiceProcess.dll', 'System.Management.dll',
          'System.Xml.dll', 'System.Xml.Linq.dll', 'System.Xaml.dll', 'Microsoft.CSharp.dll', 'System.Security.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll',
          'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll') |
    ForEach-Object { '-r:' + (Join-Path $fw $_) }
$common = @('-nologo', '-nostdlib+', '-langversion:7.3', '-platform:x64', '-optimize+', '-debug-', '-deterministic+', '-utf8output', '-warn:4', '-codepage:65001') + $refs

$build = Join-Path $root 'build'
$obj = Join-Path $build 'obj'
New-Item -ItemType Directory -Force $obj | Out-Null

function Invoke-Csc([string[]]$Arguments, [string]$Name) {
    $rsp = Join-Path $obj "$Name.rsp"
    $lines = $Arguments | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }
    [System.IO.File]::WriteAllLines($rsp, [string[]]$lines, (New-Object System.Text.UTF8Encoding $false))
    & $compiler.Dotnet $compiler.Csc '-noconfig' "@$rsp" | Out-Host
    if ($LASTEXITCODE -ne 0) { Write-Host "Compile error: $Name"; exit 1 }
}

$core = @(Get-ChildItem (Join-Path $root 'src\Core'), (Join-Path $root 'src\Catalog'), (Join-Path $root 'src\Modules') -Filter *.cs -Recurse | ForEach-Object FullName)
$ui = @(Get-ChildItem (Join-Path $root 'src\UI') -Filter *.cs -Recurse | ForEach-Object FullName)
$tests = @(Get-ChildItem (Join-Path $root 'tests') -Filter *.cs | ForEach-Object FullName)

if (-not $SkipTests) {
    # Tests are compiled with PREVIEW: the classes that can change the system do not exist in this exe.
    Invoke-Csc ($common + @('-target:exe', '-define:PREVIEW;TESTS', "-out:$(Join-Path $build 'Tests.exe')") + $core + $tests) 'tests'
    # The antivirus may lock a brand new exe for a few seconds while it scans it, so the start is tried again.
    $log = Join-Path $build 'tests.log'
    $proc = $null
    foreach ($try in 1..6) {
        try { $proc = Start-Process (Join-Path $build 'Tests.exe') -ArgumentList ('"' + $root + '"') -NoNewWindow -PassThru -RedirectStandardOutput $log -ErrorAction Stop; break }
        catch { if ($try -eq 6) { Write-Host "Tests.exe could not be started: $($_.Exception.Message)"; exit 2 }; Start-Sleep -Seconds 3 }
    }
    $null = $proc.Handle   # keeps ExitCode available
    if (-not $proc.WaitForExit(180000)) { $proc.Kill(); Write-Host 'Tests timed out.'; exit 2 }
    [System.IO.File]::ReadAllText($log) | Out-Host
    if ($proc.ExitCode -ne 0) { Write-Host 'Tests failed.'; exit 2 }
}
if ($TestsOnly) { exit 0 }

$manifest = [System.IO.File]::ReadAllText((Join-Path $root 'assets\app.manifest'))
$variants = @(
    @{ Name = 'Xyron PC Optimizer.exe'; Level = 'requireAdministrator'; Define = 'RELEASE'; Dir = (Join-Path $root 'dist') },
    @{ Name = 'Preview.exe'; Level = 'asInvoker'; Define = 'PREVIEW'; Dir = $build })
foreach ($v in $variants) {
    New-Item -ItemType Directory -Force $v.Dir | Out-Null
    $m = Join-Path $obj "$($v.Define).manifest"
    [System.IO.File]::WriteAllText($m, $manifest.Replace('__LEVEL__', $v.Level), (New-Object System.Text.UTF8Encoding $false))
    $out = Join-Path $v.Dir $v.Name
    Invoke-Csc ($common + @('-target:winexe', "-define:$($v.Define)", "-out:$out", "-win32manifest:$m", "-win32icon:$(Join-Path $root 'assets\app.ico')",
        "-res:$(Join-Path $root 'src\UI\Main.xaml'),Main.xaml", "-res:$(Join-Path $root 'src\UI\Styles.xaml'),Styles.xaml", "-res:$(Join-Path $root 'src\UI\Mini.xaml'),Mini.xaml", "-res:$(Join-Path $root 'src\UI\Tray.xaml'),Tray.xaml", "-res:$(Join-Path $root 'LICENSE'),LICENSE", "-res:$(Join-Path $root 'NOTICE'),NOTICE", "-res:$(Join-Path $root 'licenses\FR33THY-MIT.txt'),FR33THY-MIT.txt", "-res:$(Join-Path $root 'assets\app.ico'),app.ico") + $core + $ui) $v.Define
    $f = Get-Item $out
    Write-Host ("{0}  {1:N0} KB" -f $f.FullName, ($f.Length / 1KB))
}
exit 0
