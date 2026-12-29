param([switch]$Test, [switch]$WindowTest, [switch]$Stage)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $fx 'csc.exe'
    $common = @(
        '/nologo','/optimize+','/langversion:5','/codepage:65001','/platform:anycpu',
        '/r:System.dll','/r:System.Core.dll','/r:System.Xaml.dll','/r:System.Drawing.dll','/r:Microsoft.CSharp.dll',
        '/r:System.Windows.Forms.dll','/r:System.Runtime.Serialization.dll','/r:System.Web.Extensions.dll',
        "/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",
        '/resource:View.xaml,View.xaml','/resource:Daymark.ico,Daymark.ico','/win32icon:Daymark.ico',
        '/resource:LICENSE,LICENSE','AssemblyInfo.cs',
        'App.cs','Landscape.cs','Planner.cs','Editor.cs','Quota.cs','Store.cs','StartupLink.cs',
        'Appearance.cs','Scenes.cs','Coast.cs','City.cs','QuotaPanel.cs','Focus.cs','FocusView.cs','AiPlanner.cs','PlanView.cs'
    )
    $output = if ($Stage) {'Daymark2.exe'} else {'Daymark.exe'}
    & $compiler /target:winexe "/out:$output" /utf8output @common
    if ($LASTEXITCODE) {throw 'Build failed.'}
    if ($Test -or $WindowTest) {
        $work = Join-Path ([System.IO.Path]::GetTempPath()) ('DaymarkBuild-' + [Guid]::NewGuid().ToString('N'))
        $null = New-Item -ItemType Directory -Path $work
        $suites = @()
        if ($Test) { $suites += 'StartupTest','StoreTest','QuotaTest','UiTest','QuotaPanelTest','FocusTest','AiTest' }
        if ($WindowTest) { $suites += 'WindowTest' }
        foreach ($suite in $suites) {
            $runner = Join-Path $work "$suite.exe"
            & $compiler /target:exe "/out:$runner" "/main:Daymark.$suite" /utf8output @common "tests\$suite.cs"
            if ($LASTEXITCODE) {throw "$suite build failed"}
            & $runner
            if ($LASTEXITCODE) {throw "$suite failed"}
            if ($suite -eq 'WindowTest') {
                & $runner --tray
                if ($LASTEXITCODE) {throw 'Tray startup test failed'}
            }
        }
    }
} finally { Pop-Location }
