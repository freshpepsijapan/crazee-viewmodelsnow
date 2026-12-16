param(
    [string]$Game = 'C:\SPT',
    [string]$Destination = (Join-Path $PSScriptRoot '..\BepInEx\plugins\crazee-viewmodelsnow')
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $Game 'EscapeFromTarkov_Data\Managed'
$core = Join-Path $Game 'BepInEx\core'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$refs = foreach ($name in 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.PhysicsModule','UnityEngine.AnimationModule','UnityEngine.AudioModule','Assembly-CSharp','ItemTemplate.Types','ItemComponent.Types','DissonanceVoip','Comfort','Comfort.Unity') {
    '/reference:' + (Join-Path $managed ($name + '.dll'))
}
$refs += '/reference:' + (Join-Path $core 'BepInEx.dll')
$files = (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName
New-Item -ItemType Directory -Force -Path $Destination | Out-Null
$out = Join-Path $Destination 'crazee-viewmodelsnow.dll'
& $csc /nologo /noconfig /nostdlib+ /target:library /optimize+ /warn:4 /warnaserror+ "/out:$out" $refs $files
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
Get-Item -LiteralPath $out


