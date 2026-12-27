<#
.SYNOPSIS
Starts DTToolKit, opens every page in the navigation menu and fails if any page does not open.

.DESCRIPTION
The script only selects menu items. It never presses a control on a page.
If this PC is missing the DTOS OEM markers, the script writes them for the test and restores the original values afterwards.
Some pages need administrator rights, so run it elevated.
#>
param(
    [Parameter(Mandatory)][string]$ExePath,
    [string]$LogOutput,
    [int]$StartupTimeoutSeconds = 90
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$automation = [System.Windows.Automation.AutomationElement]

# GitHub-hosted runners are plain Windows images. DTToolKit refuses to start
# unless the DTOS OEM markers are present, so seed them for this test only.
$oemKeyPath = 'SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation'
$oemModel = 'DTOS'
$oemManufacturer = 'Mika'
$oemSupportUrl = 'https://dsc.gg/Mika'
$oemValueNames = @('Model', 'Manufacturer', 'SupportURL')
$oemSnapshot = $null

[xml]$window = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $PSScriptRoot '..\DTToolKit\MainWindow.xaml')
$pages = @($window.SelectNodes("//*[local-name()='NavigationViewItem']") |
    ForEach-Object { $_.GetAttribute('Name', 'http://schemas.microsoft.com/winfx/2006/xaml') })
if ($pages.Count -eq 0) { throw 'No menu items were found in MainWindow.xaml.' }

if (Get-Process DTToolKit -ErrorAction SilentlyContinue) { throw 'Close DTToolKit before running this test.' }

$logs = Join-Path $env:LOCALAPPDATA 'DTToolKit\Logs'
$started = Get-Date
$failures = [System.Collections.Generic.List[string]]::new()

function Invoke-OemKey([bool]$writable, [scriptblock]$action) {
    $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey(
        [Microsoft.Win32.RegistryHive]::LocalMachine,
        [Microsoft.Win32.RegistryView]::Registry64)
    $key = $null
    try {
        $key = if ($writable) {
            $base.CreateSubKey($oemKeyPath, $true)
        }
        else {
            $base.OpenSubKey($oemKeyPath, $false)
        }

        return & $action $key
    }
    finally {
        if ($key) { $key.Dispose() }
        $base.Dispose()
    }
}

function Test-DTOSOemMarkers {
    Invoke-OemKey $false {
        param($key)
        if (-not $key) { return $false }

        $model = [string]$key.GetValue('Model')
        $manufacturer = [string]$key.GetValue('Manufacturer')
        $supportUrl = [string]$key.GetValue('SupportURL')
        $models = @('DTOS 10', 'DTOS 11', 'DTOS')
        $urls = @('https://dsc.gg/Mika', 'https://discord.gg/Mika')
        return ($models -contains $model.Trim()) -and
            ($manufacturer.Trim() -eq $oemManufacturer) -and
            ($urls -contains $supportUrl.Trim().TrimEnd('/'))
    }
}

function Save-OemSnapshot {
    Invoke-OemKey $false {
        param($key)
        $snapshot = @{}
        foreach ($name in $oemValueNames) {
            if ($key -and ($key.GetValueNames() -contains $name)) {
                $snapshot[$name] = [string]$key.GetValue($name)
            }
            else {
                $snapshot[$name] = $null
            }
        }

        return $snapshot
    }
}

function Set-DTOSOemMarkers {
    Invoke-OemKey $true {
        param($key)
        if (-not $key) { throw 'Could not open the OEMInformation registry key for writing.' }
        $key.SetValue('Model', $oemModel, [Microsoft.Win32.RegistryValueKind]::String)
        $key.SetValue('Manufacturer', $oemManufacturer, [Microsoft.Win32.RegistryValueKind]::String)
        $key.SetValue('SupportURL', $oemSupportUrl, [Microsoft.Win32.RegistryValueKind]::String)
    }
}

function Restore-OemSnapshot($snapshot) {
    if (-not $snapshot) { return }

    Invoke-OemKey $true {
        param($key)
        if (-not $key) { return }
        foreach ($name in $oemValueNames) {
            if ($null -eq $snapshot[$name]) {
                if ($key.GetValueNames() -contains $name) {
                    $key.DeleteValue($name, $false)
                }
            }
            else {
                $key.SetValue($name, [string]$snapshot[$name], [Microsoft.Win32.RegistryValueKind]::String)
            }
        }
    }
}

function Read-AppLog {
    $file = Get-ChildItem $logs -Filter *.log -ErrorAction SilentlyContinue |
        Where-Object CreationTime -ge $started | Sort-Object CreationTime | Select-Object -Last 1
    if (-not $file) { return @() }
    # The app keeps the file open, so share it for writing.
    $stream = [IO.File]::Open($file.FullName, 'Open', 'Read', 'ReadWrite')
    try { return @(([IO.StreamReader]::new($stream)).ReadToEnd() -split '\r?\n') } finally { $stream.Dispose() }
}

# The splash screen and the main window overlap for a moment, so look in every window of the app.
function Find-MenuItem([string]$name) {
    # WinUI 3 top-level windows can be hosted under a different UIA process
    # node than the process returned by Start-Process. Search UIA globally,
    # then verify the element belongs to this app's process when possible.
    $byId = [System.Windows.Automation.PropertyCondition]::new($automation::AutomationIdProperty, $name)
    $matches = $automation::RootElement.FindAll('Descendants', $byId)
    foreach ($item in $matches) {
        if ($item.Current.ProcessId -eq $app.Id) { return $item }
    }
    if ($matches.Count -eq 1) { return $matches[0] }
}

$app = $null
try {
    if (-not (Test-DTOSOemMarkers)) {
        $oemSnapshot = Save-OemSnapshot
        Set-DTOSOemMarkers
        if (-not (Test-DTOSOemMarkers)) {
            throw 'Could not seed the DTOS OEM markers required for startup.'
        }
    }

    $app = Start-Process -FilePath $ExePath -PassThru
    $deadline = $started.AddSeconds($StartupTimeoutSeconds)
    while (-not (Read-AppLog | Select-String -SimpleMatch 'HomePage loaded' -Quiet)) {
        if (Read-AppLog | Select-String -SimpleMatch 'Blocked startup on unsupported installation' -Quiet) {
            throw 'DTToolKit blocked startup because this PC is not a supported DTOS installation.'
        }
        if ($app.HasExited) { throw "DTToolKit exited during startup with code $($app.ExitCode)." }
        if ((Get-Date) -gt $deadline) { throw "The home page did not load within $StartupTimeoutSeconds seconds." }
        Start-Sleep -Milliseconds 250
    }
    Write-Host ("Home page loaded after {0:N1} s" -f ((Get-Date) - $started).TotalSeconds)

    foreach ($page in $pages) {
        $item = $null
        for ($attempt = 0; -not $item -and $attempt -lt 12; $attempt++) {
            $item = Find-MenuItem $page
            if (-not $item) { Start-Sleep -Milliseconds 250 }
        }
        if (-not $item) { $failures.Add("$page is missing from the menu."); continue }

        $selection = $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
        $selection.Select()
        Start-Sleep -Milliseconds 1000
        if ($app.HasExited) { throw "DTToolKit exited while opening $page with code $($app.ExitCode)." }

        # The app moves the selection back when a page cannot be opened.
        if ($selection.Current.IsSelected) { Write-Host "Opened $page" } else { $failures.Add("$page did not open.") }
    }

    # Give background loading on the last page time to fail.
    Start-Sleep -Seconds 2
    Read-AppLog | Where-Object { $_ -match 'Navigation to \S+ failed|Unhandled exception|\[FATAL\]' } |
        ForEach-Object { $failures.Add($_) }
}
catch {
    $failures.Add($_.Exception.Message)
}
finally {
    if ($app -and -not $app.HasExited) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
    Restore-OemSnapshot $oemSnapshot
    $log = Read-AppLog
    if ($LogOutput) { $log | Set-Content -LiteralPath $LogOutput -Encoding UTF8 }
}

if ($failures.Count -gt 0) {
    $failures | ForEach-Object { Write-Host "FAIL: $_" }
    $log | Select-Object -Last 40 | Write-Host
    exit 1
}
Write-Host "All $($pages.Count) pages opened."
exit 0

