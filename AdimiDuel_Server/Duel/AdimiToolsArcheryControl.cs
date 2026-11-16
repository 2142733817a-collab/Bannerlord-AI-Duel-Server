using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace AdimiDuel_Server.Duel;

// This observer exists only on the server; the map uses a stock object.
internal sealed class AdimiToolsArcheryControl : MissionObject
{
    private AdimiToolsArcheryBehavior? _behavior;
    private bool _start;

    internal void Bind(AdimiToolsArcheryBehavior behavior, bool start)
    {
        _behavior = behavior;
        _start = start;
    }

    protected override bool OnHit(Agent attackerAgent, int damage, Vec3 impactPosition, Vec3 impactDirection,
        in MissionWeapon weapon, int affectorWeaponSlotOrMissileIndex, ScriptComponentBehavior attackerScriptComponentBehavior,
        out bool reportDamage, out float finalDamage, out float fireDamage, out float modifiedFireDamage)
    {
        reportDamage = false;
        finalDamage = 0f;
        fireDamage = -1f;
        modifiedFireDamage = -1f;
        if (GameNetwork.IsServer && attackerAgent != null && weapon.CurrentUsageItem is { IsMeleeWeapon: true, IsRangedWeapon: false }
            && attackerAgent.Position.DistanceSquared(impactPosition) <= 36f)
        {
            _behavior?.OnControlHit(attackerAgent, _start);
        }

        return false;
    }
}
