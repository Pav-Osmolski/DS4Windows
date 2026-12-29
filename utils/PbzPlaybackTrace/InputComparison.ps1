$trace = $PSScriptRoot

function Start-InputComparison {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$GamePath,
        [Parameter(Mandatory)][ValidateSet('native','virtual','gamepad','test')][string]$Mode,
        [Parameter(Mandatory)][ValidatePattern('^(?:pbz|deathloop|self)[a-z0-9-]{1,24}$')][string]$Tag,
        [ValidateRange(12,90)][int]$Duration=45,
        [string]$Folder=$trace
    )
    $ErrorActionPreference='Stop'
    $Tag=$Tag.ToLowerInvariant()
    $GamePath=(Get-Item -LiteralPath $GamePath).FullName
    $name=[IO.Path]::GetFileNameWithoutExtension($GamePath)
    if ($Mode -eq 'test') {
        if (!$Tag.StartsWith('self') -or $GamePath -ne "$trace\TestWindow.exe") { throw 'Wrong self-test target.' }
    } elseif ($name -notin 'PBZ','DEATHLOOP' -or !$Tag.StartsWith($name.ToLowerInvariant()) -or
              [IO.Path]::GetExtension($GamePath) -ne '.exe') {
        throw 'Use the full PBZ.exe or DEATHLOOP.exe path and a matching tag.'
    }
    $pg=@(Get-Process -Name $name -ErrorAction SilentlyContinue)
    if ($pg.Count -ne 1 -or $pg[0].Path -ne $GamePath) { throw 'Expected one game at the selected path.' }
    if ($Mode -eq 'native' -and (Get-Process -Name DS4Windows,viiper -ErrorAction SilentlyContinue)) {
        throw 'Exit the pair before the direct USB test.'
    }
    if ($Mode -in 'virtual','gamepad' -and (!(Get-Process -Name DS4Windows -ErrorAction SilentlyContinue) -or
                                         !(Get-Process -Name viiper -ErrorAction SilentlyContinue))) {
        throw 'The paired build must already be running.'
    }
    if (Get-Process -Name WatchGame,NativePlayback -ErrorAction SilentlyContinue) { throw 'Another trace is active.' }
    $Folder=(Get-Item -LiteralPath $Folder).FullName
    $path=Join-Path $Folder $Tag
    if (Get-ChildItem -LiteralPath $Folder -Filter "$Tag*") { throw 'Choose an unused tag.' }
    $previous=$env:DS4W_PBZ_PATH,$env:DS4W_DEATHLOOP_PATH
    if ($name -eq 'PBZ') { $env:DS4W_PBZ_PATH=$GamePath }
    if ($name -eq 'DEATHLOOP') { $env:DS4W_DEATHLOOP_PATH=$GamePath }
    $launched=@()
    try {
        foreach ($part in 'sessions','game') {
            $session=$part -eq 'sessions'
            $argsList=@($pg[0].Id,$Duration,$Tag)
            $prefix=$path
            $file="$trace\WatchGame.exe"
            if ($session) {
                $argsList=@($pg[0].Id,($Duration+5),$Tag,$Mode)
                $prefix="$path-routes"
                $file="$trace\NativePlayback\NativePlayback.exe"
            }
            $child=Start-Process -FilePath $file -ArgumentList $argsList -WorkingDirectory $Folder -WindowStyle Hidden -PassThru -RedirectStandardOutput "$prefix.txt" -RedirectStandardError "$prefix.err"
            $launched+=$child
            $ready=$null
            for ($i=0; $i -lt 70 -and !$child.HasExited; $i++) {
                Start-Sleep -Milliseconds 75
                $ready=Get-Content -LiteralPath "$prefix.txt" -ErrorAction SilentlyContinue | Where-Object {$_ -match '^ready '}
                if ($ready) {break}
            }
            if ($child.HasExited -or !$ready) {
                $why=(Get-Content "$prefix.err","$prefix.txt" -Head 4 -ErrorAction SilentlyContinue) -join ' '
                throw "Could not start $part observer. $why"
            }
            $ready
        }
        $launched.Id | Set-Content "$path.pid" -Encoding ascii
    } catch {
        if ($launched.Count) { [IO.File]::WriteAllText("$path.finish",'1') }
        throw
    } finally {
        $env:DS4W_PBZ_PATH,$env:DS4W_DEATHLOOP_PATH=$previous
    }
}

function Stop-InputComparison {
    param([Parameter(Mandatory)][ValidatePattern('^(?:pbz|deathloop|self)[a-z0-9-]{1,24}$')][string]$Tag,
          [string]$Folder=$trace)
    $path=Join-Path $Folder $Tag
    $ids=Get-Content -LiteralPath "$path.pid" -ErrorAction Stop
    [IO.File]::WriteAllText("$path.finish",'1')
    foreach ($target in $ids) {
        $child=Get-Process -Id ([int]$target) -ErrorAction SilentlyContinue
        if ($child -and $child.Path -in "$trace\WatchGame.exe","$trace\NativePlayback\NativePlayback.exe" -and
            !$child.WaitForExit(6000)) { throw 'Still flushing trace.' }
    }
    Get-Content "$path.txt","$path-routes.txt","$path.err","$path-routes.err" -Tail 5
}
