using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using LabApi.Features.Wrappers;
using Slml.Core.Compilation;
using Slml.DisplayKit.Resources;
using Slml.DisplayKit.Runtime;

namespace Slml.DisplayKit;

/// <summary>
/// A reusable SLML document loaded from an assembly resource or a file.
/// </summary>
public sealed class  SlmlTemplate
{
    private readonly ViewInstanceManager _views = new();

    private SlmlTemplate(SlmlBlueprint blueprint)
    {
        Blueprint = blueprint;
    }

    /// <summary>
    /// The compiled document, suitable for use with a plugin-owned view manager.
    /// </summary>
    public SlmlBlueprint Blueprint { get; }

    /// <summary>
    /// Loads and validates an SLML resource by its exact manifest name.
    /// </summary>
    public static SlmlTemplate Load(Assembly assembly, string resourceName) => Load(assembly, resourceName, Array.Empty<string>());

    /// <summary>
    /// Loads embedded markup with ordered stylesheet references relative to its manifest name.
    /// </summary>
    public static SlmlTemplate Load(Assembly assembly, string resourceName, IReadOnlyList<string> stylesheetSources,
        bool includeDeclaredStylesheets = true)
    {
        if (stylesheetSources is null)
            throw new ArgumentNullException(nameof(stylesheetSources));

        return Load(new SlmlCompilationOptions
        {
            StylesheetSources = stylesheetSources,
            IncludeDeclaredStylesheets = includeDeclaredStylesheets,
        }, assembly, resourceName);
    }

    /// <summary>
    /// Loads embedded markup and its dependencies using the supplied compilation options.
    /// </summary>
    public static SlmlTemplate Load(SlmlCompilationOptions options, Assembly assembly, string resourceName)
    {
        if (options is null)
            throw new ArgumentNullException(nameof(options));

        return new SlmlTemplate(SlmlCompiler.CompileResource(assembly, resourceName, options));
    }

    /// <summary>
    /// Loads and validates an SLML file from disk.
    /// </summary>
    public static SlmlTemplate LoadFile(string path) => LoadFile(path, Array.Empty<string>());

    /// <summary>
    /// Loads disk markup with ordered stylesheet paths resolved relative to the markup file.
    /// </summary>
    public static SlmlTemplate LoadFile(string path, IReadOnlyList<string> stylesheetSources, bool includeDeclaredStylesheets = true)
    {
        if (stylesheetSources is null)
            throw new ArgumentNullException(nameof(stylesheetSources));

        return LoadFile(new SlmlCompilationOptions
        {
            StylesheetSources = stylesheetSources,
            IncludeDeclaredStylesheets = includeDeclaredStylesheets,
        }, path);
    }

    /// <summary>
    /// Loads disk markup and its dependencies using the supplied compilation options.
    /// </summary>
    public static SlmlTemplate LoadFile(SlmlCompilationOptions options, string path)
    {
        if (options is null)
            throw new ArgumentNullException(nameof(options));

        var resourceName = Path.GetFullPath(path);
        using var stream = File.OpenRead(resourceName);
        return new SlmlTemplate(SlmlCompiler.Compile(options, stream, resourceName, TemplateResourceResolver.OpenFile));
    }

    /// <summary>
    /// Spawns one shared canvas for current and future players. Call on the game thread.
    /// </summary>
    public SlmlView SpawnGlobal(object? globalContext = null) => _views.SpawnGlobal(Blueprint, globalContext);

    /// <summary>
    /// Spawns a personal canvas using the recipient as the Player binding root. Call on the game thread.
    /// </summary>
    public SlmlView SpawnFor(Player player, object? globalContext = null, object? localContext = null) =>
        _views.SpawnFor(Blueprint, player, globalContext, localContext);
}
