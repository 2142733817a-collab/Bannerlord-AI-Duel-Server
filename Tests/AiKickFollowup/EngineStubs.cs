// Minimal engine stubs: these do not simulate Bannerlord's animation or collisions.
namespace TaleWorlds.Library
{
    public readonly struct Vec2
    {
        public Vec2(float x, float y) { this.x = x; this.y = y; }
        public readonly float x, y;
    }

    public readonly struct Vec3
    {
        public Vec3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public readonly float x, y, z;
        public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
    }
}

namespace TaleWorlds.Core
{
    public sealed class WeaponComponentData
    {
        public bool IsMeleeWeapon { get; set; } = true;
        public bool IsShield { get; set; }
        public float GetRealWeaponLength() => 1.2f;
    }
}

namespace TaleWorlds.Engine
{
    public enum BodyFlags { CommonFocusRayCastExcludeFlags }
    public sealed class Scene
    {
        public bool Occluded { get; set; }
        public bool RayCastForClosestEntityOrTerrain(TaleWorlds.Library.Vec3 from, TaleWorlds.Library.Vec3 to,
            out float distance, float radius, BodyFlags flags) { distance = 0; return Occluded; }
    }
}

namespace TaleWorlds.MountAndBlade
{
    public sealed class Mission
    {
        public TaleWorlds.Engine.Scene? Scene { get; set; }
    }

    public struct MissionWeapon
    {
        public object? Item { get; set; }
        public int CurrentUsageIndex { get; set; }
        public int WeaponsCount { get; set; }
        public TaleWorlds.Core.WeaponComponentData? CurrentUsageItem { get; set; }
    }

    public sealed class Agent
    {
        [Flags]
        public enum MovementControlFlag : uint
        {
            None = 0, Forward = 1, Backward = 2, StrafeRight = 4, StrafeLeft = 8, TurnRight = 16, TurnLeft = 32,
            AttackLeft = 64, AttackRight = 128, AttackUp = 256, AttackDown = 512,
            DefendLeft = 1024, DefendRight = 2048, DefendUp = 4096, DefendDown = 8192,
            DefendAuto = 16384, DefendBlock = 32768, Action = 65536,
            AttackMask = 960, DefendDirMask = 15360, DefendMask = 31744,
        }

        [Flags]
        public enum EventControlFlag : uint
        {
            None = 0, Dismount = 1, Mount = 2, Rear = 4, Jump = 8,
            Wield0 = 16, Wield1 = 32, Wield2 = 64, Wield3 = 128,
            Sheath0 = 256, Sheath1 = 512, ToggleAlternativeWeapon = 1024,
            Walk = 2048, Run = 4096, Kick = 32768,
        }

        public enum ActionStage { None = -1, AttackReady, AttackQuickReady, AttackRelease, Defend, DefendParry }
        public enum UsageDirection { None = -1, AttackUp, AttackDown, AttackLeft, AttackRight }
        public enum ActionCodeType
        {
            Other = 0, DefendFist = 1, DefendShield = 2, DefendUp2h = 3,
            ReadyRanged = 15, ReleaseRanged = 16, ReleaseThrowing = 17,
            ReadyMelee = 19, ReleaseMelee = 20, ParriedMelee = 21, BlockedMelee = 22,
            Fall = 23, JumpStart = 24, JumpEnd = 26, Kick = 28, KickContinue = 29, KickHit = 30,
            WeaponBash = 31, EquipUnequip = 33, SwitchAlternative = 34, Idle = 35, Guard = 36,
            Mount = 37, Dismount = 38, HitObject = 39, LadderRaise = 40, LadderRaiseEnd = 41,
            StrikeBegin = 50, StrikeEnd = 59, DefendAllBegin = DefendFist, DefendAllEnd = ReadyRanged,
        }

        public ActionCodeType Upper { get; set; } = ActionCodeType.Idle;
        public ActionCodeType Lower { get; set; } = ActionCodeType.Idle;
        public ActionStage Stage { get; set; } = ActionStage.None;
        public UsageDirection Direction { get; set; } = UsageDirection.None;
        public MovementControlFlag MovementFlags { get; set; }
        public TaleWorlds.Library.Vec3 Position { get; set; }
        public TaleWorlds.Library.Vec3 LookDirection { get; set; }
        public Mission? Mission { get; set; }
        public MissionWeapon WieldedWeapon { get; set; }
        public MissionWeapon WieldedOffhandWeapon { get; set; }
        public ActionCodeType GetCurrentActionType(int channel) => channel == 1 ? Upper : Lower;
        public ActionStage GetCurrentActionStage(int channel) => Stage;
        public UsageDirection GetCurrentActionDirection(int channel) => Direction;
        public TaleWorlds.Library.Vec3 GetEyeGlobalPosition() => Position;
    }

    public abstract class AgentComponent
    {
        protected AgentComponent(Agent agent) { Agent = agent; }
        protected Agent Agent { get; }
        public virtual void OnAIInputSet(ref Agent.EventControlFlag eventFlag,
            ref Agent.MovementControlFlag movementFlag, ref TaleWorlds.Library.Vec2 inputVector) { }
    }
}

namespace AdimiDuel_Server.Duel
{
    // The filter's other owner is outside this isolated kick regression.
    internal sealed class AdimiToolsAiArenaParryCounter
    {
        public void FilterPassiveGuard(ref TaleWorlds.MountAndBlade.Agent.EventControlFlag events,
            ref TaleWorlds.MountAndBlade.Agent.MovementControlFlag flags) { }
    }

    internal static class AdimiToolsAiArenaBackSwingGuard
    {
        public static int GetEffectiveMeleeSkill(TaleWorlds.MountAndBlade.Agent agent) => 200;
        public static double ReactionDelayForSkill(int skill) => 0.12d;
        public static TaleWorlds.MountAndBlade.Agent.MovementControlFlag GuardForDirection(
            TaleWorlds.MountAndBlade.Agent.UsageDirection direction) => direction switch
        {
            TaleWorlds.MountAndBlade.Agent.UsageDirection.AttackLeft => TaleWorlds.MountAndBlade.Agent.MovementControlFlag.DefendRight,
            TaleWorlds.MountAndBlade.Agent.UsageDirection.AttackRight => TaleWorlds.MountAndBlade.Agent.MovementControlFlag.DefendLeft,
            TaleWorlds.MountAndBlade.Agent.UsageDirection.AttackUp => TaleWorlds.MountAndBlade.Agent.MovementControlFlag.DefendUp,
            TaleWorlds.MountAndBlade.Agent.UsageDirection.AttackDown => TaleWorlds.MountAndBlade.Agent.MovementControlFlag.DefendDown,
            _ => TaleWorlds.MountAndBlade.Agent.MovementControlFlag.None,
        };
    }
}
