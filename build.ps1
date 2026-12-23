param([string]$Game='G:\SteamLibrary\steamapps\common\Rhell')
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
& .\check.ps1
$core=Join-Path $Game 'BepInEx\core'
$m=Join-Path $game 'Rhell_Data\Managed'
$refs= 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.UI','UnityEngine.CoreModule','UnityEngine.TextRenderingModule','UnityEngine.TextCoreModule','UnityEngine.UIModule','UnityEngine.IMGUIModule','Unity.TextMeshPro','Assembly-CSharp' | ForEach-Object { "/r:$m\$_.dll" }
$refs+="/r:$m\UnityEngine.AssetBundleModule.dll"
$refs+="/r:$m\UnityEngine.ImageConversionModule.dll"
$refs+="/resource:Title\Press.png,Press.png"
$refs+="/resource:Title\Subtitle.png,Subtitle.png"
$dest=New-Item -ItemType Directory -Force -Path 'dist\BepInEx\plugins\RhellRU'
$dll=Join-Path $dest.FullName 'RhellRU.dll'
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /target:library /noconfig /nostdlib /codepage:65001 /optimize+ "/out:$dll" @refs "/r:$core\BepInEx.dll" "/r:$core\0Harmony.dll" RhellRU.cs Missing.cs
if($LASTEXITCODE){throw 'Compile failed'}
# Package only the selected files, even if dist contains old logs or flags.
$translations=New-Item -ItemType Directory -Force -Path (Join-Path $dest.FullName 'Translations')
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=Join-Path $PSScriptRoot 'dist\RhellRU-1.0.0-plugin.zip'
$temp=Join-Path $PSScriptRoot ('dist\'+[guid]::NewGuid()+'.zip')
$zip=[IO.Compression.ZipFile]::Open($temp,'Create')
try {
    $base='BepInEx/plugins/RhellRU/'
    $fonts=New-Item -ItemType Directory -Force -Path (Join-Path $dest.FullName 'Fonts')
    foreach($name in 'rhellru.bundle','OFL.txt') {
        $file=Copy-Item -LiteralPath "Fonts\$name" -Destination $fonts.FullName -Force -PassThru
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$base+"Fonts/$name")
    }
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$dll,$base+'RhellRU.dll')
    foreach($name in 'dialogues','hints','interface','items','journal','map','spells') {
        $file=Copy-Item -LiteralPath "Translations\$name.tsv" -Destination $translations.FullName -Force -PassThru
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$base+"Translations/$name.tsv")
    }
} finally { $zip.Dispose() }
Move-Item -LiteralPath $temp -Destination $archive -Force
Get-FileHash $dll
