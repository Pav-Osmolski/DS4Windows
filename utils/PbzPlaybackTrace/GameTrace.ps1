$trace=$PSScriptRoot

function Start-PBZTrace([ValidatePattern('^pbz[a-z0-9-]{1,24}$')][string]$tag,[int]$duration=60){
  $pg=@(Get-Process -Name PBZ -ErrorAction SilentlyContinue)
  if(!$env:DS4W_PBZ_PATH -or $pg.Count -ne 1 -or $pg[0].Path -ne $env:DS4W_PBZ_PATH){
    throw 'Set DS4W_PBZ_PATH to the full path of the running PBZ.exe first.'
  }
  if((Get-Process -Name WatchGame -ErrorAction SilentlyContinue|Where-Object {$_.Path -eq "$trace\WatchGame.exe"})){throw 'Previous game trace is still active'}
  if($duration -lt 12 -or $duration -gt 90 -or (Test-Path "$trace/$tag.txt")){throw 'Invalid duration or duplicate trace name'}
  $app=Start-Process -FilePath "$trace/WatchGame.exe" -ArgumentList @($pg[0].Id,$duration,$tag) -WorkingDirectory $trace -WindowStyle Hidden -PassThru -RedirectStandardOutput "$trace/$tag.txt" -RedirectStandardError "$trace/$tag.err"
  for($i=0;$i -lt 35 -and !$app.HasExited;$i++){
    Start-Sleep -Milliseconds 90
    if((Get-Content "$trace/$tag.txt" -ErrorAction SilentlyContinue) -match '^ready'){break}
  }
  Get-Content "$trace/$tag.txt" -Head 8
  if($app.HasExited -or !((Get-Content "$trace/$tag.txt") -match '^ready')){Get-Content "$trace/$tag.err" -Head 4;throw 'Game trace did not become ready'}
  Set-Content -LiteralPath "$trace/$tag.pid" -Encoding ascii -Value $app.Id
}
function Stop-PBZTrace([ValidatePattern('^pbz[a-z0-9-]{1,24}$')][string]$tag){
  $targetId=[int](Get-Content "$trace/$tag.pid" -Head 1)
  $app=Get-Process -Id $targetId -ErrorAction SilentlyContinue
  if($app -and $app.Path -eq "$trace\WatchGame.exe"){
    [IO.File]::WriteAllText("$trace/$tag.finish",'1')
    if(!$app.WaitForExit(5000)){throw 'Still flushing game trace'}
  }
  Get-Content "$trace/$tag.txt" -Tail 4
  Get-Content "$trace/$tag.err" -Head 3
}
