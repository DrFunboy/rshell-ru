param([string]$Game='G:\SteamLibrary\steamapps\common\Rhell Demo')
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
& .\check.ps1
$core=Join-Path $Game 'BepInEx\core'
$m=Join-Path $game 'Rhell_Data\Managed'
$refs= 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.UI','UnityEngine.CoreModule','UnityEngine.TextRenderingModule','UnityEngine.TextCoreModule','UnityEngine.UIModule','UnityEngine.IMGUIModule','Unity.TextMeshPro','Assembly-CSharp' | ForEach-Object { "/r:$m\$_.dll" }
$dest=New-Item -ItemType Directory -Force -Path 'dist\BepInEx\plugins\RhellRU'
$dll=Join-Path $dest.FullName 'RhellRU.dll'
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /target:library /noconfig /nostdlib /codepage:65001 /optimize+ "/out:$dll" @refs "/r:$core\BepInEx.dll" "/r:$core\0Harmony.dll" RhellRU.cs Missing.cs
if($LASTEXITCODE){throw 'Compile failed'}
Copy-Item -LiteralPath 'Translations' -Destination $dest.FullName -Recurse -Force
Compress-Archive -LiteralPath 'dist\BepInEx' -DestinationPath 'dist\RhellRU-0.2.0-plugin.zip' -Force
Get-FileHash $dll
