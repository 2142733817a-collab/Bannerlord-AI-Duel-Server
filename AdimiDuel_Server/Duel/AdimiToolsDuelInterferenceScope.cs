using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace AdimiDuel_Server.Duel;

internal static class AdimiToolsDuelInterferenceScope
{
    // Check the battle's actual combatants, not the bystander's position.
    // Fail closed when an actor or position is unavailable during a transition.
    public static bool AreCombatantsOutsideBoxes(Mission mission, IEnumerable<Agent> combatants)
    {
        var teams = mission.GetMissionBehavior<AdimiToolsTeamBattleBehavior>();
        var ai = mission.GetMissionBehavior<AdimiToolsAiArenaBehavior>();
        var archery = mission.GetMissionBehavior<AdimiToolsArcheryBehavior>();
        bool found = false;
        foreach (Agent combatant in combatants)
        {
            if (!AdimiToolsMountSafety.IsLiving(mission, combatant))
            {
                return false;
            }

            Agent? mount = combatant.MountAgent;
            Vec3 position = AdimiToolsMountSafety.IsLiving(mission, mount) ? mount!.Position : combatant.Position;
            if (!combatant.Position.IsValid || !position.IsValid || teams?.IsPositionInArena(position) == true
                || ai?.IsPositionInArena(position) == true || archery?.IsPositionInArena(position) == true)
            {
                return false;
            }

            found = true;
        }

        return found;
    }
}
