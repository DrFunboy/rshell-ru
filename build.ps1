$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$game='G:\SteamLibrary\steamapps\common\Rhell Demo'
$m=Join-Path $game 'Rhell_Data\Managed'
$refs= 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.UI','UnityEngine.CoreModule','UnityEngine.TextRenderingModule','UnityEngine.TextCoreModule','UnityEngine.UIModule','UnityEngine.IMGUIModule','Unity.TextMeshPro','Assembly-CSharp' | ForEach-Object { "/r:$m\$_.dll" }
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /target:library /noconfig /nostdlib /codepage:65001 /optimize+ /out:RhellRU.dll @refs /r:loader\BepInEx\core\BepInEx.dll /r:loader\BepInEx\core\0Harmony.dll RhellRU.cs
if($LASTEXITCODE){throw 'Compile failed'}
Get-FileHash RhellRU.dll
