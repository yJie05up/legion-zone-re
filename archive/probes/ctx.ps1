param([string]$Path,[string]$Pattern,[int]$Radius=500,[int]$Max=10)
$text=[IO.File]::ReadAllText($Path)
$rx=[regex]::new($Pattern,[Text.RegularExpressions.RegexOptions]::Singleline)
$ms=$rx.Matches($text)
Write-Output ("COUNT="+$ms.Count+" LENGTH="+$text.Length)
$i=0
foreach($m in $ms){ if($i -ge $Max){break}; $s=[Math]::Max(0,$m.Index-$Radius); $l=[Math]::Min($text.Length-$s,2*$Radius+$m.Length); Write-Output ("`n--- MATCH "+$i+" @ "+$m.Index+" ---"); Write-Output $text.Substring($s,$l); $i++ }