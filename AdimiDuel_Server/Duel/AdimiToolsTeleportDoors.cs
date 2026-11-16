using NetworkMessages.FromServer;
using AdimiToolsShared;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace AdimiDuel_Server.Duel;

internal class AdimiToolsTeleportDoors : UsableMissionObject
{
    private GameEntity? _targetPoint;

    public override void OnUse(Agent userAgent, sbyte agentBoneIndex)
    {
        if (userAgent != null && userAgent.IsActive() && userAgent.IsHuman)
        {
            MissionPeer? missionPeer = userAgent.MissionPeer;
            NetworkCommunicator? networkPeer = missionPeer?.GetNetworkPeer();
            if (missionPeer == null || networkPeer == null)
            {
                return;
            }

            if (_targetPoint != null)
            {
                TeleportToTarget(userAgent, _targetPoint);
            }
        }
    }

    public void SetupDoor(GameEntity targetPoint)
    {
        _targetPoint = targetPoint;
    }

    public override TextObject GetDescriptionText(WeakGameEntity gameEntity, Agent agent)
    {
        return new TextObject("Teleport");
    }

    internal static void TeleportToTarget(Agent userAgent, GameEntity targetPoint)
    {
        Mission mission = Mission.Current;
        MissionPeer? peer = userAgent.MissionPeer;
        AdimiToolsTeamBattleBehavior? teamBattle = mission.GetMissionBehavior<AdimiToolsTeamBattleBehavior>();
        if (peer != null && teamBattle?.IsPeerReserved(peer) == true)
        {
            NotifyDenied(peer, AdimiToolsMessageLanguage.Select(
                "组队对战准备或进行中，暂时不能使用传送门。", "Portals are unavailable while a team battle is preparing or in progress."));
            return;
        }

        AdimiToolsMissionMultiplayerDuel? duels = mission.GetMissionBehavior<AdimiToolsMissionMultiplayerDuel>();
        AdimiToolsAiArenaBehavior? aiArena = mission.GetMissionBehavior<AdimiToolsAiArenaBehavior>();
        AdimiToolsArcheryBehavior? archery = mission.GetMissionBehavior<AdimiToolsArcheryBehavior>();
        if ((peer != null && (duels?.IsPeerInRealDuelForAiChallenge(peer) == true
                || aiArena?.IsPeerReserved(peer) == true || archery?.IsPeerReserved(peer) == true))
            || IsInActiveArena(mission, userAgent, duels, teamBattle, aiArena, archery))
        {
            if (peer != null)
            {
                NotifyDenied(peer, AdimiToolsMessageLanguage.Select(
                    "战斗中或处于交战场地内，暂时不能使用传送门。",
                    "Portals are unavailable while fighting or inside an active battle arena."));
            }

            return;
        }

        MatrixFrame frame = targetPoint.GetGlobalFrame();
        userAgent.TeleportToPosition(frame.origin);
        WorldPosition worldPosition = new(mission.Scene, frame.origin);
        WorldFrame worldFrame = new(frame.rotation, worldPosition);
        Vec2 direction = worldFrame.Rotation.f.AsVec2.Normalized();
        GameNetwork.BeginBroadcastModuleEvent();
        GameNetwork.WriteMessage(new AgentTeleportToFrame(userAgent.Index, worldFrame.Origin.GetGroundVec3(), direction));
        GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.AddToMissionRecord, null);
    }

    private static bool IsInActiveArena(Mission mission, Agent agent, AdimiToolsMissionMultiplayerDuel? duels,
        AdimiToolsTeamBattleBehavior? teamBattle, AdimiToolsAiArenaBehavior? aiArena, AdimiToolsArcheryBehavior? archery)
    {
        Agent? mount = agent.MountAgent;
        Vec3 position = AdimiToolsMountSafety.IsLiving(mission, mount) ? mount!.Position : agent.Position;
        if (!position.IsValid)
        {
            return false;
        }

        if (archery?.IsPositionInActiveArena(position) == true)
        {
            return true;
        }

        // Only the Box containing this player is checked. A separate active
        // arena must not disable portals in an empty or unrelated arena.
        foreach (GameEntity entity in mission.Scene.FindEntitiesWithTag(AdimiToolsAiArenaTags.AreaRoleTag)
            .Concat(mission.Scene.FindEntitiesWithTag(AdimiToolsTeamBattlePolicy.Area))
            .Concat(mission.Scene.FindEntitiesWithTag("adimi_archery_area")))
        {
            VolumeBox? area = entity.GetFirstScriptOfType<VolumeBox>();
            if (area?.IsPointIn(position) == true && (duels?.IsPortalRestrictedIn(area) == true
                || teamBattle?.IsFightingIn(area) == true || aiArena?.IsFightingIn(area) == true))
            {
                return true;
            }
        }

        return false;
    }

    private static void NotifyDenied(MissionPeer peer, string message)
    {
        NetworkCommunicator? network = peer.GetNetworkPeer();
        if (network?.IsConnectionActive == true && network.IsSynchronized)
        {
            AdimiToolsNotifier.ServerSendMessageToPlayer(network, message);
        }
    }
}
