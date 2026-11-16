namespace TaleWorlds.Library
{
    public readonly record struct Vec3(float X, float Y, float Z)
    {
        public bool IsValid => float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(Z);
    }
}

namespace TaleWorlds.MountAndBlade
{
    using TaleWorlds.Library;

    public sealed class Agent
    {
        public bool Alive { get; set; } = true;
        public Vec3 Position { get; set; }
        public Agent? MountAgent { get; set; }
    }

    public sealed class Mission
    {
        private readonly Dictionary<Type, object> _behaviors = new();
        public void Add<T>(T behavior) where T : class => _behaviors[typeof(T)] = behavior;
        public T? GetMissionBehavior<T>() where T : class => _behaviors.GetValueOrDefault(typeof(T)) as T;
    }
}

namespace AdimiDuel_Server.Duel
{
    using TaleWorlds.Library;
    using TaleWorlds.MountAndBlade;

    internal sealed class AdimiToolsTeamBattleBehavior
    {
        public bool IsPositionInArena(Vec3 position) => position.X is >= 0 and <= 4;
    }

    internal sealed class AdimiToolsAiArenaBehavior
    {
        public bool IsPositionInArena(Vec3 position) => position.X is >= 20 and <= 24;
    }

    internal sealed class AdimiToolsArcheryBehavior
    {
        public bool IsPositionInArena(Vec3 position) => position.X is >= 30 and <= 34;
    }

    internal static class AdimiToolsMountSafety
    {
        public static bool IsLiving(Mission mission, Agent? agent) => agent?.Alive == true;
    }
}
