$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$outDir = Join-Path $projectRoot 'dist'
New-Item -ItemType Directory -Path $outDir -Force | Out-Null
$sources = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' | ForEach-Object { $_.FullName })
& $compiler /nologo /target:winexe /platform:anycpu /optimize+ /utf8output /warn:4 /langversion:5 "/win32manifest:$projectRoot\app.manifest" "/win32icon:$projectRoot\assets\lightning.ico" "/resource:$projectRoot\assets\lightning.ico,Haiyuan.lightning.ico" "/resource:$projectRoot\app.config,Haiyuan.app.config" "/out:$outDir\西海岸宿舍电量查询.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll $sources
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
$obsoleteConfig = Join-Path $outDir '西海岸宿舍电量查询.exe.config'
if (Test-Path -LiteralPath $obsoleteConfig) { Remove-Item -LiteralPath $obsoleteConfig }
Write-Output "Built: $outDir\西海岸宿舍电量查询.exe"
