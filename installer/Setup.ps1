Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

[System.Windows.Forms.Application]::EnableVisualStyles()

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDir = Split-Path -Parent $scriptDir
$defaultInstallDir = Join-Path $env:LOCALAPPDATA "Programs\SoundDock"
$csprojPath = Join-Path $rootDir "src\SoundDock.App\SoundDock.App.csproj"

if (-not (Test-Path $csprojPath)) {
    [System.Windows.Forms.MessageBox]::Show(
        "Project source files were not found. Please extract SoundDock.zip into a folder first, then run Install_SoundDock.bat.",
        "SoundDock — Extract Archive",
        [System.Windows.Forms.MessageBoxButtons]::OK,
        [System.Windows.Forms.MessageBoxIcon]::Warning) | Out-Null
    exit 1
}

$form = New-Object System.Windows.Forms.Form
$form.Text = "SoundDock Setup"
$form.ClientSize = New-Object System.Drawing.Size(560, 510)
$form.StartPosition = "CenterScreen"
$form.FormBorderStyle = "FixedDialog"
$form.MaximizeBox = $false
$form.AutoScaleMode = [System.Windows.Forms.AutoScaleMode]::Dpi
$form.Font = New-Object System.Drawing.Font("Segoe UI", 9.5)

$icoFile = Join-Path $rootDir "src\SoundDock.App\Assets\app.ico"
if (Test-Path $icoFile) {
    $form.Icon = New-Object System.Drawing.Icon($icoFile)
}

$titleLabel = New-Object System.Windows.Forms.Label
$titleLabel.Text = "SoundDock Setup Wizard"
$titleLabel.Font = New-Object System.Drawing.Font("Segoe UI", 13, [System.Drawing.FontStyle]::Bold)
$titleLabel.Location = New-Object System.Drawing.Point(20, 14)
$titleLabel.Size = New-Object System.Drawing.Size(520, 28)
$form.Controls.Add($titleLabel)

$subLabel = New-Object System.Windows.Forms.Label
$subLabel.Text = "Please review the license agreement and disclaimer before continuing:"
$subLabel.Location = New-Object System.Drawing.Point(20, 46)
$subLabel.Size = New-Object System.Drawing.Size(520, 22)
$form.Controls.Add($subLabel)

$licenseBox = New-Object System.Windows.Forms.TextBox
$licenseBox.Multiline = $true
$licenseBox.ReadOnly = $true
$licenseBox.ScrollBars = "Vertical"
$licenseBox.BackColor = [System.Drawing.Color]::White
$licenseBox.Location = New-Object System.Drawing.Point(20, 72)
$licenseBox.Size = New-Object System.Drawing.Size(520, 175)
$licenseBox.Text = @"
MIT LICENSE AND DISCLAIMER OF LIABILITY

1. OPEN SOURCE SOFTWARE
SoundDock is 100% open-source software. The executable is compiled locally on your machine directly from the source files included in this package. It contains no hidden modules, telemetry, or adware.

2. DISCLAIMER OF WARRANTY ("AS IS")
THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.

IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

3. USER RESPONSIBILITY
By installing and running this software, you acknowledge that you do so voluntarily and accept full responsibility for any actions performed using this software.
"@
$form.Controls.Add($licenseBox)

$acceptCheck = New-Object System.Windows.Forms.CheckBox
$acceptCheck.Text = "I have read and accept the license agreement and terms"
$acceptCheck.Location = New-Object System.Drawing.Point(20, 256)
$acceptCheck.Size = New-Object System.Drawing.Size(520, 24)
$form.Controls.Add($acceptCheck)

$startupCheck = New-Object System.Windows.Forms.CheckBox
$startupCheck.Text = "Launch SoundDock automatically at Windows startup"
$startupCheck.Checked = $true
$startupCheck.Location = New-Object System.Drawing.Point(20, 284)
$startupCheck.Size = New-Object System.Drawing.Size(520, 24)
$form.Controls.Add($startupCheck)

$desktopCheck = New-Object System.Windows.Forms.CheckBox
$desktopCheck.Text = "Create a desktop shortcut"
$desktopCheck.Checked = $true
$desktopCheck.Location = New-Object System.Drawing.Point(20, 312)
$desktopCheck.Size = New-Object System.Drawing.Size(520, 24)
$form.Controls.Add($desktopCheck)

$progressBar = New-Object System.Windows.Forms.ProgressBar
$progressBar.Location = New-Object System.Drawing.Point(20, 344)
$progressBar.Size = New-Object System.Drawing.Size(520, 16)
$progressBar.Visible = $false
$form.Controls.Add($progressBar)

$logBox = New-Object System.Windows.Forms.TextBox
$logBox.Multiline = $true
$logBox.ReadOnly = $true
$logBox.ScrollBars = "Vertical"
$logBox.BackColor = [System.Drawing.Color]::FromArgb(245, 245, 245)
$logBox.Font = New-Object System.Drawing.Font("Consolas", 8.5)
$logBox.Location = New-Object System.Drawing.Point(20, 368)
$logBox.Size = New-Object System.Drawing.Size(520, 82)
$logBox.Visible = $false
$form.Controls.Add($logBox)

$statusLabel = New-Object System.Windows.Forms.Label
$statusLabel.Text = ""
$statusLabel.Location = New-Object System.Drawing.Point(20, 467)
$statusLabel.Size = New-Object System.Drawing.Size(220, 24)
$form.Controls.Add($statusLabel)

$cancelBtn = New-Object System.Windows.Forms.Button
$cancelBtn.Text = "Cancel"
$cancelBtn.Location = New-Object System.Drawing.Point(250, 462)
$cancelBtn.Size = New-Object System.Drawing.Size(85, 32)
$cancelBtn.Add_Click({ $form.Close() })
$form.Controls.Add($cancelBtn)

$installBtn = New-Object System.Windows.Forms.Button
$installBtn.Text = "Install && Launch"
$installBtn.Enabled = $false
$installBtn.Location = New-Object System.Drawing.Point(345, 462)
$installBtn.Size = New-Object System.Drawing.Size(195, 32)
$form.Controls.Add($installBtn)

$acceptCheck.Add_CheckedChanged({
    $installBtn.Enabled = $acceptCheck.Checked
})

function Resolve-DotNetPath {
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd -and (Test-Path $cmd.Source)) {
        return $cmd.Source
    }
    $candidates = @(
        (Join-Path $env:ProgramFiles "dotnet\dotnet.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "dotnet\dotnet.exe"),
        (Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe")
    )
    foreach ($path in $candidates) {
        if ($path -and (Test-Path $path)) {
            return $path
        }
    }
    return $null
}

function Invoke-ProcessLive {
    param(
        [string]$FilePath,
        [string]$Arguments,
        [string]$WorkingDirectory = $rootDir
    )

    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $FilePath
    $psi.Arguments = $Arguments
    $psi.WorkingDirectory = $WorkingDirectory
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8

    $proc = New-Object System.Diagnostics.Process
    $proc.StartInfo = $psi
    [void]$proc.Start()

    $outTask = $proc.StandardOutput.ReadToEndAsync()
    $errTask = $proc.StandardError.ReadToEndAsync()

    while (-not $proc.HasExited) {
        [System.Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 80
    }

    $proc.WaitForExit()
    $outText = $outTask.GetAwaiter().GetResult()
    $errText = $errTask.GetAwaiter().GetResult()
    $exitCode = [int]$proc.ExitCode
    $proc.Dispose()

    return @{
        ExitCode = $exitCode
        Output = ($outText + "`r`n" + $errText).Trim()
    }
}

$installBtn.Add_Click({
    $installBtn.Enabled = $false
    $cancelBtn.Enabled = $false
    $acceptCheck.Enabled = $false
    $startupCheck.Enabled = $false
    $desktopCheck.Enabled = $false
    $progressBar.Visible = $true
    $progressBar.Style = "Marquee"
    $logBox.Visible = $true
    $logBox.Text = "Initializing..."

    $env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
    $env:DOTNET_NOLOGO = "1"

    Stop-Process -Name "SoundDock.App" -Force -ErrorAction SilentlyContinue

    $statusLabel.Text = "Checking .NET 8 SDK..."
    [System.Windows.Forms.Application]::DoEvents()

    $dotnetExe = Resolve-DotNetPath
    $hasNet8 = $false
    if ($dotnetExe) {
        $sdks = & $dotnetExe --list-sdks 2>$null
        if ($sdks -match "^8\.") {
            $hasNet8 = $true
        }
    }

    if (-not $hasNet8) {
        $winget = Get-Command winget -ErrorAction SilentlyContinue
        if ($winget) {
            $statusLabel.Text = "Installing .NET 8 SDK..."
            $logBox.Text = "Installing .NET 8 SDK via winget..."
            [System.Windows.Forms.Application]::DoEvents()

            $wgResult = Invoke-ProcessLive -FilePath $winget.Source -Arguments "install Microsoft.DotNet.SDK.8 --silent --accept-package-agreements --accept-source-agreements"
            $env:Path = [System.Environment]::GetEnvironmentVariable("Path", "Machine") + ";" + [System.Environment]::GetEnvironmentVariable("Path", "User")
            $dotnetExe = Resolve-DotNetPath
            if ($dotnetExe) {
                $sdks = & $dotnetExe --list-sdks 2>$null
                if ($sdks -match "^8\.") {
                    $hasNet8 = $true
                }
            }
        }

        if (-not $hasNet8) {
            $progressBar.Visible = $false
            $cancelBtn.Enabled = $true
            $statusLabel.Text = ".NET 8 SDK required"
            [System.Windows.Forms.MessageBox]::Show(
                "Could not locate .NET 8 SDK. The Microsoft download page will now open. Please install .NET 8 SDK and run the installer again.",
                ".NET 8 SDK Required",
                [System.Windows.Forms.MessageBoxButtons]::OK,
                [System.Windows.Forms.MessageBoxIcon]::Information) | Out-Null
            Start-Process "https://dotnet.microsoft.com/download/dotnet/8.0"
            $form.Close()
            return
        }
    }

    $env:DOTNET_ROOT = Split-Path -Parent $dotnetExe

    if (-not (Test-Path $defaultInstallDir)) {
        New-Item -ItemType Directory -Path $defaultInstallDir -Force | Out-Null
    }

    $statusLabel.Text = "Restoring packages..."
    $logBox.Text = "Running dotnet restore..."
    [System.Windows.Forms.Application]::DoEvents()

    $rid = if ($env:PROCESSOR_ARCHITECTURE -eq "ARM64") { "win-arm64" } else { "win-x64" }
    $restoreArgs = "restore `"$csprojPath`" -r $rid --source https://api.nuget.org/v3/index.json"
    $restoreResult = Invoke-ProcessLive -FilePath $dotnetExe -Arguments $restoreArgs -WorkingDirectory $rootDir
    if ($restoreResult.ExitCode -ne 0) {
        $logFile = Join-Path $env:TEMP "SoundDock_install.log"
        Set-Content -Path $logFile -Value $restoreResult.Output -Encoding UTF8
        $progressBar.Visible = $false
        $statusLabel.Text = "Restore failed (code $($restoreResult.ExitCode))"
        $cancelBtn.Enabled = $true
        $installBtn.Enabled = $true
        $errLines = ($restoreResult.Output.Split("`n") | Where-Object { $_.Trim() -ne "" } | Select-Object -Last 10) -join "`r`n"
        $logBox.Text = $errLines
        [System.Windows.Forms.MessageBox]::Show(
            "Failed to restore packages (exit code $($restoreResult.ExitCode)):`r`n`r`n$errLines`r`n`r`nFull log: $logFile",
            "Setup Error",
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Error) | Out-Null
        return
    }

    $statusLabel.Text = "Building SoundDock..."
    $logBox.Text = "Running dotnet publish..."
    [System.Windows.Forms.Application]::DoEvents()

    $publishArgs = "publish `"$csprojPath`" -c Release -r $rid --self-contained false --no-restore -o `"$defaultInstallDir`""
    $buildResult = Invoke-ProcessLive -FilePath $dotnetExe -Arguments $publishArgs -WorkingDirectory $rootDir
    $exePath = Join-Path $defaultInstallDir "SoundDock.App.exe"

    if ($buildResult.ExitCode -ne 0 -or -not (Test-Path $exePath)) {
        $logFile = Join-Path $env:TEMP "SoundDock_install.log"
        Set-Content -Path $logFile -Value $buildResult.Output -Encoding UTF8
        $progressBar.Visible = $false
        $statusLabel.Text = "Build failed (code $($buildResult.ExitCode))"
        $cancelBtn.Enabled = $true
        $installBtn.Enabled = $true
        $errLines = ($buildResult.Output.Split("`n") | Where-Object { $_.Trim() -ne "" } | Select-Object -Last 10) -join "`r`n"
        $logBox.Text = $errLines
        [System.Windows.Forms.MessageBox]::Show(
            "Build failed (exit code $($buildResult.ExitCode)):`r`n`r`n$errLines`r`n`r`nFull log: $logFile",
            "Setup Error",
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Error) | Out-Null
        return
    }

    $wsh = New-Object -ComObject WScript.Shell
    $startMenu = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\SoundDock.lnk"
    $shortcut = $wsh.CreateShortcut($startMenu)
    $shortcut.TargetPath = $exePath
    $shortcut.WorkingDirectory = $defaultInstallDir
    $shortcut.IconLocation = "$exePath,0"
    $shortcut.Save()

    if ($desktopCheck.Checked) {
        $desktopDir = [Environment]::GetFolderPath("Desktop")
        $desktopLink = Join-Path $desktopDir "SoundDock.lnk"
        $dShortcut = $wsh.CreateShortcut($desktopLink)
        $dShortcut.TargetPath = $exePath
        $dShortcut.WorkingDirectory = $defaultInstallDir
        $dShortcut.IconLocation = "$exePath,0"
        $dShortcut.Save()
    }

    if ($startupCheck.Checked) {
        $runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
        Set-ItemProperty -Path $runKey -Name "SoundDock" -Value "`"$exePath`""
    }

    $progressBar.Style = "Continuous"
    $progressBar.Value = 100
    $statusLabel.Text = "Done!"
    $logBox.Text = "Installed to: $defaultInstallDir"
    [System.Windows.Forms.Application]::DoEvents()

    Start-Process -FilePath $exePath -WorkingDirectory $defaultInstallDir

    [System.Windows.Forms.MessageBox]::Show(
        "SoundDock is installed and running! Look for the icon in your system tray near the clock.",
        "Installation Complete",
        [System.Windows.Forms.MessageBoxButtons]::OK,
        [System.Windows.Forms.MessageBoxIcon]::Information) | Out-Null

    $form.Close()
})

[void]$form.ShowDialog()
