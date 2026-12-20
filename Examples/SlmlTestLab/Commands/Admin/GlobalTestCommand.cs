using System;
using CommandSystem;
using LabApi.Features.Console;

namespace Slml.Examples.TestLab.Commands.Admin;

/// <summary>Runs shared HUD and toast tests from the dedicated server console.</summary>
[CommandHandler(typeof(GameConsoleCommandHandler))]
public sealed class GlobalTestCommand : ICommand
{
    public string Command => "slmltestglobal";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "Run shared SLML rendering and toast tests.";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (sender is not ServerConsoleSender)
        {
            response = "Run this command from the dedicated server console.";
            return false;
        }

        if (SlmlTestLabPlugin.Session is not { } session)
        {
            response = "SlmlTestLab is disabled.";
            return false;
        }

        try
        {
            var result = session.ExecuteGlobal(arguments);
            response = result.Message;
            return result.Success;
        }
        catch (Exception error)
        {
            Logger.Error($"SlmlTestLab dedicated server test failed. {error}");
            response = error.Message;
            return false;
        }
    }
}
