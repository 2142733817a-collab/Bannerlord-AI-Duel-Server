param(
    [Parameter(Mandatory = $true)]
    [string] $InputScene,

    [Parameter(Mandatory = $true)]
    [string] $OutputScene
)

$ErrorActionPreference = 'Stop'
$inputPath = [IO.Path]::GetFullPath($InputScene)
$outputPath = [IO.Path]::GetFullPath($OutputScene)
if ([string]::Equals($inputPath, $outputPath, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Input and output must be different; the original scene is never modified.'
}
if (-not [IO.File]::Exists($inputPath)) { throw "Input scene not found: $inputPath" }
if ([IO.File]::Exists($outputPath)) { throw "Output already exists: $outputPath" }
if (-not [IO.Directory]::Exists([IO.Path]::GetDirectoryName($outputPath))) {
    throw 'The output directory must already exist.'
}

$culture = [Globalization.CultureInfo]::InvariantCulture
function Read-Vector([string] $text) {
    $items = $text.Split(',')
    if ($items.Count -ne 3) { throw "Invalid vector: $text" }
    return ,([double[]] @($items | ForEach-Object { [double]::Parse($_.Trim(), $culture) }))
}
function Format-Vector([double[]] $values) {
    return (($values | ForEach-Object { $_.ToString('F6', $culture) }) -join ', ')
}
function Add-Tag([xml] $document, [Xml.XmlElement] $entity, [string] $name) {
    $tags = $entity.SelectSingleNode('tags')
    if ($null -eq $tags) {
        $tags = $document.CreateElement('tags')
        [void] $entity.InsertBefore($tags, $entity.SelectSingleNode('transform'))
    }
    if ($null -eq $tags.SelectSingleNode("tag[@name='$name']")) {
        $tag = $document.CreateElement('tag')
        $tag.SetAttribute('name', $name)
        [void] $tags.AppendChild($tag)
    }
}
function Add-NativeSync([xml] $document, [Xml.XmlElement] $entity) {
    $scripts = $entity.SelectSingleNode('scripts')
    if ($null -eq $scripts) {
        $scripts = $document.CreateElement('scripts')
        $children = $entity.SelectSingleNode('children')
        if ($null -ne $children) { [void] $entity.InsertBefore($scripts, $children) }
        else { [void] $entity.AppendChild($scripts) }
    }
    $existing = $scripts.SelectNodes("script[@name='SynchedMissionObject']")
    if ($existing.Count -gt 1) { throw 'An entity has duplicate SynchedMissionObject scripts.' }
    if ($existing.Count -eq 0) {
        $sync = $document.CreateElement('script')
        $sync.SetAttribute('name', 'SynchedMissionObject')
        $vars = $document.CreateElement('variables')
        $nav = $document.CreateElement('variable')
        $nav.SetAttribute('name', 'NavMeshPrefabName')
        $nav.SetAttribute('value', '')
        [void] $vars.AppendChild($nav)
        [void] $sync.AppendChild($vars)
        [void] $scripts.AppendChild($sync)
    }
}

$doc = [xml]::new()
$doc.PreserveWhitespace = $true
$doc.Load($inputPath)
$arms = $doc.SelectNodes("//entities/game_entity[@name='wooden_platform_plank_f_column_33']")
$fans = @($doc.SelectNodes("//entities/game_entity[@name='sturgia_windmill_fan_a_open' or @prefab='sturgia_windmill_fan_a_open']") | Where-Object {
    $candidateTransform = $_.SelectSingleNode('transform')
    if ($null -eq $candidateTransform) { return $false }
    $candidate = Read-Vector $candidateTransform.GetAttribute('position')
    $nearRaised = [Math]::Sqrt([Math]::Pow($candidate[0] - 194.21, 2) + [Math]::Pow($candidate[1] - 146.52, 2) + [Math]::Pow($candidate[2] - 29.85, 2)) -lt 2.0
    $nearIdle = [Math]::Sqrt([Math]::Pow($candidate[0] - 194.21, 2) + [Math]::Pow($candidate[1] - 157.23, 2) + [Math]::Pow($candidate[2] - 9.17, 2)) -lt 2.0
    $nearRaised -or $nearIdle
})
if ($arms.Count -ne 1 -or $fans.Count -ne 1) {
    throw 'Expected exactly one independent arm and one nearby independent windmill from the provided scene.'
}
if ($doc.SelectNodes("//tag[@name='adimi_mechanism_windmill']").Count -ne 0) {
    throw 'A windmill carrier is already present in this scene.'
}

$arm = [Xml.XmlElement] $arms[0]
$fan = [Xml.XmlElement] $fans[0]
$armTransform = [Xml.XmlElement] $arm.SelectSingleNode('transform')
$fanTransform = [Xml.XmlElement] $fan.SelectSingleNode('transform')
if ($null -eq $armTransform -or $null -eq $fanTransform) { throw 'Arm or windmill transform is missing.' }
$armPos = Read-Vector $armTransform.GetAttribute('position')
$fanPos = Read-Vector $fanTransform.GetAttribute('position')
$armRot = Read-Vector $armTransform.GetAttribute('rotation_euler')
if ([Math]::Abs($armPos[0] - 195.72) -gt 1 -or [Math]::Abs($armPos[1] - 143.97) -gt 1 -or [Math]::Abs($armPos[2] - 15.42) -gt 1) {
    throw 'Arm position differs from the supplied scene; no changes were written.'
}

$radians = [Math]::PI / 180.0
$isRaised = [Math]::Abs($armRot[0] - (-10.20 * $radians)) -lt 0.02 -and [Math]::Abs($armRot[1]) -lt 0.02 -and [Math]::Abs($armRot[2]) -lt 0.02
$isIdle = [Math]::Abs($armRot[0] - (-64.57 * $radians)) -lt 0.02 -and [Math]::Abs([Math]::Abs($armRot[1]) - [Math]::PI) -lt 0.02 -and [Math]::Abs([Math]::Abs($armRot[2]) - [Math]::PI) -lt 0.02
if (-not $isRaised -and -not $isIdle) {
    throw 'Save the arm at one of the supplied initial or raised poses before creating a copy.'
}

# Restore the supplied starting pose on a separate unit-scale carrier. The
# original rotating model and its collision remain below that carrier.
$carrierPos = [double[]] @(194.21, 157.23, 9.17)
$expected = if ($isRaised) { [double[]] @(194.21, 146.52, 29.85) } else { $carrierPos }
if ([Math]::Sqrt([Math]::Pow($fanPos[0] - $expected[0], 2) + [Math]::Pow($fanPos[1] - $expected[1], 2) + [Math]::Pow($fanPos[2] - $expected[2], 2)) -gt 2.0) {
    throw 'The windmill is not at the supplied position; no changes were written.'
}

$windmillScript = $fan.SelectSingleNode("scripts/script[@name='WindMill']")
if ($null -eq $windmillScript) { throw 'The selected windmill has no native WindMill script.' }
$speed = $windmillScript.SelectSingleNode("variables/variable[@name='rotationSpeed']")
if ($null -eq $speed) { throw 'The selected windmill has no native rotation-speed setting.' }

$armTransform.SetAttribute('rotation_euler', (Format-Vector ([double[]] @((-64.57 * $radians), (-[Math]::PI), (-[Math]::PI)))))
$arm.SetAttribute('mobility', '1')
Add-Tag $doc $arm 'adimi_mechanism_arm'
Add-NativeSync $doc $arm

$carrier = $doc.CreateElement('game_entity')
$carrier.SetAttribute('name', 'adimi_mechanism_windmill_carrier')
$carrier.SetAttribute('old_prefab_name', '')
$carrier.SetAttribute('mobility', '1')
$transform = $doc.CreateElement('transform')
$transform.SetAttribute('position', (Format-Vector $carrierPos))
$transform.SetAttribute('rotation_euler', (Format-Vector ([double[]] @((0.77 * $radians), (-5.94 * $radians), (-89.55 * $radians)))))
$transform.SetAttribute('scale', '1.000, 1.000, 1.000')
[void] $carrier.AppendChild($transform)
Add-Tag $doc $carrier 'adimi_mechanism_windmill'
Add-NativeSync $doc $carrier
$children = $doc.CreateElement('children')
[void] $carrier.AppendChild($children)

$entities = $fan.ParentNode
[void] $entities.InsertBefore($carrier, $fan)
[void] $children.AppendChild($fan)
$fan.SetAttribute('mobility', '1')
$fanTransform.SetAttribute('position', '0.000, 0.000, 0.000')
$fanTransform.RemoveAttribute('non_orthogonal_rotation_mat')
$fanTransform.SetAttribute('rotation_euler', '0.000, 0.000, 0.000')
$fanTransform.SetAttribute('scale', '1.000, 1.000, 1.000')
$speed.SetAttribute('value', '500.000')

$settings = [Xml.XmlWriterSettings]::new()
$settings.Encoding = [Text.UTF8Encoding]::new($false)
$settings.Indent = $false
$settings.NewLineHandling = [Xml.NewLineHandling]::None
$stream = [IO.File]::Open($outputPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
try {
    $writer = [Xml.XmlWriter]::Create($stream, $settings)
    try { $doc.Save($writer) } finally { $writer.Dispose() }
}
finally { $stream.Dispose() }

Write-Output "Created scene copy: $outputPath"
Write-Output "Arm pivot: $(Format-Vector $armPos); initial rotation: -64.57, -180, -180 degrees"
Write-Output "Windmill initial position: $(Format-Vector $carrierPos); native speed: 500"
Write-Output 'Original model, collision, and windmill script were preserved; the supplied initial pose and unit scale were restored in the copy.'
