[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Target,
    [ValidateRange(1, 3600)][int]$TimeoutSeconds = 120
)

$ErrorActionPreference = 'Stop'
$work = $null
$worker = $null
$problem = $null
$identity = $null
$staging = $null
$stagingOwned = $false
try {
    if ($env:OS -ne 'Windows_NT') { throw 'This prototype requires Windows and desktop Visio.' }
    $sourcePath = [IO.Path]::GetFullPath($Source)
    $targetPath = [IO.Path]::GetFullPath($Target)
    if ([IO.Path]::GetExtension($sourcePath) -ine '.vsd' -or
        [IO.Path]::GetExtension($targetPath) -ine '.vsdx') {
        throw 'Source must be .vsd and target must be .vsdx.'
    }
    if (-not [IO.File]::Exists($sourcePath)) { throw "Source does not exist: $sourcePath" }
    if ([IO.File]::Exists($targetPath)) { throw 'Target already exists; the prototype never overwrites files.' }
    if (-not [IO.Directory]::Exists([IO.Path]::GetDirectoryName($targetPath))) {
        throw 'Target directory does not exist.'
    }
    $before = (Get-FileHash -LiteralPath $sourcePath -Algorithm SHA256).Hash
    $work = Join-Path ([IO.Path]::GetTempPath()) ('visio-prototype-' + [Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($work)
    [IO.File]::Copy($sourcePath, (Join-Path $work 'input.vsd'))
    $existing = @(Get-Process VISIO -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })
    @{ ExistingPids = $existing } | ConvertTo-Json -Compress |
        Set-Content -LiteralPath (Join-Path $work 'config.json') -Encoding UTF8
    $workerPath = Join-Path $PSScriptRoot 'visio-prototype-worker.ps1'
    $args = '-NoLogo -NoProfile -NonInteractive -STA -ExecutionPolicy Bypass -File "{0}" -Work "{1}"' -f $workerPath, $work
    $worker = Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -ArgumentList $args -PassThru `
        -RedirectStandardOutput (Join-Path $work 'stdout.txt') -RedirectStandardError (Join-Path $work 'stderr.txt')
    if (-not $worker.WaitForExit($TimeoutSeconds * 1000)) {
        Stop-Process -Id $worker.Id -Force
        $worker.WaitForExit()
        $stage = if (Test-Path -LiteralPath (Join-Path $work 'stage.txt')) {
            (Get-Content -LiteralPath (Join-Path $work 'stage.txt') -Raw).Trim()
        } else { 'before stage reporting' }
        $problem = "Timeout after $TimeoutSeconds seconds at '$stage'; worker stopped."
        if (Test-Path -LiteralPath (Join-Path $work 'version.txt')) {
            $problem += " Visio version: $((Get-Content -LiteralPath (Join-Path $work 'version.txt') -Raw).Trim())."
        }
    }
    $identityPath = Join-Path $work 'visio-process.json'
    if (Test-Path -LiteralPath $identityPath) {
        $identity = Get-Content -LiteralPath $identityPath -Raw | ConvertFrom-Json
        $visio = Get-Process -Id $identity.Id -ErrorAction SilentlyContinue
        if ($null -ne $visio -and $visio.ProcessName -eq 'VISIO' -and
            $visio.StartTime.ToUniversalTime().Ticks.ToString() -eq $identity.StartTicks -and
            $existing -notcontains [int]$identity.Id) {
            if (-not $visio.WaitForExit(10000)) {
                Stop-Process -Id $identity.Id -Force
                $visio.WaitForExit()
                $problem = "$problem Visio process $($identity.Id) required forced termination."
            }
        }
    } elseif ($problem -or $worker.ExitCode -ne 0) {
        $problem = "$problem Visio process identity was not established; check for an orphan manually."
    }
    $stderr = Get-Content -LiteralPath (Join-Path $work 'stderr.txt') -Raw
    if ($worker.ExitCode -ne 0 -and $stderr) { $problem = "$problem Worker failed: $stderr" }
    if ($worker.ExitCode -ne 0 -and -not $problem) { $problem = 'Worker failed without diagnostic output.' }
    if ($problem) { throw $problem }
    $output = Join-Path $work 'output.vsdx'
    if (-not (Test-Path -LiteralPath $output) -or -not (Test-Path -LiteralPath (Join-Path $work 'result.json'))) {
        throw 'Visio did not produce both an output and a result.'
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($output)
    try {
        foreach ($entry in $zip.Entries) {
            $stream = $entry.Open()
            try { $stream.CopyTo([IO.Stream]::Null) } finally { $stream.Dispose() }
        }
        foreach ($name in @('[Content_Types].xml', '_rels/.rels', 'visio/document.xml', 'visio/pages/pages.xml')) {
            $entry = $zip.GetEntry($name)
            if ($null -eq $entry) { throw "Missing VSDX part: $name" }
            $stream = $entry.Open()
            try {
                $xml = New-Object System.Xml.XmlDocument
                $xml.XmlResolver = $null
                $xml.Load($stream)
            } finally { $stream.Dispose() }
        }
    } finally { $zip.Dispose() }
    if ((Get-FileHash -LiteralPath $sourcePath -Algorithm SHA256).Hash -ne $before) {
        throw 'Source hash changed during conversion; output was not published.'
    }
    # Stage in the target directory; Move refuses to replace an existing destination.
    $staging = Join-Path ([IO.Path]::GetDirectoryName($targetPath)) ('.visio-prototype-' + [Guid]::NewGuid().ToString('N') + '.tmp')
    $inputStream = [IO.File]::OpenRead($output)
    try {
        $targetStream = [IO.File]::Open($staging, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        $stagingOwned = $true
        try { $inputStream.CopyTo($targetStream) } finally { $targetStream.Dispose() }
    } finally { $inputStream.Dispose() }
    [IO.File]::Move($staging, $targetPath)
    $stagingOwned = $false
    $result = Get-Content -LiteralPath (Join-Path $work 'result.json') -Raw | ConvertFrom-Json
    Write-Output "Visio $($result.Version); process $($result.ProcessId); VSDX structural check passed: $targetPath"
    Write-Warning 'Experimental: fidelity, macros, and complete VSDX validity are not guaranteed.'
}
catch {
    $problem = $_.Exception.Message
}
finally {
    if ($stagingOwned -and [IO.File]::Exists($staging)) {
        try { [IO.File]::Delete($staging) }
        catch { $problem = "$problem Staging file could not be removed: $staging ($($_.Exception.Message))" }
    }
    if ($null -ne $work -and [IO.Directory]::Exists($work)) {
        try { [IO.Directory]::Delete($work, $true) }
        catch { $problem = "$problem Temporary directory could not be removed: $work ($($_.Exception.Message))" }
    }
}
if ($problem) { Write-Error $problem; exit 1 }
