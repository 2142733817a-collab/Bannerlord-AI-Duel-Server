using System.ComponentModel;

namespace TaleWorlds.Library
{
    public readonly record struct Vec2(float X, float Y)
    {
        public Vec2 Normalized() => this;
    }

    public readonly record struct Vec3(float X, float Y, float Z)
    {
        public bool IsValid => float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(Z);
        public Vec2 AsVec2 => new(X, Y);
        public float DistanceSquared(Vec3 other) => (X - other.X) * (X - other.X)
            + (Y - other.Y) * (Y - other.Y) + (Z - other.Z) * (Z - other.Z);
    }

    public struct Mat3 { public Vec3 f; }
    public struct MatrixFrame { public Vec3 origin; public Mat3 rotation; }
}

namespace TaleWorlds.Core
{
    public enum FormationClass { Infantry, Ranged, Cavalry, HorseArcher, LightCavalry, HeavyCavalry }
    public enum AgentState { Active, Deleted }
    public sealed class BasicCharacterObject { public FormationClass DefaultFormationClass { get; set; } }
    public sealed class WeaponComponentData { public bool IsMeleeWeapon { get; set; } public bool IsRangedWeapon { get; set; } }
}

namespace TaleWorlds.Localization
{
    public sealed class TextObject(string text) { public string Text { get; } = text; }
}

namespace TaleWorlds.Engine
{
    using TaleWorlds.Library;

    public readonly record struct WeakGameEntity(bool IsValid);
    public sealed class VolumeBox
    {
        public float MinX { get; init; }
        public float MaxX { get; init; }
        public bool IsPointIn(Vec3 point) => point.X >= MinX && point.X <= MaxX;
    }

    public sealed class GameEntity(string name, params string[] tags)
    {
        private readonly List<object> _scripts = new();
        public string Name { get; } = name;
        public string[] Tags { get; } = tags;
        public bool HasTag(string tag) => Tags.Contains(tag);
        public Vec3 GlobalPosition => Frame.origin;
        public WeakGameEntity WeakEntity { get; set; } = new(true);
        public MatrixFrame Frame { get; set; }
        public T? GetFirstScriptOfType<T>() where T : class => _scripts.OfType<T>().FirstOrDefault();
        public void AddScript(object script) => _scripts.Add(script);
        public MatrixFrame GetGlobalFrame() => Frame;
    }

    public sealed class Scene
    {
        public List<GameEntity> Entities { get; } = new();
        public IEnumerable<GameEntity> FindEntitiesWithTag(string tag) => Entities.Where(entity => entity.Tags.Contains(tag));
    }

    public readonly struct WorldPosition(Scene scene, Vec3 point)
    {
        public Vec3 GetGroundVec3() => point;
    }
}

namespace TaleWorlds.MountAndBlade
{
    using TaleWorlds.Core;
    using TaleWorlds.Engine;
    using TaleWorlds.Library;
    using TaleWorlds.Localization;

    public sealed class Team { public bool IsDefender { get; set; } }
    public class ScriptComponentBehavior { }
    public struct MissionWeapon { public WeaponComponentData? CurrentUsageItem { get; set; } }
    public class SynchedMissionObject
    {
        public GameEntity GameEntity { get; set; } = null!;
        protected virtual bool OnHit(Agent attackerAgent, int damage, Vec3 impactPosition, Vec3 impactDirection,
            in MissionWeapon weapon, int slot, ScriptComponentBehavior attackerScript, out bool reportDamage,
            out float finalDamage, out float fireDamage, out float modifiedFireDamage)
        { reportDamage = false; finalDamage = damage; fireDamage = modifiedFireDamage = -1; return false; }
    }
    public sealed class Agent
    {
        public MissionPeer? MissionPeer { get; set; }
        public Agent? MountAgent { get; set; }
        public Vec3 Position { get; set; }
        public AgentState State { get; set; }
        public float Health { get; set; } = 100f;
        public bool IsHuman { get; set; } = true;
        public bool Alive { get; set; } = true;
        public int Index { get; set; }
        public int Teleports { get; private set; }
        public BasicCharacterObject Character { get; } = new();
        public bool IsActive() => Alive;
        public bool IsFadingOut() => false;
        public void TeleportToPosition(Vec3 point) { Position = point; Teleports++; }
    }

    public sealed class MissionPeer
    {
        public Agent? ControlledAgent { get; set; }
        public NetworkCommunicator Network { get; set; } = null!;
        public VirtualPlayer Peer => Network.VirtualPlayer;
        public Team? Team { get; set; } = new();
        public bool TeamInitialPerkInfoReady { get; set; } = true;
        public NetworkCommunicator GetNetworkPeer() => Network;
    }

    public sealed class VirtualPlayer { public int Id { get; set; } }
    public sealed class NetworkCommunicator
    {
        public MissionPeer? Peer { get; set; }
        public bool IsConnectionActive { get; set; } = true;
        public bool IsSynchronized { get; set; } = true;
        public bool IsServerPeer { get; set; }
        public VirtualPlayer VirtualPlayer { get; } = new();
        public List<string> Messages { get; } = new();
        public List<(string Message, bool Banner)> AdminMessages { get; } = new();
        public int GuidanceSounds { get; set; }
        public T? GetComponent<T>() where T : class => Peer as T;
    }

    public sealed class Mission
    {
        private readonly Dictionary<Type, object> _behaviors = new();
        public static Mission Current { get; set; } = null!;
        public Scene Scene { get; } = new();
        public List<Agent> AllAgents { get; } = new();
        public Team SpectatorTeam { get; } = new();
        public double CurrentTime { get; set; }
        public event PropertyChangedEventHandler? OnMissionReset;
        public void Reset() => OnMissionReset?.Invoke(this, new PropertyChangedEventArgs(null));
        public void Add<T>(T behavior) where T : class => _behaviors[typeof(T)] = behavior;
        public T? GetMissionBehavior<T>() where T : class => _behaviors.GetValueOrDefault(typeof(T)) as T;
    }

    public class MissionLogic
    {
        public Mission Mission { get; set; } = null!;
        public virtual void AfterStart() { }
        public virtual void OnMissionTick(float dt) { }
        public virtual void OnClearScene() { }
        public virtual void OnRemoveBehavior() { }
        protected virtual void OnEndMission() { }
    }

    public class UsableMissionObject
    {
        public virtual void OnUse(Agent agent, sbyte bone) { }
        public virtual TextObject GetDescriptionText(WeakGameEntity entity, Agent agent) => new("");
    }

    public readonly struct WorldFrame(Mat3 rotation, WorldPosition origin)
    {
        public Mat3 Rotation { get; } = rotation;
        public WorldPosition Origin { get; } = origin;
    }

    public static class GameNetwork
    {
        public enum EventBroadcastFlags { AddToMissionRecord }
        public static bool IsServer { get; set; } = true;
        public static List<NetworkCommunicator> NetworkPeers { get; } = new();
        public static int Broadcasts { get; private set; }
        public static void BeginBroadcastModuleEvent() { }
        public static void WriteMessage(object message) => Broadcasts++;
        public static void EndBroadcastModuleEvent(EventBroadcastFlags flags, object? excluded) { }
    }
}

namespace NetworkMessages.FromServer
{
    using TaleWorlds.Library;
    public sealed class AgentTeleportToFrame(int index, Vec3 position, Vec2 direction) { }
}

namespace AdimiToolsShared
{
    using TaleWorlds.MountAndBlade;
    public static class AdimiToolsNotifier
    {
        public static void ServerSendMessageToPlayer(NetworkCommunicator network, string message) => network.Messages.Add(message);
        public static void ServerSendGuidanceToPlayer(NetworkCommunicator network, string message, bool sound = false)
        {
            network.Messages.Add(message);
            if (sound) network.GuidanceSounds++;
        }
        public static void AdminAnnouncement(NetworkCommunicator? network, string message, bool isBroadcast)
        {
            if (network == null) throw new InvalidOperationException("Archery announcements must be targeted to a player.");
            network.AdminMessages.Add((message, isBroadcast));
        }
    }
}

namespace AdimiDuel_Server.Duel
{
    using TaleWorlds.Engine;
    using TaleWorlds.Library;
    using TaleWorlds.MountAndBlade;

    internal static class AdimiToolsConsoleLog { public static void Log(string message) { } }
    internal static class AdimiToolsAiArenaTags { public const string AreaRoleTag = "adimi_ai_area"; }
    internal static class AdimiToolsTeamBattlePolicy { public const string Area = "adimi_team_area"; }
    internal static class AdimiToolsMountSafety { public static bool IsLiving(Mission mission, Agent? agent) => agent?.Alive == true; }
    internal sealed class AdimiToolsMissionMultiplayerDuel
    {
        internal sealed class DuelConfig { public int FirstToLimit { get; set; } }
        public static Dictionary<int, DuelConfig> PlayersDuelConfig { get; } = new();
        public HashSet<MissionPeer> Fighters { get; } = new();
        public HashSet<VolumeBox> FightingAreas { get; } = new();
        public bool IsPeerInRealDuelForAiChallenge(MissionPeer peer) => Fighters.Contains(peer);
        public bool IsFightingIn(VolumeBox area) => FightingAreas.Contains(area);
        public bool IsPortalRestrictedIn(VolumeBox area) => FightingAreas.Contains(area);
    }
    internal sealed class AdimiToolsTeamBattleBehavior
    {
        public HashSet<MissionPeer> Fighters { get; } = new();
        public HashSet<VolumeBox> FightingAreas { get; } = new();
        public HashSet<MissionPeer> ActiveFighters { get; } = new();
        public VolumeBox? ModeArea { get; set; }
        public bool ModeActive { get; set; }
        public int TeamTarget { get; set; } = 1;
        public bool IsPeerReserved(MissionPeer peer) => Fighters.Contains(peer);
        public bool IsFightingIn(VolumeBox area) => FightingAreas.Contains(area);
        public bool IsPeerInActiveMatch(MissionPeer peer) => ActiveFighters.Contains(peer);
        public bool TryHandleModeSelectorHit(Vec3 position, Agent? attacker, bool meleeInRange)
        {
            if (ModeArea?.IsPointIn(position) != true) return false;
            if (!meleeInRange || ModeActive || attacker == null) return true;
            var scope = AdimiToolsModeSelectorPolicy.ForArena(Mission.Current, ModeArea);
            if (scope == AdimiToolsModeSelectorScope.Personal) return false;
            if (scope == AdimiToolsModeSelectorScope.Team) TeamTarget = AdimiToolsDuelModes.GetNextLimit(TeamTarget);
            return true;
        }
    }
    internal sealed class AdimiToolsAiArenaBehavior
    {
        public HashSet<MissionPeer> Fighters { get; } = new();
        public HashSet<VolumeBox> FightingAreas { get; } = new();
        public bool IsPeerReserved(MissionPeer peer) => Fighters.Contains(peer);
        public bool IsFightingIn(VolumeBox area) => FightingAreas.Contains(area);
    }
    internal sealed class AdimiToolsArcheryBehavior
    {
        public HashSet<MissionPeer> Fighters { get; } = new();
        public bool Active { get; set; }
        public bool IsPeerReserved(MissionPeer peer) => Fighters.Contains(peer);
        public bool IsPositionInActiveArena(Vec3 position) => Active && position.X is >= 30 and <= 40;
    }
}
