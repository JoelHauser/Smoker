# Every 5 s: log memory; below 5 GB free RAM or 12 GB free commit, stop ONE of this session's checks (never the build).
$dir = 'H:\SPTMods\Smoker\.work\build6'; $log = "$dir\mem.log"
function Stop-Tree($id, $all) {
  foreach ($c in ($all | ? { $_.ParentProcessId -eq $id })) { Stop-Tree $c.ProcessId $all }
  Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
}
$n = 0; $peak = 0; $mine = 0; $min = 999; $stops = 0
while ($true) {
  $o = Get-CimInstance Win32_OperatingSystem
  $ram = $o.FreePhysicalMemory/1MB; $com = $o.FreeVirtualMemory/1MB
  if ($ram -lt $min) { $min = $ram }
  if ($n++ % 12 -eq 0) { ("{0:HH:mm:ss} free RAM {1:n1} (lowest {2:n1}) commit {3:n1} GB, mine {4:n1} (peak {5:n1})" -f (Get-Date),$ram,$min,$com,$mine,$peak) | Out-File $log -Append -Encoding utf8 }
  $all = @(Get-CimInstance Win32_Process -Filter "name like 'python%'")
  # this work's own memory, children included: 20 GB at most (the user, 2026-12-02)
  $ids = @{}; foreach ($x in ($all | ? { $_.CommandLine -match 'author\.py|split_check\.py|frame_check\.py' })) { $ids[$x.ProcessId] = 1 }
  foreach ($x in $all) { if ($ids[$x.ParentProcessId]) { $ids[$x.ProcessId] = 1 } }
  $mine = (($all | ? { $ids[$_.ProcessId] } | Measure-Object WorkingSetSize -Sum).Sum)/1GB
  if ($mine -gt $peak) { $peak = $mine }
  if ($ram -lt 5 -or $com -lt 12 -or $mine -gt 20) {
    $hit = $null
    foreach ($pat in 'frame_check\.py.*build6[\/]fc_','split_check\.py.*build6/serial','split_check\.py.*build6/split') {
      $hit = $all | ? { $_.CommandLine -match $pat -and $_.CommandLine -notmatch 'author\.py' }
      if ($hit) { break }
    }
    if ($hit) {
      foreach ($h in $hit) { Stop-Tree $h.ProcessId $all }
      $stops++
      $m = "{0:HH:mm:ss} MEMORY LIMIT: free RAM {1:n1} commit {2:n1} mine {4:n1} GB, stopped: {3}" -f (Get-Date),$ram,$com,$pat,$mine
      $m | Out-File $log -Append -Encoding utf8; Write-Output $m
    } else { Write-Output "LOW MEMORY and nothing of mine left to stop (RAM $ram)"; exit 2 }
    Start-Sleep 10
  }
  if (-not ($all | ? { $_.CommandLine -match 'author\.py|split_check\.py|frame_check\.py' })) { if (++$idle -gt 24) { "all done, lowest free RAM {0:n1} GB, {1} stops" -f $min,$stops; exit 0 } } else { $idle = 0 }
  Start-Sleep 5
}
