<#
.SYNOPSIS
    Moves the current branch onto the latest Sidekick release, builds it, and restarts Sidekick.
.DESCRIPTION
    The app is built to artifacts/app. The running version is only replaced once the new one is built, and a failed
    rebase or build puts the branch back where it was. Conflicts are handed to Claude Code, and its result has to pass
    the parser tests.
.PARAMETER ProcessId
    The Sidekick process to close before switching versions. The Update button passes its own process.
.PARAMETER NoStart
    Does not start Sidekick after the update.
.PARAMETER Pause
    Waits for a key after a failure, so the window opened by the Update button can be read.
#>
param(
    [int]$ProcessId = 0,
    [switch]$NoStart,
    [switch]$Pause
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $repository 'artifacts'
$app = Join-Path $artifacts 'app'
$next = Join-Path $artifacts 'app-next'
$previous = Join-Path $artifacts 'app-previous'
$lock = $null
$startCommit = $null
$resolvedCommit = $null

function Invoke-Checked([string]$Description, [scriptblock]$Command) {
    & $Command | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "$Description failed (exit code $LASTEXITCODE)." }
}

function Remove-Folder([string]$Path) {
    if (Test-Path -LiteralPath $Path) { Remove-Item -LiteralPath $Path -Recurse -Force }
}

function Test-Rebasing {
    $gitFolder = git rev-parse --absolute-git-dir
    return (Test-Path -LiteralPath "$gitFolder/rebase-merge") -or (Test-Path -LiteralPath "$gitFolder/rebase-apply")
}

# Opens Claude Code in this window with the rebase still stopped at the conflict, then checks what it left behind.
function Resolve-Conflicts([string]$Tag, [string]$Branch) {
    if (-not (Get-Command claude -ErrorAction SilentlyContinue)) { throw "Rebasing onto $Tag has conflicts, and Claude Code is not installed to resolve them." }

    Write-Host 'The rebase has conflicts. Claude Code will resolve them. Type /exit when it is done to continue the update.' -ForegroundColor Yellow
    $prompt = "A git rebase of the branch $Branch onto the upstream release $Tag stopped on conflicts. Resolve them and finish the rebase. " +
        'Read the section on local changes in CLAUDE.md first: keep what those commits are for, and otherwise follow the upstream code. ' +
        'Use git add and git rebase --continue until the rebase is finished. Do not skip or abort commits, push, or change unrelated code. ' +
        'Then run dotnet restore tests/Sidekick.Game.Parser.Tests --source https://api.nuget.org/v3/index.json, and dotnet test tests/Sidekick.Game.Parser.Tests --no-restore. ' +
        'If a test fails because of the resolution, fix it and amend the commit it belongs to. Leave no uncommitted files. ' +
        'Finish with a short summary in Traditional Chinese of what conflicted and how it was resolved, and remind the user to type /exit.'

    # Without this, git rebase --continue would wait for an editor.
    $previousEditor = $env:GIT_EDITOR
    $env:GIT_EDITOR = 'true'
    try {
        claude $prompt --permission-mode acceptEdits --allowedTools 'Bash(git status:*)' 'Bash(git diff:*)' 'Bash(git log:*)' 'Bash(git show:*)' 'Bash(git add:*)' 'Bash(git rebase --continue)' 'Bash(dotnet restore:*)' 'Bash(dotnet test:*)'
    }
    finally { $env:GIT_EDITOR = $previousEditor }

    if (Test-Rebasing) { throw 'The conflicts were not resolved.' }
    if ((git symbolic-ref --quiet --short HEAD) -ne $Branch) { throw "The branch $Branch is no longer checked out." }
    git merge-base --is-ancestor $Tag HEAD
    if ($LASTEXITCODE -ne 0) { throw "The branch was not moved onto $Tag." }
    if (git status --porcelain) { throw 'Uncommitted changes were left behind while resolving the conflicts.' }

    $script:resolvedCommit = git rev-parse HEAD
    Invoke-Checked 'Restoring the tests' { dotnet restore tests/Sidekick.Game.Parser.Tests --source https://api.nuget.org/v3/index.json --artifacts-path (Join-Path $artifacts 'build') }
    Invoke-Checked 'Testing the resolved conflicts' { dotnet test tests/Sidekick.Game.Parser.Tests --no-restore --artifacts-path (Join-Path $artifacts 'build') }
}

Push-Location -LiteralPath $repository
try {
    New-Item -ItemType Directory -Force -Path $artifacts | Out-Null
    try { $lock = [IO.File]::Open((Join-Path $artifacts 'update.lock'), 'OpenOrCreate', 'ReadWrite', 'None') }
    catch { throw 'Another update is already running.' }

    $branch = git symbolic-ref --quiet --short HEAD
    if ($LASTEXITCODE -ne 0) { throw 'No branch is checked out, or a rebase is still in progress.' }
    $changes = git status --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'git status failed.' }
    if ($changes) { throw "There are uncommitted changes. Commit them first:`n$($changes -join "`n")" }

    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $tag = (Invoke-RestMethod 'https://api.github.com/repos/Sidekick-Poe/Sidekick/releases/latest' -Headers @{ 'User-Agent' = 'Sidekick' }).tag_name
    if ($tag -notmatch '^v(\d+\.\d+\.\d+)$') { throw "The release tag '$tag' is not a version." }
    $version = $Matches[1]
    Write-Host "Latest release: $tag. Branch: $branch." -ForegroundColor Cyan

    Invoke-Checked 'Fetching the release' { git fetch --no-tags origin "refs/tags/${tag}:refs/tags/${tag}" }

    $startCommit = git rev-parse HEAD
    git merge-base --is-ancestor $tag HEAD
    if ($LASTEXITCODE -eq 0) { Write-Host 'The branch already contains this release.' }
    else {
        git rebase $tag | Out-Host
        if ($LASTEXITCODE -ne 0) {
            if (-not (Test-Rebasing)) { throw 'The rebase could not be started.' }
            Resolve-Conflicts $tag $branch
        }
    }

    Remove-Folder $next
    # A separate artifacts path keeps the build away from the files of a Sidekick started with dotnet run.
    Invoke-Checked 'Building' {
        dotnet publish src/Sidekick.Avalonia/Sidekick.Avalonia.csproj -c Release -o $next `
            --artifacts-path (Join-Path $artifacts 'build') `
            --source https://api.nuget.org/v3/index.json `
            "-p:Version=$version" "-p:AssemblyVersion=$version.0" "-p:FileVersion=$version.0" "-p:InformationalVersion=$version"
    }
    if (-not (Test-Path -LiteralPath (Join-Path $next 'Sidekick.exe'))) { throw 'The build did not create Sidekick.exe.' }

    # Tells the Update button which repository the app was built from.
    [IO.File]::WriteAllText((Join-Path $next 'source-repository.txt'), $repository)

    $exe = Join-Path $app 'Sidekick.exe'
    $running = @(Get-Process -Name Sidekick -ErrorAction SilentlyContinue | Where-Object { $_.Id -eq $ProcessId -or $_.Path -eq $exe })
    foreach ($process in $running) {
        Stop-Process -InputObject $process -Force
        $process.WaitForExit(10000) | Out-Null
    }

    Remove-Folder $previous
    if (Test-Path -LiteralPath $app) { Move-Item -LiteralPath $app -Destination $previous }
    try { Move-Item -LiteralPath $next -Destination $app }
    catch {
        if (Test-Path -LiteralPath $previous) { Move-Item -LiteralPath $previous -Destination $app }
        if ($running -and (Test-Path -LiteralPath $exe)) { Start-Process -FilePath $exe -WorkingDirectory $app }
        throw
    }

    Write-Host "Sidekick $version is ready: $exe" -ForegroundColor Green
    if (-not $NoStart) { Start-Process -FilePath $exe -WorkingDirectory $app }
}
catch {
    $message = $_.Exception.Message
    if ($startCommit) {
        if (Test-Rebasing) { git rebase --abort | Out-Host }
        # The tree was clean before the update, and --keep refuses to overwrite anything changed since.
        if ((git rev-parse HEAD) -ne $startCommit) { git reset --keep $startCommit | Out-Host }
    }
    Write-Host "Update failed, the current version was kept. $message" -ForegroundColor Red
    if ($resolvedCommit) { Write-Host "The resolved conflicts are still in commit $resolvedCommit." -ForegroundColor Yellow }
    if ($Pause) { Read-Host 'Press Enter to close' | Out-Null }
    exit 1
}
finally {
    if ($lock) { $lock.Dispose() }
    Pop-Location
}
