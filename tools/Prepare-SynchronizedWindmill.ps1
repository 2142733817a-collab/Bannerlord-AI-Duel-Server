param(
    [Parameter(Mandatory = $true)] [string] $InputScene,
    [Parameter(Mandatory = $true)] [string] $OutputScene
)

$ErrorActionPreference = 'Stop'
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
$rotors = $carriers[0].SelectNodes("children/game_entity[tags/tag[@name='adimi_mechanism_rotor']]")
if ($rotors.Count -ne 1) { throw 'The carrier needs exactly one tagged rotor child.' }
$rotor = [Xml.XmlElement] $rotors[0]
if ($rotor.SelectNodes("scripts/script[@name='SynchedMissionObject']").Count -ne 1 -or
    $rotor.SelectNodes("scripts/script[@name='DestructableComponent']").Count -ne 0 -or
    $null -eq $rotor.SelectSingleNode("components/meta_mesh_component[@name='sturgia_windmill_fan_a_open']") -or
    $null -eq $rotor.SelectSingleNode("physics[@shape='bo_sturgia_windmill_fan_a_open']")) {
    throw 'The tagged rotor is not the expected synchronized native windmill fan.'
}
$scripts = $rotor.SelectSingleNode('scripts')
$nativeWindmills = @($scripts.SelectNodes("script[@name='WindMill']"))
if ($nativeWindmills.Count -gt 1) { throw 'The main rotor has duplicate WindMill scripts.' }
foreach ($windmill in $nativeWindmills) { [void] $scripts.RemoveChild($windmill) }

$stream = [IO.File]::Open($outputPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
try {
    $writer = [IO.StreamWriter]::new($stream, [Text.UTF8Encoding]::new($false))
    try { $writer.Write($doc.OuterXml) } finally { $writer.Dispose() }
}
finally { $stream.Dispose() }

Write-Output "Created scene copy: $outputPath"
Write-Output 'The main synchronized rotor is controlled by the server; labels and other scene objects are unchanged.'
