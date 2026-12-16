param([string]$Path,[int]$Start=0,[int]$Length=5000)
$t=[IO.File]::ReadAllText($Path)
if($Start -lt 0){$Start=0}; if($Start -gt $t.Length){$Start=$t.Length}; $n=[Math]::Min($Length,$t.Length-$Start); Write-Output $t.Substring($Start,$n)