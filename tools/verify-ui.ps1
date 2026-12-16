param(
    [string]$RepoRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$ScreenshotDir = "",
    [string]$DocsDir = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($ScreenshotDir)) {
    $ScreenshotDir = Join-Path $RepoRoot "tools\captures"
}
if ([string]::IsNullOrWhiteSpace($DocsDir)) {
    $DocsDir = Join-Path $RepoRoot "docs"
}

New-Item -ItemType Directory -Force -Path $ScreenshotDir | Out-Null
New-Item -ItemType Directory -Force -Path $DocsDir | Out-Null

function Invoke-CheckedCmd {
    param([string]$ScriptPath, [string]$Label)
    Write-Host "[BUILD] $Label ($ScriptPath)..."
    & cmd.exe /c "`"$ScriptPath`""
    if ($LASTEXITCODE -ne 0) {
        throw "$Label failed with exit code $LASTEXITCODE"
    }
}

Push-Location $RepoRoot
try {
    # 1. Build preview first (can also refresh icon if needed), then formal, smoke, preview
    Invoke-CheckedCmd (Join-Path $RepoRoot "build.cmd") "build.cmd"
    Invoke-CheckedCmd (Join-Path $RepoRoot "build-smoke.cmd") "build-smoke.cmd"
    Invoke-CheckedCmd (Join-Path $RepoRoot "build-preview.cmd") "build-preview.cmd"

    $requiredFiles = @(
        "LegionMode.exe",
        "LegionModeGui.exe",
        "LegionModeGuiSmoke.exe",
        "tools\LegionModeGuiPreview.exe",
        "assets\legion-mode.ico"
    )
    foreach ($rel in $requiredFiles) {
        $full = Join-Path $RepoRoot $rel
        if (-not (Test-Path $full)) {
            throw "Missing expected build artifact: $full"
        }
        $len = (Get-Item $full).Length
        if ($len -le 0) {
            throw "Empty build artifact: $full"
        }
        Write-Host ("[OK] {0} ({1:N0} bytes)" -f $rel, $len)
    }

    # 2. Verify UI_PREVIEW isolation in formal LegionModeGui.exe (UTF-16LE + UTF-8 check)
    $guiPath = Join-Path $RepoRoot "LegionModeGui.exe"
    $guiBytes = [System.IO.File]::ReadAllBytes($guiPath)
    $utf8Text = [System.Text.Encoding]::ASCII.GetString($guiBytes)
    $utf16Text = [System.Text.Encoding]::Unicode.GetString($guiBytes)

    $forbiddenTokens = @("ApplyPreviewScenario", "RenderPreviewElementToPng", "RunPreview")
    foreach ($tok in $forbiddenTokens) {
        if ($utf8Text.Contains($tok) -or $utf16Text.Contains($tok)) {
            throw "ISOLATION FAILURE: formal LegionModeGui.exe contains preview symbol '$tok'"
        }
    }
    if (-not $utf8Text.Contains("requireAdministrator")) {
        throw "MANIFEST FAILURE: formal LegionModeGui.exe missing requireAdministrator"
    }
    if (-not $utf8Text.Contains("PerMonitorV2")) {
        throw "MANIFEST FAILURE: formal LegionModeGui.exe missing PerMonitorV2"
    }
    Write-Host "[OK] Formal LegionModeGui.exe excludes preview symbols and embeds requireAdministrator + PerMonitorV2."

    # 3. Non-elevated CLI status safety check
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    $isAdmin = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    $cliPath = Join-Path $RepoRoot "LegionMode.exe"
    if (-not $isAdmin) {
        Write-Host "[TEST] Running non-elevated LegionMode.exe status..."
        $cliOut = & $cliPath status 2>&1 | Out-String
        $cliCode = $LASTEXITCODE
        if ($cliCode -ne 3) {
            throw "Expected non-elevated LegionMode.exe status exit code 3, got $cliCode. Output: $cliOut"
        }
        if (-not $cliOut.Contains("Administrator")) {
            throw "Expected admin requirement message in non-elevated output, got: $cliOut"
        }
        Write-Host "[OK] Non-elevated CLI returned exit code 3: $($cliOut.Trim())"
    }
    else {
        Write-Host "[SKIP] Shell is elevated; skipping non-elevated exit-3 check to avoid altering test context."
    }

    # 4. Render all preview states & themes
    $previewExe = Join-Path $RepoRoot "tools\LegionModeGuiPreview.exe"
    $cases = @(
        @{ State = "extreme";    Theme = "dark";  File = "extreme-dark.png" },
        @{ State = "extreme";    Theme = "light"; File = "extreme-light.png" },
        @{ State = "balanced";   Theme = "dark";  File = "balanced-dark.png" },
        @{ State = "balanced";   Theme = "light"; File = "balanced-light.png" },
        @{ State = "mismatch";   Theme = "dark";  File = "mismatch-dark.png" },
        @{ State = "error";      Theme = "dark";  File = "error-dark.png" },
        @{ State = "busy";       Theme = "dark";  File = "busy-dark.png" },
        @{ State = "power-gate"; Theme = "dark";  File = "power-gate-dark.png" },
        @{ State = "settings";   Theme = "dark";  File = "settings-dark.png" },
        @{ State = "settings";   Theme = "light"; File = "settings-light.png" },
        @{ State = "osd";        Theme = "dark";  File = "osd-dark.png" }
    )

    foreach ($c in $cases) {
        $outPng = Join-Path $ScreenshotDir $c.File
        Write-Host "[RENDER] state=$($c.State) theme=$($c.Theme) -> $outPng"
        $proc = Start-Process -FilePath $previewExe -ArgumentList @("--preview-state", $c.State, "--theme", $c.Theme, "--screenshot", $outPng) -Wait -PassThru -NoNewWindow
        if ($proc.ExitCode -ne 0) {
            throw "Preview render failed for $($c.State)/$($c.Theme) with exit $($proc.ExitCode)"
        }
        if (-not (Test-Path $outPng) -or (Get-Item $outPng).Length -le 0) {
            throw "Missing or empty preview PNG: $outPng"
        }
    }

    # 5. Copy curated showcase PNGs to docs/
    $showcaseMap = @{
        "extreme-dark.png"  = "preview-dark.png"
        "extreme-light.png" = "preview-light.png"
        "settings-dark.png" = "preview-settings-dark.png"
        "error-dark.png"    = "preview-error-dark.png"
        "osd-dark.png"      = "preview-osd.png"
    }
    foreach ($srcName in $showcaseMap.Keys) {
        $srcPath = Join-Path $ScreenshotDir $srcName
        $dstPath = Join-Path $DocsDir $showcaseMap[$srcName]
        Copy-Item -Path $srcPath -Destination $dstPath -Force
        Write-Host "[SHOWCASE] $($showcaseMap[$srcName]) updated from $srcName"
    }

    Write-Host "VERIFY_UI_PASS"
}
finally {
    Pop-Location
}
