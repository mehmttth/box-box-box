# Inspect serialized hands and their pose asset. No Unity, renderer or input device.
$ErrorActionPreference='Stop'
$assets=Join-Path $PSScriptRoot '../../BoxBoxBox/Assets/_Project'
$scene=Get-Content -LiteralPath "$assets/Scenes/PitGarage.unity" -Raw
$asset="$assets/Art/Generated/HandPoses.asset"
$guid=[regex]::Match((Get-Content -LiteralPath "$asset.meta" -Raw),'(?m)^guid: ([a-f0-9]+)').Groups[1].Value
if(!$guid -or $scene -notmatch "poseSet: \{fileID: 11400000, guid: $guid,") { throw 'Hand pose reference changed' }
$objects=@{}; $bindings=@{}; $parents=@{}; $renderers=@{}
foreach($chunk in [regex]::Split($scene,'(?m)^--- !u!')) {
    if($chunk -notmatch '^(1|4|23) &(-?\d+)\r?\n'){continue}
    $kind=$Matches[1]; $id=$Matches[2]
    if($kind -eq '1') {
        $objects[$id]=[regex]::Match($chunk,'(?m)^  m_Name: (.+)').Groups[1].Value.Trim()
        continue
    }
    $owner=[regex]::Match($chunk,'m_GameObject: \{fileID: (-?\d+)').Groups[1].Value
    if($kind -eq '23') { $renderers[$owner]=$true; continue }
    $bindings[$id]=$owner
    $parents[$id]=[regex]::Match($chunk,'m_Father: \{fileID: (-?\d+)').Groups[1].Value
}
$poses=Get-Content -LiteralPath $asset -Raw
$paths=@([regex]::Matches($poses,'(?m)^  - (Forearm_[LR]/[^\r\n]+)')|ForEach-Object {$_.Groups[1].Value})
$clips=@([regex]::Split($poses,'(?m)^  - name: ')|Select-Object -Skip 1)
foreach($name in 'idle','reach','grip','release','tool','trigger') {
    if(!($clips -match "^$name\r?\n")) {throw "Missing pose $name"}
}
foreach($side in 'L','R') {
    $arm=[regex]::Match($scene,"forearm$side\: \{fileID: (-?\d+)").Groups[1].Value
    $grip=[regex]::Match($scene,"grip$side\: \{fileID: (-?\d+)").Groups[1].Value
    $wrist=$parents[$grip]
    if(!$wrist -or $parents[$wrist] -ne $arm -or $objects[$bindings[$wrist]] -cne "Wrist_$side" -or
        $objects[$bindings[$grip]] -cne "Grip_$side") { throw "Unexpected arm hierarchy $side" }
    $underGrip=0; $underWrist=0; $sleeve=0
    $joints=@{}
    foreach($id in $bindings.Keys) {
        $node=$id; $path=''; $hand=$false; $marker=$false
        for($n=0;$n -lt 24 -and $node -and $node -ne '0' -and $node -ne $arm;$n++) {
            if(!$bindings.ContainsKey($node)){break} # unrelated RectTransform or prefab
            if($node -eq $wrist){$hand=$true}
            if($node -eq $grip){$marker=$true}
            $path='/'+$objects[$bindings[$node]]+$path
            $node=$parents[$node]
        }
        if($node -ne $arm){continue}
        $joints["Forearm_$side$path"]=$true
        if(!$renderers[$bindings[$id]]){continue}
        if($marker){$underGrip++}
        if($hand){$underWrist++}else{$sleeve++}
    }
    if($underGrip -ne 0 -or $underWrist -eq 0 -or $sleeve -eq 0){throw "Unexpected geometry split $side"}
    $sidePaths=@($paths|Where-Object {$_ -like "Forearm_$side/*"})
    if($sidePaths.Count -ne 22){throw "Joint count $side"}
    foreach($path in $sidePaths) {if(!$joints[$path]){throw "Unbound joint $path"}}
    $index=[array]::IndexOf($paths,"Forearm_$side/Wrist_$side/Grip_$side")
    if($index -lt 0){throw "Missing grip marker $side"}
    $baseline=$null
    foreach($clip in $clips) {
        $rotations=[regex]::Matches($clip,'(?m)^    - \{x: [^\r\n]+\}')
        if($rotations.Count -ne $paths.Count){throw 'Incomplete clip'}
        $current=$rotations[$index].Value
        if($null -ne $baseline -and $baseline -ne $current){throw "Grip basis differs across poses $side"}
        $baseline=$current
    }
    "Hand $side PASS ($($sidePaths.Count) joints, $($clips.Count) clips, $underGrip marker meshes, $underWrist wrist meshes, $sleeve forearm meshes)"
}
