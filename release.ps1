param([Parameter(Mandatory=$true)][string]$Loader)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression.FileSystem
if((Get-FileHash -LiteralPath $Loader).Hash -ne '6C57A714A892EFB4E9E1FEF63D608A3391F30EC984031C465404E4EE381A0755'){throw 'Expected BepInEx_win_x64_5.4.23.6.zip'}
$out=Join-Path $PSScriptRoot 'dist\RhellRU-1.0.0-win-x64.zip'
$tmp=Join-Path $PSScriptRoot ('dist\'+[guid]::NewGuid()+'.zip')
Copy-Item -LiteralPath $Loader -Destination $tmp
$plugin=[IO.Compression.ZipFile]::OpenRead((Join-Path $PSScriptRoot 'dist\RhellRU-1.0.0-plugin.zip'))
try {
    $z=[IO.Compression.ZipFile]::Open($tmp,'Update')
    try {
        foreach($entry in $plugin.Entries){
            if(!$entry.FullName.StartsWith('BepInEx/plugins/RhellRU/') -or $entry.FullName.Contains('..')){throw 'Unexpected entry'}
            $source=$entry.Open()
            try {
                $target=$z.CreateEntry($entry.FullName).Open()
                try {$source.CopyTo($target)} finally {$target.Dispose()}
            } finally {$source.Dispose()}
        }
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z,(Join-Path $PSScriptRoot 'BepInEx-LICENSE.txt'),'BepInEx/RhellRU-BepInEx-LICENSE.txt')
    } finally {$z.Dispose()}
} finally {$plugin.Dispose()}
Move-Item -LiteralPath $tmp -Destination $out -Force
Get-FileHash $out
