# Compile the production progression core and isolated tests using Unity's bundled SDK.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$sdk = 'C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Data/DotNetSdk'
$dir = Join-Path $root 'Temp/ExpeditionChecks'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$refs = Get-ChildItem "$sdk/packs/Microsoft.NETCore.App.Ref/*/ref/net8.0/*.dll" |
    ForEach-Object { '-r:"' + $_.FullName + '"' }
$refs | Set-Content "$dir/refs.rsp" -Encoding utf8
'{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' |
    Set-Content "$dir/check.runtimeconfig.json" -Encoding ascii
& "$sdk/dotnet.exe" "$sdk/sdk/8.0.318/Roslyn/bincore/csc.dll" -nologo "@$dir/refs.rsp" "-out:$dir/check.dll" `
    "$root/Assets/FPS/Scripts/Gameplay/Expedition.cs" "$PSScriptRoot/ExpeditionChecks.cs"
if ($LASTEXITCODE) { throw 'Test compilation failed' }
& "$sdk/dotnet.exe" "$dir/check.dll"
if ($LASTEXITCODE) { throw 'Progression test failed' }
