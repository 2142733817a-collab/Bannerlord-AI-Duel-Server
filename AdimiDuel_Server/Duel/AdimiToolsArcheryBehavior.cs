using AdimiToolsShared;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace AdimiDuel_Server.Duel;

// Opt-in, one arena per scene. All scene-side network objects are native.
internal sealed class AdimiToolsArcheryBehavior : MissionLogic
{
    private const string AreaTag = "adimi_archery_area";
    private const string LaneTag = "adimi_archery_lane";
    private const string TargetTag = "adimi_archery_target";
    private const string StaticTag = "adimi_archery_static";
    private const string BrokenTag = "adimi_archery_broken";
    private const string StartTag = "adimi_archery_start";
    private const string ResetTag = "adimi_archery_reset";
    private const string IdPrefix = "adimi_archery_id_";
    private const string PathPrefix = "adimi_archery_path_";
    private const string SpeedPrefix = "adimi_archery_speed_";
    private const string HitsPrefix = "adimi_archery_hits_";
    private const string ScorePrefix = "adimi_archery_score_";
    private const float DefaultSpeed = 2f;
    private const float PathStepSeconds = 0.2f;

    private sealed class Target
    {
        public GameEntity Entity { get; init; } = null!;
        public GameEntity BrokenEntity { get; init; } = null!;
        public SynchedMissionObject Synched { get; init; } = null!;
        public SynchedMissionObject BrokenSynched { get; init; } = null!;
        public MatrixFrame Start { get; init; }
        public TaleWorlds.Engine.Path? Path { get; init; }
        public float Length { get; init; }
        public float InitialDistance { get; init; }
        public float Speed { get; init; }
        public int RequiredHits { get; init; }
        public int Points { get; init; }
        public double StartedAt { get; set; }
        public double NextStepAt { get; set; }
    }

    private readonly AdimiToolsArcheryContest<MissionPeer, Target> _contest = new();
    private readonly List<Target> _targets = new();
    private readonly List<VolumeBox> _lanes = new();
    private KeyValuePair<MissionPeer, int>[] _finalScores = Array.Empty<KeyValuePair<MissionPeer, int>>();
    private double _finalScoresUntil;
    private VolumeBox? _area;
    private bool _ready;
    private double _nextStartHit;
    private double _nextResetHit;
    private double _nextClearAt;

    public override void AfterStart()
    {
        if (!GameNetwork.IsServer)
        {
            return;
        }

        try
        {
            Initialize();
        }
        catch (Exception exception)
        {
            _ready = false;
            AdimiToolsConsoleLog.Log($"Archery competition disabled: {exception.Message}");
        }
    }

    public override void OnMissionTick(float dt)
    {
        if (!_ready)
        {
            return;
        }

        try
        {
            double now = Mission.CurrentTime;
            if (_contest.IsTimeUp(now))
            {
                FinishContest();
            }

            if (_contest.Running && now >= _nextClearAt)
            {
                _nextClearAt = now + 1d;
                if (!ClearBystanders(_contest.Scores.Keys.ToArray()))
                {
                    CancelContest();
                }
            }

            foreach (Target target in _targets)
            {
                if (target.Path == null || _contest.IsBroken(target))
                {
                    continue;
                }

                // Keep the authoritative collision body moving each mission
                // tick; clients interpolate shorter, non-recorded updates.
                MatrixFrame current = PositionAt(target, now);
                target.Entity.SetFrame(ref current);
                if (now >= target.NextStepAt)
                {
                    MoveAlongPath(target, now);
                }
            }
        }
        catch (Exception exception)
        {
            DisableAfterFailure(exception);
        }
    }

    public override void OnRegisterBlow(Agent attacker, Agent victim, WeakGameEntity realHitEntity, Blow blow,
        ref AttackCollisionData collisionData, in MissionWeapon attackerWeapon)
    {
        if (!_ready || _area == null || !realHitEntity.IsValid || !IsLiving(attacker)
            || !attacker.IsHuman || attacker.MissionPeer is not MissionPeer peer
            || !ReferenceEquals(peer.ControlledAgent, attacker)
            || peer.GetNetworkPeer() is not { IsConnectionActive: true, IsSynchronized: true })
        {
            return;
        }

        try
        {
            if (_contest.IsTimeUp(Mission.CurrentTime))
            {
                FinishContest();
                return;
            }

            GameEntity? hit = GameEntity.CreateFromWeakEntity(realHitEntity);
            Target? target = null;
            for (GameEntity? current = hit; current != null && target == null; current = current.Parent)
            {
                target = _targets.FirstOrDefault(candidate => candidate.Entity == current);
            }

            if (target == null)
            {
                return;
            }

            WeaponClass? weaponClass = attackerWeapon.IsEmpty ? null : attackerWeapon.CurrentUsageItem?.WeaponClass;
            bool arrow = collisionData.IsMissile && weaponClass is WeaponClass.Arrow or WeaponClass.Bolt
                or WeaponClass.Bow or WeaponClass.Crossbow;
            bool eligible = arrow && _area.IsPointIn(Ground(attacker));
            int missileIndex = collisionData.IsMissile ? collisionData.AffectorWeaponSlotOrMissileIndex : -1;
            if (_contest.TryHit(target, peer, eligible, Mission.CurrentTime, target.RequiredHits, target.Points, missileIndex))
            {
                BreakTarget(target);
                if (_contest.Running && _contest.Scores.TryGetValue(peer, out int score))
                {
                    Notify(peer, AdimiToolsMessageLanguage.Select($"当前得分：{score}。", $"Your score: {score}."));
                }
            }
        }
        catch (Exception exception)
        {
            DisableAfterFailure(exception);
        }
    }

    public override void OnClearScene()
    {
        _ready = false;
        base.OnClearScene();
    }

    public override void OnRemoveBehavior()
    {
        if (_ready && !Mission.IsFinalized)
        {
            var participants = _contest.Finish().Select(pair => pair.Key).ToArray();
            try
            {
                ResetTargets(resumeMotion: false);
            }
            catch (Exception exception)
            {
                AdimiToolsConsoleLog.Log($"Archery cleanup failed: {exception.Message}");
            }

            Broadcast(participants, AdimiToolsMessageLanguage.Select("射箭比赛已取消。", "The archery contest was canceled."));
        }

        _ready = false;
        base.OnRemoveBehavior();
    }

    internal bool IsPeerReserved(MissionPeer peer) => _ready && _contest.IsParticipant(peer);

    internal bool IsPositionInArena(Vec3 position)
        => _ready && _area?.IsPointIn(position) == true;

    internal bool IsPositionInActiveArena(Vec3 position)
        => _ready && _contest.Running && _area?.IsPointIn(position) == true;

    internal KeyValuePair<MissionPeer, int>[] GetVisibleScores()
    {
        if (!_ready)
        {
            return Array.Empty<KeyValuePair<MissionPeer, int>>();
        }

        return _contest.Running ? _contest.Scores.ToArray()
            : Mission.CurrentTime < _finalScoresUntil ? _finalScores : Array.Empty<KeyValuePair<MissionPeer, int>>();
    }

    internal void OnControlHit(Agent attacker, bool start)
    {
        if (!_ready || _area == null || !IsLiving(attacker) || !attacker.IsHuman
            || attacker.MissionPeer is not MissionPeer peer || !ReferenceEquals(peer.ControlledAgent, attacker)
            || peer.GetNetworkPeer() is not { IsConnectionActive: true, IsSynchronized: true }
            || !_area.IsPointIn(Ground(attacker)))
        {
            return;
        }

        double now = Mission.CurrentTime;
        if (start ? now < _nextStartHit : now < _nextResetHit)
        {
            return;
        }

        if (start)
        {
            _nextStartHit = now + 0.5d;
        }
        else
        {
            _nextResetHit = now + 0.5d;
        }

        try
        {
            if (_contest.IsTimeUp(now))
            {
                FinishContest();
            }

            if (_contest.Running)
            {
                Notify(peer, AdimiToolsMessageLanguage.Select("射箭比赛正在进行中，无法开始或复原靶子。",
                    "An archery contest is in progress; targets cannot be reset."));
                return;
            }

            if (!start)
            {
                ResetTargets();
                _contest.ResetPractice();
                Notify(peer, AdimiToolsMessageLanguage.Select("所有射箭陶罐已复原。", "All archery targets have been restored."));
                return;
            }

            StartContest(peer, now);
        }
        catch (Exception exception)
        {
            DisableAfterFailure(exception);
            Notify(peer, AdimiToolsMessageLanguage.Select("射箭场地同步失败，比赛未能继续。", "Archery synchronization failed; the contest cannot continue."));
        }
    }

    // Body flags are not included in the stock object's initial snapshot.
    internal void SynchronizeTargets(NetworkCommunicator network)
    {
        if (!_ready || network.IsServerPeer || !network.IsConnectionActive || !network.IsSynchronized)
        {
            return;
        }

        try
        {
            foreach (Target target in _targets)
            {
                bool broken = _contest.IsBroken(target);
                MatrixFrame frame = target.Entity.GetFrame();
                MatrixFrame brokenFrame = target.BrokenEntity.GetFrame();
                SendTo(network, new AddMissionObjectBodyFlags(target.Synched.Id, BodyFlags.Moveable, applyToChildren: true));
                if (broken)
                {
                    SendTo(network, new AddMissionObjectBodyFlags(target.Synched.Id, BodyFlags.Disabled, applyToChildren: true));
                }
                else
                {
                    SendTo(network, new RemoveMissionObjectBodyFlags(target.Synched.Id, BodyFlags.Disabled, applyToChildren: true));
                }

                SendTo(network, new SetMissionObjectFrame(target.Synched.Id, ref frame));
                SendTo(network, new SetMissionObjectVisibility(target.Synched.Id, !broken));
                SendTo(network, new AddMissionObjectBodyFlags(target.BrokenSynched.Id, BodyFlags.Disabled, applyToChildren: true));
                SendTo(network, new SetMissionObjectFrame(target.BrokenSynched.Id, ref brokenFrame));
                SendTo(network, new SetMissionObjectVisibility(target.BrokenSynched.Id, broken));
                if (!broken && target.Path != null)
                {
                    MatrixFrame destination = PositionAt(target, Mission.CurrentTime + PathStepSeconds);
                    SendTo(network, new SetMissionObjectFrameOverTime(target.Synched.Id, ref destination, PathStepSeconds));
                }
            }
        }
        catch (Exception exception)
        {
            AdimiToolsConsoleLog.Log($"Archery late-join synchronization failed: {exception.Message}");
        }
    }

    private static int GetGroupId(GameEntity entity)
    {
        string[] values = entity.Tags.Where(tag => tag.StartsWith(IdPrefix, StringComparison.Ordinal)).ToArray();
        if (values.Length != 1 || !int.TryParse(values[0][IdPrefix.Length..], out int id) || id <= 0
            || values[0] != IdPrefix + id.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            throw new InvalidOperationException($"{entity.Name} needs one canonical {IdPrefix}N tag.");
        }

        return id;
    }

    private static Dictionary<int, GameEntity> IndexEntities(IEnumerable<GameEntity> entities)
    {
        var result = new Dictionary<int, GameEntity>();
        foreach (GameEntity entity in entities.Distinct())
        {
            if (!result.TryAdd(GetGroupId(entity), entity))
            {
                throw new InvalidOperationException("Archery object IDs must be unique for each role.");
            }
        }

        return result;
    }

    private static float GetSpeed(GameEntity entity)
    {
        string[] tags = entity.Tags.Where(tag => tag.StartsWith(SpeedPrefix, StringComparison.Ordinal)).ToArray();
        if (tags.Length == 0)
        {
            return DefaultSpeed;
        }

        if (tags.Length != 1 || !int.TryParse(tags[0][SpeedPrefix.Length..], out int speed) || speed is < 1 or > 10)
        {
            throw new InvalidOperationException($"{entity.Name} has an invalid speed tag; use 1 to 10 metres per second.");
        }

        return speed;
    }

    private static int GetTargetSetting(GameEntity entity, string prefix, int maximum)
    {
        string[] tags = entity.Tags.Where(tag => tag.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        if (tags.Length == 0)
        {
            return 1;
        }

        if (tags.Length != 1 || !int.TryParse(tags[0][prefix.Length..], System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out int value)
            || value < 1 || value > maximum
            || tags[0] != prefix + value.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            throw new InvalidOperationException($"{entity.Name} needs at most one {prefix}N tag, with N from 1 to {maximum}.");
        }

        return value;
    }

    private static float FindInitialDistance(TaleWorlds.Engine.Path path, float length, Vec3 position)
    {
        int samples = Math.Clamp((int)Math.Ceiling(length * 2f), 32, 1024);
        float bestDistance = 0f;
        float bestSquared = float.MaxValue;
        for (int index = 0; index <= samples; index++)
        {
            float distance = length * index / samples;
            Vec3 point = path.GetFrameForDistance(distance).origin;
            if (!point.IsValid)
            {
                throw new InvalidOperationException("An archery path contains an invalid point.");
            }

            float squared = point.DistanceSquared(position);
            if (squared < bestSquared)
            {
                bestSquared = squared;
                bestDistance = distance;
            }
        }

        if (bestSquared > 1f)
        {
            throw new InvalidOperationException("Place each archery pot within one metre of its path.");
        }

        return bestDistance;
    }

    private static SynchedMissionObject GetNativeSynched(GameEntity entity)
    {
        SynchedMissionObject? synched = entity.GetFirstScriptOfType<SynchedMissionObject>();
        if (entity.Parent != null || synched == null || synched.GetType() != typeof(SynchedMissionObject)
            || entity.GetFirstScriptOfType<DestructableComponent>() != null
            || synched.Id.Id is < 0 or >= 8191 || synched.Id.CreatedAtRuntime || synched.IsDisabled)
        {
            throw new InvalidOperationException($"{entity.Name} must be a root scene object with a native SynchedMissionObject.");
        }

        return synched;
    }

    private static void BreakTarget(Target target)
    {
        MatrixFrame current = target.Entity.GetFrame();
        target.Synched.SetFrameSynched(ref current);
        BroadcastFrame(target.Synched.Id, ref current);
        target.Synched.AddBodyFlagsSynched(BodyFlags.Disabled, applyToChildren: true);
        target.Synched.SetVisibleSynched(false, forceChildrenVisible: true);
        target.BrokenSynched.SetFrameSynched(ref current);
        target.BrokenSynched.SetVisibleSynched(true, forceChildrenVisible: true);
        target.BrokenSynched.BurstParticlesSynched(doChildren: true);
    }

    private static MatrixFrame PositionAt(Target target, double now)
    {
        if (target.Path is not { } path)
        {
            return target.Start;
        }

        double distance = target.InitialDistance + (Math.Max(0d, now - target.StartedAt) * target.Speed);
        double phase = distance % (target.Length * 2d);
        float pathDistance = (float)(phase <= target.Length ? phase : (target.Length * 2d) - phase);
        MatrixFrame frame = target.Start;
        frame.origin = path.GetFrameForDistance(pathDistance).origin;
        return frame;
    }

    private static void MoveAlongPath(Target target, double now)
    {
        MatrixFrame next = PositionAt(target, now + PathStepSeconds);
        GameNetwork.BeginBroadcastModuleEvent();
        try
        {
            GameNetwork.WriteMessage(new SetMissionObjectFrameOverTime(target.Synched.Id, ref next, PathStepSeconds));
        }
        finally
        {
            // These updates repeat for the entire mission and must not grow
            // the mission replay record without bound.
            GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
        }

        target.NextStepAt = now + PathStepSeconds;
    }

    private static void BroadcastFrame(MissionObjectId id, ref MatrixFrame frame)
    {
        GameNetwork.BeginBroadcastModuleEvent();
        try
        {
            GameNetwork.WriteMessage(new SetMissionObjectFrame(id, ref frame));
        }
        finally
        {
            GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
        }
    }

    private static void SendTo(NetworkCommunicator receiver, TaleWorlds.MountAndBlade.Network.Messages.GameNetworkMessage message)
    {
        GameNetwork.BeginModuleEventAsServer(receiver);
        try
        {
            GameNetwork.WriteMessage(message);
        }
        finally
        {
            GameNetwork.EndModuleEventAsServer();
        }
    }

    private static Vec3 Ground(Agent agent)
        => agent.MountAgent is { } mount && mount.IsActive() && mount.Health > 0f ? mount.Position : agent.Position;

    private static void Broadcast(IEnumerable<MissionPeer> peers, string message)
    {
        foreach (MissionPeer peer in peers)
        {
            Notify(peer, message);
        }
    }

    private static void Notify(MissionPeer peer, string message)
    {
        NetworkCommunicator? network = peer.GetNetworkPeer();
        if (network?.IsConnectionActive == true)
        {
            try
            {
                AdimiToolsNotifier.ServerSendMessageToPlayer(network, message);
            }
            catch (Exception exception)
            {
                AdimiToolsConsoleLog.Log($"Archery notification failed: {exception.Message}");
            }
        }
    }

    private void Initialize()
    {
        GameEntity[] areaEntities = Mission.Scene.FindEntitiesWithTag(AreaTag).Distinct().ToArray();
        if (areaEntities.Length == 0)
        {
            return;
        }

        if (areaEntities.Length != 1 || areaEntities[0].GetFirstScriptOfType<VolumeBox>() is not VolumeBox area)
        {
            throw new InvalidOperationException("A scene needs exactly one archery area VolumeBox.");
        }

        _area = area;
        GameEntity[] lanes = Mission.Scene.FindEntitiesWithTag(LaneTag).Distinct().ToArray();
        if (lanes.Length is < 1 or > AdimiToolsArcheryContest<MissionPeer, Target>.MaximumPlayers)
        {
            throw new InvalidOperationException("One to five archery lane boxes are required.");
        }

        foreach (GameEntity lane in lanes)
        {
            if (lane.GetFirstScriptOfType<VolumeBox>() is not VolumeBox box || !area.IsPointIn(lane.GlobalPosition))
            {
                throw new InvalidOperationException("Each archery lane needs a VolumeBox inside the competition area.");
            }

            _lanes.Add(box);
        }

        var pots = IndexEntities(Mission.Scene.FindEntitiesWithTag(TargetTag));
        var broken = IndexEntities(Mission.Scene.FindEntitiesWithTag(BrokenTag));
        if (pots.Count == 0 || !pots.Keys.ToHashSet().SetEquals(broken.Keys))
        {
            throw new InvalidOperationException("Every archery target needs exactly one matching broken model.");
        }

        foreach (var pair in pots)
        {
            GameEntity intact = pair.Value;
            GameEntity debris = broken[pair.Key];
            if (!area.IsPointIn(intact.GlobalPosition) || !area.IsPointIn(debris.GlobalPosition) || intact == debris)
            {
                throw new InvalidOperationException("Archery objects must be inside the competition area.");
            }

            string[] pathTags = intact.Tags.Where(tag => tag.StartsWith(PathPrefix, StringComparison.Ordinal)).ToArray();
            bool isStatic = intact.HasTag(StaticTag);
            if (isStatic && (pathTags.Length != 0 || intact.Tags.Any(tag => tag.StartsWith(SpeedPrefix, StringComparison.Ordinal))))
            {
                throw new InvalidOperationException($"{intact.Name} is static and cannot have a path or speed tag.");
            }

            if (pathTags.Length > 1)
            {
                throw new InvalidOperationException("Each archery pot can name only one path.");
            }

            TaleWorlds.Engine.Path? path = null;
            float length = 0f;
            float initialDistance = 0f;
            float speed = 0f;
            MatrixFrame first = intact.GetFrame();
            if (!isStatic)
            {
                string pathName = pathTags.Length == 1 ? pathTags[0] : PathPrefix + pair.Key.ToString(System.Globalization.CultureInfo.InvariantCulture);
                path = Mission.Scene.GetPathWithName(pathName);
                if (path == null || path.NumberOfPoints < 2 || !float.IsFinite(path.TotalDistance) || path.TotalDistance < 0.1f)
                {
                    throw new InvalidOperationException($"Archery path {pathName} is missing or too short.");
                }

                length = path.TotalDistance;
                int checks = Math.Clamp((int)Math.Ceiling(length * 2f), 2, 1024);
                for (int step = 0; step <= checks; step++)
                {
                    Vec3 point = path.GetFrameForDistance(length * step / checks).origin;
                    if (!point.IsValid || !area.IsPointIn(point))
                    {
                        throw new InvalidOperationException($"Archery path {pathName} must stay inside the competition area.");
                    }
                }

                initialDistance = FindInitialDistance(path, length, intact.GlobalPosition);
                first.origin = path.GetFrameForDistance(initialDistance).origin;
                speed = GetSpeed(intact);
            }

            _targets.Add(new Target
            {
                Entity = intact,
                BrokenEntity = debris,
                Synched = GetNativeSynched(intact),
                BrokenSynched = GetNativeSynched(debris),
                Start = first,
                Path = path,
                Length = length,
                InitialDistance = initialDistance,
                Speed = speed,
                RequiredHits = GetTargetSetting(intact, HitsPrefix, 5),
                Points = GetTargetSetting(intact, ScorePrefix, 3),
            });
        }

        GameEntity[] starters = Mission.Scene.FindEntitiesWithTag(StartTag).Distinct().ToArray();
        GameEntity[] resetters = Mission.Scene.FindEntitiesWithTag(ResetTag).Distinct().ToArray();
        if (starters.Length != 1 || resetters.Length != 1 || starters[0] == resetters[0]
            || !area.IsPointIn(starters[0].GlobalPosition) || !area.IsPointIn(resetters[0].GlobalPosition))
        {
            throw new InvalidOperationException("A start and a separate reset control are required inside the archery area.");
        }

        var scoreDisplay = Mission.GetMissionBehavior<AdimiToolsArcheryScoreSync>();
        int maximumScore = _targets.Sum(target => target.Points);
        if (scoreDisplay == null || !scoreDisplay.HasCapacity(_lanes.Count, maximumScore))
        {
            throw new InvalidOperationException($"Archery score display slots are missing or cannot display the maximum score {maximumScore} (limit 999).");
        }

        foreach (Target target in _targets)
        {
            target.Synched.AddBodyFlagsSynched(BodyFlags.Moveable, applyToChildren: true);
            target.BrokenSynched.AddBodyFlagsSynched(BodyFlags.Disabled | BodyFlags.Moveable, applyToChildren: true);
        }

        ResetTargets();
        BindControl(starters[0], start: true);
        BindControl(resetters[0], start: false);
        _ready = true;
        AdimiToolsConsoleLog.Log($"Archery competition ready: {_lanes.Count} lanes, {_targets.Count} targets ({_targets.Count(target => target.Path != null)} moving).");
    }

    private void BindControl(GameEntity entity, bool start)
    {
        var control = entity.GetFirstScriptOfType<AdimiToolsArcheryControl>();
        if (control == null)
        {
            entity.CreateAndAddScriptComponent("AdimiToolsArcheryControl", callScriptCallbacks: true);
            control = entity.GetFirstScriptOfType<AdimiToolsArcheryControl>();
        }

        if (control == null)
        {
            throw new InvalidOperationException("Could not attach an archery control.");
        }

        control.Bind(this, start);
    }

    private void StartContest(MissionPeer initiator, double now)
    {
        var roster = new List<MissionPeer>();
        var occupied = new HashSet<int>();
        foreach (NetworkCommunicator network in GameNetwork.NetworkPeers)
        {
            MissionPeer? peer = network.GetComponent<MissionPeer>();
            Agent? agent = peer?.ControlledAgent;
            if (peer == null || !network.IsConnectionActive || !network.IsSynchronized || !IsLiving(agent)
                || !agent!.IsHuman || !ReferenceEquals(agent.MissionPeer, peer) || _area?.IsPointIn(Ground(agent)) != true)
            {
                continue;
            }

            int[] matching = _lanes.Select((lane, index) => (lane, index))
                .Where(pair => pair.lane.IsPointIn(Ground(agent))).Select(pair => pair.index).ToArray();
            if (matching.Length == 0)
            {
                continue;
            }

            if (matching.Length != 1 || !occupied.Add(matching[0]) || IsBusyElsewhere(peer))
            {
                Notify(initiator, AdimiToolsMessageLanguage.Select("每个准备区只能站一名空闲玩家，请检查位置与其他对局。",
                    "Each lane needs at most one available player; check overlaps and other matches."));
                return;
            }

            roster.Add(peer);
        }

        if (roster.Count == 0)
        {
            Notify(initiator, AdimiToolsMessageLanguage.Select("请至少一名玩家站进射箭准备区。", "At least one player must enter a lane."));
            return;
        }

        if (!ClearBystanders(roster))
        {
            Notify(initiator, AdimiToolsMessageLanguage.Select("场内有其他对局或缺少场外出生点，无法清场。", "The area is occupied or an outside spawn point is unavailable."));
            return;
        }

        ResetTargets();
        if (!_contest.TryStart(roster, now))
        {
            throw new InvalidOperationException("Invalid archery roster.");
        }

        _nextClearAt = now + 1d;
        _finalScores = Array.Empty<KeyValuePair<MissionPeer, int>>();
        _finalScoresUntil = 0d;
        foreach (MissionPeer peer in roster)
        {
            Mission.GetMissionBehavior<AdimiToolsMissionMultiplayerDuel>()?.CancelIncomingDuelRequestsForAiChallenge(peer);
        }

        BroadcastRoster(AdimiToolsMessageLanguage.Select($"射箭比赛开始：{roster.Count} 人，限时 2 分钟；击碎陶罐获得其对应分数。",
            $"Archery contest started: {roster.Count} players, 2 minutes; each broken target awards its configured points."));
    }

    private bool ClearBystanders(IReadOnlyCollection<MissionPeer> roster)
    {
        var moves = new List<(Agent agent, MatrixFrame frame)>();
        foreach (Agent agent in Mission.AllAgents.ToArray())
        {
            if (!IsLiving(agent) || _area?.IsPointIn(Ground(agent)) != true)
            {
                continue;
            }

            if (!agent.IsHuman)
            {
                continue;
            }

            if (agent.MissionPeer is not MissionPeer peer)
            {
                return false;
            }

            if (roster.Contains(peer))
            {
                continue;
            }

            if (IsBusyElsewhere(peer))
            {
                return false;
            }

            bool mounted = IsLiving(agent.MountAgent);
            GameEntity? spawn = Mission.Scene.FindEntitiesWithTag("spawnpoint")
                .Where(entity => _area?.IsPointIn(entity.GlobalPosition) != true
                    && Mission.GetMissionBehavior<AdimiToolsTeamBattleBehavior>()?.IsPositionInArena(entity.GlobalPosition) != true
                    && Mission.GetMissionBehavior<AdimiToolsAiArenaBehavior>()?.IsPositionInArena(entity.GlobalPosition) != true
                    && !(mounted && entity.HasTag("exclude_mounted")) && !(!mounted && entity.HasTag("exclude_footmen")))
                .OrderBy(entity => entity.GlobalPosition.DistanceSquared(agent.Position)).FirstOrDefault();
            if (spawn == null)
            {
                return false;
            }

            moves.Add((agent, spawn.GetGlobalFrame()));
        }

        foreach (var move in moves)
        {
            if (move.agent.IsUsingGameObject)
            {
                move.agent.StopUsingGameObject(isSuccessful: false, Agent.StopUsingGameObjectFlags.None);
            }

            if (IsLiving(move.agent.MountAgent))
            {
                move.agent.MountAgent!.TeleportToPosition(move.frame.origin);
            }

            move.agent.TeleportToPosition(move.frame.origin);
            WorldPosition position = new(Mission.Scene, move.frame.origin);
            Vec2 direction = move.frame.rotation.f.AsVec2.Normalized();
            if (direction.LengthSquared < 0.1f)
            {
                direction = new Vec2(0f, 1f);
            }

            GameNetwork.BeginBroadcastModuleEvent();
            try
            {
                GameNetwork.WriteMessage(new AgentTeleportToFrame(move.agent.Index, position.GetGroundVec3(), direction));
            }
            finally
            {
                GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.AddToMissionRecord);
            }

            Notify(move.agent.MissionPeer!, AdimiToolsMessageLanguage.Select("射箭比赛即将开始，你已被移到场外。", "The archery contest is starting; you were moved outside."));
        }

        return true;
    }

    private void FinishContest()
    {
        var results = _contest.Finish();
        if (results.Length == 0)
        {
            return;
        }

        ResetTargets();
        _finalScores = results;
        _finalScoresUntil = Mission.CurrentTime + 10d;
        Broadcast(results.Select(pair => pair.Key), AdimiToolsMessageLanguage.Select(
            "射箭比赛结束，陶罐已复原；头顶分数保留 10 秒。",
            "The archery contest ended; targets are restored and scores remain visible for 10 seconds."));
    }

    private void CancelContest()
    {
        var participants = _contest.Finish().Select(pair => pair.Key).ToArray();
        ResetTargets();
        _finalScores = Array.Empty<KeyValuePair<MissionPeer, int>>();
        _finalScoresUntil = 0d;
        Broadcast(participants, AdimiToolsMessageLanguage.Select("射箭比赛因场地被其他对局占用或无法清场而取消，陶罐已复原。",
            "The archery contest was canceled because the area could not be cleared; targets were restored."));
    }

    private void ResetTargets(bool resumeMotion = true)
    {
        foreach (Target target in _targets)
        {
            MatrixFrame initial = target.Start;
            target.Synched.SetFrameSynched(ref initial);
            BroadcastFrame(target.Synched.Id, ref initial);
            target.BrokenSynched.SetVisibleSynched(false, forceChildrenVisible: true);
            target.Synched.RemoveBodyFlagsSynched(BodyFlags.Disabled, applyToChildren: true);
            target.Synched.SetVisibleSynched(true, forceChildrenVisible: true);
            target.StartedAt = Mission.CurrentTime;
            if (resumeMotion && target.Path != null)
            {
                MoveAlongPath(target, Mission.CurrentTime);
            }
        }
    }

    private bool IsBusyElsewhere(MissionPeer peer)
        => Mission.GetMissionBehavior<AdimiToolsMissionMultiplayerDuel>()?.IsPeerBusyForAiChallenge(peer) == true
            || Mission.GetMissionBehavior<AdimiToolsTeamBattleBehavior>()?.IsPeerReserved(peer) == true
            || Mission.GetMissionBehavior<AdimiToolsAiArenaBehavior>()?.IsPeerReserved(peer) == true
            || Mission.GetMissionBehavior<AdimiToolsAiArenaBehavior>()?.HasPendingAiRespawn(peer) == true;

    private bool IsLiving(Agent? agent) => agent != null && Mission.AllAgents.Contains(agent)
        && agent.State != AgentState.Deleted && agent.IsActive() && agent.Health > 0f && !agent.IsFadingOut();

    private void BroadcastRoster(string message) => Broadcast(_contest.Scores.Keys, message);

    private void DisableAfterFailure(Exception exception)
    {
        var participants = _contest.Finish().Select(pair => pair.Key).ToArray();
        _ready = false;
        AdimiToolsConsoleLog.Log($"Archery competition disabled after an error: {exception.Message}");
        try
        {
            ResetTargets(resumeMotion: false);
        }
        catch (Exception resetException)
        {
            AdimiToolsConsoleLog.Log($"Archery targets could not be restored: {resetException.Message}");
        }

        Broadcast(participants, AdimiToolsMessageLanguage.Select("射箭比赛因场地同步错误取消。", "The archery contest was canceled due to a synchronization error."));
    }
}
