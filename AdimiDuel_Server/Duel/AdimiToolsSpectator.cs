using AdimiToolsShared;
using NetworkMessages.FromServer;
using TaleWorlds.MountAndBlade;

namespace AdimiDuel_Server.Duel;

internal static class AdimiToolsSpectator
{
    public static void Change(NetworkCommunicator network, bool returnToPlay)
    {
        Mission? mission = Mission.Current;
        MissionPeer? peer = network.GetComponent<MissionPeer>();
        if (!GameNetwork.IsServer || mission == null || !network.IsSynchronized || !network.IsConnectionActive
            || peer == null || mission.GetMissionBehavior<AdimiToolsMissionMultiplayerDuel>() is not { } duel)
        {
            return;
        }

        Team? spectatorTeam = mission.SpectatorTeam;
        Team? playerTeam = mission.AttackerTeam;
        MissionLobbyComponent? lobby = mission.GetMissionBehavior<MissionLobbyComponent>();
        AdimiToolsDuelSpawningBehavior? spawning = mission.GetMissionBehavior<SpawnComponent>()?.SpawningBehavior as AdimiToolsDuelSpawningBehavior;
        if (spectatorTeam == null || playerTeam == null || lobby == null || spawning == null)
        {
            Notify(network, "观战功能尚未准备好，请稍后再试。", "Spectator mode is not ready. Please try again.");
            return;
        }

        bool spectating = ReferenceEquals(peer.Team, spectatorTeam);
        if ((!returnToPlay && spectating) || (returnToPlay && !spectating))
        {
            Notify(network, spectating ? "你已经在观战中。输入 !play 返回参战。" : "你已经处于参战状态。输入 !spec 进入观战。",
                spectating ? "You are already spectating. Type !play to return." : "You are already playing. Type !spec to spectate.");
            return;
        }

        // Server-list watchers/streamers have a distinct connection type and
        // cannot become combatants by bypassing the native join flow.
        if (returnToPlay && (network.IsWatcher || network.IsStreamer))
        {
            Notify(network, "请以普通玩家身份重新加入服务器后参战。", "Rejoin as a regular player to play.");
            return;
        }

        var aiArena = mission.GetMissionBehavior<AdimiToolsAiArenaBehavior>();
        var teamBattle = mission.GetMissionBehavior<AdimiToolsTeamBattleBehavior>();
        if (duel.IsPeerBusyForAiChallenge(peer) || !duel.CheckIfPlayerCanDespawn(peer)
            || aiArena?.IsPeerReserved(peer) == true || aiArena?.HasPendingAiRespawn(peer) == true
            || teamBattle?.IsPeerReserved(peer) == true)
        {
            Notify(network, "对局或挑战正在进行，请结束后再切换观战。", "Finish your current match or challenge before changing spectator mode.");
            return;
        }

        if (!returnToPlay && peer.Team != playerTeam)
        {
            Notify(network, "当前队伍无法切换观战，请稍后重试。", "You cannot enter spectator mode from your current team.");
            return;
        }

        if (returnToPlay && peer.ControlledAgent != null)
        {
            Notify(network, "角色仍在退出，请稍后再次输入 !play。", "Your character is still leaving. Please try !play again shortly.");
            return;
        }

        if (!returnToPlay && !peer.TeamInitialPerkInfoReady)
        {
            Notify(network, "兵种或装备正在切换，请稍后再试。", "Your troop or equipment is changing. Please try again shortly.");
            return;
        }

        Team? originalTeam = peer.Team;
        try
        {
            duel.CancelIncomingDuelRequestsForAiChallenge(peer);
            if (!returnToPlay)
            {
                // An old class preview would otherwise compete with the
                // native spectator camera after the team switch.
                if (peer.HasSpawnedAgentVisuals)
                {
                    peer.HasSpawnedAgentVisuals = false;
                    GameNetwork.BeginBroadcastModuleEvent();
                    try
                    {
                        GameNetwork.WriteMessage(new RemoveAgentVisualsForPeer(network));
                    }
                    finally
                    {
                        GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
                    }
                }

                peer.Team = spectatorTeam;
                lobby.DespawnPlayer(peer);
            }
            else
            {
                // Preserve the player's chosen culture and use the existing
                // native class-preview/respawn handshake on return.
                peer.Team = playerTeam;
                spawning.RequestClassSelection(peer);
                if (AdimiToolsMissionMultiplayerDuel.PlayersDuelConfig.TryGetValue(peer.Peer.Id, out var config))
                {
                    // A past duel's one-use recovery must not overwrite the
                    // fresh class that the returning player selects.
                    config.RespawnEquip = null;
                    config.NoWeaponTreshold = 0;
                }

                AdimiToolsMissionMultiplayerDuel.PlayerDuelData.PlayerDuelList.Remove(peer.Peer.Id);
            }
        }
        catch (Exception exception)
        {
            AdimiToolsConsoleLog.Log($"Spectator switch failed for {peer.Peer.Id}: {exception}");
            try
            {
                if (originalTeam != null && !ReferenceEquals(peer.Team, originalTeam))
                {
                    peer.Team = originalTeam;
                }
            }
            catch (Exception rollbackException)
            {
                AdimiToolsConsoleLog.Log($"Spectator team rollback failed for {peer.Peer.Id}: {rollbackException}");
            }

            Notify(network, "观战切换未完成，请稍后重试。", "Could not complete the spectator switch. Please try again.");
            return;
        }

        if (returnToPlay)
        {
            Notify(network, "已退出观战，请选择兵种后参战。", "Spectator mode ended. Select a troop to play.");
        }
        else
        {
            Notify(network, "已进入观战。输入 !play 返回选兵参战。", "Spectating. Type !play to select a troop and return.");
        }
    }

    private static void Notify(NetworkCommunicator network, string chinese, string english)
        => AdimiToolsNotifier.ServerSendGuidanceToPlayer(network,
            $"{AdimiToolsDuelGuidanceText.Highlight(AdimiToolsMessageLanguage.Select("【观战】", "【Spectator】"))}\n{AdimiToolsMessageLanguage.Select(chinese, english)}");
}
