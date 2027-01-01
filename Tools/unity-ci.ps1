# テスト、シーンの生成、Web 版のビルドをまとめて実行する。Unity Hub を起動してから使うこと（ライセンス取得のため）。
#   powershell -ExecutionPolicy Bypass -File Tools\unity-ci.ps1 -Step test|scene|build|all
#   all: シーンを作り直してからビルドする
param([ValidateSet('test', 'scene', 'build', 'all')][string]$Step = 'test')
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$results = "$root\TestResults"
New-Item -ItemType Directory -Force "$root\Logs", $results | Out-Null
$version = ((Get-Content "$root\ProjectSettings\ProjectVersion.txt" | Select-String 'm_EditorVersion:') -split ':\s*')[1].Trim()
$unity = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
if (-not (Get-Process 'Unity Hub' -ErrorAction SilentlyContinue)) { Write-Host 'Unity Hub が動いていません。ライセンスを取得できないので、先に起動してください。' }
$log = "$root\Logs\$Step.log"
$a = @('-batchmode', '-projectPath', "`"$root`"", '-buildTarget', 'WebGL', '-logFile', "`"$log`"")
switch ($Step) {
  'test'  { $a += @('-runTests', '-testPlatform', 'EditMode', '-testResults', "`"$results\editmode.xml`"") }
  'scene' { $a += @('-quit', '-executeMethod', 'ZapFlow.Editor.SceneBuilder.Build') }
  'build' { $a += @('-quit', '-executeMethod', 'ZapFlow.Editor.BuildScript.BuildWeb') }
  'all'   { $a += @('-quit', '-executeMethod', 'ZapFlow.Editor.BuildScript.SceneAndBuild') }
}
if ($Step -eq 'test' -and (Test-Path "$results\editmode.xml")) { Remove-Item "$results\editmode.xml" }
$p = Start-Process $unity -PassThru -Wait -ArgumentList $a
Get-Content $log -Encoding UTF8 | Where-Object { $_ -match 'error CS\d+|\[ZF\]|No valid Unity|Exception:|Shader error' } | Select-Object -Unique
if ($Step -eq 'test' -and (Test-Path "$results\editmode.xml")) {
  $r = ([xml](Get-Content "$results\editmode.xml" -Encoding UTF8)).'test-run'
  "total=$($r.total) passed=$($r.passed) failed=$($r.failed)"
}
exit $p.ExitCode
