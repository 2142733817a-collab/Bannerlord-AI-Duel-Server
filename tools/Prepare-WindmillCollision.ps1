param(
    [Parameter(Mandatory = $true)]
    [string] $InputScene,

    [Parameter(Mandatory = $true)]
    [string] $OutputScene,

    [string] $NativePrefabs = 'F:\steam\steamapps\common\Mount & Blade II Bannerlord\Modules\Native\Prefabs\archhitecture_sturgia.xml'
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'MechanismWindmillAudio.ps1')
$inputPath = [IO.Path]::GetFullPath($InputScene)
$outputPath = [IO.Path]::GetFullPath($OutputScene)
if ([string]::Equals($inputPath, $outputPath, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Input and output must be different; the original scene is never modified.'
}
if (-not [IO.File]::Exists($inputPath)) { throw "Input scene not found: $inputPath" }
if ([IO.File]::Exists($outputPath)) { throw "Output already exists: $outputPath" }
if (-not [IO.Directory]::Exists([IO.Path]::GetDirectoryName($outputPath))) { throw 'The output directory must already exist.' }

$doc = [xml]::new()
$doc.PreserveWhitespace = $true
$doc.Load($inputPath)
$carriers = $doc.SelectNodes("//game_entity[tags/tag[@name='adimi_mechanism_windmill']]")
if ($carriers.Count -ne 1) { throw 'The scene needs exactly one tagged mechanical windmill carrier.' }
if ($doc.SelectNodes("//tag[@name='adimi_mechanism_rotor']").Count -ne 0) { throw 'This scene already has a synchronized rotor.' }
$fans = $carriers[0].SelectNodes("children/game_entity[@prefab='sturgia_windmill_fan_a_open' or @name='sturgia_windmill_fan_a_open']")
if ($fans.Count -ne 1) { throw 'The windmill carrier needs exactly one direct native fan child.' }
$fan = [Xml.XmlElement] $fans[0]

if ($fan.HasAttribute('prefab')) {
    if (-not [IO.File]::Exists($NativePrefabs)) { throw "Native prefab definitions not found: $NativePrefabs" }
    $native = [xml]::new()
    $native.PreserveWhitespace = $true
    $native.Load([IO.Path]::GetFullPath($NativePrefabs))
    $prefab = $native.SelectSingleNode("//game_entity[@name='sturgia_windmill_fan_a_open']")
    if ($null -eq $prefab) { throw 'The native windmill prefab was not found.' }
    $rotor = [Xml.XmlElement] $doc.ImportNode($prefab, $true)
    foreach ($name in @('transform', 'physics', 'components', 'tags', 'children', 'flags', 'visibility_masks', 'levels', 'edit_mode_data')) {
        $source = $fan.SelectSingleNode($name)
        if ($null -eq $source) { continue }
        $existing = $rotor.SelectSingleNode($name)
        if ($name -eq 'physics' -and -not $source.HasAttribute('shape')) {
            throw 'The instance has a partial physics override; inspect it before converting the fan.'
        }
        $import = $doc.ImportNode($source, $true)
        if ($null -ne $existing) { [void] $rotor.ReplaceChild($import, $existing) }
        else { [void] $rotor.AppendChild($import) }
    }

    # Preserve user-edited variables such as the windmill's ambient sound.
    $scripts = $rotor.SelectSingleNode('scripts')
    if ($null -eq $scripts) { $scripts = $doc.CreateElement('scripts'); [void] $rotor.AppendChild($scripts) }
    foreach ($sourceScript in $fan.SelectNodes('scripts/script')) {
        $scriptName = $sourceScript.GetAttribute('name')
        if ($scriptName -eq 'WindMill') { continue }
        $targetScript = @($scripts.SelectNodes('script') | Where-Object { $_.GetAttribute('name') -eq $scriptName }) | Select-Object -First 1
        if ($null -eq $targetScript) {
            [void] $scripts.AppendChild($doc.ImportNode($sourceScript, $true))
            continue
        }
        $targetVariables = $targetScript.SelectSingleNode('variables')
        if ($null -eq $targetVariables) {
            $targetVariables = $doc.CreateElement('variables')
            [void] $targetScript.AppendChild($targetVariables)
        }
        foreach ($variable in $sourceScript.SelectNodes('variables/variable')) {
            $variableName = $variable.GetAttribute('name')
            $targetVariable = @($targetVariables.SelectNodes('variable') | Where-Object { $_.GetAttribute('name') -eq $variableName }) | Select-Object -First 1
            if ($null -eq $targetVariable) { [void] $targetVariables.AppendChild($doc.ImportNode($variable, $true)) }
            else { $targetVariable.SetAttribute('value', $variable.GetAttribute('value')) }
        }
    }
}
else {
    $rotor = [Xml.XmlElement] $fan.CloneNode($true)
}

$physics = $rotor.SelectSingleNode('physics')
$mesh = $rotor.SelectSingleNode("components/meta_mesh_component[@name='sturgia_windmill_fan_a_open']")
if ($null -eq $physics -or $physics.GetAttribute('shape') -ne 'bo_sturgia_windmill_fan_a_open' -or $null -eq $mesh) {
    throw 'The original native fan mesh or matching collision body is missing; no changes were written.'
}
$rotor.SetAttribute('name', 'adimi_mechanism_rotor')
$rotor.SetAttribute('old_prefab_name', '')
$rotor.SetAttribute('mobility', '1')
$tags = $rotor.SelectSingleNode('tags')
if ($null -eq $tags) {
    $tags = $doc.CreateElement('tags')
    [void] $rotor.InsertBefore($tags, $rotor.SelectSingleNode('transform'))
}
$tag = $doc.CreateElement('tag')
$tag.SetAttribute('name', 'adimi_mechanism_rotor')
[void] $tags.AppendChild($tag)
$scripts = $rotor.SelectSingleNode('scripts')
if ($null -eq $scripts) { $scripts = $doc.CreateElement('scripts'); [void] $rotor.AppendChild($scripts) }
foreach ($windmill in @($scripts.SelectNodes("script[@name='WindMill']"))) { [void] $scripts.RemoveChild($windmill) }
if ($scripts.SelectNodes("script[@name='SynchedMissionObject']").Count -gt 1) { throw 'The fan has duplicate synchronization scripts.' }
if ($scripts.SelectNodes("script[@name='SynchedMissionObject']").Count -eq 0) {
    $sync = $doc.CreateElement('script')
    $sync.SetAttribute('name', 'SynchedMissionObject')
    $vars = $doc.CreateElement('variables')
    $nav = $doc.CreateElement('variable')
    $nav.SetAttribute('name', 'NavMeshPrefabName')
    $nav.SetAttribute('value', '')
    [void] $vars.AppendChild($nav)
    [void] $sync.AppendChild($vars)
    [void] $scripts.AppendChild($sync)
}
Set-MechanismWindmillEmitterVolume -Rotor $rotor
[void] $fan.ParentNode.ReplaceChild($rotor, $fan)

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
Write-Output 'The native six-blade collision mesh and visual mesh were retained.'
Write-Output 'A stock synchronized rotor replaces the independently ticking WindMill script; the server supplies speed 500.'
Write-Output 'The mechanism windmill ambient sound multiplier is set to 0.5.'
