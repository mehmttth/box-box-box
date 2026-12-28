# PowerShell 7. Compile the actual transport-independent sources in memory.
$ErrorActionPreference = 'Stop'
$game = Join-Path $PSScriptRoot '../../BoxBoxBox/Assets/_Project/Scripts/Runtime/Game'
$files = @(
    "$game/DuoLobby.cs"
    "$PSScriptRoot/LobbyChecks.cs"
    "$game/PitSnapshot.cs"
    "$PSScriptRoot/SnapshotChecks.cs"
    "$game/PitAuthority.cs"
    "$PSScriptRoot/AuthorityChecks.cs"
    "$game/PitLayout.cs"
    "$PSScriptRoot/LayoutChecks.cs"
    "$game/PitCrewRoom.cs"
    "$PSScriptRoot/CrewRoomChecks.cs"
    "$game/CircuitConditions.cs"
    "$PSScriptRoot/CircuitChecks.cs"
    "$game/CrewSeats.cs"
    "$PSScriptRoot/CrewSeatChecks.cs"
)
Add-Type -Path $files -CompilerOptions '/parallel-'
"Lobby PASS $([BoxBoxBox.LobbyChecks]::Run())"
"Snapshot PASS $([BoxBoxBox.SnapshotChecks]::Run())"
"Authority PASS $([BoxBoxBox.AuthorityChecks]::Run())"
"Layout PASS $([BoxBoxBox.LayoutChecks]::Run())"
"Crew room PASS $([BoxBoxBox.CrewRoomChecks]::Run())"
"Circuit PASS $([BoxBoxBox.CircuitChecks]::Run())"
"Seats PASS $([BoxBoxBox.CrewSeatChecks]::Run())"
