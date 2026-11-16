using NetworkMessages.FromServer;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace AdimiDuel_Server.Duel;

// The stock windmill script rotates independently on each peer. The server
// instead owns this rotor's local frame so the moving collision and the
// clients' visible blades follow a common phase.
internal sealed class AdimiToolsMechanicalRotor
{
    // Native WindMill multiplies its rotationSpeed field by 0.001 radians/s.
    private const double NativeSpeedFactor = 0.001d;
    private const double UpdateInterval = 0.05d;
    private const float ClientLookAheadSeconds = 0.15f;
    private readonly GameEntity _entity;
    private readonly SynchedMissionObject _synched;
    private readonly MatrixFrame _initial;
    private double _referenceTime;
    private double _referenceAngle;
    private double _nextUpdateAt;
    private bool _prepared;

    public AdimiToolsMechanicalRotor(GameEntity entity, SynchedMissionObject synched, double now)
    {
        if (!double.IsFinite(now))
        {
            throw new ArgumentOutOfRangeException(nameof(now));
        }

        _entity = entity;
        _synched = synched;
        _initial = entity.GetFrame();
        _referenceTime = now;
        _nextUpdateAt = now;
    }

    public int RotationSpeed { get; private set; } = 500;

    public void SetRotationSpeed(int speed, double now)
    {
        if (speed is not (500 or 1000))
        {
            throw new ArgumentOutOfRangeException(nameof(speed));
        }

        if (!double.IsFinite(now))
        {
            throw new ArgumentOutOfRangeException(nameof(now));
        }

        // Capture the old phase at the switch instant before changing rate.
        _referenceAngle = AngleAt(now);
        _referenceTime = now;
        RotationSpeed = speed;
        _nextUpdateAt = now;
    }

    public void PreparePhysics()
    {
        if (_prepared)
        {
            return;
        }

        _entity.AddBodyFlags(BodyFlags.Moveable, applyToChildren: true);
        GameNetwork.BeginBroadcastModuleEvent();
        try
        {
            GameNetwork.WriteMessage(new AddMissionObjectBodyFlags(_synched.Id, BodyFlags.Moveable, applyToChildren: true));
        }
        finally
        {
            GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.AddToMissionRecord);
        }

        _prepared = true;
    }

    public void Tick(double now)
    {
        if (!double.IsFinite(now))
        {
            throw new ArgumentOutOfRangeException(nameof(now));
        }

        // Update the server's physical body every mission tick, rather than
        // letting the rendered blades spin independently of the collider.
        MatrixFrame current = FrameAt(now);
        _entity.SetLocalFrame(ref current, isTeleportation: false);
        if (now < _nextUpdateAt)
        {
            return;
        }

        MatrixFrame destination = FrameAt(now + ClientLookAheadSeconds);
        GameNetwork.BeginBroadcastModuleEvent();
        try
        {
            GameNetwork.WriteMessage(new SetMissionObjectFrameOverTime(_synched.Id, ref destination, ClientLookAheadSeconds));
        }
        finally
        {
            // A repeating update must not grow the mission replay forever.
            GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
        }

        _nextUpdateAt = now + UpdateInterval;
    }

    public void Synchronize(NetworkCommunicator network, double now)
    {
        if (!_prepared)
        {
            return;
        }

        MatrixFrame current = FrameAt(now);
        MatrixFrame destination = FrameAt(now + ClientLookAheadSeconds);
        GameNetwork.BeginModuleEventAsServer(network);
        try
        {
            GameNetwork.WriteMessage(new AddMissionObjectBodyFlags(_synched.Id, BodyFlags.Moveable, applyToChildren: true));
        }
        finally
        {
            GameNetwork.EndModuleEventAsServer();
        }

        GameNetwork.BeginModuleEventAsServer(network);
        try
        {
            GameNetwork.WriteMessage(new SetMissionObjectFrame(_synched.Id, ref current));
        }
        finally
        {
            GameNetwork.EndModuleEventAsServer();
        }

        GameNetwork.BeginModuleEventAsServer(network);
        try
        {
            GameNetwork.WriteMessage(new SetMissionObjectFrameOverTime(_synched.Id, ref destination, ClientLookAheadSeconds));
        }
        finally
        {
            GameNetwork.EndModuleEventAsServer();
        }
    }

    private MatrixFrame FrameAt(double now)
    {
        float angle = (float)AngleAt(now);
        MatrixFrame result = _initial;
        result.rotation.RotateAboutForward(angle);
        return result;
    }

    private double AngleAt(double now)
        => (_referenceAngle + (Math.Max(0d, now - _referenceTime) * RotationSpeed * NativeSpeedFactor)) % (2d * Math.PI);
}
