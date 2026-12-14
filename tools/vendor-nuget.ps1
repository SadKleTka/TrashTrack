# Кладёт NuGet-пакеты ИИ (OnnxRuntime, ImageSharp и все их зависимости) в папку nuget-local/
# и пишет nuget.config, чтобы на компьютере без доступа к nuget.org они брались из репозитория.
#
# Запускать на машине, где Restore прошёл успешно (ноутбук), из корня репозитория:
#   powershell -ExecutionPolicy Bypass -File tools/vendor-nuget.ps1
# Потом: git add -A; git commit; git push

param(
    [string[]] $Roots = @('Microsoft.ML.OnnxRuntime', 'SixLabors.ImageSharp'),
    [string] $AssetsFile = 'Manager/ServiceManager/obj/project.assets.json'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
Set-Location $repo

$assetsPath = Join-Path $repo $AssetsFile
if (-not (Test-Path $assetsPath)) {
    throw "Нет $AssetsFile. Сначала сделайте Restore решения."
}

# Глобальная папка пакетов (обычно %USERPROFILE%\.nuget\packages)
$globalPackages = ((dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', '').Trim()
if (-not (Test-Path $globalPackages)) { throw "Не найдена папка пакетов: $globalPackages" }

# Граф зависимостей из project.assets.json: "Id/Version" -> dependencies
$assets = Get-Content $assetsPath -Raw -Encoding UTF8 | ConvertFrom-Json
$target = ($assets.targets.PSObject.Properties | Where-Object { $_.Name -notmatch '/' } | Select-Object -First 1).Value
$versions = @{}
$deps = @{}
foreach ($entry in $target.PSObject.Properties) {
    if ($entry.Value.type -ne 'package') { continue }
    $id, $version = $entry.Name -split '/', 2
    $key = $id.ToLowerInvariant()
    $versions[$key] = @{ Id = $id; Version = $version }
    $deps[$key] = @()
    if ($entry.Value.dependencies) {
        $deps[$key] = @($entry.Value.dependencies.PSObject.Properties | ForEach-Object { $_.Name.ToLowerInvariant() })
    }
}

# Все пакеты, до которых можно дойти от корневых
$needed = New-Object System.Collections.Generic.HashSet[string]
$queue = New-Object System.Collections.Generic.Queue[string]
foreach ($root in $Roots) {
    $key = $root.ToLowerInvariant()
    if (-not $versions.ContainsKey($key)) { throw "Пакет $root не найден в $AssetsFile" }
    $queue.Enqueue($key)
}
while ($queue.Count -gt 0) {
    $key = $queue.Dequeue()
    if (-not $needed.Add($key)) { continue }
    foreach ($dep in $deps[$key]) {
        if ($versions.ContainsKey($dep)) { $queue.Enqueue($dep) }
    }
}

$feed = Join-Path $repo 'nuget-local'
New-Item -ItemType Directory -Force $feed | Out-Null

$copied = @()
$large = $false
foreach ($key in ($needed | Sort-Object)) {
    $v = $versions[$key]
    $file = "$key.$($v.Version.ToLowerInvariant()).nupkg"
    $source = Join-Path $globalPackages (Join-Path $key (Join-Path $v.Version.ToLowerInvariant() $file))
    if (-not (Test-Path $source)) { throw "Нет файла $source" }
    Copy-Item $source $feed -Force
    $sizeMb = [math]::Round((Get-Item $source).Length / 1MB, 1)
    if ($sizeMb -gt 95) { $large = $true }
    $copied += $v.Id
    Write-Host ("{0,-45} {1,-10} {2,7} MB" -f $v.Id, $v.Version, $sizeMb)
}

# nuget.config: эти пакеты берутся только из nuget-local, остальное — с nuget.org
$patterns = ($copied | Sort-Object | ForEach-Object { "      <package pattern=`"$_`" />" }) -join "`r`n"
$config = @"
<?xml version="1.0" encoding="utf-8"?>
<!-- Сгенерировано tools/vendor-nuget.ps1. Пакеты ИИ лежат в nuget-local/, потому что в рабочей сети nuget.org недоступен. -->
<configuration>
  <packageSources>
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
    <add key="local" value="nuget-local" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
    <packageSource key="local">
$patterns
    </packageSource>
  </packageSourceMapping>
</configuration>
"@
Set-Content -Path (Join-Path $repo 'nuget.config') -Value $config -Encoding UTF8

# GitHub не принимает файлы больше 100 МБ: такие пакеты храним через Git LFS
if ($large) {
    git lfs install | Out-Null
    git lfs track "nuget-local/*.nupkg" | Out-Null
    Write-Host 'Есть пакеты больше 95 МБ: nuget-local/*.nupkg переведены в Git LFS (.gitattributes).'
}

Write-Host ''
Write-Host "Готово: $($copied.Count) пакетов в nuget-local/, nuget.config обновлён."
Write-Host 'Дальше: git add -A; git commit -m "Локальные NuGet-пакеты для ИИ"; git push'
