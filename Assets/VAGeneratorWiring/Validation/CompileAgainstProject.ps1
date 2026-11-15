param([string]$ProjectRoot = 'C:\Users\Efeak\Documents\VA_GIt\VA',
      [string]$EditorData = 'C:\Program Files\Unity\Hub\Editor\6000.5.10f1\Editor\Data')
$ErrorActionPreference = 'Stop'
$refs = @(Get-ChildItem -LiteralPath (Join-Path $EditorData 'NetStandard\ref\2.1.0') -Filter '*.dll')
$refs += Get-ChildItem -LiteralPath (Join-Path $EditorData 'Managed\UnityEngine') -Filter '*.dll'
$refs += Get-Item -LiteralPath (Join-Path $EditorData 'Managed\UnityEngine.dll'),(Join-Path $EditorData 'Managed\UnityEditor.dll')
foreach ($name in @('UnityEngine.UI.dll','Unity.InputSystem.dll','Assembly-CSharp.dll')) {
    $refs += Get-Item -LiteralPath (Join-Path $ProjectRoot ('Library\ScriptAssemblies\' + $name))
}
$sources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot '..\Assets\VAGeneratorWiring') -Recurse -Filter '*.cs'
$rsp = @('/nologo','/target:library','/langversion:9','/define:UNITY_EDITOR,UNITY_6000_0_OR_NEWER,ENABLE_INPUT_SYSTEM',
    ('/out:"'+$PSScriptRoot+'\GeneratorCompileCheck.dll"'))
$rsp += $refs | Sort-Object FullName -Unique | ForEach-Object { '/reference:"'+$_.FullName+'"' }
$rsp += $sources | ForEach-Object { '"'+$_.FullName+'"' }
$responseFile = Join-Path $PSScriptRoot 'compile.rsp'
$rsp | Set-Content -LiteralPath $responseFile
$compiler = Get-ChildItem -LiteralPath (Join-Path $EditorData 'DotNetSdk\sdk') -Directory | ForEach-Object {
    Join-Path $_.FullName 'Roslyn\bincore\csc.dll'
} | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
& (Join-Path $EditorData 'DotNetSdk\dotnet.exe') $compiler ('@'+$responseFile)
if ($LASTEXITCODE -ne 0) { throw 'Generator source compilation failed.' }
Write-Host 'PASS: runtime and editor sources compile against the inspected Unity/game assemblies.'
