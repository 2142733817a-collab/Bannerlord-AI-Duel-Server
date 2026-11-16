namespace TaleWorlds.Library
{
    public readonly record struct Vec3(float X, float Y, float Z);
}

namespace TaleWorlds.MountAndBlade
{
    using TaleWorlds.Library;

    public sealed class Mission
    {
    }

    public sealed class SynchedMissionObject
    {
    }

    public sealed class VolumeBox
    {
        public float MinX { get; init; }
        public float MaxX { get; init; }
        public bool IsPointIn(Vec3 position) => position.X >= MinX && position.X <= MaxX;
    }
}

namespace TaleWorlds.Engine
{
    using TaleWorlds.MountAndBlade;

    public sealed class GameEntity
    {
        private readonly SynchedMissionObject _script = new();
        public GameEntity? Parent { get; init; }
        public T? GetFirstScriptOfType<T>() where T : class => _script as T;
    }
}
