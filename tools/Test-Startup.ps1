<#
.SYNOPSIS
  Startet die gebaute EXE wirklich mit Fenster und meldet, wenn dabei etwas schiefgeht.
.DESCRIPTION
  Die Unit-Tests laufen ohne WPF, --validate öffnet kein Fenster. Ein Absturz beim Öffnen fällt nur hier auf.
  "Prozess lebt noch" reicht nicht: Fehler im Fenster fängt die App mit einer Meldung ab und läuft weiter.
  Deshalb zählt pro Start: Fenster mit erwartetem Titel da, kein ERROR im Log, schließt sich mit Exit 0.
  Läuft in Windows PowerShell 5.1 und 7. Die Liste "zuletzt geöffnet" ist danach wieder wie vorher.
.EXAMPLE
  .\tools\Test-Startup.ps1 -Exe .\publish\JsonConfigEditor\JsonConfigEditor.exe
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Exe,
    [int]$TimeoutSeconds = 60,
    # so lange muss das Fenster nach dem Erscheinen ohne Fehler offen bleiben
    [int]$StaySeconds = 3
)
$ErrorActionPreference = 'Stop'

$Exe = (Resolve-Path $Exe).Path
$samples = Join-Path (Split-Path $PSScriptRoot -Parent) 'samples'
$logDir = Join-Path $env:LOCALAPPDATA 'JsonConfigEditor\logs'
$recent = Join-Path $env:APPDATA 'JsonConfigEditor\recent.json'
$temp = Join-Path ([IO.Path]::GetTempPath()) "jce-start-$PID"
New-Item -ItemType Directory -Force $temp | Out-Null

$cases = @(
    @{ Name = 'Editor TestApp'; Title = 'TestApp'; Args = @("`"$samples\testapp\TestApp.editor.json`"", '--user', "`"$temp\testapp.json`"") }
    @{ Name = 'Editor PraxisRecorder'; Title = 'PraxisRecorder'; Args = @("`"$samples\praxisrecorder\appsettings.editor.json`"", '--user', "`"$temp\praxis.json`"") }
    @{ Name = 'Startseite'; Title = 'json-config-editor'; Args = @('--pick') }
)

function Get-LogError([int]$ProcessId) {
    if (-not (Test-Path $logDir)) { return }
    Get-ChildItem $logDir -Filter 'editor-*.log' | Sort-Object LastWriteTime | Select-Object -Last 2 |
        Select-String -Pattern "ERROR \[$ProcessId\]" -Encoding utf8 -Context 0, 12 |
        ForEach-Object { (@($_.Line) + $_.Context.PostContext) -join [Environment]::NewLine }
}

# Gibt den Grund zurück, wenn etwas nicht passt, sonst nichts
function Test-Start($case) {
    $p = Start-Process -FilePath $Exe -ArgumentList $case.Args -PassThru
    $null = $p.Handle # sonst fehlt in PowerShell 5.1 später der Exit-Code
    try {
        $limit = (Get-Date).AddSeconds($TimeoutSeconds)
        while (-not $p.HasExited -and $p.MainWindowHandle -eq [IntPtr]::Zero -and (Get-Date) -lt $limit) {
            Start-Sleep -Milliseconds 200
            $p.Refresh()
        }
        if (-not $p.HasExited) { Start-Sleep -Seconds $StaySeconds; $p.Refresh() }

        $logged = Get-LogError $p.Id
        if ($logged) { return "Fehler im Log: $logged" }
        if ($p.HasExited) { return "beim Start beendet, Exit $($p.ExitCode)" }
        if ($p.MainWindowHandle -eq [IntPtr]::Zero) { return "kein Fenster nach $TimeoutSeconds s" }
        if ($p.MainWindowTitle -notlike "*$($case.Title)*") { return "falscher Fenstertitel '$($p.MainWindowTitle)', erwartet '$($case.Title)'" }

        $null = $p.CloseMainWindow()
        if (-not $p.WaitForExit(15000)) { return 'schließt sich nicht' }
        if ($p.ExitCode -ne 0) { return "Exit $($p.ExitCode) beim Schließen" }
        $logged = Get-LogError $p.Id
        if ($logged) { return "Fehler im Log beim Schließen: $logged" }
    }
    finally {
        if (-not $p.HasExited) { $p.Kill(); $null = $p.WaitForExit(5000) }
    }
}

$hadRecent = Test-Path $recent
if ($hadRecent) { Copy-Item $recent (Join-Path $temp 'recent.json') }
$failed = 0
try {
    foreach ($case in $cases) {
        $problem = Test-Start $case
        if ($problem) { $failed++; Write-Host "FEHLER  $($case.Name): $problem" }
        else { Write-Host "OK      $($case.Name)" }
    }
}
finally {
    if ($hadRecent) { Copy-Item (Join-Path $temp 'recent.json') $recent -Force }
    elseif (Test-Path $recent) { Remove-Item $recent }
    Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue
}
if ($failed) { Write-Host "$failed von $($cases.Count) Starts fehlgeschlagen"; exit 1 }
