using System.IO;

namespace Slml.Core.Resources;

/// <summary>Opens a resource relative to its referring resource and returns its resolved name for future lookups.</summary>
/// <remarks>The caller owns the returned stream.</remarks>
public delegate (string ResourceName, Stream Stream) SlmlResourceResolver(string referringResourceName, string reference);
