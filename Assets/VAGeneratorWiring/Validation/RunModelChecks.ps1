$ErrorActionPreference = 'Stop'
$editorData = 'C:\Program Files\Unity\Hub\Editor\6000.5.10f1\Editor\Data'
$mono = Join-Path $editorData 'MonoBleedingEdge\bin\mono.exe'
$compiler = Join-Path $editorData 'MonoBleedingEdge\lib\mono\4.5\csc.exe'
$modelSource = Join-Path $PSScriptRoot '..\Assets\VAGeneratorWiring\Runtime\GeneratorModel.cs'
$testSource = Join-Path $PSScriptRoot 'GeneratorModelChecks.cs'
$testExecutable = Join-Path $PSScriptRoot 'GeneratorModelChecks.exe'
& $mono $compiler /nologo /langversion:latest /target:exe "/out:$testExecutable" $modelSource $testSource
if ($LASTEXITCODE -ne 0) { throw 'Generator model checks did not compile.' }
& $mono $testExecutable
if ($LASTEXITCODE -ne 0) { throw 'Generator model checks failed.' }
