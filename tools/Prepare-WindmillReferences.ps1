param(
    [Parameter(Mandatory = $true)]
    [string] $InputReferences,

    [Parameter(Mandatory = $true)]
    [string] $OutputReferences
)

$ErrorActionPreference = 'Stop'
$inputPath = [IO.Path]::GetFullPath($InputReferences)
$outputPath = [IO.Path]::GetFullPath($OutputReferences)
if ([string]::Equals($inputPath, $outputPath, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Input and output must be different; the original references file is never modified.'
}
if (-not [IO.File]::Exists($inputPath)) { throw "Input references not found: $inputPath" }
if ([IO.File]::Exists($outputPath)) { throw "Output already exists: $outputPath" }
if (-not [IO.Directory]::Exists([IO.Path]::GetDirectoryName($outputPath))) { throw 'The output directory must already exist.' }

$lines = [IO.File]::ReadAllLines($inputPath)
$count = 0
if ($lines.Length -eq 0 -or -not [int]::TryParse($lines[0], [ref] $count) -or $count -ne $lines.Length - 1) {
    throw 'The reference count does not match the file; no changes were written.'
}
$entries = [Collections.Generic.List[string]]::new()
for ($i = 1; $i -lt $lines.Length; $i++) { $entries.Add($lines[$i]) }
$mesh = 'mesh sturgia_windmill_fan_a_open'
if (-not $entries.Contains($mesh)) {
    $lastMesh = -1
    for ($i = 0; $i -lt $entries.Count; $i++) {
        if ($entries[$i].StartsWith('mesh ', [StringComparison]::Ordinal)) { $lastMesh = $i }
    }
    if ($lastMesh -lt 0) { throw 'No mesh reference section was found.' }
    $entries.Insert($lastMesh + 1, $mesh)
}
$content = ($entries.Count.ToString([Globalization.CultureInfo]::InvariantCulture) + "`r`n" + (($entries -join "`r`n") + "`r`n"))
$stream = [IO.File]::Open($outputPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
try {
    $writer = [IO.StreamWriter]::new($stream, [Text.UTF8Encoding]::new($false))
    try { $writer.Write($content) } finally { $writer.Dispose() }
}
finally { $stream.Dispose() }
Write-Output "Created updated references copy: $outputPath"
