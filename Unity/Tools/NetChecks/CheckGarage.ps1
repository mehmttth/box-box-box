# Serialized references only. This never opens Unity or loads the models.
$ErrorActionPreference='Stop'
$assets = Join-Path $PSScriptRoot '../../BoxBoxBox/Assets/_Project'
$scene = Get-Content -LiteralPath "$assets/Scenes/PitGarage.unity" -Raw
$jack = Get-Content -LiteralPath "$assets/Prefabs/FloorJack.prefab" -Raw
$tire = Get-Content -LiteralPath "$assets/Prefabs/Tire.prefab" -Raw
function Confirm-PitReference([string]$source,[string]$field) {
    $id=[regex]::Match($source,"(?m)^  $field\: \{fileID: (-?[1-9]\d*)\}").Groups[1].Value
    if (!$id -or $source -notmatch "(?m)^--- !u!\d+ &$id\b") { throw "Missing reference $field" }
}
function Confirm-PitArray([string]$field,[int]$expected) {
    $list=[regex]::Match($scene,"(?m)^  $field\:\r?\n(?:  - \{fileID: -?[1-9]\d*\}\r?\n)+").Value
    $ids=@([regex]::Matches($list,'fileID: (-?\d+)') | ForEach-Object { $_.Groups[1].Value })
    if ($ids.Count -ne $expected -or @($ids|Sort-Object -Unique).Count -ne $expected) { throw "$field size or duplicate" }
    foreach ($id in $ids) {
        if ($scene -notmatch "(?m)^--- !u!\d+ &$id\b") { throw "Missing $field member $id" }
    }
}
Confirm-PitArray hubs 4
Confirm-PitArray rackSlots 10
Confirm-PitArray jacks 2
foreach ($name in 'playerCamera','gun','chassis','gripL','gripR','forearmL','forearmR') { Confirm-PitReference $scene $name }
foreach ($name in 'handle','liftArm','saddle') { Confirm-PitReference $jack $name }
foreach ($name in 'centerLock','tireRenderer') { Confirm-PitReference $tire $name }
foreach ($name in 'FuelKit','WingKit') {
    $file=Join-Path $assets "Art/Models/Resources/$name.fbx"
    if ([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($file),0,18) -ne 'Kaydara FBX Binary') { throw "Missing FBX data $name" }
}
if (!(Test-Path -LiteralPath "$assets/Art/Teammate/Resources/BBB_Teammate.prefab")) { throw 'Missing teammate' }
'Garage source PASS (4 hubs, 10 rack slots, 2 jacks, camera, hands, car, wheel, fuel, wing and teammate sources)'
