using TaleWorlds.MountAndBlade;

namespace AdimiDuel_Server.Duel;

// The engine requires a MissionObject for remote hits against scene props.
// MissionLogic handles the hit; the stock base class does not alter damage.
internal sealed class AdimiToolsMechanismHitObserver : MissionObject
{
}
