param([Parameter(Mandatory = $true)][string]$Work)

$ErrorActionPreference = 'Stop'
Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class VisioWindowProcess {
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr window, StringBuilder className, int size);
}
'@

$app = $null
$doc = $null
$owned = $false
$failure = $null
function Set-Stage([string]$stage) {
    Set-Content -LiteralPath (Join-Path $Work 'stage.txt') -Value $stage -Encoding UTF8
}
try {
    $config = Get-Content -LiteralPath (Join-Path $Work 'config.json') -Raw | ConvertFrom-Json
    Set-Stage 'Creating Visio instance'
    $app = New-Object -ComObject Visio.InvisibleApp
    $processId = [uint32]0
    $handle = [IntPtr]([int64]$app.WindowHandle32)
    $className = New-Object System.Text.StringBuilder 256
    if ($handle -ne [IntPtr]::Zero) {
        [void][VisioWindowProcess]::GetWindowThreadProcessId($handle, [ref]$processId)
        [void][VisioWindowProcess]::GetClassName($handle, $className, $className.Capacity)
    }
    if ($processId -eq 0 -or $className.ToString() -ne 'VISIOA') {
        throw "Cannot identify the Visio process (window=$handle, process=$processId, class=$className); refusing to manipulate an unverified instance."
    }
    $process = Get-Process -Id $processId -ErrorAction Stop
    if ($process.ProcessName -ne 'VISIO' -or @($config.ExistingPids) -contains [int]$processId) {
        throw "Visio process $processId is not a verified new instance."
    }
    $identity = @{ Id = [int]$processId; StartTicks = $process.StartTime.ToUniversalTime().Ticks.ToString() }
    $identity | ConvertTo-Json -Compress | Set-Content -LiteralPath (Join-Path $Work 'visio-process.json') -Encoding UTF8
    $owned = $true
    Set-Stage 'Reading version'
    $version = [string]$app.Version
    Set-Content -LiteralPath (Join-Path $Work 'version.txt') -Value $version -Encoding UTF8
    $app.AlertResponse = 7
    $documents = $app.Documents
    try {
        # Open the private copy, hidden, without macros or a recent-files entry.
        Set-Stage 'Opening VSD'
        $doc = $documents.OpenEx((Join-Path $Work 'input.vsd'), 202)
        if ($null -eq $doc) { throw 'Visio returned no document.' }
        Set-Stage 'Saving VSDX'
        $doc.SaveAs((Join-Path $Work 'output.vsdx')) | Out-Null
    }
    finally {
        if ($null -ne $documents) { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($documents) }
    }
    @{ Version = $version; ProcessId = [int]$processId } |
        ConvertTo-Json -Compress | Set-Content -LiteralPath (Join-Path $Work 'result.json') -Encoding UTF8
}
catch {
    $failure = $_.Exception.ToString()
}
finally {
    if ($null -ne $doc) {
        Set-Stage 'Closing document'
        try { $doc.Close() } catch { $failure = "$failure`nDocument close failed: $($_.Exception.Message)" }
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($doc)
    }
    if ($null -ne $app) {
        if ($owned) {
            Set-Stage 'Quitting Visio'
            try { $app.Quit() } catch { $failure = "$failure`nVisio quit failed: $($_.Exception.Message)" }
        }
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($app)
    }
}
if ($failure) {
    [Console]::Error.WriteLine($failure)
    exit 1
}
