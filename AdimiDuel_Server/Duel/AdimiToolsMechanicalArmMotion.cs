using NetworkMessages.FromServer;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace AdimiDuel_Server.Duel;

// The arm is an optional native synchronized root. Its editor-authored frame
// is the idle pose; the user's second editor pose is its raised world rotation.
internal sealed class AdimiToolsMechanicalArmMotion
{
    private const double TravelSeconds = 3d;
    private const double StepSeconds = 0.05d;
    private readonly GameEntity _root;
    private readonly SynchedMissionObject _synched;
    private readonly GameEntity? _follower;
    private readonly SynchedMissionObject? _followerSynched;
    private readonly MatrixFrame _idle;
    private readonly MatrixFrame _raised;
    private readonly MatrixFrame _followerIdle;
    private bool _physicsPrepared;
    private bool _moving;
    private double _startedAt;
    private double _nextStepAt;
    private float _progress;
    private float _from;
    private float _to;

    public AdimiToolsMechanicalArmMotion(GameEntity root, SynchedMissionObject synched,
        GameEntity? follower = null, SynchedMissionObject? followerSynched = null)
    {
        _root = root;
        _synched = synched;
        if ((follower == null) != (followerSynched == null) || ReferenceEquals(root, follower))
        {
            throw new ArgumentException("The optional windmill carrier needs its own synchronized scene root.");
        }

        _follower = follower;
        _followerSynched = followerSynched;
        _followerIdle = follower?.GetFrame() ?? MatrixFrame.Identity;
        _idle = root.GetFrame();
        const double degreesToRadians = Math.PI / 180d;
        Vec3 targetEuler = new((float)(-10.20d * degreesToRadians), 0f, 0f);
        _raised = AdimiToolsAiArenaLadderRotation.CreateTargetFrame(in _idle, in targetEuler);
    }

    public void SetRaised(bool raised, double now)
    {
        if (!double.IsFinite(now))
        {
            throw new ArgumentOutOfRangeException(nameof(now));
        }

        if (_moving)
        {
            Advance(now, force: true);
        }

        float target = raised ? 1f : 0f;
        if (_progress == target)
        {
            _moving = false;
            return;
        }

        PreparePhysics();
        _from = _progress;
        _to = target;
        _startedAt = now;
        _nextStepAt = now;
        _moving = true;
    }

    public void Tick(double now) => Advance(now, force: false);

    public void SetRaisedImmediately()
    {
        PreparePhysics();
        MatrixFrame raised = _raised;
        Apply(ref raised, forceBroadcast: true);
        _progress = 1f;
        _moving = false;
    }

    public void RestoreImmediately()
    {
        if (_progress == 0f && !_moving)
        {
            return;
        }

        MatrixFrame idle = _idle;
        Apply(ref idle, forceBroadcast: true);
        _progress = 0f;
        _moving = false;
    }

    public void Synchronize(NetworkCommunicator network)
    {
        if (!_physicsPrepared)
        {
            return;
        }

        SynchronizeObject(network, _root, _synched);
        if (_follower != null && _followerSynched != null)
        {
            SynchronizeObject(network, _follower, _followerSynched);
        }
    }

    private static void SynchronizeObject(NetworkCommunicator network, GameEntity entity, SynchedMissionObject synched)
    {
        MatrixFrame current = entity.GetFrame();
        GameNetwork.BeginModuleEventAsServer(network);
        try
        {
            GameNetwork.WriteMessage(new AddMissionObjectBodyFlags(synched.Id, BodyFlags.Moveable, applyToChildren: true));
        }
        finally
        {
            GameNetwork.EndModuleEventAsServer();
        }

        GameNetwork.BeginModuleEventAsServer(network);
        try
        {
            GameNetwork.WriteMessage(new SetMissionObjectFrame(synched.Id, ref current));
        }
        finally
        {
            GameNetwork.EndModuleEventAsServer();
        }
    }

    public void PreparePhysics()
    {
        if (_physicsPrepared)
        {
            return;
        }

        PrepareObjectPhysics(_root, _synched);
        if (_follower != null && _followerSynched != null)
        {
            PrepareObjectPhysics(_follower, _followerSynched);
        }

        _physicsPrepared = true;
    }

    private static void PrepareObjectPhysics(GameEntity entity, SynchedMissionObject synched)
    {
        // The native helper may skip descendants when the root is already
        // movable. Set them recursively and send the same stock flag to clients.
        entity.AddBodyFlags(BodyFlags.Moveable, applyToChildren: true);
        GameNetwork.BeginBroadcastModuleEvent();
        try
        {
            GameNetwork.WriteMessage(new AddMissionObjectBodyFlags(synched.Id, BodyFlags.Moveable, applyToChildren: true));
        }
        finally
        {
            GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.AddToMissionRecord);
        }

    }

    private void Advance(double now, bool force)
    {
        if (!_moving)
        {
            return;
        }

        if (!double.IsFinite(now))
        {
            throw new ArgumentOutOfRangeException(nameof(now));
        }

        if (!force && now < _nextStepAt && now < _startedAt + TravelSeconds)
        {
            return;
        }

        float t = (float)Math.Clamp((now - _startedAt) / TravelSeconds, 0d, 1d);
        float progress = _from + ((_to - _from) * t);
        MatrixFrame frame = AdimiToolsAiArenaLadderRotation.Interpolate(in _idle, in _raised, progress);
        bool finished = t >= 1f;
        Apply(ref frame, forceBroadcast: finished);
        _progress = progress;
        _nextStepAt = now + StepSeconds;
        if (finished)
        {
            _moving = false;
        }
    }

    private void Apply(ref MatrixFrame frame, bool forceBroadcast)
    {
        ApplyObject(_root, _synched, ref frame, forceBroadcast);
        if (_follower != null && _followerSynched != null)
        {
            MatrixFrame follower = frame.Equals(_idle) ? _followerIdle
                : AdimiToolsAiArenaLadderRotation.FollowRigid(in _idle, in frame, in _followerIdle);
            ApplyObject(_follower, _followerSynched, ref follower, forceBroadcast);
        }
    }

    private static void ApplyObject(GameEntity entity, SynchedMissionObject synched, ref MatrixFrame frame, bool forceBroadcast)
    {
        bool unchanged = entity.GetFrame().Equals(frame);
        synched.SetFrameSynched(ref frame);
        if (forceBroadcast && unchanged)
        {
            GameNetwork.BeginBroadcastModuleEvent();
            try
            {
                GameNetwork.WriteMessage(new SetMissionObjectFrame(synched.Id, ref frame));
            }
            finally
            {
                GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.AddToMissionRecord);
            }
        }
    }
}
