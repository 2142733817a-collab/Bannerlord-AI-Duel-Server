param(
    [Parameter(Mandatory = $true)]
    [string] $InputScene,

    [Parameter(Mandatory = $true)]
    [string] $OutputScene
)

$ErrorActionPreference = 'Stop'
$inputPath = [System.IO.Path]::GetFullPath($InputScene)
$outputPath = [System.IO.Path]::GetFullPath($OutputScene)
if ([string]::Equals($inputPath, $outputPath, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw 'Input and output must be different files; the original scene is never modified.'
}

if (-not [System.IO.File]::Exists($inputPath)) {
    throw "Input scene does not exist: $inputPath"
}

if ([System.IO.File]::Exists($outputPath)) {
    throw "Output already exists and will not be overwritten: $outputPath"
}

$directory = [System.IO.Path]::GetDirectoryName($outputPath)
if (-not [System.IO.Directory]::Exists($directory)) {
    throw "Output directory does not exist: $directory"
}

$reader = [System.IO.StreamReader]::new($inputPath, [System.Text.UTF8Encoding]::new($false), $true)
try {
    $scene = $reader.ReadToEnd()
    $encoding = $reader.CurrentEncoding
}
finally {
    $reader.Dispose()
}
if ($scene -match '<tag\s+name="adimi_archery_digit"\s*/>') {
    throw 'The input scene already contains archery digit slots.'
}

$closing = '</entities>'
$at = $scene.IndexOf($closing, [System.StringComparison]::Ordinal)
if ($at -lt 0 -or $at -ne $scene.LastIndexOf($closing, [System.StringComparison]::Ordinal)) {
    throw 'Expected exactly one closing </entities> element.'
}

# Seven rectangular segments form the ten stock-mesh digit models.
$segments = @(
    @{ x = '0.000'; y = '0.125'; sx = '0.180'; sy = '0.035' },
    @{ x = '0.090'; y = '0.062'; sx = '0.035'; sy = '0.125' },
    @{ x = '0.090'; y = '-0.062'; sx = '0.035'; sy = '0.125' },
    @{ x = '0.000'; y = '-0.125'; sx = '0.180'; sy = '0.035' },
    @{ x = '-0.090'; y = '-0.062'; sx = '0.035'; sy = '0.125' },
    @{ x = '-0.090'; y = '0.062'; sx = '0.035'; sy = '0.125' },
    @{ x = '0.000'; y = '0.000'; sx = '0.180'; sy = '0.035' }
)
$patterns = @{
    0 = @(0, 1, 2, 3, 4, 5)
    1 = @(1, 2)
    2 = @(0, 1, 6, 4, 3)
    3 = @(0, 1, 6, 2, 3)
    4 = @(5, 6, 1, 2)
    5 = @(0, 5, 6, 2, 3)
    6 = @(0, 5, 6, 4, 2, 3)
    7 = @(0, 1, 2)
    8 = @(0, 1, 2, 3, 4, 5, 6)
    9 = @(0, 1, 2, 3, 5, 6)
}

$head = @'
        <game_entity name="adimi_archery_digit_{0}_{1}_{2}" old_prefab_name="" visible="false" mobility="1">
            <tags>
                <tag name="adimi_archery_digit"/>
                <tag name="adimi_archery_slot_{0}"/>
                <tag name="adimi_archery_place_{1}"/>
                <tag name="adimi_archery_value_{2}"/>
            </tags>
            <transform position="0.000, 0.000, -100.000" rotation_euler="0.000, 0.000, 0.000"/>
            <visibility_masks><visibility_mask name="no_shadow" value="true"/></visibility_masks>
            <scripts><script name="SynchedMissionObject"><variables><variable name="NavMeshPrefabName" value=""/></variables></script></scripts>
            <children>
'@
$segment = @'
                <game_entity name="digit_segment_{0}" old_prefab_name="" mobility="1">
                    <transform position="{1}, {2}, 0.000" scale="{3}, {4}, 0.025"/>
                    <components><meta_mesh_component name="editor_cube"><mesh name="editor_cube" material="plain_white"/></meta_mesh_component></components>
                </game_entity>
'@
$tail = @'
            </children>
        </game_entity>
'@

$generated = [System.Text.StringBuilder]::new()
for ($player = 0; $player -lt 5; $player++) {
    for ($place = 0; $place -lt 3; $place++) {
        for ($value = 0; $value -lt 10; $value++) {
            [void] $generated.AppendLine(($head -f $player, $place, $value))
            foreach ($segmentId in $patterns[$value]) {
                $piece = $segments[$segmentId]
                [void] $generated.AppendLine(($segment -f $segmentId, $piece.x, $piece.y, $piece.sx, $piece.sy))
            }

            [void] $generated.AppendLine($tail)
        }
    }
}

$result = $scene.Substring(0, $at) + $generated.ToString() + $scene.Substring($at)
[void] [xml] $result
[System.IO.File]::WriteAllText($outputPath, $result, $encoding)
Write-Output "Created a scene copy with 150 hidden score digit objects: $outputPath"
