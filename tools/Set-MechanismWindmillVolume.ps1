param(
    [Parameter(Mandatory = $true)] [string] $InputScene,
    [Parameter(Mandatory = $true)] [string] $OutputScene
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
$rotors = $carriers[0].SelectNodes("children/game_entity[tags/tag[@name='adimi_mechanism_rotor']]")
if ($rotors.Count -ne 1) { throw 'The windmill carrier needs exactly one tagged synchronized rotor.' }
Set-MechanismWindmillEmitterVolume -Rotor $rotors[0]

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
Write-Output 'Enabled native sound overrides and set the mechanism windmill volume multiplier to 0.5.'
