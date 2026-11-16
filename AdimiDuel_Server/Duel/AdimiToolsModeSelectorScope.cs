using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace AdimiDuel_Server.Duel;

internal enum AdimiToolsModeSelectorScope
{
    Unavailable,
    Personal,
    Team,
}

internal static class AdimiToolsModeSelectorPolicy
{
    internal static AdimiToolsModeSelectorScope ForArena(Mission mission, VolumeBox area)
    {
        var players = new HashSet<MissionPeer>(ReferenceEqualityComparer.Instance);
        foreach (Agent agent in mission.AllAgents)
        {
            if (!agent.IsHuman || agent.State == AgentState.Deleted || !agent.IsActive()
                || agent.Health <= 0f || agent.IsFadingOut() || agent.MissionPeer is not MissionPeer peer
                || !ReferenceEquals(peer.ControlledAgent, agent) || peer.Team == null
                || ReferenceEquals(peer.Team, mission.SpectatorTeam)
                || peer.GetNetworkPeer() is not { IsServerPeer: false, IsConnectionActive: true, IsSynchronized: true })
            {
                continue;
            }

            Agent? mount = agent.MountAgent;
            Vec3 position = AdimiToolsMountSafety.IsLiving(mission, mount) ? mount!.Position : agent.Position;
            if (position.IsValid && area.IsPointIn(position) && players.Add(peer) && players.Count >= 3)
            {
                return AdimiToolsModeSelectorScope.Team;
            }
        }

        return players.Count == 0 ? AdimiToolsModeSelectorScope.Unavailable : AdimiToolsModeSelectorScope.Personal;
    }

    internal static bool IsPersonalLocked(Mission? mission, MissionPeer peer)
        => peer.Team?.IsDefender == true
            || mission?.GetMissionBehavior<AdimiToolsTeamBattleBehavior>()?.IsPeerInActiveMatch(peer) == true;
}
