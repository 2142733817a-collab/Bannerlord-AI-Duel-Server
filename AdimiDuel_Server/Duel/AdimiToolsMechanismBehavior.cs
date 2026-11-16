using AdimiToolsShared;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace AdimiDuel_Server.Duel;

// A standalone toggle: it requires no archery area, roster, targets or scores.
internal sealed class AdimiToolsMechanismBehavior : MissionLogic
{
    private const string ArmTag = "adimi_mechanism_arm";
    private const string WindmillTag = "adimi_mechanism_windmill";
    private const string RotorTag = "adimi_mechanism_rotor";
    private const string TriggerTag = "adimi_mechanism_trigger";
    private const string SpeedTriggerTag = "adimi_mechanism_speed";
    private const double HitCooldownSeconds = 0.5d;
    private GameEntity? _trigger;
    private GameEntity? _speedTrigger;
    private AdimiToolsMechanicalArmMotion? _motion;
    private AdimiToolsMechanicalRotor? _rotor;
    private bool _ready;
    private bool _raised;
    private double _nextHit;
    private double _nextSpeedHit;

    public override void AfterStart()
    {
        if (!GameNetwork.IsServer)
        {
            return;
        }

        try
        {
            GameEntity[] arms = Mission.Scene.FindEntitiesWithTag(ArmTag).Distinct().ToArray();
            GameEntity[] windmills = Mission.Scene.FindEntitiesWithTag(WindmillTag).Distinct().ToArray();
            GameEntity[] rotors = Mission.Scene.FindEntitiesWithTag(RotorTag).Distinct().ToArray();
            GameEntity[] triggers = Mission.Scene.FindEntitiesWithTag(TriggerTag).Distinct().ToArray();
            GameEntity[] speedTriggers = Mission.Scene.FindEntitiesWithTag(SpeedTriggerTag).Distinct().ToArray();
            if (arms.Length == 0 && windmills.Length == 0 && rotors.Length == 0 && triggers.Length == 0 && speedTriggers.Length == 0)
            {
                return;
            }

            if (arms.Length != 1 || windmills.Length != 1 || triggers.Length != 1 || rotors.Length > 1 || speedTriggers.Length > 1
                || arms[0] == windmills[0] || arms[0] == triggers[0] || windmills[0] == triggers[0])
            {
                throw new InvalidOperationException("The mechanism needs one separate arm, windmill carrier and trigger.");
            }

            SynchedMissionObject armSync = GetNativeSynched(arms[0]);
            SynchedMissionObject windmillSync = GetNativeSynched(windmills[0]);
            if (speedTriggers.Length == 1
                && (IsSameOrAncestor(speedTriggers[0], triggers[0]) || IsSameOrAncestor(triggers[0], speedTriggers[0])
                    || IsSameOrAncestor(arms[0], speedTriggers[0]) || IsSameOrAncestor(windmills[0], speedTriggers[0])))
            {
                throw new InvalidOperationException("The speed control must be a separate scene object.");
            }

            AttachHitObserver(triggers[0]);
            if (speedTriggers.Length == 1)
            {
                AttachHitObserver(speedTriggers[0]);
                _speedTrigger = speedTriggers[0];
            }

            _trigger = triggers[0];
            _motion = new AdimiToolsMechanicalArmMotion(arms[0], armSync, windmills[0], windmillSync);
            if (rotors.Length == 1)
            {
                if (rotors[0].Parent != windmills[0] || rotors[0].GetFirstScriptOfType<WindMill>() != null)
                {
                    throw new InvalidOperationException("The synchronized rotor must be a direct windmill child without the native WindMill script.");
                }

                _rotor = new AdimiToolsMechanicalRotor(rotors[0], GetNativeSynched(rotors[0], requireRoot: false), Mission.CurrentTime);
            }
            else
            {
                AdimiToolsConsoleLog.Log("Mechanical windmill uses the legacy unsynchronized rotor; update the scene to enable synchronized blade collision.");
                if (_speedTrigger != null)
                {
                    AdimiToolsConsoleLog.Log("Windmill speed control requires the synchronized rotor scene update.");
                }
            }

            // Start stowed high so the first lift-control hit lowers it.
            _motion.PreparePhysics();
            _rotor?.PreparePhysics();
            _motion.SetRaisedImmediately();
            _raised = true;
            _ready = true;
            AdimiToolsConsoleLog.Log("Mechanical arm toggle ready; melee and missile hits are enabled.");
        }
        catch (Exception exception)
        {
            AdimiToolsConsoleLog.Log($"Mechanical arm toggle disabled: {exception.Message}");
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
            _motion?.Tick(Mission.CurrentTime);
            _rotor?.Tick(Mission.CurrentTime);
        }
        catch (Exception exception)
        {
            DisableAfterFailure(exception);
        }
    }

    public override void OnRegisterBlow(Agent attacker, Agent victim, WeakGameEntity realHitEntity, Blow blow,
        ref AttackCollisionData collisionData, in MissionWeapon attackerWeapon)
    {
        if (!_ready || _trigger == null || _motion == null || !realHitEntity.IsValid
            || attacker == null || !Mission.AllAgents.Contains(attacker) || !attacker.IsActive()
            || attacker.Health <= 0f || attacker.IsFadingOut() || !attacker.IsHuman
            || attacker.MissionPeer is not MissionPeer peer || !ReferenceEquals(peer.ControlledAgent, attacker)
            || peer.GetNetworkPeer() is not { IsConnectionActive: true, IsSynchronized: true })
        {
            return;
        }

        bool melee = !attackerWeapon.IsEmpty && attackerWeapon.CurrentUsageItem is { IsMeleeWeapon: true, IsRangedWeapon: false }
            && attacker.Position.DistanceSquared(collisionData.CollisionGlobalPosition) <= 36f;
        if (!collisionData.IsMissile && !melee)
        {
            return;
        }

        GameEntity? hit = GameEntity.CreateFromWeakEntity(realHitEntity);
        while (hit != null && hit != _trigger && hit != _speedTrigger)
        {
            hit = hit.Parent;
        }

        bool speedControl = hit != null && hit == _speedTrigger;
        if (hit == null || (!speedControl && hit != _trigger)
            || Mission.CurrentTime < (speedControl ? _nextSpeedHit : _nextHit))
        {
            return;
        }

        try
        {
            double now = Mission.CurrentTime;
            if (speedControl)
            {
                _nextSpeedHit = now + HitCooldownSeconds;
                if (_rotor == null)
                {
                    Notify(peer, "当前风车没有同步扇叶，无法切换转速。", "The synchronized windmill rotor is required to change speed.");
                    return;
                }

                int speed = _rotor.RotationSpeed == 500 ? 1000 : 500;
                _rotor.SetRotationSpeed(speed, now);
                _rotor.Tick(now);
                Notify(peer, $"风车转速已切换为 {speed}。", $"Windmill speed set to {speed}.");
                return;
            }

            bool raised = !_raised;
            _motion.SetRaised(raised, now);
            _raised = raised;
            _nextHit = now + HitCooldownSeconds;
            Notify(peer, raised ? "机关正在收起，耗时 3 秒。" : "机关正在放下，耗时 3 秒。",
                raised ? "The mechanism is raising over 3 seconds." : "The mechanism is lowering over 3 seconds.");
        }
        catch (Exception exception)
        {
            DisableAfterFailure(exception);
        }
    }

    internal void Synchronize(NetworkCommunicator network)
    {
        if (!_ready || network.IsServerPeer || !network.IsConnectionActive || !network.IsSynchronized)
        {
            return;
        }

        try
        {
            _motion?.Synchronize(network);
            _rotor?.Synchronize(network, Mission.CurrentTime);
        }
        catch (Exception exception)
        {
            AdimiToolsConsoleLog.Log($"Mechanical arm late-join synchronization failed: {exception.Message}");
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
            try
            {
                _motion?.RestoreImmediately();
            }
            catch (Exception exception)
            {
                AdimiToolsConsoleLog.Log($"Mechanical arm restore failed: {exception.Message}");
            }
        }

        _ready = false;
        base.OnRemoveBehavior();
    }

    private static bool IsSameOrAncestor(GameEntity candidate, GameEntity entity)
    {
        for (GameEntity? current = entity; current != null; current = current.Parent)
        {
            if (current == candidate)
            {
                return true;
            }
        }

        return false;
    }

    private static void AttachHitObserver(GameEntity trigger)
    {
        if (trigger.GetFirstScriptOfType<AdimiToolsMechanismHitObserver>() == null)
        {
            // Missile callbacks require a MissionObject; clients need no custom script.
            trigger.CreateAndAddScriptComponent(nameof(AdimiToolsMechanismHitObserver), callScriptCallbacks: true);
        }

        if (trigger.GetFirstScriptOfType<AdimiToolsMechanismHitObserver>() == null)
        {
            throw new InvalidOperationException("Could not attach the server-only hit observer to a mechanism control.");
        }
    }

    private static SynchedMissionObject GetNativeSynched(GameEntity entity, bool requireRoot = true)
    {
        SynchedMissionObject? synced = entity.GetFirstScriptOfType<SynchedMissionObject>();
        if ((requireRoot && entity.Parent != null) || synced == null || synced.GetType() != typeof(SynchedMissionObject)
            || entity.GetFirstScriptOfType<DestructableComponent>() != null || synced.IsDisabled
            || synced.Id.CreatedAtRuntime || synced.Id.Id is < 0 or >= 8191)
        {
            throw new InvalidOperationException($"{entity.Name} must be an independent root with a native SynchedMissionObject.");
        }

        return synced;
    }

    private static void Notify(MissionPeer peer, string chinese, string english)
    {
        NetworkCommunicator? network = peer.GetNetworkPeer();
        if (network?.IsConnectionActive == true)
        {
            try
            {
                AdimiToolsNotifier.ServerSendMessageToPlayer(network, AdimiToolsMessageLanguage.Select(chinese, english));
            }
            catch (Exception exception)
            {
                AdimiToolsConsoleLog.Log($"Mechanical arm notification failed: {exception.Message}");
            }
        }
    }

    private void DisableAfterFailure(Exception exception)
    {
        _ready = false;
        AdimiToolsConsoleLog.Log($"Mechanical arm disabled after an error: {exception.Message}");
        try
        {
            _motion?.RestoreImmediately();
        }
        catch (Exception restoreException)
        {
            AdimiToolsConsoleLog.Log($"Mechanical arm restore failed: {restoreException.Message}");
        }
    }
}
