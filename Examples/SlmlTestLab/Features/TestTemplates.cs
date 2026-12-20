using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using Slml.Components;
using Slml.Core.Compilation;
using Slml.DisplayKit;
using Slml.Examples.TestLab.Models;

namespace Slml.Examples.TestLab.Features;

internal sealed class TestTemplates
{
    private const string ResourcePrefix = "SlmlTestLab/Views/";
    private static readonly Assembly Assembly = typeof(TestTemplates).Assembly;
    private readonly string _diskDirectory;
    private readonly SlmlCompilationOptions _options = new()
    {
        ResourceAssemblies = new Dictionary<string, Assembly> { ["Stock"] = typeof(StandardComponents).Assembly },
        ComponentPropTypes = new Dictionary<string, Type> { ["DemoRows"] = typeof(ObservableCollection<DemoRow>) },
        StylesheetSources = new[] { "Override.slss" },
    };

    public TestTemplates(string configDirectory)
    {
        _diskDirectory = Path.Combine(configDirectory, "views");
        Personal = SlmlTemplate.Load(_options, Assembly, ResourcePrefix + "Personal.slml");
        Global = SlmlTemplate.Load(Assembly, ResourcePrefix + "Global.slml");

        Directory.CreateDirectory(_diskDirectory);
        foreach (var fileName in new[] { "Personal.slml", "RowGroup.slml", "Theme.slss", "Override.slss" })
        {
            var path = Path.Combine(_diskDirectory, fileName);
            if (File.Exists(path))
                continue;

            using var resource = Assembly.GetManifestResourceStream(ResourcePrefix + fileName)
                ?? throw new InvalidOperationException($"Missing test resource '{fileName}'.");
            using var file = File.Open(path, FileMode.CreateNew, FileAccess.Write);
            resource.CopyTo(file);
        }
    }

    public SlmlTemplate Personal { get; }
    public SlmlTemplate Global { get; }

    public SlmlTemplate LoadDisk() =>
        SlmlTemplate.LoadFile(_options, Path.Combine(_diskDirectory, "Personal.slml"));
}
