using AdimiDuel_Server.Duel;
using TaleWorlds.MountAndBlade;

namespace AdimiToolsShared.ChatCommands;

internal sealed class SpectatorCommand : ChatCommand
{
    public SpectatorCommand(bool returnToPlay)
    {
        Name = returnToPlay ? "play" : "spec";
        Alias = returnToPlay ? new[] { "return", "参战" } : new[] { "spectate", "观战" };
        Description = AdimiToolsMessageLanguage.Select("输入 !spec 观战，输入 !play 返回参战。",
            "Type !spec to spectate or !play to return.");
        Overloads = new[] { new CommandOverload(Array.Empty<ChatCommandParameterType>(),
            (peer, _) => AdimiToolsSpectator.Change(peer, returnToPlay)) };
    }
}
