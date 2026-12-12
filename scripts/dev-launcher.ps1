#requires -Version 5.1
<#
  Лаунчер ToolSnap для тестування: база (Docker), API, адмін-панель і застосунок на телефоні
  або емуляторі. Запуск: scripts\dev-launcher.cmd (подвійний клік). Опис — README, «Лаунчер».

  -DryRun   лише надрукувати, що було б зроблено.
  -Watchdog службовий режим (сторожовий процес), вручну не запускається.
#>
param(
    [switch]$DryRun,
    [switch]$Watchdog,
    [int]$LauncherPid,
    [string]$LauncherStart
)

$ErrorActionPreference = 'Stop'

$RepoRoot = Split-Path $PSScriptRoot -Parent
$WorkDir = Join-Path $PSScriptRoot '.dev-launcher'
$LogDir = Join-Path $WorkDir 'logs'
$StateFile = Join-Path $WorkDir 'state.json'
$LogFile = Join-Path $LogDir 'launcher.log'

$ApiPort = 5029
$ApiHealthUrl = "http://127.0.0.1:$ApiPort/health/ready"

$script:Ui = $false          # чи крутити цикл повідомлень WinForms під час очікування
$script:Abort = $false       # користувач закрив вікно під час довгої дії

# ─────────────────────────── Загальні функції ───────────────────────────

function Write-Log([string]$Text) {
    $line = '{0:yyyy-MM-dd HH:mm:ss} [{1}] {2}{3}' -f (Get-Date), $PID, $Text, [Environment]::NewLine
    foreach ($try in 1..3) {
        try { [IO.File]::AppendAllText($LogFile, $line, [Text.Encoding]::UTF8); return }
        catch { [Threading.Thread]::Sleep(100) }
    }
}

function Wait-Ui([int]$Milliseconds) {
    $until = (Get-Date).AddMilliseconds($Milliseconds)
    do {
        if ($script:Ui) { [Windows.Forms.Application]::DoEvents() }
        [Threading.Thread]::Sleep(50)
    } while ((Get-Date) -lt $until)
}

# Крок очікування, що не губить натискань. У потоці вікна не можна вживати Start-Sleep (у PS 5.1
# це кероване очікування), WaitForExit, Task.Wait і синхронний HTTP: під час таких очікувань
# Windows сама вибирає повідомлення вікна, і натискання на хрестик зникає. Лише Thread.Sleep.
function Step-Ui {
    if ($script:Ui) { [Windows.Forms.Application]::DoEvents() }
    [Threading.Thread]::Sleep(30)
}

function Assert-NotAborted {
    if ($script:Abort) { throw 'Перервано користувачем.' }
}

# Запускає консольну утиліту без вікна й повертає код виходу та вивід.
function Invoke-Tool([string]$File, [string[]]$Arguments, [int]$TimeoutSec = 60) {
    $psi = New-Object Diagnostics.ProcessStartInfo
    $psi.FileName = $File
    $psi.Arguments = ($Arguments | ForEach-Object { if ($_ -match '[\s{}&|<>^]') { '"' + $_ + '"' } else { $_ } }) -join ' '
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $process = [Diagnostics.Process]::Start($psi)
    $out = $process.StandardOutput.ReadToEndAsync()
    $err = $process.StandardError.ReadToEndAsync()
    $until = (Get-Date).AddSeconds($TimeoutSec)
    while (-not $process.HasExited) {
        Step-Ui
        if ((Get-Date) -gt $until) {
            try { $process.Kill() } catch { }
            return [pscustomobject]@{ Code = -1; Out = "Перевищено час очікування ($TimeoutSec с)." }
        }
    }
    $text = ''
    $until = (Get-Date).AddSeconds(3)
    while (-not ($out.IsCompleted -and $err.IsCompleted) -and (Get-Date) -lt $until) { Step-Ui }
    if ($out.IsCompleted -and $err.IsCompleted) {
        $text = ($out.Result + $err.Result).Trim()
    }
    return [pscustomobject]@{ Code = $process.ExitCode; Out = $text }
}

function Test-PortListening([int]$Port) {
    $listeners = [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
    return [bool]($listeners | Where-Object { $_.Port -eq $Port })
}

function Get-HttpBody([string]$Url) {
    try {
        $request = [Net.WebRequest]::Create($Url)
        $request.Proxy = $null
        $task = $request.GetResponseAsync()
        $until = (Get-Date).AddMilliseconds(3000)
        while (-not $task.IsCompleted) {
            if ((Get-Date) -gt $until) { $request.Abort(); return $null }
            Step-Ui
        }
        $response = $task.Result
        try { return (New-Object IO.StreamReader($response.GetResponseStream())).ReadToEnd() }
        finally { $response.Close() }
    } catch { return $null }
}

function Get-StartStamp([Diagnostics.Process]$Process) {
    return $Process.StartTime.ToUniversalTime().Ticks.ToString()
}

# Чи живий саме той процес (PID міг дістатися іншому, тому звіряємо час запуску).
function Get-OwnProcess([int]$Id, [string]$Start) {
    $process = Get-Process -Id $Id -ErrorAction SilentlyContinue
    if (-not $process) { return $null }
    try { if ((Get-StartStamp $process) -eq $Start) { return $process } } catch { }
    return $null
}

# ─────────────────────────── Стан і очищення ───────────────────────────

function New-State {
    $me = Get-Process -Id $PID
    return [pscustomobject]@{
        LauncherPid             = $PID
        LauncherStart           = Get-StartStamp $me
        Docker                  = $null
        Adb                     = $null
        Container               = $null
        ContainerStartedByUs    = $false
        Package                 = $null
        Processes               = @()   # @{ Name; Pid; Start }
        Devices                 = @()   # @{ Serial; ReverseAdded; AppStarted }
        Emulators               = @()   # серійні номери емуляторів, які запустив лаунчер
        Connected               = @()   # бездротові пристрої, які підключив лаунчер
    }
}

function Save-State {
    $json = $script:State | ConvertTo-Json -Depth 5
    [IO.File]::WriteAllText($StateFile, $json, [Text.Encoding]::UTF8)
}

function Read-State {
    if (-not (Test-Path $StateFile)) { return $null }
    try { return Get-Content $StateFile -Raw -Encoding UTF8 | ConvertFrom-Json } catch {
        Write-Log "Файл стану пошкоджений: $($_.Exception.Message)"
        return $null
    }
}

# Запуск поза Job Object і поза деревом процесів лаунчера (через WMI): такий процес переживе
# завершення лаунчера. Повертає код WMI (0 — запущено).
function Start-Detached([string]$CommandLine, [switch]$Visible) {
    $window = [uint16]0
    if ($Visible) { $window = [uint16]1 }
    return (Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{
            CommandLine               = $CommandLine
            ProcessStartupInformation = (New-CimInstance -ClassName Win32_ProcessStartup -ClientOnly -Property @{ ShowWindow = $window })
        }).ReturnValue
}

# adb сам запускає фоновий сервер. Запускаємо його поза Job Object, щоб він не загинув
# разом із лаунчером (ним можуть користуватися Android Studio тощо).
function Start-AdbServer([string]$Adb) {
    if (Test-PortListening 5037) { return }
    $code = Start-Detached "`"$Adb`" start-server"
    if ($code -ne 0) { Write-Log "Не вдалося запустити adb-сервер (код $code)." }
    foreach ($i in 1..50) { if (Test-PortListening 5037) { return }; Wait-Ui 200 }
}

function Invoke-CleanupStep([string]$Title, [scriptblock]$Action) {
    try {
        $result = & $Action
        Write-Log "Очищення: $Title — $(if ($result -and $result.Code -ne 0) { "код $($result.Code): $($result.Out)" } else { 'виконано' })"
    } catch {
        Write-Log "Очищення: $Title — помилка: $($_.Exception.Message)"
    }
}

# Ідемпотентне очищення за файлом стану. $OwnerPid — для сторожа: чужий стан не чіпати.
function Invoke-Cleanup([int]$OwnerPid = 0) {
    $mutex = New-Object Threading.Mutex($false, 'Global\ToolSnapDevLauncher.Cleanup')
    try {
        try { [void]$mutex.WaitOne(180000) } catch [Threading.AbandonedMutexException] { }
        $state = Read-State
        if (-not $state) { return }
        if ($OwnerPid -and $state.LauncherPid -ne $OwnerPid) { return }
        Write-Log "Очищення: початок (лаунчер PID $($state.LauncherPid))."

        $devices = @($state.Devices | Where-Object { $_ })
        $emulators = @($state.Emulators | Where-Object { $_ })
        $connected = @($state.Connected | Where-Object { $_ })
        if ($state.Adb -and ($devices.Count -or $emulators.Count -or $connected.Count)) {
            Invoke-CleanupStep 'adb-сервер' { Start-AdbServer $state.Adb }
            foreach ($device in $devices) {
                if ($device.AppStarted) {
                    Invoke-CleanupStep "зупинка застосунку на $($device.Serial)" {
                        Invoke-Tool $state.Adb @('-s', $device.Serial, 'shell', 'am', 'force-stop', $state.Package) 20
                    }
                }
                if ($device.ReverseAdded) {
                    Invoke-CleanupStep "adb reverse --remove на $($device.Serial)" {
                        Invoke-Tool $state.Adb @('-s', $device.Serial, 'reverse', '--remove', "tcp:$ApiPort") 20
                    }
                }
            }
            foreach ($serial in $emulators) {
                Invoke-CleanupStep "закриття емулятора $serial" { Invoke-Tool $state.Adb @('-s', $serial, 'emu', 'kill') 20 }
            }
            foreach ($address in $connected) {
                Invoke-CleanupStep "adb disconnect $address" { Invoke-Tool $state.Adb @('disconnect', $address) 20 }
            }
        }

        foreach ($item in @($state.Processes | Where-Object { $_ })) {
            if (Get-OwnProcess $item.Pid $item.Start) {
                Invoke-CleanupStep "зупинка «$($item.Name)» (PID $($item.Pid))" {
                    Invoke-Tool 'taskkill.exe' @('/T', '/F', '/PID', "$($item.Pid)") 30
                }
            }
        }

        if ($state.ContainerStartedByUs -and $state.Docker) {
            Invoke-CleanupStep "docker stop $($state.Container)" { Invoke-Tool $state.Docker @('stop', $state.Container) 90 }
        }

        Remove-Item $StateFile -Force
        Write-Log 'Очищення: завершено.'
    } finally {
        try { $mutex.ReleaseMutex() } catch { }
        $mutex.Dispose()
    }
}

# ─────────────────────────── Сторожовий процес ───────────────────────────

New-Item -ItemType Directory -Force -Path $LogDir | Out-Null

if ($Watchdog) {
    try {
        Write-Log "Сторож: стежу за лаунчером PID $LauncherPid."
        $launcher = Get-OwnProcess $LauncherPid $LauncherStart
        if ($launcher) { $launcher.WaitForExit() }
        Invoke-Cleanup -OwnerPid $LauncherPid
        Write-Log 'Сторож: завершив роботу.'
    } catch {
        Write-Log "Сторож: помилка: $($_.Exception.Message)"
    }
    exit 0
}

# ─────────────────────────── Налаштування ───────────────────────────

function Get-Config {
    $config = @{
        adminPath   = '..\ToolSnap.Admin'
        flutterPath = '..\ToolSnap.Flutter'
        androidSdk  = ''
        container   = 'toolsnap-db'
        dbUser      = 'postgres'
        adminPort   = 5173
    }
    $local = Join-Path $PSScriptRoot 'dev-launcher.local.json'
    if (Test-Path $local) {
        $json = Get-Content $local -Raw -Encoding UTF8 | ConvertFrom-Json
        foreach ($property in $json.PSObject.Properties) {
            if ($config.ContainsKey($property.Name) -and "$($property.Value)") { $config[$property.Name] = $property.Value }
        }
    }
    foreach ($key in 'adminPath', 'flutterPath') {
        if (-not [IO.Path]::IsPathRooted($config[$key])) {
            $config[$key] = [IO.Path]::GetFullPath((Join-Path $RepoRoot $config[$key]))
        }
    }
    return $config
}

function Find-Command([string]$Name) {
    $command = Get-Command $Name -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($command) { return $command.Source }
    return $null
}

function Find-AndroidSdk {
    $candidates = @($Config.androidSdk)
    $properties = Join-Path $Config.flutterPath 'android\local.properties'
    if (Test-Path $properties) {
        $line = Get-Content $properties | Where-Object { $_ -match '^sdk\.dir=' } | Select-Object -First 1
        if ($line) { $candidates += $line.Substring(8).Replace('\\', '\').Replace('\:', ':') }
    }
    $candidates += $env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, (Join-Path $env:LOCALAPPDATA 'Android\Sdk')
    foreach ($path in $candidates) {
        if ($path -and (Test-Path (Join-Path $path 'platform-tools\adb.exe'))) { return $path }
    }
    return $null
}

function Get-PackageName {
    foreach ($file in 'android\app\build.gradle.kts', 'android\app\build.gradle') {
        $path = Join-Path $Config.flutterPath $file
        if (-not (Test-Path $path)) { continue }
        $text = Get-Content $path -Raw -Encoding UTF8
        if ($text -match 'applicationId\s*=?\s*["'']([\w.]+)["'']') {
            $id = $Matches[1]
            $namespace = $id
            if ($text -match 'namespace\s*=?\s*["'']([\w.]+)["'']') { $namespace = $Matches[1] }
            return [pscustomobject]@{ Id = $id; Activity = "$id/$namespace.MainActivity" }
        }
    }
    throw 'Не знайдено applicationId у android\app\build.gradle(.kts).'
}

function Get-Avds {
    if (-not $Emulator) { return @() }
    $result = Invoke-Tool $Emulator @('-list-avds') 30
    return @($result.Out -split '\r?\n' | Where-Object { $_ -match '^[\w.\-]+$' })
}

$Config = Get-Config
$Docker = Find-Command 'docker.exe'
$Dotnet = Find-Command 'dotnet.exe'
$Npm = Find-Command 'npm.cmd'
$Flutter = Find-Command 'flutter.bat'
$Sdk = Find-AndroidSdk
$Adb = $null
$Emulator = $null
if ($Sdk) {
    $Adb = Join-Path $Sdk 'platform-tools\adb.exe'
    if (Test-Path (Join-Path $Sdk 'emulator\emulator.exe')) { $Emulator = Join-Path $Sdk 'emulator\emulator.exe' }
}
# Скрізь 127.0.0.1, а не localhost: на деяких машинах IPv6 loopback (::1) не приймає з'єднання,
# а Vite й .NET типово пробують саме його.
$AdminUrl = "http://127.0.0.1:$($Config.adminPort)/"
$AdminArgs = "run dev -- --host 127.0.0.1 --port $($Config.adminPort) --strictPort"
$ApkPath = Join-Path $Config.flutterPath 'build\app\outputs\flutter-apk\app-debug.apk'
$BuildArgs = "build apk --debug --dart-define=API_BASE_URL=http://127.0.0.1:$ApiPort"

# ─────────────────────────── Сухий запуск ───────────────────────────

if ($DryRun) {
    try { [Console]::OutputEncoding = [Text.Encoding]::UTF8 } catch { }
    function Show-Value($Name, $Value) { '  {0,-18} {1}' -f $Name, $(if ($Value) { $Value } else { '(не знайдено)' }) }
    'СУХИЙ ЗАПУСК: нічого не запускається і не змінюється.'
    ''
    'Знайдено:'
    Show-Value 'репозиторій' $RepoRoot
    Show-Value 'адмінка' $(if (Test-Path (Join-Path $Config.adminPath 'package.json')) { $Config.adminPath })
    Show-Value 'Flutter-проєкт' $(if (Test-Path (Join-Path $Config.flutterPath 'pubspec.yaml')) { $Config.flutterPath })
    Show-Value 'docker' $Docker
    Show-Value 'dotnet' $Dotnet
    Show-Value 'npm' $Npm
    Show-Value 'flutter' $Flutter
    Show-Value 'Android SDK' $Sdk
    Show-Value 'пакет застосунку' $(try { (Get-PackageName).Id } catch { $null })
    Show-Value 'емулятори (AVD)' ((Get-Avds) -join ', ')
    ''
    'Зараз:'
    if ($Docker) {
        $inspect = Invoke-Tool $Docker @('inspect', '-f', '{{.State.Running}}', $Config.container) 20
        if ($inspect.Code -ne 0) { "  контейнер $($Config.container): недоступний (Docker не запущений або контейнера немає)" }
        else { "  контейнер $($Config.container): $(if ($inspect.Out -eq 'true') { 'працює' } else { 'зупинений' })" }
    }
    "  порт $ApiPort (API): $(if (Test-PortListening $ApiPort) { 'зайнятий' } else { 'вільний' })"
    "  порт $($Config.adminPort) (адмінка): $(if (Test-PortListening $Config.adminPort) { 'зайнятий' } else { 'вільний' })"
    "  файл стану попереднього запуску: $(if (Test-Path $StateFile) { 'є' } else { 'немає' })"
    ''
    'Було б зроблено:'
    '  1. Перевірка, що лаунчер не запущений двічі; очищення залишків; Job Object і сторожовий процес.'
    "  2. docker start $($Config.container) (лише якщо не працює); очікування pg_isready."
    "  3. dotnet run --project src/Api --launch-profile https; очікування $ApiHealthUrl."
    "  4. npm $AdminArgs у $($Config.adminPath); відкрити $AdminUrl"
    '  5. Вікно вибору: емулятор / телефон по Wi-Fi (QR) / підключений телефон / нічого.'
    "  6. adb reverse tcp:$ApiPort tcp:$ApiPort; flutter $BuildArgs; adb install -r; adb shell am start."
    'Під час завершення: am force-stop, reverse --remove, emu kill і disconnect (лише своє),'
    'taskkill /T /PID для своїх процесів, docker stop — лише якщо контейнер запустив лаунчер.'
    exit 0
}

# ─────────────────────────── Інтерфейс ───────────────────────────

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()

function Show-Message([string]$Text) {
    [void][Windows.Forms.MessageBox]::Show($Text, 'Лаунчер ToolSnap')
}

$single = New-Object Threading.Mutex($false, 'Global\ToolSnapDevLauncher')
$acquired = $false
try { $acquired = $single.WaitOne(0) } catch [Threading.AbandonedMutexException] { $acquired = $true }
if (-not $acquired) {
    Show-Message 'Лаунчер уже запущений. Скористайтеся відкритим вікном.'
    exit 1
}

# Лаунчер вміщує в Job Object самого себе: усі нащадки (dotnet, node, emulator, gradle…)
# потрапляють туди ж і гинуть разом із ним, хоч би як його завершили.
Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

public static class ToolSnapJob
{
    [StructLayout(LayoutKind.Sequential)]
    struct BasicLimits
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct IoCounters { public ulong A, B, C, D, E, F; }

    [StructLayout(LayoutKind.Sequential)]
    struct ExtendedLimits
    {
        public BasicLimits Basic;
        public IoCounters Io;
        public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr CreateJobObject(IntPtr attributes, string name);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref ExtendedLimits info, int length);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    // Дескриптор не успадковується і навмисно не закривається: його закриє Windows,
    // коли процес лаунчера зникне.
    static IntPtr handle;

    public static void Enter()
    {
        handle = CreateJobObject(IntPtr.Zero, null);
        if (handle == IntPtr.Zero) throw new Win32Exception();
        var info = new ExtendedLimits();
        info.Basic.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        if (!SetInformationJobObject(handle, 9, ref info, Marshal.SizeOf(info))) throw new Win32Exception();
        if (!AssignProcessToJobObject(handle, Process.GetCurrentProcess().Handle)) throw new Win32Exception();
    }
}
'@

$form = New-Object Windows.Forms.Form
$form.SuspendLayout()
$form.AutoScaleDimensions = New-Object Drawing.SizeF(96, 96)
$form.AutoScaleMode = 'Dpi'
$form.Text = 'Лаунчер ToolSnap'
$form.ClientSize = New-Object Drawing.Size(560, 520)
$form.FormBorderStyle = 'FixedSingle'
$form.MaximizeBox = $false
$form.StartPosition = 'CenterScreen'
$form.Font = New-Object Drawing.Font('Segoe UI', 9)

function Add-Control($Parent, [string]$Type, [int]$X, [int]$Y, [int]$W, [int]$H, [string]$Text = '') {
    $control = New-Object "Windows.Forms.$Type"
    $control.Location = New-Object Drawing.Point($X, $Y)
    $control.Size = New-Object Drawing.Size($W, $H)
    if ($Text) { $control.Text = $Text }
    $Parent.Controls.Add($control)
    return $control
}

$stateBox = Add-Control $form 'GroupBox' 12 8 536 132 'Стан'
$StatusLabels = @{}
$row = 24
foreach ($item in @(@('db', 'Контейнер бази'), @('api', 'API'), @('admin', 'Адмінка'), @('device', 'Пристрій'))) {
    [void](Add-Control $stateBox 'Label' 12 $row 110 20 $item[1])
    $StatusLabels[$item[0]] = Add-Control $stateBox 'Label' 126 $row 270 20
    $row += 26
}
$openAdmin = Add-Control $stateBox 'Button' 402 72 122 28 'Відкрити адмінку'

$phoneBox = Add-Control $form 'GroupBox' 12 146 536 190 'Телефон'
$radioEmulator = Add-Control $phoneBox 'RadioButton' 12 22 510 22 'Емулятор Android'
$radioWifi = Add-Control $phoneBox 'RadioButton' 12 46 510 22 'Телефон по Wi-Fi (QR)'
$radioDevice = Add-Control $phoneBox 'RadioButton' 12 70 510 22 'Телефон уже підключено (USB або Wi-Fi)'
$radioNone = Add-Control $phoneBox 'RadioButton' 12 94 510 22 'Нічого не піднімати'
$radioNone.Checked = $true
$choiceList = Add-Control $phoneBox 'ComboBox' 12 124 390 24
$choiceList.DropDownStyle = 'DropDownList'
$refreshButton = Add-Control $phoneBox 'Button' 408 123 116 27 'Оновити список'
$runButton = Add-Control $phoneBox 'Button' 12 154 160 28 'Виконати'

$message = Add-Control $form 'TextBox' 12 344 536 92
$message.Multiline = $true
$message.ReadOnly = $true
$message.ScrollBars = 'Vertical'
$logsButton = Add-Control $form 'Button' 12 444 120 26 'Журнали'
$retryButton = Add-Control $form 'Button' 138 444 160 26 'Повторити запуск'
$retryButton.Visible = $false
$finishButton = Add-Control $form 'Button' 12 476 536 36 'Завершити'
$finishButton.Font = New-Object Drawing.Font('Segoe UI', 12, [Drawing.FontStyle]::Bold)

# Панель спарювання по Wi-Fi: з'являється праворуч.
$pairPanel = Add-Control $form 'Panel' 560 8 360 504
$pairPanel.Visible = $false
$pairHint = Add-Control $pairPanel 'Label' 0 0 348 54 'На телефоні: Налаштування → Параметри розробника → Налагодження бездротовою мережею → Підключити пристрій за QR-кодом'
$qrBox = Add-Control $pairPanel 'PictureBox' 44 58 260 260
$qrBox.SizeMode = 'Zoom'
$manualBox = Add-Control $pairPanel 'GroupBox' 0 324 348 140 'QR не спрацював? «Спарювання за кодом»'
$manualBox.Visible = $false
[void](Add-Control $manualBox 'Label' 8 24 170 20 'IP:порт спарювання')
$pairAddress = Add-Control $manualBox 'TextBox' 180 21 158 23
[void](Add-Control $manualBox 'Label' 8 52 170 20 'Код (6 цифр)')
$pairCode = Add-Control $manualBox 'TextBox' 180 49 158 23
[void](Add-Control $manualBox 'Label' 8 80 170 20 'IP:порт підключення')
$connectAddress = Add-Control $manualBox 'TextBox' 180 77 158 23
$manualButton = Add-Control $manualBox 'Button' 180 106 158 27 'Спарити'
$cancelPair = Add-Control $pairPanel 'Button' 0 472 120 27 'Скасувати'
$form.ResumeLayout($false)

$script:Busy = $false
$script:Cleaning = $false
$script:Finished = $false
$script:Started = @{}       # які компоненти вже запускали (для періодичної перевірки)
$script:ActiveSerial = $null
$script:ManualRequest = $false
$script:PairCancel = $false

function Set-Status([string]$Key, [string]$Kind, [string]$Note = '') {
    $map = @{
        ok      = @('● працює', 'Green')
        error   = @('● помилка', 'Firebrick')
        none    = @('○ не запускали', 'Gray')
        busy    = @('◌ запускається…', 'DarkOrange')
    }
    $label = $StatusLabels[$Key]
    $label.Text = $map[$Kind][0] + $(if ($Note) { " — $Note" })
    $label.ForeColor = [Drawing.Color]::FromName($map[$Kind][1])
}

function Show-Info([string]$Text) {
    Write-Log $Text
    $message.AppendText($Text + [Environment]::NewLine)
}

function Set-Controls([bool]$Enabled) {
    foreach ($control in $runButton, $refreshButton, $retryButton, $radioEmulator, $radioWifi, $radioDevice, $radioNone, $choiceList) {
        $control.Enabled = $Enabled
    }
}

# Одна довга дія за раз: кнопки вимкнені, помилка потрапляє у вікно.
function Invoke-Step([scriptblock]$Action) {
    if ($script:Busy -or $script:Cleaning) { return }
    $script:Busy = $true
    Set-Controls $false
    try { & $Action }
    catch {
        if (-not $script:Abort) { Show-Info "Помилка: $($_.Exception.Message)" }
    } finally {
        $script:Busy = $false
        if (-not $script:Cleaning -and -not $script:Finished) { Set-Controls $true }
        if ($script:Abort) { $form.Close() }
    }
}

# Чекає, доки $Test поверне $true.
function Wait-For([scriptblock]$Test, [int]$TimeoutSec, [string]$Failure) {
    $until = (Get-Date).AddSeconds($TimeoutSec)
    while ($true) {
        Assert-NotAborted
        if (& $Test) { return }
        if ((Get-Date) -gt $until) { throw $Failure }
        Wait-Ui 700
    }
}

function Get-LogTail([string]$Path, [int]$Lines = 15) {
    if (-not (Test-Path $Path)) { return '' }
    try { return (Get-Content $Path -Tail $Lines -Encoding UTF8) -join [Environment]::NewLine } catch { return '' }
}

# Запускає довгий процес через cmd (вивід — у журнал) і записує його PID у стан.
function Start-Logged([string]$Name, [string]$CommandLine, [string]$Directory, [string]$Log, [hashtable]$Environment = @{}) {
    $psi = New-Object Diagnostics.ProcessStartInfo
    $psi.FileName = $env:ComSpec
    $psi.Arguments = "/d /s /c `"$CommandLine > `"$Log`" 2>&1`""
    $psi.WorkingDirectory = $Directory
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    foreach ($key in $Environment.Keys) { $psi.EnvironmentVariables[$key] = $Environment[$key] }
    $process = [Diagnostics.Process]::Start($psi)
    $script:State.Processes = @($script:State.Processes) + @([pscustomobject]@{
            Name = $Name; Pid = $process.Id; Start = Get-StartStamp $process
        })
    Save-State
    Write-Log "Запущено «$Name» (PID $($process.Id)): $CommandLine"
    return $process
}

# ─────────────────────────── База, API, адмінка ───────────────────────────

function Start-Database {
    Set-Status 'db' 'busy'
    try {
        if (-not $Docker) { throw 'Не знайдено docker. Встановіть Docker Desktop.' }
        $inspect = Invoke-Tool $Docker @('inspect', '-f', '{{.State.Running}}', $Config.container) 30
        if ($inspect.Code -ne 0) {
            if ((Invoke-Tool $Docker @('version', '-f', '{{.Server.Version}}') 30).Code -ne 0) {
                throw 'Docker Desktop не запущений. Запустіть його, дочекайтеся готовності й натисніть «Повторити запуск».'
            }
            throw "Контейнера $($Config.container) немає. Створіть його (README, «Швидкий старт»)."
        }
        if ($inspect.Out -ne 'true') {
            # Позначку ставимо до запуску: навіть якщо лаунчер уб'ють посередині, сторож зупинить контейнер.
            $script:State.ContainerStartedByUs = $true
            Save-State
            $start = Invoke-Tool $Docker @('start', $Config.container) 90
            if ($start.Code -ne 0) { throw "docker start: $($start.Out)" }
            Show-Info "Контейнер $($Config.container) запущено."
        } elseif (-not $script:State.ContainerStartedByUs) {
            Show-Info "Контейнер $($Config.container) уже працював — після завершення лишиться працювати."
        }
        Wait-For { (Invoke-Tool $Docker @('exec', $Config.container, 'pg_isready', '-U', $Config.dbUser) 20).Code -eq 0 } 90 'База не стала готовою за 90 с.'
        $script:Started.db = $true
        Set-Status 'db' 'ok'
    } catch {
        Set-Status 'db' 'error'
        throw
    }
}

function Start-Api {
    Set-Status 'api' 'busy'
    try {
        if (Test-PortListening $ApiPort) {
            if ($null -eq (Get-HttpBody $ApiHealthUrl)) { throw "Порт $ApiPort зайнятий іншим процесом, який не відповідає як API." }
            $script:Started.api = $true
            Set-Status 'api' 'ok' 'уже працював, не чіпатиму'
            return
        }
        if (-not $Dotnet) { throw 'Не знайдено dotnet (потрібен .NET SDK 10).' }
        $log = Join-Path $LogDir 'api.log'
        # Профіль https: адмінка звертається до https://localhost:7062, телефон — до http :5029.
        $process = Start-Logged 'API' "`"$Dotnet`" run --project src/Api --launch-profile https" $RepoRoot $log
        Wait-For {
            if ($process.HasExited) { throw "API завершився з помилкою. Кінець журналу:`r`n$(Get-LogTail $log)" }
            $null -ne (Get-HttpBody $ApiHealthUrl)
        } 300 "API не відповів на /health/ready за 5 хв. Журнал: $log"
        $script:Started.api = $true
        Set-Status 'api' 'ok'
    } catch {
        Set-Status 'api' 'error'
        throw
    }
}

# Браузер і провідник відкриваємо поза Job Object: інакше щойно запущений браузер
# закрився б разом із лаунчером.
function Open-External([string]$Target) {
    $code = Start-Detached "explorer.exe `"$Target`"" -Visible
    if ($code -ne 0) { Show-Info "Не вдалося відкрити $Target (код $code)." }
}

function Open-Admin { Open-External $AdminUrl }

function Start-Admin {
    Set-Status 'admin' 'busy'
    try {
        if (Test-PortListening $Config.adminPort) {
            if ("$(Get-HttpBody $AdminUrl)" -notmatch 'toolsnap') { throw "Порт $($Config.adminPort) зайнятий: там не відповідає адмінка на 127.0.0.1. Зупиніть той процес (можливо, це раніше запущений npm run dev)." }
            Set-Status 'admin' 'ok' 'уже працювала, не чіпатиму'
        } else {
            if (-not (Test-Path (Join-Path $Config.adminPath 'package.json'))) { throw "Не знайдено адмінку: $($Config.adminPath). Задайте adminPath у dev-launcher.local.json." }
            if (-not (Test-Path (Join-Path $Config.adminPath 'node_modules'))) { throw "Залежності адмінки не встановлені: виконайте npm install у $($Config.adminPath)." }
            if (-not $Npm) { throw 'Не знайдено npm (потрібен Node.js).' }
            $log = Join-Path $LogDir 'admin.log'
            # Проксі адмінки до API — теж на 127.0.0.1 (змінну, задану вручну, не перебиваємо).
            $variables = @{}
            if (-not $env:API_PROXY_TARGET) { $variables.API_PROXY_TARGET = 'https://127.0.0.1:7062' }
            $process = Start-Logged 'Адмінка' "`"$Npm`" $AdminArgs" $Config.adminPath $log $variables
            Wait-For {
                if ($process.HasExited) { throw "Dev-сервер адмінки завершився. Кінець журналу:`r`n$(Get-LogTail $log)" }
                $null -ne (Get-HttpBody $AdminUrl)
            } 120 "Адмінка не відповіла за 2 хв. Журнал: $log"
            Set-Status 'admin' 'ok'
        }
        $script:Started.admin = $true
        Open-Admin
    } catch {
        Set-Status 'admin' 'error'
        throw
    }
}

# ─────────────────────────── Android ───────────────────────────

function Initialize-Adb {
    if (-not $Adb) { throw 'Не знайдено Android SDK (adb). Задайте androidSdk у dev-launcher.local.json.' }
    Start-AdbServer $Adb
}

function Invoke-Adb([string[]]$Arguments, [int]$TimeoutSec = 30) {
    return Invoke-Tool $Adb $Arguments $TimeoutSec
}

function Get-AdbDevices {
    foreach ($line in (Invoke-Adb @('devices', '-l')).Out -split '\r?\n') {
        if ($line -match '^(.+?)\s+(device|offline|unauthorized)\b(.*)$') {
            $serial = $Matches[1]; $status = $Matches[2]
            $model = ''
            if ($Matches[3] -match 'model:(\S+)') { $model = $Matches[1] }
            [pscustomobject]@{ Serial = $serial; Status = $status; Model = $model }
        }
    }
}

function Test-Wireless([string]$Serial) { return $Serial -match ':\d+$' -or $Serial -match '_adb-tls-connect' }

function Add-Connected([string]$Address) {
    if (@($script:State.Connected) -notcontains $Address) {
        $script:State.Connected = @($script:State.Connected) + @($Address)
        Save-State
    }
}

function Publish-App([string]$Serial) {
    Set-Status 'device' 'busy' $Serial
    if (-not $Flutter) { throw 'Не знайдено flutter у PATH.' }
    if (-not (Test-Path (Join-Path $Config.flutterPath 'pubspec.yaml'))) { throw "Не знайдено Flutter-проєкт: $($Config.flutterPath). Задайте flutterPath у dev-launcher.local.json." }
    $package = Get-PackageName
    $script:State.Package = $package.Id

    $device = @($script:State.Devices) | Where-Object { $_.Serial -eq $Serial } | Select-Object -First 1
    if (-not $device) {
        $device = [pscustomobject]@{ Serial = $Serial; ReverseAdded = $false; AppStarted = $false }
        $script:State.Devices = @($script:State.Devices) + @($device)
    }
    Save-State

    if ((Invoke-Adb @('-s', $Serial, 'reverse', '--list')).Out -notmatch "tcp:$ApiPort\b") {
        $reverse = Invoke-Adb @('-s', $Serial, 'reverse', "tcp:$ApiPort", "tcp:$ApiPort")
        if ($reverse.Code -ne 0) { throw "adb reverse: $($reverse.Out)" }
        $device.ReverseAdded = $true
        Save-State
    }

    Show-Info 'Збираю debug-APK (перший раз це може тривати кілька хвилин)…'
    New-Item -ItemType Directory -Force -Path 'C:\tmp' | Out-Null
    $log = Join-Path $LogDir 'build.log'
    $build = Start-Logged 'Збірка APK' "`"$Flutter`" $BuildArgs" $Config.flutterPath $log @{
        JAVA_TOOL_OPTIONS = '-Djdk.net.unixdomain.tmpdir=C:\tmp'
    }
    Wait-For { $build.HasExited } 1800 "Збірка триває понад 30 хв. Журнал: $log"
    if ($build.ExitCode -ne 0 -or -not (Test-Path $ApkPath)) { throw "Збірка APK не вдалася. Кінець журналу:`r`n$(Get-LogTail $log)" }

    Show-Info "Встановлюю застосунок на $Serial…"
    $install = Invoke-Adb @('-s', $Serial, 'install', '-r', $ApkPath) 400
    if ($install.Out -notmatch 'Success') { throw "adb install: $($install.Out)" }
    Assert-NotAborted
    $device.AppStarted = $true
    Save-State
    $launch = Invoke-Adb @('-s', $Serial, 'shell', 'am', 'start', '-n', $package.Activity)
    if ($launch.Code -ne 0 -or $launch.Out -match '(?m)^Error') { throw "Не вдалося запустити застосунок: $($launch.Out)" }

    $script:ActiveSerial = $Serial
    $script:Started.device = $true
    Set-Status 'device' 'ok' $Serial
    Show-Info 'Застосунок встановлено й запущено.'
}

function Start-Emulator([string]$Avd) {
    if (-not $Emulator) { throw 'Не знайдено емулятор в Android SDK.' }
    if (-not $Avd) { throw 'Немає жодного AVD. Створіть його в Android Studio (Device Manager).' }
    Initialize-Adb
    Set-Status 'device' 'busy' $Avd

    $serial = $null
    $used = @()
    foreach ($item in @(Get-AdbDevices)) {
        if ($item.Serial -notmatch '^emulator-(\d+)$') { continue }
        $used += [int]$Matches[1]
        $name = ((Invoke-Adb @('-s', $item.Serial, 'emu', 'avd', 'name')).Out -split '\r?\n')[0]
        if ($name -eq $Avd) { $serial = $item.Serial }
    }

    $process = $null
    if ($serial) {
        Show-Info "Емулятор $Avd уже працював ($serial) — після завершення лишиться відкритим."
    } else {
        $port = 5554
        while ($port -lt 5586 -and ($used -contains $port -or (Test-PortListening $port) -or (Test-PortListening ($port + 1)))) { $port += 2 }
        $serial = "emulator-$port"
        $script:State.Emulators = @($script:State.Emulators) + @($serial)
        Save-State
        $log = Join-Path $LogDir 'emulator.log'
        $process = Start-Logged 'Емулятор' "`"$Emulator`" -avd $Avd -port $port" (Split-Path $Emulator) $log
    }

    Show-Info "Чекаю завантаження емулятора $serial…"
    Wait-For {
        if ($process -and $process.HasExited) { throw "Емулятор закрився. Кінець журналу:`r`n$(Get-LogTail (Join-Path $LogDir 'emulator.log'))" }
        (Invoke-Adb @('-s', $serial, 'shell', 'getprop', 'sys.boot_completed')).Out -eq '1'
    } 420 'Емулятор не завантажився за 7 хв.'
    Publish-App $serial
}

# ─────────────────────────── Спарювання по Wi-Fi ───────────────────────────

function Get-MdnsServices {
    foreach ($line in (Invoke-Adb @('mdns', 'services')).Out -split '\r?\n') {
        if ($line -match '^(.+?)\s+_adb-tls-(pairing|connect)\._tcp\.?\s+(\S+):(\d+)\s*$') {
            [pscustomobject]@{ Name = $Matches[1].Trim(); Type = $Matches[2]; Host = $Matches[3]; Address = "$($Matches[3]):$($Matches[4])" }
        }
    }
}

function Connect-Wireless([string]$Address) {
    $result = Invoke-Adb @('connect', $Address) 20
    if ($result.Out -notmatch '^(connected|already connected) to') { return $false }
    foreach ($i in 1..10) {
        if ((Invoke-Adb @('-s', $Address, 'get-state')).Out -eq 'device') { return $true }
        Wait-Ui 500
    }
    [void](Invoke-Adb @('disconnect', $Address))
    return $false
}

# Вже спарений телефон: уже в списку пристроїв або його видно через mDNS і він приймає підключення.
function Find-PairedPhone {
    $ready = @(Get-AdbDevices | Where-Object { $_.Status -eq 'device' -and (Test-Wireless $_.Serial) })
    if ($ready.Count) { return $ready[0].Serial }
    foreach ($service in @(Get-MdnsServices | Where-Object { $_.Type -eq 'connect' })) {
        Assert-NotAborted
        if (Connect-Wireless $service.Address) {
            Add-Connected $service.Address
            return $service.Address
        }
    }
    return $null
}

# Після спарювання: adb міг підключитися сам, інакше підключаємось за mDNS або заданою адресою.
function Wait-PairedConnection([string]$Guid, [string]$PairHost, [string]$Manual) {
    $until = (Get-Date).AddSeconds(60)
    while ((Get-Date) -lt $until -and -not $script:PairCancel) {
        Assert-NotAborted
        if ($Guid) {
            $auto = @(Get-AdbDevices | Where-Object { $_.Status -eq 'device' -and $_.Serial.StartsWith($Guid) })
            if ($auto.Count) { Add-Connected $auto[0].Serial; return $auto[0].Serial }
        }
        $addresses = @()
        if ($Manual) { $addresses += $Manual }
        $addresses += @(Get-MdnsServices | Where-Object { $_.Type -eq 'connect' -and ($_.Name -eq $Guid -or $_.Host -eq $PairHost) } | ForEach-Object { $_.Address })
        foreach ($address in $addresses) {
            if (Connect-Wireless $address) { Add-Connected $address; return $address }
        }
        Wait-Ui 1000
    }
    return $null
}

function Invoke-Pair([string]$Address, [string]$Secret) {
    $result = Invoke-Adb @('pair', $Address, $Secret) 30
    if ($result.Out -notmatch 'Successfully paired') { Show-Info "Спарювання не вдалося: $($result.Out)"; return $null }
    Show-Info 'Телефон спарено.'
    $guid = ''
    if ($result.Out -match 'guid=([^\]\s]+)') { $guid = $Matches[1] }
    return [pscustomobject]@{ Guid = $guid; Host = $Address -replace ':\d+$', '' }
}

# QR малює бібліотека QRCoder (один DLL з NuGet) у кеші лаунчера; проєкти репозиторіїв не змінюються.
function Initialize-QrLibrary {
    $lib = Join-Path $WorkDir 'lib'
    $dll = Join-Path $lib 'QRCoder.dll'
    $package = Join-Path $lib 'qrcoder.1.6.0.nupkg'
    $expected = 'D84BFFE9DECF1FA2B8755610407959F998209029C3B6B95A1B282CEB9983A36F'
    New-Item -ItemType Directory -Force -Path $lib | Out-Null
    if (-not (Test-Path $package)) {
        Show-Info 'Завантажую бібліотеку QRCoder 1.6.0 з nuget.org (один раз)…'
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        (New-Object Net.WebClient).DownloadFile('https://api.nuget.org/v3-flatcontainer/qrcoder/1.6.0/qrcoder.1.6.0.nupkg', $package)
    }
    if ((Get-FileHash $package -Algorithm SHA256).Hash -ne $expected) { throw "Контрольна сума $package не збігається — файл не використовується. Перейменуйте його й повторіть." }
    if (-not (Test-Path $dll)) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::OpenRead($package)
        try {
            $entry = $zip.Entries | Where-Object { $_.FullName -eq 'lib/net40/QRCoder.dll' }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $dll, $true)
        } finally { $zip.Dispose() }
    }
    Add-Type -Path $dll
}

function New-QrImage([string]$Text) {
    $generator = New-Object QRCoder.QRCodeGenerator
    $data = $generator.CreateQrCode($Text, [QRCoder.QRCodeGenerator+ECCLevel]::M)
    $bytes = (New-Object QRCoder.PngByteQRCode($data)).GetGraphic(8)
    $stream = New-Object IO.MemoryStream(, [byte[]]$bytes)
    return [Drawing.Image]::FromStream($stream)
}

function Get-RandomText([int]$Length) {
    $alphabet = 'abcdefghijkmnpqrstuvwxyz23456789'
    $bytes = New-Object byte[] $Length
    (New-Object Security.Cryptography.RNGCryptoServiceProvider).GetBytes($bytes)
    return -join ($bytes | ForEach-Object { $alphabet[$_ % $alphabet.Length] })
}

function Set-PairPanel([bool]$Visible) {
    $pairPanel.Visible = $Visible
    $width = 560
    if ($Visible) { $width = 920 }
    $scale = $finishButton.Width / 536.0
    $form.ClientSize = New-Object Drawing.Size([int]($width * $scale), $form.ClientSize.Height)
}

function Start-WifiPhone {
    Initialize-Adb
    Set-Status 'device' 'busy' 'Wi-Fi'
    Show-Info 'Шукаю вже спарений телефон…'
    $serial = Find-PairedPhone
    if (-not $serial) {
        Initialize-QrLibrary
        $name = 'toolsnap-' + (Get-RandomText 8)
        $password = Get-RandomText 12
        $qrBox.Image = New-QrImage "WIFI:T:ADB;S:$name;P:$password;;"
        $manualBox.Visible = $false
        $script:PairCancel = $false
        $script:ManualRequest = $false
        Set-PairPanel $true
        try {
            $manualAfter = (Get-Date).AddSeconds(60)
            while (-not $serial -and -not $script:PairCancel) {
                Assert-NotAborted
                if (-not $manualBox.Visible -and (Get-Date) -gt $manualAfter) {
                    $manualBox.Visible = $true
                    Show-Info 'За 60 с телефон не знайдено. Можна спарити вручну: на телефоні «Спарювання за кодом», дані — у поля праворуч.'
                }
                $paired = $null
                $manual = ''
                if ($script:ManualRequest) {
                    $script:ManualRequest = $false
                    $address = $pairAddress.Text.Trim()
                    $code = $pairCode.Text.Trim()
                    $manual = $connectAddress.Text.Trim()
                    if ($address -notmatch '^[\d.]+:\d+$' -or $code -notmatch '^\d{6}$' -or ($manual -and $manual -notmatch '^[\d.]+:\d+$')) {
                        Show-Info 'Перевірте поля: адреса у вигляді 192.168.0.10:37123, код — 6 цифр.'
                    } else {
                        $paired = Invoke-Pair $address $code
                    }
                } else {
                    $service = Get-MdnsServices | Where-Object { $_.Type -eq 'pairing' -and $_.Name -eq $name } | Select-Object -First 1
                    if ($service) { $paired = Invoke-Pair $service.Address $password }
                }
                if ($paired) {
                    $serial = Wait-PairedConnection $paired.Guid $paired.Host $manual
                    if (-not $serial) {
                        $manualBox.Visible = $true
                        Show-Info 'Спарено, але підключитися не вдалося. Введіть «IP:порт підключення» з екрана налагодження бездротовою мережею і натисніть «Спарити».'
                    }
                }
                if (-not $serial) { Wait-Ui 1000 }
            }
        } finally {
            Set-PairPanel $false
        }
    }
    if (-not $serial) {
        Set-Status 'device' 'none'
        Show-Info 'Підключення по Wi-Fi скасовано.'
        return
    }
    Publish-App $serial
}

# ─────────────────────────── Вікно: дії ───────────────────────────

function Update-ChoiceList {
    $choiceList.Items.Clear()
    if ($radioEmulator.Checked) {
        foreach ($avd in @(Get-Avds)) { [void]$choiceList.Items.Add($avd) }
    } elseif ($radioDevice.Checked) {
        Initialize-Adb
        foreach ($item in @(Get-AdbDevices)) {
            if ($item.Status -eq 'device') { [void]$choiceList.Items.Add("$($item.Serial)  $($item.Model)".Trim()) }
            else { Show-Info "Пристрій $($item.Serial): $($item.Status) (дозвольте налагодження на телефоні)." }
        }
        if (-not $choiceList.Items.Count) { Show-Info 'Підключених пристроїв немає.' }
    }
    if ($choiceList.Items.Count) { $choiceList.SelectedIndex = 0 }
    $hasList = $radioEmulator.Checked -or $radioDevice.Checked
    $choiceList.Visible = $hasList
    $refreshButton.Visible = $hasList
}

function Invoke-Choice {
    try {
        if ($radioEmulator.Checked) { Start-Emulator ([string]$choiceList.SelectedItem) }
        elseif ($radioWifi.Checked) { Start-WifiPhone }
        elseif ($radioDevice.Checked) {
            if ($null -eq $choiceList.SelectedItem) { throw 'Виберіть пристрій у списку.' }
            Initialize-Adb
            Publish-App (([string]$choiceList.SelectedItem) -split '  ')[0]
        } else {
            Show-Info 'Телефон не піднімаю: працюють лише база, API й адмінка.'
        }
    } catch {
        if (-not $radioNone.Checked) { Set-Status 'device' 'error' }
        throw
    }
}

function Start-Servers {
    $retryButton.Visible = $false
    try {
        Start-Database
        Start-Api
        Start-Admin
        Show-Info 'Готово. Виберіть, що робити з телефоном, і натисніть «Виконати».'
    } catch {
        $retryButton.Visible = $true
        throw
    }
}

function Stop-Everything {
    if ($script:Finished) { return }
    $script:Cleaning = $true
    Set-Controls $false
    $finishButton.Enabled = $false
    Show-Info 'Завершую: зупиняю все, що запустив лаунчер…'
    try { Invoke-Cleanup } catch { Write-Log "Помилка очищення: $($_.Exception.Message)" }
    $script:Finished = $true
}

$timer = New-Object Windows.Forms.Timer
$timer.Interval = 5000
$script:Polling = $false
$timer.Add_Tick({
        if ($script:Busy -or $script:Cleaning -or $script:Finished -or $script:Polling) { return }
        $script:Polling = $true
        try {
            if ($script:Started.db) {
                $running = (Invoke-Tool $Docker @('inspect', '-f', '{{.State.Running}}', $Config.container) 10).Out -eq 'true'
                if (-not $script:Busy) { Set-Status 'db' $(if ($running) { 'ok' } else { 'error' }) }
            }
            if ($script:Started.api -and -not $script:Busy) {
                Set-Status 'api' $(if ($null -ne (Get-HttpBody $ApiHealthUrl)) { 'ok' } else { 'error' })
            }
            if ($script:Started.admin -and -not $script:Busy) {
                Set-Status 'admin' $(if (Test-PortListening $Config.adminPort) { 'ok' } else { 'error' })
            }
            if ($script:Started.device -and -not $script:Busy) {
                $alive = (Invoke-Adb @('-s', $script:ActiveSerial, 'get-state') 10).Out -eq 'device'
                if (-not $script:Busy) { Set-Status 'device' $(if ($alive) { 'ok' } else { 'error' }) $script:ActiveSerial }
            }
        } catch { Write-Log "Перевірка стану: $($_.Exception.Message)" }
        finally { $script:Polling = $false }
    })

$openAdmin.Add_Click({ Open-Admin })
$logsButton.Add_Click({ Open-External $LogDir })
$finishButton.Add_Click({ $form.Close() })
$retryButton.Add_Click({ Invoke-Step { Start-Servers } })
$runButton.Add_Click({ Invoke-Step { Invoke-Choice } })
$refreshButton.Add_Click({ Invoke-Step { Update-ChoiceList } })
foreach ($radio in $radioEmulator, $radioWifi, $radioDevice, $radioNone) {
    $radio.Add_CheckedChanged({ param($sender) if ($sender.Checked) { Invoke-Step { Update-ChoiceList } } })
}
$manualButton.Add_Click({ $script:ManualRequest = $true })
$cancelPair.Add_Click({ $script:PairCancel = $true })

$form.Add_FormClosing({
        param($sender, $e)
        Write-Log "Закриття вікна: $($e.CloseReason), зайнятий=$($script:Busy), завершено=$($script:Finished)."
        if ($script:Finished) { return }
        if ($e.CloseReason -eq [Windows.Forms.CloseReason]::WindowsShutDown) { Stop-Everything; return }
        if ($script:Cleaning) { $e.Cancel = $true; return }
        if ($script:Busy) {
            # Спочатку перериваємо поточну дію; вона сама закриє вікно.
            $script:Abort = $true
            $e.Cancel = $true
            return
        }
        Stop-Everything
    })

$form.Add_Shown({
        $form.WindowState = 'Normal'
        $form.Activate()
        $choiceList.Visible = $false
        $refreshButton.Visible = $false
        Invoke-Step {
            if (Test-Path $StateFile) {
                Show-Info 'Знайдено залишки попереднього запуску — прибираю.'
                Invoke-Cleanup
            }
            $script:State = New-State
            $script:State.Docker = $Docker
            $script:State.Adb = $Adb
            $script:State.Container = $Config.container
            Save-State

            # Сторож запускається через WMI: він не в Job Object і не є нащадком лаунчера.
            $command = "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$PSCommandPath`" -Watchdog -LauncherPid $PID -LauncherStart $($script:State.LauncherStart)"
            $code = Start-Detached $command
            if ($code -ne 0) { throw "Не вдалося запустити сторожовий процес (код $code). Нічого не запускаю." }

            Start-Servers
        }
    })

# ─────────────────────────── Запуск ───────────────────────────

try {
    [ToolSnapJob]::Enter()
    $script:Ui = $true
    foreach ($key in 'db', 'api', 'admin', 'device') { Set-Status $key 'none' }
    foreach ($log in 'api.log', 'admin.log', 'build.log', 'emulator.log') {
        Remove-Item (Join-Path $LogDir $log) -Force -ErrorAction SilentlyContinue
    }
    Write-Log 'Лаунчер запущено.'
    $timer.Start()
    [Windows.Forms.Application]::Run($form)
} catch {
    Write-Log "Аварія лаунчера: $($_.Exception.Message)`r`n$($_.ScriptStackTrace)"
    Show-Message "Лаунчер аварійно завершується:`r`n$($_.Exception.Message)"
} finally {
    $timer.Stop()
    $script:Ui = $false
    if (-not $script:Finished -and $script:State) { Invoke-Cleanup }
    Write-Log 'Лаунчер завершено.'
}
