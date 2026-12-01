param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Target,
    [Parameter(Mandatory = $true)][string]$Work,
    [Parameter(Mandatory = $true)][string]$Cancel,
    [Parameter(Mandatory = $true)][string]$Config
)

$ErrorActionPreference = 'Stop'
$stage = 'Reading process snapshot'
$app = $null
$doc = $null
$checkDoc = $null
$owned = $false
$failure = $null
$version = $null
$identityPath = Join-Path $Work 'visio-process.json'
$resultPath = Join-Path $Work 'result.json'
$errorPath = Join-Path $Work 'error.json'
$stagePath = Join-Path $Work 'stage.txt'

Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class VisioWorkerNative {
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr window, StringBuilder className, int size);
}
'@

function Write-JsonFile([string]$Path, $Value) {
    $Value | ConvertTo-Json -Compress | Set-Content -LiteralPath $Path -Encoding UTF8
}

function Set-Stage([string]$Value) {
    $script:stage = $Value
    Set-Content -LiteralPath $stagePath -Value $Value -Encoding UTF8
}

try {
    Set-Stage $stage
    $configValue = Get-Content -LiteralPath $Config -Raw | ConvertFrom-Json
    $existing = @($configValue.Existing)

    Set-Stage 'Creating Visio COM instance'
    $app = New-Object -ComObject Visio.InvisibleApp

    Set-Stage 'Verifying Visio process identity'
    $window = [IntPtr]([int64]$app.WindowHandle32)
    $processId = [uint32]0
    $className = New-Object System.Text.StringBuilder 256
    if ($window -ne [IntPtr]::Zero) {
        [void][VisioWorkerNative]::GetWindowThreadProcessId($window, [ref]$processId)
        [void][VisioWorkerNative]::GetClassName($window, $className, $className.Capacity)
    }
    if ($window -eq [IntPtr]::Zero -or $processId -eq 0) {
        throw "Cannot resolve the Visio process from its window handle (window=$window, process=$processId, class=$className); no existing process will be touched."
    }

    $visioProcess = Get-Process -Id $processId -ErrorAction Stop
    $startTicks = $visioProcess.StartTime.ToUniversalTime().Ticks.ToString()
    if ($visioProcess.ProcessName -ne 'VISIO' -or
        @($existing | Where-Object { [int]$_.Id -eq [int]$processId }) -or
        @($existing | Where-Object { [string]$_.StartTicks -eq $startTicks })) {
        throw "Visio process $processId was not uniquely created by this worker."
    }
    Write-JsonFile $identityPath @{ Id = [int]$processId; StartTicks = $startTicks }
    $owned = $true

    if (Test-Path -LiteralPath $Cancel) {
        throw 'Visio worker cancellation was requested.'
    }

    Set-Stage 'Reading Visio version'
    $version = [string]$app.Version
    $app.AlertResponse = 7
    $documents = $app.Documents
    try {
        Set-Stage 'Opening VSD'
        $doc = $documents.OpenEx($Source, 202)
        if ($null -eq $doc) { throw 'Visio returned no document for the VSD.' }

        Set-Stage 'Saving VSDX'
        $doc.SaveAs($Target) | Out-Null
        $doc.Close()
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($doc)
        $doc = $null

        Set-Stage 'Reopening saved VSDX in Visio'
        $checkDoc = $documents.OpenEx($Target, 202)
        if ($null -eq $checkDoc -or $checkDoc.Pages.Count -lt 1) {
            throw 'Visio did not reopen the saved VSDX with at least one page.'
        }
        $checkDoc.Close()
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($checkDoc)
        $checkDoc = $null
    }
    finally {
        if ($null -ne $documents) {
            [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($documents)
        }
    }
}
catch {
    $exception = $_.Exception
    $hresult = '0x{0:X8}' -f $exception.HResult
    $failure = @{ Stage = $stage; Message = $exception.Message; HResult = $hresult }
}
finally {
    if ($null -ne $checkDoc) {
        try { $checkDoc.Close() } catch { if ($null -eq $failure) { $failure = @{ Stage = 'Closing validation document'; Message = $_.Exception.Message; HResult = $null } } }
        try { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($checkDoc) } catch {}
    }
    if ($null -ne $doc) {
        try { $doc.Close() } catch { if ($null -eq $failure) { $failure = @{ Stage = 'Closing source document'; Message = $_.Exception.Message; HResult = $null } } }
        try { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($doc) } catch {}
    }
    if ($null -ne $app) {
        if ($owned) {
            try { $app.Quit() } catch { if ($null -eq $failure) { $failure = @{ Stage = 'Quitting Visio'; Message = $_.Exception.Message; HResult = $null } } }
        }
        try { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($app) } catch {}
    }
}

if ($null -ne $failure) {
    Write-JsonFile $errorPath $failure
    [Console]::Error.WriteLine(($failure | ConvertTo-Json -Compress))
    exit 1
}

Write-JsonFile $resultPath @{ Version = $version; ProcessId = [int]$processId; StartTicks = $startTicks }
exit 0
