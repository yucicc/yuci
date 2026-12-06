# 尖塔传承（SpireLegacy）一键编译 + 安装脚本
# 用法：双击同一个文件夹里的 install.bat 即可（不用直接运行这个文件）。
# 它会：检查 .NET SDK → 找到游戏目录 → 备份存档 → 编译 MOD → 复制到游戏的 mods 文件夹。

param(
    [string]$GamePath = "",
    [switch]$SkipBackup,
    [switch]$Uninstall
)

$ErrorActionPreference = "Stop"

# 让编译工具输出的中文正常显示（不设置的话会变成乱码）
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }
$env:DOTNET_NOLOGO = "1"
$ModId = "SpireLegacy"
$AppId = "2868840"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$Project = Join-Path $ScriptDir "$ModId.csproj"
$BuildLog = Join-Path $ScriptDir "build.log"

function Say([string]$msg, [string]$color = "White") { Write-Host $msg -ForegroundColor $color }

function Fail([string]$msg) {
    Say ""
    Say "【没成功】$msg" Red
    Say "请把这个窗口里的文字截图（或者复制）发给我。" Yellow
    exit 1
}

function Test-GameDir([string]$dir) {
    if ([string]::IsNullOrWhiteSpace($dir)) { return $false }
    return (Test-Path (Join-Path $dir "data_sts2_windows_x86_64\sts2.dll"))
}

function Find-GameDir {
    $roots = @()
    foreach ($key in @("HKCU:\Software\Valve\Steam", "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam", "HKLM:\SOFTWARE\Valve\Steam")) {
        try {
            $p = Get-ItemProperty -Path $key -ErrorAction Stop
            if ($p.SteamPath) { $roots += ($p.SteamPath -replace '/', '\') }
            if ($p.InstallPath) { $roots += $p.InstallPath }
        } catch { }
    }
    $roots += "C:\Program Files (x86)\Steam"
    $roots += "C:\Program Files\Steam"

    $libs = @()
    foreach ($root in ($roots | Select-Object -Unique)) {
        if (-not (Test-Path $root)) { continue }
        $libs += $root
        $vdf = Join-Path $root "steamapps\libraryfolders.vdf"
        if (Test-Path $vdf) {
            $text = Get-Content $vdf -Raw -Encoding UTF8
            foreach ($m in [regex]::Matches($text, '"path"\s+"([^"]+)"')) {
                $libs += ($m.Groups[1].Value -replace '\\\\', '\')
            }
        }
    }

    foreach ($lib in ($libs | Select-Object -Unique)) {
        $dirName = "Slay the Spire 2"
        $manifest = Join-Path $lib "steamapps\appmanifest_$AppId.acf"
        if (Test-Path $manifest) {
            $m = [regex]::Match((Get-Content $manifest -Raw -Encoding UTF8), '"installdir"\s+"([^"]+)"')
            if ($m.Success) { $dirName = $m.Groups[1].Value }
        }
        $game = Join-Path $lib "steamapps\common\$dirName"
        if (Test-GameDir $game) { return $game }
    }
    return $null
}

function Test-DotnetSdk {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        $default = Join-Path $env:ProgramFiles "dotnet"
        if (Test-Path (Join-Path $default "dotnet.exe")) { $env:Path = "$default;$env:Path" } else { return $false }
    }
    $sdks = & dotnet --list-sdks 2>$null
    foreach ($line in $sdks) {
        if ($line -match '^(\d+)\.') { if ([int]$Matches[1] -ge 9) { return $true } }
    }
    return $false
}

Say "==============================================" Cyan
Say "  尖塔传承（SpireLegacy）安装程序" Cyan
Say "==============================================" Cyan
Say ""

# ---------- 1. 找游戏目录 ----------
Say "[1/5] 寻找杀戮尖塔2 的安装位置……"
if ($GamePath) { $GamePath = $GamePath.Trim().Trim('"').TrimEnd('\') }
if (-not (Test-GameDir $GamePath)) { $GamePath = Find-GameDir }
while (-not (Test-GameDir $GamePath)) {
    Say "没有自动找到游戏。" Yellow
    Say "请在 Steam 里：右键「杀戮尖塔2」→ 管理 → 浏览本地文件，" Yellow
    Say "然后把打开的那个文件夹拖进这个窗口（或者复制它的地址粘贴进来），再按回车。" Yellow
    $GamePath = (Read-Host "游戏文件夹").Trim().Trim('"').TrimEnd('\')
    if (-not (Test-GameDir $GamePath)) { Say "这个文件夹里没有 data_sts2_windows_x86_64\sts2.dll，不像是游戏目录，再试一次。" Red }
}
$GamePath = $GamePath.TrimEnd('\')
$ModDir = Join-Path $GamePath "mods\$ModId"
Say "找到了：$GamePath" Green
try {
    $ver = (Get-Item (Join-Path $GamePath "data_sts2_windows_x86_64\sts2.dll")).VersionInfo
    Say ("游戏文件版本：" + $ver.ProductVersion) DarkGray
} catch { }

# ---------- 卸载 ----------
if ($Uninstall) {
    if (Test-Path $ModDir) {
        try { Remove-Item $ModDir -Recurse -Force } catch { Fail "删除失败，请先关闭游戏再试。($($_.Exception.Message))" }
        Say "已卸载：删除了 $ModDir" Green
    } else {
        Say "游戏里没有装尖塔传承，不需要卸载。" Green
    }
    Say "（你的传承进度保存在 %AppData%\SlayTheSpire2\SpireLegacy，没有删除，重新安装后还在。）" DarkGray
    exit 0
}

# ---------- 2. 检查游戏是否在运行 ----------
Say ""
Say "[2/5] 检查游戏是否在运行……"
$running = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($GamePath, [System.StringComparison]::OrdinalIgnoreCase) }
while ($running) {
    Say "游戏正在运行。请先完全退出游戏，然后按回车继续。" Yellow
    [void](Read-Host)
    $running = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($GamePath, [System.StringComparison]::OrdinalIgnoreCase) }
}
Say "游戏没在运行。" Green

# ---------- 3. 备份存档 ----------
Say ""
Say "[3/5] 备份存档……"
$saveRoot = Join-Path $env:APPDATA "SlayTheSpire2"
if ($SkipBackup) {
    Say "按你的要求跳过备份。" DarkGray
} elseif (Test-Path $saveRoot) {
    $desktop = [Environment]::GetFolderPath("Desktop")
    $dest = Join-Path $desktop ("杀戮尖塔2存档备份_" + (Get-Date -Format "yyyyMMdd_HHmmss"))
    try {
        Copy-Item $saveRoot $dest -Recurse -Force
        Say "已把存档复制到桌面：$dest" Green
    } catch {
        Say "自动备份失败：$($_.Exception.Message)" Yellow
        Say "请手动把 $saveRoot 文件夹复制一份到别的地方，然后按回车继续。" Yellow
        [void](Read-Host)
    }
} else {
    Say "没在默认位置找到存档（$saveRoot）。" Yellow
    Say "如果你知道存档在哪里，请先自己复制一份备份，然后按回车继续。" Yellow
    [void](Read-Host)
}

# ---------- 4. 编译 ----------
Say ""
Say "[4/5] 编译 MOD……"
if (-not (Test-DotnetSdk)) {
    Say "没有找到 .NET SDK 9（编译需要它，只用装一次）。" Yellow
    if (Get-Command winget -ErrorAction SilentlyContinue) {
        $ans = Read-Host "要现在自动安装吗？输入 Y 然后回车（会弹出安装窗口，选“是”）"
        if ($ans -match '^[Yy]') {
            & winget install --id Microsoft.DotNet.SDK.9 -e --accept-package-agreements --accept-source-agreements
            $env:Path = [Environment]::GetEnvironmentVariable("Path", "Machine") + ";" + [Environment]::GetEnvironmentVariable("Path", "User")
        }
    }
    if (-not (Test-DotnetSdk)) {
        Fail "还是没有 .NET SDK。请打开 https://dotnet.microsoft.com/zh-cn/download/dotnet/9.0 ，下载 “SDK” 里的 Windows x64 安装包，装好后重新双击 install.bat。"
    }
}
Say "正在编译（第一次可能要一两分钟）……" DarkGray
& dotnet build $Project -c Release -nologo "-p:Sts2Path=$GamePath" 2>&1 | Tee-Object -FilePath $BuildLog | Out-Host
if ($LASTEXITCODE -ne 0) {
    Fail "编译出错了。详细记录在 $BuildLog ，请把这个文件发给我。"
}
$dll = Join-Path $ScriptDir "bin\Release\$ModId.dll"
if (-not (Test-Path $dll)) { Fail "编译显示成功，但没找到 $dll 。请把 $BuildLog 发给我。" }
Say "编译成功。" Green

# ---------- 5. 安装 ----------
Say ""
Say "[5/5] 安装到游戏……"
try {
    New-Item -ItemType Directory -Force -Path $ModDir | Out-Null
    Copy-Item $dll $ModDir -Force
    Copy-Item (Join-Path $ScriptDir "$ModId.json") $ModDir -Force
} catch {
    Fail "复制文件失败：$($_.Exception.Message)。请确认游戏已经完全退出。"
}
Say "已安装到：$ModDir" Green

Say ""
Say "==============================================" Cyan
Say "  全部完成！" Green
Say "  1. 启动游戏。如果游戏问要不要加载 MOD，选加载/启用。" White
Say "  2. 主菜单会多一个「传承」按钮。" White
Say "  3. 出问题时，把 %AppData%\SlayTheSpire2\logs\godot.log 发给我。" White
Say "==============================================" Cyan
exit 0
