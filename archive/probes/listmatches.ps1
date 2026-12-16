param([string]$Root,[string]$Pattern)
$rx=[regex]::new($Pattern)
$seen=New-Object "System.Collections.Generic.HashSet[string]"
foreach($f in [IO.Directory]::GetFiles($Root,"*.js",[IO.SearchOption]::AllDirectories)){
 try{$t=[IO.File]::ReadAllText($f); foreach($m in $rx.Matches($t)){ if($seen.Add($m.Value)){Write-Output ($m.Value+"  @ "+[IO.Path]::GetFileName($f))} }}catch{}
}