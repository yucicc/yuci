# 尖塔传承（SpireLegacy）安装 / 卸载 / 打包分享脚本
# 用法：双击同一个文件夹里的 install.bat（安装）、uninstall.bat（卸载）、share.bat（打包发给朋友）。
# 安装：找到游戏目录 → 备份存档 → 编译 MOD → 复制到游戏的 mods 文件夹。
# 朋友收到的安装包里没有源代码、只有编译好的 MOD：这时不编译，直接复制（也不需要 .NET SDK）。

param(
    [string]$GamePath = "",
    [switch]$SkipBackup,
    [switch]$Uninstall,
    [switch]$Share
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
# 旁边没有源代码（.csproj）= 这是发给朋友的安装包，SpireLegacy 文件夹里是编译好的 MOD
$Prebuilt = -not (Test-Path $Project)
$PackedMod = Join-Path $ScriptDir $ModId
$BuildInfo = Join-Path $ScriptDir "build-info.txt"

function Say([string]$msg, [string]$color = "White") { Write-Host $msg -ForegroundColor $color }

function Fail([string]$msg) {
    Say ""
    Say "【没成功】$msg" Red
    Say "请把这个窗口里的文字截图（或者复制）发给我。" Yellow
    exit 1
}

$script:StepNo = 0
function Step([string]$text) {
    $script:StepNo++
    Say ""
    Say "[$($script:StepNo)/$($script:StepTotal)] $text"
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

# 游戏版本：优先读游戏目录里的 release_info.json（例如 v0.114.0），读不到再用 sts2.dll 的文件版本
function Get-GameVersion([string]$dir) {
    $info = Join-Path $dir "release_info.json"
    if (Test-Path $info) {
        try {
            $raw = Get-Content $info -Raw -Encoding UTF8
            try {
                $obj = $raw | ConvertFrom-Json
                foreach ($p in $obj.PSObject.Properties) {
                    if ($p.Name -match '^(release_?)?version$' -and $p.Value -is [string] -and $p.Value -match '\d+\.\d+') { return $p.Value.Trim() }
                }
            } catch { }
            $m = [regex]::Match($raw, 'v\d+\.\d+\.\d+')
            if ($m.Success) { return $m.Value }
        } catch { }
    }
    try { return [string](Get-Item (Join-Path $dir "data_sts2_windows_x86_64\sts2.dll")).VersionInfo.ProductVersion } catch { return "" }
}

function Get-ModVersion {
    $json = Join-Path $ScriptDir "$ModId.json"
    if (-not (Test-Path $json)) { $json = Join-Path $PackedMod "$ModId.json" }
    try { return [string](Get-Content $json -Raw -Encoding UTF8 | ConvertFrom-Json).version } catch { return "" }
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

function Invoke-Build {
    if (-not (Test-DotnetSdk)) {
        Say "没有找到 .NET SDK 9（编译需要它，只用装一次）。" Yellow
        if (Get-Command winget -ErrorAction SilentlyContinue) {
            $ans = Read-Host "要现在自动安装吗？输入 Y 然后回车（会弹出安装窗口，选“是”）"
            if ($ans -match '^[Yy]') {
                & winget install --id Microsoft.DotNet.SDK.9 -e --accept-package-agreements --accept-source-agreements | Out-Host
                $env:Path = [Environment]::GetEnvironmentVariable("Path", "Machine") + ";" + [Environment]::GetEnvironmentVariable("Path", "User")
            }
        }
        if (-not (Test-DotnetSdk)) {
            Fail "还是没有 .NET SDK。请打开 https://dotnet.microsoft.com/zh-cn/download/dotnet/9.0 ，下载 “SDK” 里的 Windows x64 安装包，装好后重新双击。"
        }
    }
    Say "正在编译（第一次可能要一两分钟）……" DarkGray
    & dotnet build $Project -c Release -nologo "-p:Sts2Path=$GamePath" 2>&1 | Tee-Object -FilePath $BuildLog | Out-Host
    if ($LASTEXITCODE -ne 0) {
        Fail "编译出错了。详细记录在 $BuildLog ，请把这个文件发给我。"
    }
    if (-not (Test-Path (Join-Path $ScriptDir "bin\Release\$ModId.dll"))) {
        Fail "编译显示成功，但没找到编译出来的 $ModId.dll 。请把 $BuildLog 发给我。"
    }
    Say "编译成功。" Green
}

# 朋友安装包里的说明（{MODVERSION}、{GAMEVERSION} 打包时会换成实际版本号）
$ShareReadme = @'
尖塔传承（Spire Legacy）v{MODVERSION}
杀戮尖塔2 的局外养成 MOD：每打完一局都会结算「余烬」，用余烬学永久天赋，下一局生效。

━━ 安装 ━━
1. 先完全退出游戏。
2. 把压缩包解压出来（右键 → 全部解压缩），打开解压出来的文件夹。
3. 双击「安装.bat」。它会自动找到游戏，把存档备份到桌面，再把 MOD 放进游戏的 mods 文件夹。
   如果弹出安全提示，选“运行”或“仍要运行”。
4. 启动游戏。如果游戏问要不要加载 MOD，选启用。主菜单会多一个「传承」按钮。

━━ 安装.bat 用不了时：手动安装 ━━
把这里的 SpireLegacy 文件夹整个复制到游戏目录的 mods 文件夹里（没有 mods 就新建一个）。
游戏目录：Steam 里右键「杀戮尖塔2」→ 管理 → 浏览本地文件。
放好以后应该是：游戏目录\mods\SpireLegacy\SpireLegacy.dll

━━ 游戏版本 ━━
这个 MOD 是按游戏版本 {GAMEVERSION} 打包的。
你的游戏版本不一样的话，MOD 可能用不了：在 Steam 里右键「杀戮尖塔2」→ 属性 → 测试版，换成同一个版本。

━━ 怎么玩 ━━
· 打完一局（输赢都算）结算余烬，在主菜单「传承」里学天赋，下一局生效。
· 天赋可以随时免费重置；选角色时可以关掉本局的传承效果（关掉的话这局余烬多给 30%）。
· 联机、每日挑战等特殊模式里天赋不生效，但照常结算余烬。
· 装了 MOD 后游戏会用单独的一份存档（MOD 存档），原来的存档不会被改动。

━━ 卸载 ━━
双击「卸载.bat」，或者直接删掉 游戏目录\mods\SpireLegacy 文件夹。

━━ 遇到问题 ━━
出问题后先别重开游戏（重开可能会把记录冲掉），把这个文件发给作者：
%AppData%\SlayTheSpire2\logs\godot.log
（在文件管理器地址栏输入 %AppData%\SlayTheSpire2\logs 回车就能找到）
'@

# 打包：编译好的 MOD + 安装/卸载脚本 + 说明 → 桌面上的 zip
function New-SharePackage([string]$gameVersion) {
    $modVersion = Get-ModVersion
    $shownGame = $gameVersion
    if (-not $shownGame) { $shownGame = "（未知）" }
    $name = "尖塔传承-v$modVersion"
    $stage = Join-Path ([System.IO.Path]::GetTempPath()) ("SpireLegacyShare_" + [guid]::NewGuid().ToString("N"))
    $root = Join-Path $stage $name
    $modOut = Join-Path $root $ModId
    New-Item -ItemType Directory -Force -Path $modOut | Out-Null
    Copy-Item (Join-Path $ScriptDir "bin\Release\$ModId.dll") $modOut -Force
    Copy-Item (Join-Path $ScriptDir "$ModId.json") $modOut -Force
    Copy-Item (Join-Path $ScriptDir "install.ps1") $root -Force
    Copy-Item (Join-Path $ScriptDir "install.bat") (Join-Path $root "安装.bat") -Force
    Copy-Item (Join-Path $ScriptDir "uninstall.bat") (Join-Path $root "卸载.bat") -Force
    $noBom = New-Object System.Text.UTF8Encoding($false)
    $withBom = New-Object System.Text.UTF8Encoding($true)
    [System.IO.File]::WriteAllText((Join-Path $root "build-info.txt"), "ModVersion=$modVersion`r`nGameVersion=$gameVersion`r`n", $noBom)
    $readme = $ShareReadme.Replace("{MODVERSION}", $modVersion).Replace("{GAMEVERSION}", $shownGame)
    $readme = [regex]::Replace($readme, "`r?`n", "`r`n")
    [System.IO.File]::WriteAllText((Join-Path $root "说明.txt"), $readme, $withBom)

    $desktop = [Environment]::GetFolderPath("Desktop")
    if ([string]::IsNullOrWhiteSpace($desktop) -or -not (Test-Path $desktop)) { $desktop = $ScriptDir }
    $script:ZipPath = Join-Path $desktop "$name.zip"
    if (Test-Path $script:ZipPath) { Remove-Item $script:ZipPath -Force }
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($root, $script:ZipPath, [System.IO.Compression.CompressionLevel]::Optimal, $true, [System.Text.Encoding]::UTF8)
    Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
}

if ($Share -and $Prebuilt) { Fail "这是发给朋友的安装包，不能再打包。请在 MOD 源代码文件夹里双击 share.bat。" }

$title = "安装程序"
$script:StepTotal = 5
if ($Share) { $title = "打包分享"; $script:StepTotal = 3 }
elseif ($Uninstall) { $title = "卸载"; $script:StepTotal = 2 }
elseif ($Prebuilt) { $script:StepTotal = 4 }

Say "==============================================" Cyan
Say "  尖塔传承（SpireLegacy）$title" Cyan
Say "==============================================" Cyan

# ---------- 找游戏目录 ----------
Step "寻找杀戮尖塔2 的安装位置……"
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
$gameVersion = Get-GameVersion $GamePath
if ($gameVersion) { Say ("游戏文件版本：" + $gameVersion) DarkGray }

# ---------- 卸载 ----------
if ($Uninstall) {
    Step "卸载……"
    if (Test-Path $ModDir) {
        try { Remove-Item $ModDir -Recurse -Force } catch { Fail "删除失败，请先关闭游戏再试。($($_.Exception.Message))" }
        Say "已卸载：删除了 $ModDir" Green
    } else {
        Say "游戏里没有装尖塔传承，不需要卸载。" Green
    }
    Say "（传承进度保存在 %AppData%\SlayTheSpire2\SpireLegacy，没有删除，重新安装后还在。）" DarkGray
    exit 0
}

# ---------- 打包分享 ----------
if ($Share) {
    Step "编译 MOD……"
    Invoke-Build
    Step "打包……"
    try { New-SharePackage $gameVersion } catch { Fail "打包失败：$($_.Exception.Message)" }
    Say "已生成：$($script:ZipPath)" Green
    Say ""
    Say "==============================================" Cyan
    Say "  打包完成！" Green
    Say "  1. 把桌面上的这个压缩包发给朋友（QQ、微信都行）。" White
    Say "  2. 朋友解压后双击「安装.bat」，说明都写在里面的「说明.txt」。" White
    if ($gameVersion) { Say "  3. 朋友的游戏版本要和你一样（你的是 $gameVersion）。" White }
    else { Say "  3. 朋友的游戏版本要和你一样（同一个 Steam 测试版分支）。" White }
    Say "==============================================" Cyan
    try { Start-Process -FilePath "explorer.exe" -ArgumentList "/select,`"$($script:ZipPath)`"" } catch { }
    exit 0
}

# ---------- 安装包：核对游戏版本 ----------
if ($Prebuilt) {
    if (-not (Test-Path (Join-Path $PackedMod "$ModId.dll")) -or -not (Test-Path (Join-Path $PackedMod "$ModId.json"))) {
        Fail "安装包不完整：缺少 $ModId 文件夹里的文件。请把整个压缩包重新解压，再双击「安装.bat」。"
    }
    $packedFor = ""
    if (Test-Path $BuildInfo) {
        foreach ($line in (Get-Content $BuildInfo -Encoding UTF8)) {
            if ($line -match '^GameVersion=(.*)$') { $packedFor = $Matches[1].Trim() }
        }
    }
    if ($packedFor -and $gameVersion -and $packedFor -ne $gameVersion) {
        Say ""
        Say "注意：这个 MOD 是按游戏版本 $packedFor 打包的，你的游戏是 $gameVersion。" Yellow
        Say "版本不同可能用不了。最好换成同一个版本：Steam 里右键「杀戮尖塔2」→ 属性 → 测试版。" Yellow
        [void](Read-Host "想先装上试试就按回车继续（不想装就直接关掉这个窗口）")
    }
}

# ---------- 检查游戏是否在运行 ----------
Step "检查游戏是否在运行……"
$running = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($GamePath, [System.StringComparison]::OrdinalIgnoreCase) }
while ($running) {
    Say "游戏正在运行。请先完全退出游戏，然后按回车继续。" Yellow
    [void](Read-Host)
    $running = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($GamePath, [System.StringComparison]::OrdinalIgnoreCase) }
}
Say "游戏没在运行。" Green

# ---------- 备份存档 ----------
Step "备份存档……"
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

# ---------- 编译（安装包里已经编译好，跳过） ----------
if ($Prebuilt) {
    $dll = Join-Path $PackedMod "$ModId.dll"
    $json = Join-Path $PackedMod "$ModId.json"
} else {
    Step "编译 MOD……"
    Invoke-Build
    $dll = Join-Path $ScriptDir "bin\Release\$ModId.dll"
    $json = Join-Path $ScriptDir "$ModId.json"
}

# ---------- 安装 ----------
Step "安装到游戏……"
try {
    New-Item -ItemType Directory -Force -Path $ModDir | Out-Null
    Copy-Item $dll $ModDir -Force
    Copy-Item $json $ModDir -Force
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
