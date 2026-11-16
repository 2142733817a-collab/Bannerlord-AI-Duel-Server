using System.Diagnostics;
using AdimiDuel_Server.Duel;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Direction = TaleWorlds.MountAndBlade.Agent.UsageDirection;
using Event = TaleWorlds.MountAndBlade.Agent.EventControlFlag;
using Move = TaleWorlds.MountAndBlade.Agent.MovementControlFlag;
using Action = TaleWorlds.MountAndBlade.Agent.ActionCodeType;
using Stage = TaleWorlds.MountAndBlade.Agent.ActionStage;

internal static class Program
{
    private static int _checks;

    private sealed class Scenario
    {
        private long _clock;
        public readonly AdimiToolsAiArenaKickPunish Punish;
        public readonly AdimiToolsAiArenaParryGuardFilter Filter;

        public Scenario()
        {
            var bot = new Agent();
            Punish = new AdimiToolsAiArenaKickPunish(bot, () => _clock);
            Filter = new AdimiToolsAiArenaParryGuardFilter(bot);
            Filter.BindKickPunish(Punish);
        }

        public void Time(double time) => _clock = (long)(time * Stopwatch.Frequency);

        public void Sample(double time, bool enemyKick = false, bool ownKick = false, bool ownAttack = false,
            bool hardStun = false, bool otherThreat = false, int target = 17, bool eligible = true,
            Move guard = Move.None, bool observedReady = false, Direction direction = Direction.None)
        {
            Time(time);
            Punish.Observe(time, target, eligible, enemyKick, ownKick, ownAttack, hardStun, otherThreat,
                3, 0d, Move.AttackMask, Move.AttackRight, sampledGuard: guard,
                observedReady: observedReady, observedDirection: direction);
        }

        public void StartKick()
        {
            Sample(0d, enemyKick: true);
            Sample(.10d);
            Sample(.23d);
            True(Punish.WantsCounterKick(17), "observed enemy miss allows a counter-kick");
            Punish.NotifyCounterKickSent(.23d, 17);
            Sample(.25d, ownKick: true);
        }

        public AdimiToolsAiArenaKickPunish.OwnKickContactResult Contact(double time, int victim, bool canFollow)
        {
            Time(time);
            return Punish.NotifyOwnKickCollision(time, victim, canFollow, out _);
        }

        public Move Input(double time, Move flags, Event events = Event.Run, Move lateGuard = Move.None,
            bool clearBetweenComponents = false)
        {
            Time(time);
            Vec2 vector = new(.25f, -.5f);
            Filter.OnAIInputSet(ref events, ref flags, ref vector);
            flags |= lateGuard;
            if (clearBetweenComponents) Punish.Clear();
            Punish.OnAIInputSet(ref events, ref flags, ref vector);
            return flags;
        }
    }

    private static void Main()
    {
        HitStartsAndReleasesAttack();
        MissAndNonTargetContact();
        GuardPriorityAndExpiry();
        GuardReadsActualDirection();
        Console.WriteLine($"AiKickFollowup: {_checks} checks passed (synthetic engine; real game not verified).");
    }

    private static void HitStartsAndReleasesAttack()
    {
        var s = new Scenario();
        s.StartKick();
        Equal(AdimiToolsAiArenaKickPunish.OwnKickContactResult.FollowAttack, s.Contact(.27d, 17, true),
            "confirmed hostile body contact opens follow-up");
        Equal(17, s.Punish.GetPendingFollowTargetIndex(.27d), "follow-up remains tied to actual victim");
        s.Sample(.28d, ownKick: true, guard: Move.DefendLeft);
        Equal(Move.Forward | Move.AttackRight, s.Input(.28d, Move.Forward | Move.DefendLeft),
            "matching sampled passive guard yields to the follow-up");
        s.Sample(.30d, ownAttack: true, observedReady: true, direction: Direction.AttackRight);
        Equal(Move.Forward, s.Input(.30d, Move.Forward | Move.AttackRight),
            "confirmed matching ready is released for a strike");
        s.Sample(.32d, ownAttack: true);
        Equal(Move.Forward | Move.AttackRight, s.Input(.32d, Move.Forward | Move.AttackRight),
            "once release is observed the native input is left alone");
        True(!s.Punish.HasPendingOrControl, "one kick does not request a second follow-up");

        var differentReady = new Scenario();
        differentReady.StartKick();
        differentReady.Contact(.27d, 17, true);
        differentReady.Sample(.28d, ownKick: true);
        differentReady.Input(.28d, Move.None);
        differentReady.Sample(.30d, ownAttack: true, observedReady: true, direction: Direction.AttackLeft);
        Equal(Move.AttackLeft, differentReady.Input(.30d, Move.AttackLeft),
            "a different native ready is not released by the follow-up");
    }

    private static void MissAndNonTargetContact()
    {
        var miss = new Scenario();
        miss.StartKick();
        miss.Sample(.36d, ownKick: true);
        miss.Sample(.40d);
        True(!miss.Punish.WantsGuardAfterMiss(17), "a single animation gap is not an immediate miss");
        miss.Sample(.49d, otherThreat: true);
        True(miss.Punish.WantsGuardAfterMiss(17), "a confirmed missed kick allows defensive reading during a threat");
        Equal(-1, miss.Punish.GetPendingFollowTargetIndex(.49d), "a miss never opens the attack follow-up");
        Equal(Move.DefendLeft, miss.Input(.49d, Move.DefendLeft), "a miss does not override defense with attack");

        var blocked = new Scenario();
        blocked.StartKick();
        Equal(AdimiToolsAiArenaKickPunish.OwnKickContactResult.ContactOnly, blocked.Contact(.28d, 17, false),
            "blocked contact is not a successful body hit");
        blocked.Sample(.40d);
        blocked.Sample(.49d, otherThreat: true);
        True(blocked.Punish.WantsGuardAfterMiss(17), "a non-actionable contact can still transition to defense");
        Equal(-1, blocked.Punish.GetPendingFollowTargetIndex(.49d), "blocked contact never starts the strike");

        var multiple = new Scenario();
        multiple.StartKick();
        multiple.Contact(.27d, 99, false);
        Equal(AdimiToolsAiArenaKickPunish.OwnKickContactResult.FollowAttack, multiple.Contact(.28d, 17, true),
            "an earlier ineligible contact cannot erase a later valid hit");
        Equal(AdimiToolsAiArenaKickPunish.OwnKickContactResult.None, multiple.Contact(.281d, 17, true),
            "duplicate callbacks cannot open a second follow-up");

        var enemyHit = new Scenario();
        enemyHit.Sample(0d, enemyKick: true);
        enemyHit.Time(.04d);
        enemyHit.Punish.NotifyEnemyKickContact(.04d, 17);
        enemyHit.Sample(.05d, enemyKick: true);
        enemyHit.Sample(.10d);
        enemyHit.Sample(.30d);
        True(!enemyHit.Punish.WantsCounterKick(17), "an enemy kick that hit is not treated as a miss");
    }

    private static void GuardPriorityAndExpiry()
    {
        Scenario HitWithGuard()
        {
            var s = new Scenario();
            s.StartKick();
            s.Contact(.27d, 17, true);
            s.Sample(.28d, ownKick: true, guard: Move.DefendLeft);
            return s;
        }

        Equal(Move.DefendRight, HitWithGuard().Input(.28d, Move.DefendRight), "a changed guard is not stripped");
        Equal(Move.DefendRight, HitWithGuard().Input(.28d, Move.DefendLeft, lateGuard: Move.DefendRight),
            "a later threat reader's guard takes priority");
        Equal(Move.DefendLeft, HitWithGuard().Input(.28d, Move.DefendLeft, clearBetweenComponents: true),
            "an interrupted follow-up restores the removed passive guard");
        Equal(Move.DefendLeft, HitWithGuard().Input(.311d, Move.DefendLeft), "an expired passive guard sample is not removed");
        Equal(Move.DefendLeft | Move.DefendRight, HitWithGuard().Input(.28d, Move.DefendLeft | Move.DefendRight),
            "ambiguous defense is never overridden");
        Equal(Move.DefendLeft, HitWithGuard().Input(.28d, Move.DefendLeft, events: Event.Jump),
            "special events are never overridden");

        var danger = HitWithGuard();
        danger.Sample(.29d, otherThreat: true, guard: Move.DefendLeft);
        Equal(Move.DefendLeft, danger.Input(.29d, Move.DefendLeft), "a new incoming attack cancels the follow-up");

        var auto = new Scenario();
        auto.StartKick();
        auto.Contact(.27d, 17, true);
        auto.Sample(.28d, guard: Move.DefendAuto);
        Equal(Move.DefendAuto, auto.Input(.28d, Move.DefendAuto), "automatic defense is never stripped");
    }

    private static void GuardReadsActualDirection()
    {
        foreach (var (attack, expected, direction) in new[]
        {
            (Move.AttackLeft, Move.DefendRight, Direction.AttackLeft),
            (Move.AttackRight, Move.DefendLeft, Direction.AttackRight),
            (Move.AttackUp, Move.DefendUp, Direction.AttackUp),
            (Move.AttackDown, Move.DefendDown, Direction.AttackDown),
        })
        {
            var kick = new Scenario();
            kick.StartKick();
            var mission = new Mission { Scene = new Scene() };
            var weapon = new MissionWeapon { Item = new object(), CurrentUsageIndex = 0, WeaponsCount = 1,
                CurrentUsageItem = new WeaponComponentData() };
            var bot = new Agent { Mission = mission, Position = new Vec3(0, 0, 0), LookDirection = new Vec3(1, 0, 0),
                WieldedWeapon = weapon, Lower = Action.Kick };
            var player = new Agent { Mission = mission, Position = new Vec3(1, 0, 0), LookDirection = new Vec3(-1, 0, 0),
                WieldedWeapon = weapon, Upper = Action.ReadyMelee, Stage = Stage.AttackReady,
                MovementFlags = attack, Direction = direction };
            var guard = new AdimiToolsAiArenaReadGuard(bot, () => 0d);
            guard.BeginSampling(.25d, observeAfterKick: kick.Punish.CanObserveGuardAfterKick(17), normalReadEnabled: false);
            guard.ConsiderAttacker(player);
            guard.EndSampling();
            var events = Event.Run;
            var flags = Move.Forward;
            var vector = new Vec2(0, 0);
            guard.OnAIInputSet(ref events, ref flags, ref vector);
            Equal(Move.Forward, flags, "observation during the kick does not prematurely defend");

            bot.Lower = Action.Idle;
            kick.Sample(.40d);
            kick.Sample(.49d, otherThreat: true);
            guard.BeginSampling(.49d, afterMiss: kick.Punish.WantsGuardAfterMiss(17),
                observeAfterKick: kick.Punish.CanObserveGuardAfterKick(17), normalReadEnabled: false);
            guard.ConsiderAttacker(player);
            guard.EndSampling();
            flags = Move.Forward | Move.AttackUp;
            guard.OnAIInputSet(ref events, ref flags, ref vector);
            Equal(Move.Forward | expected, flags, $"missed kick reads {direction} into the matching guard");

            guard.Suspend();
            flags = Move.Forward;
            guard.OnAIInputSet(ref events, ref flags, ref vector);
            Equal(Move.Forward, flags, "confirmed contact can immediately withdraw stale defensive input");
        }

        var quickKick = new Scenario();
        quickKick.StartKick();
        quickKick.Sample(.40d);
        quickKick.Sample(.49d, otherThreat: true);
        var quickMission = new Mission { Scene = new Scene() };
        var quickWeapon = new MissionWeapon { Item = new object(), CurrentUsageIndex = 0, WeaponsCount = 1,
            CurrentUsageItem = new WeaponComponentData() };
        var quickBot = new Agent { Mission = quickMission, Position = new Vec3(0, 0, 0), LookDirection = new Vec3(1, 0, 0),
            WieldedWeapon = quickWeapon, Upper = Action.ReadyMelee, Stage = Stage.AttackQuickReady };
        var quickPlayer = new Agent { Mission = quickMission, Position = new Vec3(1, 0, 0), LookDirection = new Vec3(-1, 0, 0),
            WieldedWeapon = quickWeapon, Upper = Action.ReadyMelee, Stage = Stage.AttackReady,
            MovementFlags = Move.AttackLeft, Direction = Direction.AttackLeft };
        var quickGuard = new AdimiToolsAiArenaReadGuard(quickBot, () => 0d);
        quickGuard.BeginSampling(.49d, afterMiss: quickKick.Punish.WantsGuardAfterMiss(17), normalReadEnabled: false);
        quickGuard.ConsiderAttacker(quickPlayer);
        quickGuard.EndSampling();
        quickKick.Sample(.62d, ownAttack: true, otherThreat: true);
        quickGuard.BeginSampling(.62d, afterMiss: quickKick.Punish.WantsGuardAfterMiss(17), normalReadEnabled: false);
        quickGuard.ConsiderAttacker(quickPlayer);
        quickGuard.EndSampling();
        var quickEvents = Event.Run;
        var quickFlags = Move.AttackUp;
        var quickVector = new Vec2(0, 0);
        quickGuard.OnAIInputSet(ref quickEvents, ref quickFlags, ref quickVector);
        Equal(Move.DefendRight, quickFlags, "quick-ready attack can yield to defense after a missed kick");
    }

    private static void True(bool value, string label)
    {
        _checks++;
        if (!value) throw new Exception(label);
    }

    private static void Equal<T>(T expected, T actual, string label) where T : notnull
    {
        _checks++;
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{label}: expected {expected}, got {actual}");
    }
}
