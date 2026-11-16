param(
    [Parameter(Mandatory = $true)] [string] $InputScene,
    [Parameter(Mandatory = $true)] [string] $OutputScene
)

$ErrorActionPreference = 'Stop'
$inputPath = [IO.Path]::GetFullPath($InputScene)
$outputPath = [IO.Path]::GetFullPath($OutputScene)
if ([string]::Equals($inputPath, $outputPath, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The output must be a separate copy; the input is never overwritten.'
}
if (-not [IO.File]::Exists($inputPath)) { throw "Input scene not found: $inputPath" }
if ([IO.File]::Exists($outputPath)) { throw "Output already exists: $outputPath" }
if (-not [IO.Directory]::Exists([IO.Path]::GetDirectoryName($outputPath))) { throw 'The output directory must already exist.' }

$bytes = [IO.File]::ReadAllBytes($inputPath)
$hasBom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xef -and $bytes[1] -eq 0xbb -and $bytes[2] -eq 0xbf
$offset = if ($hasBom) { 3 } else { 0 }
$utf8 = [Text.UTF8Encoding]::new($false, $true)
$source = $utf8.GetString($bytes, $offset, $bytes.Length - $offset)

# XML provides the semantic check; exact text spans preserve every unrelated
# transform, component, script, comment, tag, line ending and numeric value.
$expected = [Xml.XmlDocument]::new()
$expected.LoadXml($source)
$doors = @($expected.SelectNodes("//game_entity[tags/tag[@name='teleport_door']]"))
if ($doors.Count -eq 0) { throw 'No teleport_door entities found.' }
$expectedRemovals = 0
foreach ($door in $doors) {
    if ($door.SelectNodes("scripts/script[@name='CastleGate']").Count -ne 1) {
        throw 'Every tagged teleport door must retain exactly one native CastleGate.'
    }
    $destructibles = @($door.SelectNodes("scripts/script[@name='DestructableComponent']"))
    if ($destructibles.Count -gt 1) { throw 'A teleport door has duplicate destructible scripts.' }
    foreach ($script in $destructibles) {
        [void] $script.ParentNode.RemoveChild($script)
        $expectedRemovals++
    }
}
if ($expectedRemovals -eq 0) { throw 'No destructible scripts need removal.' }

$entityTokens = [regex]::Matches($source, '(?s)</?game_entity\b[^>]*>')
$removals = [Collections.Generic.List[object]]::new()
$matchedDoors = 0
for ($i = 0; $i -lt $entityTokens.Count; $i++) {
    $token = $entityTokens[$i]
    if ($token.Value -match '^</' -or $token.Value -match '/\s*>$') { continue }
    if ($i + 1 -ge $entityTokens.Count) { throw 'Unexpected end of scene entity structure.' }
    $header = $source.Substring($token.Index, $entityTokens[$i + 1].Index - $token.Index)
    $tags = [regex]::Match($header, '(?s)<tags\b[^>]*>.*?</tags\s*>')
    if (-not $tags.Success -or $tags.Value -notmatch '<tag\s+name\s*=\s*["'']teleport_door["'']\s*/>') { continue }
    $matchedDoors++
    $scriptBlocks = [regex]::Matches($header, '(?ms)^[\t ]*<script\s+name\s*=\s*["'']DestructableComponent["'']\s*>.*?^[\t ]*</script>[\t ]*(?:\r?\n|$)')
    if ($scriptBlocks.Count -gt 1) { throw 'Unexpected duplicate destructible script text.' }
    foreach ($match in $scriptBlocks) {
        $removals.Add([pscustomobject]@{ Index = $token.Index + $match.Index; Length = $match.Length })
    }
}
if ($matchedDoors -ne $doors.Count -or $removals.Count -ne $expectedRemovals) {
    throw "Scene text and XML structures disagree: doors $matchedDoors/$($doors.Count), scripts $($removals.Count)/$expectedRemovals."
}

$result = $source
foreach ($removal in ($removals | Sort-Object Index -Descending)) {
    $result = $result.Remove($removal.Index, $removal.Length)
}
$actual = [Xml.XmlDocument]::new()
$actual.LoadXml($result)
if ($actual.OuterXml -cne $expected.OuterXml) {
    throw 'Validation failed: the result differs from removing only the selected scripts.'
}

$stream = [IO.File]::Open($outputPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
try {
    $writer = [IO.StreamWriter]::new($stream, [Text.UTF8Encoding]::new($hasBom, $true))
    try { $writer.Write($result) } finally { $writer.Dispose() }
} finally { $stream.Dispose() }

Write-Output "Created validated copy: $outputPath"
Write-Output "Removed $expectedRemovals DestructableComponent scripts from $($doors.Count) teleport doors; native gates and other scene content are preserved."
