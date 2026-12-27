using namespace Mono.Cecil
using namespace Mono.Cecil.Cil
param([Parameter(Mandatory)][string]$Root, [Parameter(Mandatory)][string]$Out)
$ErrorActionPreference='Stop'
$src=Join-Path $Root 'dist/runtime/skua-runner'
$dll=Join-Path $src 'CodexSkuaRunner.dll'
if((Get-FileHash -LiteralPath $dll).Hash -ne '1DC0E50AF5FD19BFD7C7FD800FF59270EDF5A361EE3EDCD546D888161B8E9778'){throw 'Requires timer-fixed runner'}
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$outDir=(Resolve-Path $Out).Path
if ($outDir -eq (Resolve-Path $src).Path){throw 'Use a separate staging folder'}
$helper=Join-Path $outDir 'GrimCodex.QuestFlow.dll'
$refs=Get-ChildItem "$env:ProgramFiles/dotnet/packs/Microsoft.NETCore.App.Ref/8.*/ref/net8.0" -Directory | Sort-Object FullName -Descending | Select-Object -First 1
$csc=Get-ChildItem "$env:ProgramFiles/dotnet/sdk/8.*/Roslyn/bincore/csc.dll" | Sort-Object FullName -Descending | Select-Object -First 1
$references=Get-ChildItem $refs.FullName -Filter '*.dll' | ForEach-Object {"/reference:$($_.FullName)"}
dotnet $csc.FullName /nologo /deterministic /target:library /optimize+ /nullable:enable /nostdlib "/out:$helper" $references "/reference:$src/Skua.Core.Interfaces.dll" "/reference:$src/Skua.Core.Models.dll" "/reference:$src/CommunityToolkit.Mvvm.dll" "$PSScriptRoot/QuestFlow.cs"
if ($LASTEXITCODE){throw 'Compiler failed'}
Add-Type -Path (Join-Path $Root 'grim/packages/Fody.6.8.2/netstandardtask/Mono.Cecil.dll')
$resolver=[DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory($src)
$resolver.AddSearchDirectory($outDir)
$reader=[ReaderParameters]::new()
$reader.AssemblyResolver=$resolver
$m=[ModuleDefinition]::ReadModule($dll,$reader)
$adapter=[ModuleDefinition]::ReadModule($helper,$reader)
try {
    $flow=$adapter.GetType('GrimCodex.Skua.QuestFlow')
    $quest=$m.GetType('CodexSkuaRunner.Bridge.ScriptQuestImpl')
    $bot=$quest.Fields | Where-Object Name -eq '<bot>P'
    foreach($method in $flow.Methods | Where-Object IsPublic){
        $call=$m.ImportReference($method)
        if ($method.Name -eq 'Tick'){
            $timer=$m.GetType('CodexSkuaRunner.Bridge.ScriptInterfaceImpl').Methods | Where-Object Name -eq '<.ctor>b__163_0'
            $il=$timer.Body.GetILProcessor()
            $first=$timer.Body.Instructions[0]
            $il.InsertBefore($first,$il.Create([OpCodes]::Ldarg_0))
            $il.InsertBefore($first,$il.Create([OpCodes]::Call,$call))
            continue
        }
        $sig=($method.Parameters | Select-Object -Skip 1 | ForEach-Object {$_.ParameterType.FullName}) -join ','
        $target=@($quest.Methods | Where-Object {$_.Name -eq $method.Name -and ($_.Parameters.ParameterType.FullName -join ',') -eq $sig})
        if($target.Count -ne 1 -or $target[0].ReturnType.FullName -ne $method.ReturnType.FullName){throw "Signature mismatch $method"}
        $f=$target[0]
        $f.Body=[MethodBody]::new($f)
        $il=$f.Body.GetILProcessor()
        $il.Emit([OpCodes]::Ldarg_0)
        $il.Emit([OpCodes]::Ldfld,$bot)
        foreach ($arg in $f.Parameters){$il.Emit([OpCodes]::Ldarg,$arg)}
        $il.Emit([OpCodes]::Call,$call)
        $il.Emit([OpCodes]::Ret)
    }
    $m.Write((Join-Path $outDir 'CodexSkuaRunner.dll'))
    $deps=Get-Content -LiteralPath "$src/CodexSkuaRunner.deps.json" -Raw
    if (!$deps.Contains('"CodexSkuaRunner.dll": {}')){throw 'Unexpected dependency layout'}
    $deps.Replace('"CodexSkuaRunner.dll": {}','"CodexSkuaRunner.dll": {}, "GrimCodex.QuestFlow.dll": {}') | Set-Content -LiteralPath "$outDir/CodexSkuaRunner.deps.json" -Encoding utf8NoBOM
}finally{$adapter.Dispose();$m.Dispose();$resolver.Dispose()}
