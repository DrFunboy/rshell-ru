$ErrorActionPreference='Stop'
$rows=[System.Collections.Generic.Dictionary[string,string]]::new([StringComparer]::OrdinalIgnoreCase)
$utf8=[Text.UTF8Encoding]::new($false,$true)
$tag='<[^>]+>|\[+|\]+'
foreach($name in 'dialogues','hints','interface','items','journal','map','spells') {
    $file=Join-Path $PSScriptRoot "Translations\$name.tsv"
    $line=0
    foreach($row in [IO.File]::ReadAllLines($file,$utf8)){
        $line++
        $pair=$row.Split([char]9)
        if($pair.Length -ne 2 -or !$pair[0] -or !$pair[1]){throw "$name line $line invalid row"}
        $key=$pair[0]
        if(($key.Trim() -replace '\s+',' ') -cne $key){throw "$name line $line whitespace"}
        if($rows.ContainsKey($key)){throw "$name line $line duplicate"}
        if(([regex]::Matches($key,$tag).Value -join '|') -cne ([regex]::Matches($pair[1],$tag).Value -join '|')){throw "$name line $line markup"}
        if($pair[1] -notmatch '[\u0400-\u04FF]'){throw "$name line $line Cyrillic missing"}
        $rows.Add($key,$pair[1])
    }
}
foreach($key in 'Push','Twist','Coin','you got a','you learnt','Fascinating, fascinating!','Hey kid, you know where the library is?','Oh boo hoo!!! Booooo hoo! Woe is me.','Start Game'){
    if(!$rows.ContainsKey($key)){throw "Missing $key"}
}
foreach($key in 'Ending A:','Ending b:','Ending c:','Thank','you','for','playing!',
    'Cast Void','The heart shatters.','The world was saved.',
    'Looks easy. I just need to step on that button.'){
    if(!$rows.ContainsKey($key)){throw "Missing full game key: $key"}
}
Write-Output "Validated $($rows.Count) entries"
