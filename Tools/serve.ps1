# ビルドした Web 版を、この PC の中だけで開けるようにする。
#   powershell -ExecutionPolicy Bypass -File Tools/serve.ps1 [-Root Build/Web] [-Port 8123]
param([string]$Root = 'Build/Web', [int]$Port = 8123)
$base = [IO.Path]::GetFullPath((Join-Path (Resolve-Path (Join-Path $PSScriptRoot '..')) $Root)).TrimEnd('\') + '\'
$types = @{ '.html' = 'text/html; charset=utf-8'; '.js' = 'text/javascript'; '.wasm' = 'application/wasm'; '.css' = 'text/css'; '.json' = 'application/json'; '.png' = 'image/png' }
$listener = [Net.HttpListener]::new(); $listener.Prefixes.Add("http://localhost:$Port/"); $listener.Start()
Write-Host "http://localhost:$Port/  ($Root)"
while ($true) {
  $context = $listener.GetContext(); $response = $context.Response
  try {
    $name = [Uri]::UnescapeDataString($context.Request.Url.AbsolutePath).TrimStart('/')
    if (-not $name) { $name = 'index.html' }
    $file = [IO.Path]::GetFullPath((Join-Path $base $name))
    if ($file.StartsWith($base) -and [IO.File]::Exists($file)) {
      $type = $types[[IO.Path]::GetExtension($file)]; if (-not $type) { $type = 'application/octet-stream' }
      $response.ContentType = $type; $response.Headers['Cache-Control'] = 'no-store'
      $bytes = [IO.File]::ReadAllBytes($file); $response.ContentLength64 = $bytes.Length
      $response.OutputStream.Write($bytes, 0, $bytes.Length)
    }
    else { $response.StatusCode = 404 }
  }
  catch { Write-Host $_.Exception.Message }
  finally { try { $response.Close() } catch { } }
}
