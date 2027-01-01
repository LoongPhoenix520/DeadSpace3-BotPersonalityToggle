param(
    [string]$TccPath = ''
)

$ErrorActionPreference = 'Stop'

$ProjectDir     = Split-Path -Parent $MyInvocation.MyCommand.Path
$SrcCore        = Join-Path $ProjectDir 'src\patch_core.c'
$SrcVerMain     = Join-Path $ProjectDir 'src\version_proxy.c'
$SrcVerExports  = Join-Path $ProjectDir 'src\version_exports.c'
$SrcDsMain      = Join-Path $ProjectDir 'src\dsound_proxy.c'
$SrcDsExports   = Join-Path $ProjectDir 'src\dsound_exports.c'
$SrcAsiMain     = Join-Path $ProjectDir 'src\asi_plugin.c'

$OutDir         = Join-Path $ProjectDir 'dll成品'
$OutVerDll      = Join-Path $OutDir 'version.dll'
$OutDsDll       = Join-Path $OutDir 'dsound.dll'
$OutAsi         = Join-Path $OutDir 'DS3NoBotPersonality.asi'
$TmpDir         = Join-Path $ProjectDir '.build_tmp'

function Resolve-TccExecutable {
    param([string]$Hint)

    if (-not [string]::IsNullOrWhiteSpace($Hint)) {
        if (Test-Path -LiteralPath $Hint) { return (Resolve-Path -LiteralPath $Hint).Path }
        throw "指定的 TCC 编译器不存在: $Hint"
    }

    if (-not [string]::IsNullOrWhiteSpace($env:TCC_PATH)) {
        $envPath = $env:TCC_PATH.Trim().Trim('"')
        if (Test-Path -LiteralPath $envPath) { return (Resolve-Path -LiteralPath $envPath).Path }
    }

    $localConfig = Join-Path $ProjectDir '.tcc_path'
    if (Test-Path -LiteralPath $localConfig) {
        $line = Get-Content -LiteralPath $localConfig -Encoding UTF8 |
            ForEach-Object { $_.Trim() } |
            Where-Object { $_ -and -not $_.StartsWith('#') } |
            Select-Object -First 1
        if ($line) {
            $candidate = $line.Trim('"')
            if (-not [System.IO.Path]::IsPathRooted($candidate)) {
                $candidate = Join-Path $ProjectDir $candidate
            }
            if (Test-Path -LiteralPath $candidate) { return (Resolve-Path -LiteralPath $candidate).Path }
            throw ".tcc_path 中指定的 TCC 编译器不存在: $candidate"
        }
    }

    $cmd = Get-Command 'tcc.exe' -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    throw '未找到 32 位 TCC 编译器（tcc.exe）。请将其加入 PATH、设置环境变量 TCC_PATH、在项目根目录创建 .tcc_path，或通过 -TccPath 指定路径。'
}

# 原地修正 PE 导出表的 AddressOfFunctions 与 AddressOfNameOrdinals，
# 使 dsound.dll 的 12 个导出序数（1..12）与 SysWOW64\dsound.dll 逐项一致。
function Set-PeExportOrdinals {
    param(
        [string]$DllPath,
        [hashtable]$ExpectedOrdinalByName
    )

    [byte[]]$bytes = [System.IO.File]::ReadAllBytes($DllPath)
    $peOff = [BitConverter]::ToUInt32($bytes, 0x3C)
    if ([BitConverter]::ToUInt32($bytes, $peOff) -ne 0x00004550) {
        throw "无效的 PE 头: $DllPath"
    }

    $numSec = [BitConverter]::ToUInt16($bytes, $peOff + 6)
    $optSz  = [BitConverter]::ToUInt16($bytes, $peOff + 20)
    $expRva = [BitConverter]::ToUInt32($bytes, $peOff + 24 + 96)
    if ($expRva -eq 0) {
        throw "DLL 缺少导出表: $DllPath"
    }

    $sections = @()
    $secBase = $peOff + 24 + $optSz
    for ($i = 0; $i -lt $numSec; $i++) {
        $off = $secBase + $i * 40
        $vsz  = [BitConverter]::ToUInt32($bytes, $off + 8)
        $va   = [BitConverter]::ToUInt32($bytes, $off + 12)
        $rsz  = [BitConverter]::ToUInt32($bytes, $off + 16)
        $rptr = [BitConverter]::ToUInt32($bytes, $off + 20)
        $sz   = [Math]::Max($vsz, $rsz)
        $sections += [PSCustomObject]@{ VA = $va; Size = $sz; RawPtr = $rptr }
    }

    function Convert-RvaToOffset([uint32]$rva) {
        foreach ($s in $sections) {
            if ($rva -ge $s.VA -and $rva -lt ($s.VA + $s.Size)) {
                return [int]($s.RawPtr + ($rva - $s.VA))
            }
        }
        throw "无法映射 RVA: 0x$($rva.ToString('X8'))"
    }

    $expOff = Convert-RvaToOffset $expRva
    $nFuncs = [BitConverter]::ToUInt32($bytes, $expOff + 20)
    $nNames = [BitConverter]::ToUInt32($bytes, $expOff + 24)
    $fRva   = [BitConverter]::ToUInt32($bytes, $expOff + 28)
    $nRva   = [BitConverter]::ToUInt32($bytes, $expOff + 32)
    $oRva   = [BitConverter]::ToUInt32($bytes, $expOff + 36)

    if ($nFuncs -ne $ExpectedOrdinalByName.Count -or $nNames -ne $ExpectedOrdinalByName.Count) {
        throw "导出数量不匹配: 实际 funcs=$nFuncs names=$nNames，预期 $($ExpectedOrdinalByName.Count)"
    }

    $fOff = Convert-RvaToOffset $fRva
    $nOff = Convert-RvaToOffset $nRva
    $oOff = Convert-RvaToOffset $oRva

    $orderedNames = @()
    $funcRvaByName = @{}
    for ($i = 0; $i -lt $nNames; $i++) {
        $nameRva = [BitConverter]::ToUInt32($bytes, $nOff + $i * 4)
        $ordIdx  = [BitConverter]::ToUInt16($bytes, $oOff + $i * 2)
        $fnRva   = [BitConverter]::ToUInt32($bytes, $fOff + $ordIdx * 4)
        $strOff  = Convert-RvaToOffset $nameRva
        $strEnd  = $strOff
        while ($bytes[$strEnd] -ne 0) { $strEnd++ }
        $name = [System.Text.Encoding]::ASCII.GetString($bytes, $strOff, $strEnd - $strOff)
        $orderedNames += $name
        $funcRvaByName[$name] = $fnRva
    }

    # 校验所有预期导出名存在且 AddressOfNames 保持 ASCII 严格升序
    for ($i = 0; $i -lt $orderedNames.Count; $i++) {
        $nm = $orderedNames[$i]
        if (-not $ExpectedOrdinalByName.ContainsKey($nm)) {
            throw "发现未预期的导出函数: $nm"
        }
        if ($i -gt 0 -and [string]::CompareOrdinal($orderedNames[$i - 1], $nm) -ge 0) {
            throw "AddressOfNames 未按 ASCII 升序排列: $($orderedNames[$i - 1]) >= $nm"
        }
    }

    # Base 固定为 1
    [Array]::Copy([BitConverter]::GetBytes([uint32]1), 0, $bytes, $expOff + 16, 4)

    # 重建 AddressOfFunctions（按真实序数 1..N 槽位排列）
    $newEat = New-Object uint32[] $nFuncs
    foreach ($kv in $ExpectedOrdinalByName.GetEnumerator()) {
        $slot = [int]$kv.Value - 1
        $newEat[$slot] = [uint32]$funcRvaByName[$kv.Key]
    }
    for ($i = 0; $i -lt $nFuncs; $i++) {
        [Array]::Copy([BitConverter]::GetBytes($newEat[$i]), 0, $bytes, $fOff + $i * 4, 4)
    }

    # 重建 AddressOfNameOrdinals（将每个字母序名字映射到真实序数槽位）
    for ($i = 0; $i -lt $nNames; $i++) {
        $nm = $orderedNames[$i]
        $slot = [uint16]([int]$ExpectedOrdinalByName[$nm] - 1)
        [Array]::Copy([BitConverter]::GetBytes($slot), 0, $bytes, $oOff + $i * 2, 2)
    }

    [System.IO.File]::WriteAllBytes($DllPath, $bytes)
}

$TccExe = Resolve-TccExecutable -Hint $TccPath

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
New-Item -ItemType Directory -Force -Path $TmpDir | Out-Null

$prevTemp = $env:TEMP
$prevTmp  = $env:TMP
try {
    $env:TEMP = $TmpDir
    $env:TMP  = $TmpDir

    Push-Location $ProjectDir
    try {
        # 1. 构建 version.dll（主槽位）
        & $TccExe -shared -O2 -Wall -o $OutVerDll $SrcCore $SrcVerMain $SrcVerExports -lkernel32
        if ($LASTEXITCODE -ne 0) { throw "编译 version.dll 失败，退出码: $LASTEXITCODE" }

        # 2. 构建 dsound.dll（备用槽位，并修正非字母序导出序数 1..12）
        & $TccExe -shared -O2 -Wall -o $OutDsDll $SrcCore $SrcDsMain $SrcDsExports -lkernel32
        if ($LASTEXITCODE -ne 0) { throw "编译 dsound.dll 失败，退出码: $LASTEXITCODE" }

        $dsoundOrdinals = @{
            'DirectSoundCreate'            = 1
            'DirectSoundEnumerateA'        = 2
            'DirectSoundEnumerateW'        = 3
            'DllCanUnloadNow'              = 4
            'DllGetClassObject'            = 5
            'DirectSoundCaptureCreate'     = 6
            'DirectSoundCaptureEnumerateA' = 7
            'DirectSoundCaptureEnumerateW' = 8
            'GetDeviceID'                  = 9
            'DirectSoundFullDuplexCreate'  = 10
            'DirectSoundCreate8'           = 11
            'DirectSoundCaptureCreate8'    = 12
        }
        Set-PeExportOrdinals -DllPath $OutDsDll -ExpectedOrdinalByName $dsoundOrdinals

        # 3. 构建 DS3NoBotPersonality.asi（纯插件版，供 TauPatch / ASI Loader 加载）
        & $TccExe -shared -O2 -Wall -o $OutAsi $SrcCore $SrcAsiMain -lkernel32
        if ($LASTEXITCODE -ne 0) { throw "编译 DS3NoBotPersonality.asi 失败，退出码: $LASTEXITCODE" }

        # 清理 TCC 附带生成的 .def 文件
        Get-ChildItem -LiteralPath $OutDir -Filter '*.def' -ErrorAction SilentlyContinue | Remove-Item -Force
    } finally {
        Pop-Location
    }
} finally {
    $env:TEMP = $prevTemp
    $env:TMP  = $prevTmp
    if (Test-Path -LiteralPath $TmpDir) {
        Remove-Item -Recurse -Force -LiteralPath $TmpDir
    }
}

foreach ($f in @($OutVerDll, $OutDsDll, $OutAsi)) {
    $info = Get-Item -LiteralPath $f
    $sha  = (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Host ("编译成功: {0} ({1} bytes, SHA256={2})" -f $info.Name, $info.Length, $sha)
}
