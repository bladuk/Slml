# Build and editor tools

[Documentation home](README.md)

## Build from source

Use the .NET 10 SDK and the .NET Framework 4.8 targeting pack. The C# projects use C# 14 and target `net48`. The current adapter references `Northwood.LabAPI` 2.0.0-beta.2 and `YamlDotNet` 11.0.1.

For the adapter, set `ScpSlReferences` to a directory containing compatible `Northwood.SCPSL.dll`, `Mirror.dll`, `UnityEngine.CoreModule.dll`, `UnityEngine.TextRenderingModule.dll`, and `UnityEngine.UIElementsModule.dll`. The matching dedicated server's `SCPSL_Data/Managed` directory supplies these assemblies. Use compile-time references that match its DisplayKit API. At runtime, use the server's game assemblies.

Run this from the repository root. Restore uses NuGet for the LabAPI and YAML references. The solution contains the three SLML libraries.

```powershell
$slmlReferences = 'C:\path\to\references'
dotnet msbuild Slml.sln -restore -p:RestorePackagesConfig=true -p:Configuration=Release "-p:ScpSlReferences=$slmlReferences"
```

| Project | Release output | Purpose |
| --- | --- | --- |
| `Slml.Core` | `Slml.Core/bin/Release/Slml.Core.dll` | Language compiler and resource APIs without game dependencies. |
| `Slml.DisplayKit` | `Slml.DisplayKit/bin/Release/Slml.dll` | Template loading, DisplayKit rendering, and view lifecycle. |
| `Slml.Components` | `Slml.Components/bin/Release/Slml.Components.dll` | Stock markup controls and their public model types. |

Deploy these matching SLML DLLs in the server's LabAPI dependencies directory. Plugins that call the adapter use `Slml.DisplayKit` and `Slml.DisplayKit.Runtime`; tools that only compile markup can reference `Slml.Core.dll` alone.

To build the compiler and stock controls without game references, build the components project.

```powershell
dotnet msbuild Slml.Components/Slml.Components.csproj -p:Configuration=Release
```

## Build SlmlTestLab

SlmlTestLab is a standalone host-test project outside `Slml.sln`. With `$slmlReferences` set as above, build it from the repository root.

```powershell
dotnet msbuild Examples/SlmlTestLab/SlmlTestLab.csproj -restore -p:RestorePackagesConfig=true -p:Configuration=Release "-p:ScpSlReferences=$slmlReferences"
```

SlmlTestLab also references `CommandSystem.Core.dll` and builds against LabAPI 2.0.0-beta.2. The release output is `Examples/SlmlTestLab/bin/Release/net48/SlmlTestLab.dll`. See the [interactive SlmlTestLab guide](../Examples/SlmlTestLab/README.md) for installation and use.

## Run the test harness

The C# harness exercises parsing, bindings, conditions, loops, components, transitions, toast queues, and view ownership against a simulated DisplayKit host. It needs the .NET Framework 4.8 toolchain and runs without game assemblies.

```powershell
dotnet msbuild Tests/Slml.Tests/Slml.Tests.csproj -m:1 -p:Configuration=Release -p:UseSharedCompilation=false
./Tests/Slml.Tests/bin/Release/Slml.Tests.exe
```

Use a DisplayKit server and client to verify rendering, recipient isolation, and cleanup in the live host. [Host validation checklist](../Tests/HostValidation.md)

## Use the Rider plugin

The extension targets Rider 2026.2 and 2026.3. It highlights `.slml` as XML with additional highlighting for bindings, conditions, and loops. Use **Ctrl+Space** for element tags, style attributes, enum values, directives, binding roots, and loop aliases. In a component definition, type `Props.` to complete declared prop names. The extension can also suggest props at a component call site when it resolves the definition to a local file. For manifest references, it can look up a literal `LogicalName` in the nearest C# project. With Rider's bundled CSS plugin enabled, `.slss` files also have syntax highlighting and completion for SLSS properties, enum values, and named colors.

With PowerShell 7 and JDK 25 on `PATH`, build against a supported Rider installation.

```powershell
./RiderPlugin/Build.ps1 -RiderHome 'C:\path\to\Rider'
```

In Rider, open **Settings → Plugins**, use **Install Plugin from Disk** from the gear menu, and select `RiderPlugin/build/SLML.zip`.

The plugin ID is `io.github.bladuk.slml`. If upgrading from a build with the previous ID, uninstall that build before installing the new archive.

Run the syntax smoke test with JDK 25 and the same Rider installation used for the build:

```powershell
$riderHome = 'C:\path\to\Rider'
$riderLib = "$riderHome\lib\*"
foreach ($bundledPlugin in 'xml-plugin', 'css-plugin') {
    $pluginLib = Join-Path $riderHome "plugins/$bundledPlugin/lib"
    if (Test-Path -LiteralPath $pluginLib -PathType Container) {
        $riderLib += ";$pluginLib\*;$pluginLib\modules\*"
    }
}
$sources = (Get-ChildItem ./RiderPlugin/src/main/java, ./RiderPlugin/src/test/java -Recurse -Filter '*.java').FullName
javac --release 25 -encoding UTF-8 -classpath $riderLib -d RiderPlugin/build/conditional-tests @sources
java -classpath "$riderLib;RiderPlugin/build/conditional-tests" io.github.bladuk.slml.SlmlConditionHighlightTest
```
