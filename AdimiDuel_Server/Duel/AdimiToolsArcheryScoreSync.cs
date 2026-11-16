using AdimiToolsShared;
using NetworkMessages.FromServer;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace AdimiDuel_Server.Duel;

// Each scene slot is a stock synchronized object containing one fixed digit.
// Individual viewers get their own frame and visibility, as with team orbs.
internal sealed class AdimiToolsArcheryScoreSync : MissionLogic
{
    internal const string DigitTag = "adimi_archery_digit";
    internal const string SlotPrefix = "adimi_archery_slot_";
    internal const string PlacePrefix = "adimi_archery_place_";
    internal const string ValuePrefix = "adimi_archery_value_";
    private const int MaximumDigits = 3;
    private const double UpdateSeconds = 0.25d;
    private const float MoveSeconds = 0.18f;
    private const float DigitSpacing = 0.23f;
    private const float HeightAboveEyes = 0.55f;
    private const float MinMovementSquared = 0.04f * 0.04f;
    private const float MinFacingSquared = 0.10f * 0.10f;

    private readonly record struct SlotKey(int Player, int Place, int Value);
    private readonly record struct Digit(Agent Agent, Vec3 Position, Vec3 Facing);

    private sealed class View
    {
        public View(Agent agent) => Agent = agent;
        public Agent Agent { get; }
        public Vec3 Position { get; set; }
        public Vec3 Facing { get; set; }
        public bool Positioned { get; set; }
    }

    private readonly Dictionary<SlotKey, SynchedMissionObject> _slots = new();
    private readonly Dictionary<MissionPeer, Dictionary<SynchedMissionObject, View>> _views = new();
    private AdimiToolsArcheryBehavior? _archery;
    private bool _loaded;
    private bool _valid;
    private double _nextUpdate;

    public override void AfterStart()
    {
        _archery = Mission.GetMissionBehavior<AdimiToolsArcheryBehavior>();
        LoadSlots();
    }

    public override void OnMissionTick(float dt)
    {
        if (!_valid || _slots.Count == 0 || Mission.CurrentTime < _nextUpdate)
        {
            return;
        }

        _nextUpdate = Mission.CurrentTime + UpdateSeconds;
        KeyValuePair<MissionPeer, int>[] scores = _archery?.GetVisibleScores() ?? Array.Empty<KeyValuePair<MissionPeer, int>>();
        MissionPeer[] observers = GameNetwork.NetworkPeers
            .Where(network => !network.IsServerPeer && network.IsConnectionActive && network.IsSynchronized)
            .Select(network => network.GetComponent<MissionPeer>()).OfType<MissionPeer>().ToArray();

        foreach (MissionPeer observer in _views.Keys.Except(observers).ToArray())
        {
            _views.Remove(observer);
        }

        foreach (MissionPeer observer in observers)
        {
            try
            {
                UpdateObserver(observer, scores);
            }
            catch (Exception exception)
            {
                AdimiToolsConsoleLog.Log($"Archery score display failed: {exception.Message}");
            }
        }
    }

    public override void OnClearScene()
    {
        ClearViews();
        base.OnClearScene();
    }

    public override void OnRemoveBehavior()
    {
        if (Mission.IsFinalized)
        {
            _views.Clear();
        }
        else
        {
            ClearViews();
        }

        base.OnRemoveBehavior();
    }

    internal bool HasCapacity(int players, int maximumScore)
    {
        LoadSlots();
        if (!_valid || players is < 1 or > 5 || maximumScore is < 1 or > 999)
        {
            return false;
        }

        int places = maximumScore.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
        for (int player = 0; player < players; player++)
        {
            for (int place = 0; place < places; place++)
            {
                for (int value = 0; value < 10; value++)
                {
                    if (!_slots.ContainsKey(new SlotKey(player, place, value)))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    internal void ResetObserver(MissionPeer peer)
    {
        _views.Remove(peer);
        _nextUpdate = 0d;
    }

    private static bool TryReadTag(GameEntity entity, string prefix, out int result)
    {
        string[] tags = entity.Tags.Where(tag => tag.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        result = -1;
        return tags.Length == 1 && int.TryParse(tags[0][prefix.Length..], out result)
            && tags[0] == prefix + result.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static void Send(NetworkCommunicator receiver, GameNetworkMessage message)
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

    private static Vec3 GetFacing(Agent? anchor, Agent target, Vec3 head)
    {
        float dx;
        float dy;
        if (ReferenceEquals(anchor, target))
        {
            dx = -target.LookDirection.x;
            dy = -target.LookDirection.y;
        }
        else if (anchor != null)
        {
            dx = anchor.Position.x - head.x;
            dy = anchor.Position.y - head.y;
        }
        else
        {
            return new Vec3(0f, 1f, 0f);
        }

        float squared = (dx * dx) + (dy * dy);
        if (!float.IsFinite(squared) || squared < 0.0001f)
        {
            return new Vec3(0f, 1f, 0f);
        }

        float inverse = 1f / System.MathF.Sqrt(squared);
        return new Vec3(dx * inverse, dy * inverse, 0f);
    }

    private void LoadSlots()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        _valid = true;
        var objectIds = new HashSet<MissionObjectId>();
        foreach (GameEntity entity in Mission.Scene.FindEntitiesWithTag(DigitTag).Distinct())
        {
            SynchedMissionObject? script = entity.GetFirstScriptOfType<SynchedMissionObject>();
            if (entity.Parent != null || entity.GetVisibilityExcludeParents() || script == null
                || script.GetType() != typeof(SynchedMissionObject) || script.IsDisabled || script.Id.CreatedAtRuntime
                || script.Id.Id is < 0 or >= 8191 || !objectIds.Add(script.Id)
                || !TryReadTag(entity, SlotPrefix, out int player) || player is < 0 or >= 5
                || !TryReadTag(entity, PlacePrefix, out int place) || place is < 0 or >= MaximumDigits
                || !TryReadTag(entity, ValuePrefix, out int value) || value is < 0 or > 9
                || !_slots.TryAdd(new SlotKey(player, place, value), script))
            {
                _valid = false;
                AdimiToolsConsoleLog.Log($"Invalid archery score slot: {entity.Name}.");
                return;
            }
        }
    }

    private bool IsLiving(Agent? agent) => agent != null && Mission.AllAgents.Contains(agent)
        && agent.IsActive() && agent.Health > 0f;

    private void UpdateObserver(MissionPeer observer, IReadOnlyList<KeyValuePair<MissionPeer, int>> scores)
    {
        var desired = new Dictionary<SynchedMissionObject, Digit>();
        Agent? anchor = IsLiving(observer.ControlledAgent) ? observer.ControlledAgent
            : IsLiving(observer.FollowedAgent) ? observer.FollowedAgent : null;
        for (int player = 0; player < scores.Count && player < 5; player++)
        {
            Agent? target = scores[player].Key.ControlledAgent;
            if (!IsLiving(target))
            {
                continue;
            }

            string value = Math.Max(0, scores[player].Value).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (value.Length > MaximumDigits)
            {
                continue;
            }

            Vec3 head = target!.GetEyeGlobalPosition() + new Vec3(0f, 0f, HeightAboveEyes);
            if (!head.IsValid)
            {
                continue;
            }

            Vec3 facing = GetFacing(anchor, target, head);
            Vec3 right = new(-facing.y, facing.x, 0f);
            for (int place = 0; place < value.Length; place++)
            {
                int number = value[value.Length - 1 - place] - '0';
                if (_slots.TryGetValue(new SlotKey(player, place, number), out SynchedMissionObject? slot))
                {
                    float offset = (((value.Length - 1) / 2f) - place) * DigitSpacing;
                    desired.Add(slot, new Digit(target, head + (right * offset), facing));
                }
            }
        }

        if (!_views.TryGetValue(observer, out var views))
        {
            if (desired.Count == 0)
            {
                return;
            }

            views = new Dictionary<SynchedMissionObject, View>();
            _views.Add(observer, views);
        }

        NetworkCommunicator network = observer.GetNetworkPeer();
        foreach (var (slot, view) in views.ToArray())
        {
            if (!desired.TryGetValue(slot, out Digit digit) || !ReferenceEquals(view.Agent, digit.Agent))
            {
                Send(network, new SetMissionObjectVisibility(slot.Id, false));
                views.Remove(slot);
            }
        }

        foreach (var (slot, digit) in desired)
        {
            if (!views.TryGetValue(slot, out View? view))
            {
                view = new View(digit.Agent);
                views.Add(slot, view);
            }

            if (!view.Positioned || view.Position.DistanceSquared(digit.Position) >= MinMovementSquared
                || view.Facing.DistanceSquared(digit.Facing) >= MinFacingSquared)
            {
                MatrixFrame frame = MatrixFrame.Identity;
                frame.origin = digit.Position;
                frame.rotation.s = new Vec3(-digit.Facing.y, digit.Facing.x, 0f);
                frame.rotation.f = new Vec3(0f, 0f, 1f);
                frame.rotation.u = digit.Facing;
                if (!view.Positioned)
                {
                    Send(network, new SetMissionObjectFrame(slot.Id, ref frame));
                    Send(network, new SetMissionObjectVisibility(slot.Id, true));
                }
                else
                {
                    Send(network, new SetMissionObjectFrameOverTime(slot.Id, ref frame, MoveSeconds));
                }

                view.Positioned = true;
                view.Position = digit.Position;
                view.Facing = digit.Facing;
            }
        }
    }

    private void ClearViews()
    {
        foreach (var (peer, views) in _views)
        {
            NetworkCommunicator? network = peer.GetNetworkPeer();
            if (network?.IsConnectionActive != true)
            {
                continue;
            }

            foreach (SynchedMissionObject slot in views.Keys)
            {
                try
                {
                    Send(network, new SetMissionObjectVisibility(slot.Id, false));
                }
                catch (Exception exception)
                {
                    AdimiToolsConsoleLog.Log($"Archery score cleanup failed: {exception.Message}");
                }
            }
        }

        _views.Clear();
    }
}
