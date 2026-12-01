namespace TaleWorlds.Core
{
    public enum BattleSideEnum { None, Attacker, Defender }
}

namespace TaleWorlds.MountAndBlade
{
    using TaleWorlds.Core;

    public sealed class Team(BattleSideEnum side)
    {
        public BattleSideEnum Side { get; } = side;
    }

    public sealed class Agent { }
    public sealed class VirtualPlayer { public string Id { get; set; } = "player"; }
    public sealed class MissionPeer
    {
        public Team Team { get; set; } = null!;
        public Agent? ControlledAgent { get; set; }
        public bool TeamInitialPerkInfoReady { get; set; } = true;
        public bool HasSpawnedAgentVisuals { get; set; }
        public VirtualPlayer Peer { get; } = new();
        public string Culture { get; set; } = "empire";
    }

    public sealed class NetworkCommunicator
    {
        public bool IsSynchronized { get; set; } = true;
        public bool IsConnectionActive { get; set; } = true;
        public bool IsWatcher { get; set; }
        public bool IsStreamer { get; set; }
        public int Index { get; set; }
        public string UserName { get; set; } = "player";
        public MissionPeer? MissionPeer { get; set; }
        public List<string> Messages { get; } = new();
        public T? GetComponent<T>() where T : class => MissionPeer as T;
    }

    public sealed class Mission
    {
        private readonly Dictionary<Type, object> _behaviors = new();
        public static Mission? Current { get; set; }
        public Team? SpectatorTeam { get; set; }
        public Team? AttackerTeam { get; set; }
        public void Add<T>(T behavior) where T : class => _behaviors[typeof(T)] = behavior;
        public T? GetMissionBehavior<T>() where T : class => _behaviors.TryGetValue(typeof(T), out object? value) ? (T)value : null;
    }

    public sealed class MissionLobbyComponent
    {
        public int Despawns { get; private set; }
        public bool DeferRemoval { get; set; }
        public bool ThrowOnDespawn { get; set; }
        public void DespawnPlayer(MissionPeer peer)
        {
            if (ThrowOnDespawn) throw new InvalidOperationException("despawn failed");
            Despawns++;
            if (!DeferRemoval) peer.ControlledAgent = null;
        }
    }

    public sealed class SpawnComponent { public object? SpawningBehavior { get; set; } }

    public abstract class GameHandler
    {
        public virtual void OnAfterSave() { }
        public virtual void OnBeforeSave() { }
        protected virtual void OnGameNetworkBegin() { }
        protected virtual void OnGameNetworkEnd() { }
    }

    public static class GameNetwork
    {
        public static bool IsServer { get; set; } = true;
        public static List<NetworkCommunicator> NetworkPeers { get; } = new();
        public static List<object> Sent { get; } = new();
        public static void BeginBroadcastModuleEvent() { }
        public static void WriteMessage(object message) => Sent.Add(message);
        public static void EndBroadcastModuleEvent(EventBroadcastFlags flags) { }
        public enum EventBroadcastFlags { None }

        public sealed class NetworkMessageHandlerRegisterer
        {
            public enum RegisterMode { Add, Remove }
            public NetworkMessageHandlerRegisterer(RegisterMode mode) { }
            public void Register<T>(Func<NetworkCommunicator, T, bool> handler) { }
        }
    }
}

namespace NetworkMessages.FromServer
{
    using TaleWorlds.MountAndBlade;
    public sealed record RemoveAgentVisualsForPeer(NetworkCommunicator Peer);
}

namespace NetworkMessages.FromClient
{
    public sealed record PlayerMessageAll(string Message);
    public sealed record PlayerMessageTeam(string Message);
}

namespace AdimiToolsShared
{
    using TaleWorlds.MountAndBlade;
    public static class AdimiToolsNotifier
    {
        public static void ServerSendGuidanceToPlayer(NetworkCommunicator peer, string message) => peer.Messages.Add(message);
        public static void ServerSendMessageToPlayer(NetworkCommunicator peer, string message) => peer.Messages.Add(message);
    }
    public static class AdimiToolsConsoleLog { public static void Log(string message) { } }
    public sealed class AdimiToolsLogManager
    {
        public static AdimiToolsLogManager Instance { get; } = new();
        public Task Log(string message) => Task.CompletedTask;
    }
}

namespace AdimiDuel_Server.Duel
{
    using TaleWorlds.MountAndBlade;
    internal sealed class AdimiToolsMissionMultiplayerDuel
    {
        internal sealed class DuelConfig
        {
            public string? RespawnEquip { get; set; }
            public int NoWeaponTreshold { get; set; }
            public int FirstToLimit { get; set; } = 1;
        }
        internal sealed class PlayerDuelData
        {
            public static Dictionary<string, PlayerDuelData> PlayerDuelList { get; } = new();
        }
        public static Dictionary<string, DuelConfig> PlayersDuelConfig { get; } = new();
        public bool Busy { get; set; }
        public bool CanDespawn { get; set; } = true;
        public int Cancelled { get; private set; }
        public bool IsPeerBusyForAiChallenge(MissionPeer peer) => Busy;
        public bool CheckIfPlayerCanDespawn(MissionPeer peer) => CanDespawn;
        public int CancelIncomingDuelRequestsForAiChallenge(MissionPeer peer) => ++Cancelled;
    }
    internal sealed class AdimiToolsAiArenaBehavior
    {
        public bool Reserved { get; set; }
        public bool Pending { get; set; }
        public bool IsPeerReserved(MissionPeer peer) => Reserved;
        public bool HasPendingAiRespawn(MissionPeer peer) => Pending;
    }
    internal sealed class AdimiToolsTeamBattleBehavior
    {
        public bool Reserved { get; set; }
        public bool IsPeerReserved(MissionPeer peer) => Reserved;
    }
    internal sealed class AdimiToolsDuelSpawningBehavior
    {
        public bool ThrowOnRequest { get; set; }
        public int Selections { get; private set; }
        public void RequestClassSelection(MissionPeer peer)
        {
            if (ThrowOnRequest) throw new InvalidOperationException("selection failed");
            peer.HasSpawnedAgentVisuals = false;
            Selections++;
        }
    }
    internal static class AdimiToolsMessageLanguage
    {
        public static bool IsEnglish => false;
        public static string Select(string chinese, string english) => chinese;
    }
    internal static class AdimiToolsDuelGuidanceText { public static string Highlight(string text) => text; }
}

namespace AdimiToolsShared.ChatCommands
{
    using TaleWorlds.MountAndBlade;
    internal sealed class FirstToDuelCommand : ChatCommand
    {
        public bool TryExecuteShortcut(NetworkCommunicator peer, string message) => false;
    }
}
