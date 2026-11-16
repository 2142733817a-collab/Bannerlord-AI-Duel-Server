function Set-MechanismWindmillEmitterVolume {
    param([Parameter(Mandatory = $true)][Xml.XmlElement] $Rotor)

    $emitters = $Rotor.SelectNodes("scripts/script[@name='AmbientSoundEmitter']")
    if ($emitters.Count -ne 1) { throw 'The mechanism rotor needs exactly one ambient sound emitter.' }
    $variables = $emitters[0].SelectSingleNode('variables')
    if ($null -eq $variables) { throw 'The windmill ambient sound has no variables.' }
    $events = $variables.SelectNodes("variable[@name='Event Path']")
    if ($events.Count -ne 1 -or $events[0].GetAttribute('value') -ne 'event:/mission/ambient/detail/building/windmill') {
        throw 'The mechanism rotor is not using the expected native windmill sound.'
    }
    $volumes = $variables.SelectNodes("variable[@name='Overrided Volume Multiplier']")
    if ($volumes.Count -ne 1) { throw 'The windmill ambient sound needs exactly one volume multiplier.' }
    $overrides = $variables.SelectNodes("variable[@name='Override Sound']")
    if ($overrides.Count -gt 1) { throw 'The windmill ambient sound has duplicate override switches.' }
    if ($overrides.Count -eq 0) {
        $enabled = $Rotor.OwnerDocument.CreateElement('variable')
        $enabled.SetAttribute('name', 'Override Sound')
        [void] $variables.AppendChild($enabled)
    }
    else { $enabled = $overrides[0] }

    $enabled.SetAttribute('value', 'true')
    $volumes[0].SetAttribute('value', '0.500000')
}
