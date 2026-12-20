using System;
using CommandSystem;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;

namespace Slml.Examples.TestLab.Commands.Client;

/// <summary>Runs tests scoped to the connected player who issued the command.</summary>
[CommandHandler(typeof(ClientCommandHandler))]
public sealed class ClientTestCommand : ICommand
{
    public string Command => "slmltest";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "Run personal SLML rendering and toast tests.";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (SlmlTestLabPlugin.Session is not { } session)
        {
            response = "SlmlTestLab is disabled.";
            return false;
        }

        if (Player.Get(sender) is not { IsPlayer: true, IsDestroyed: false, ConnectionToClient: not null } player)
        {
            response = "Run this command from a connected game client.";
            return false;
        }

        try
        {
            var result = session.ExecutePersonal(player, arguments);
            response = result.Message;
            return result.Success;
        }
        catch (Exception error)
        {
            Logger.Error($"SlmlTestLab client test failed for network ID {player.NetworkId}. {error}");
            response = error.Message;
            return false;
        }
    }
}
