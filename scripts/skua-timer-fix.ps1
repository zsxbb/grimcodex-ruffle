using namespace Mono.Cecil
using namespace Mono.Cecil.Cil
param([Parameter(Mandatory)][string]$OutputFile, [string]$Root = (Split-Path $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$source = Join-Path $Root 'dist/runtime/skua-runner/CodexSkuaRunner.dll'
if ((Get-FileHash -LiteralPath $source).Hash -ne 'DC80F54D4D8685F1BF778F9B26502BA8254F9E94455AFAC4460FF56A1DD516F9') {
    throw 'Requires original GrimCodex Skua runner. Refusing to patch an unknown or already patched build.'
}
if (Test-Path -LiteralPath $OutputFile) { throw 'Choose a new output path.' }
Add-Type -Path (Join-Path $Root 'grim/packages/Fody.6.8.2/netstandardtask/Mono.Cecil.dll')
$resolver = [DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory((Split-Path $source))
$reader = [ReaderParameters]::new()
$reader.AssemblyResolver = $resolver
$module = [ModuleDefinition]::ReadModule($source, $reader)
try {
    $type = $module.GetType('CodexSkuaRunner.Bridge.ScriptSkillImpl')
    $callback = $type.Methods | Where-Object Name -eq '<Start>b__34_0'
    $exchange = $module.GetMemberReferences() | Where-Object FullName -eq 'System.Int32 System.Threading.Interlocked::Exchange(System.Int32&,System.Int32)'
    $cancelled = $module.GetTypeReferences() | Where-Object FullName -eq 'System.OperationCanceledException'
    $log = $module.GetMemberReferences() | Where-Object FullName -eq 'System.Void System.Console::WriteLine(System.String)'
    $body = $callback.Body
    if (!$exchange -or !$cancelled -or !$log -or !$body -or $body.ExceptionHandlers.Count) {throw 'Unsupported callback'}
    # Equivalent to if (Interlocked.Exchange(ref busy, 1) != 0) return;
    # try { original callback } catch (OperationCanceledException) { report skipped tick; }
    # finally { Interlocked.Exchange(ref busy, 0); }
    $busy = [FieldDefinition]::new('_skillTickBusy',[FieldAttributes]::Private,$module.TypeSystem.Int32)
    $type.Fields.Add($busy)
    $il = $body.GetILProcessor()
    $start = $body.Instructions[0]
    $done = $il.Create([OpCodes]::Ret)
    foreach ($instruction in $body.Instructions) {
        if ($instruction.OpCode.Code -eq [Code]::Ret) {
            $instruction.OpCode = [OpCodes]::Leave
            $instruction.Operand = $done
        }
    }
    $il.InsertBefore($start,$il.Create([OpCodes]::Ldarg_0))
    $il.InsertBefore($start,$il.Create([OpCodes]::Ldflda,$busy))
    $il.InsertBefore($start,$il.Create([OpCodes]::Ldc_I4_1))
    $il.InsertBefore($start,$il.Create([OpCodes]::Call,$exchange))
    $il.InsertBefore($start,$il.Create([OpCodes]::Brtrue,$done))
    $handler = $il.Create([OpCodes]::Pop)
    $il.Append($handler)
    $il.Emit([OpCodes]::Ldstr,'[Skua] Skill tick cancelled; retrying on next interval.')
    $il.Emit([OpCodes]::Call,$log)
    $il.Emit([OpCodes]::Leave,$done)
    $release = $il.Create([OpCodes]::Ldarg_0)
    $il.Append($release)
    $il.Emit([OpCodes]::Ldflda,$busy)
    $il.Emit([OpCodes]::Ldc_I4_0)
    $il.Emit([OpCodes]::Call,$exchange)
    $il.Emit([OpCodes]::Pop)
    $il.Emit([OpCodes]::Endfinally)
    $il.Append($done)
    $catch = [ExceptionHandler]::new([ExceptionHandlerType]::Catch)
    $catch.CatchType = $cancelled
    $catch.TryStart = $start
    $catch.TryEnd = $handler
    $catch.HandlerStart = $handler
    $catch.HandlerEnd = $release
    $body.ExceptionHandlers.Add($catch)
    $finally = [ExceptionHandler]::new([ExceptionHandlerType]::Finally)
    $finally.TryStart = $start
    $finally.TryEnd = $release
    $finally.HandlerStart = $release
    $finally.HandlerEnd = $done
    $body.ExceptionHandlers.Add($finally)
    $module.Write([IO.Path]::GetFullPath($OutputFile))
} finally { $module.Dispose(); $resolver.Dispose() }
