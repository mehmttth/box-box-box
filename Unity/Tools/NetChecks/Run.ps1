# PowerShell 7. Compile the actual transport-independent sources in memory.
$ErrorActionPreference = 'Stop'
$game = Join-Path $PSScriptRoot '../../BoxBoxBox/Assets/_Project/Scripts/Runtime/Game'
$files = @(
    "$game/DuoLobby.cs"
    "$PSScriptRoot/LobbyChecks.cs"
)
Add-Type -Path $files -CompilerOptions '/parallel-'
"Lobby PASS $([BoxBoxBox.LobbyChecks]::Run())"
