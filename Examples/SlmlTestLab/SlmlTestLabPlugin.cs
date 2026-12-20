using System;
using LabApi.Features.Console;
using LabApi.Loader;
using LabApi.Loader.Features.Plugins;
using Slml.Examples.TestLab.Features;

namespace Slml.Examples.TestLab;

/// <summary>LabAPI entry point for the interactive SLML and SLSS host tests.</summary>
public sealed class SlmlTestLabPlugin : Plugin
{
    internal static TestSession? Session { get; private set; }

    public override string Name => "SlmlTestLab";
    public override string Description => "Interactive SLML and SLSS rendering tests for a beta dedicated server.";
    public override string Author => "bladuk.";
    public override Version Version => new(1, 0, 0);
    public override Version RequiredApiVersion => new(2, 0, 0);

    public override void Enable()
    {
        if (Session is not null)
            return;

        var templates = new TestTemplates(this.GetConfigDirectory().FullName);
        var session = new TestSession(templates);
        try
        {
            session.Start();
            Session = session;
        }
        catch
        {
            session.Dispose();
            throw;
        }

        Logger.Info("SlmlTestLab enabled. Use .slmltest in the client console and slmltestglobal in the dedicated server console.");
    }

    public override void Disable()
    {
        var session = Session;
        Session = null;
        session?.Dispose();
    }
}
