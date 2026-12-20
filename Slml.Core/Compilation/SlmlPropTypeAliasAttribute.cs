using System;

namespace Slml.Core.Compilation;

/// <summary>Gives component markup embedded in this assembly a case-sensitive alias for a CLR prop type.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class SlmlPropTypeAliasAttribute(string alias, Type type) : Attribute
{
    public string Alias { get; } = alias;

    public Type Type { get; } = type;
}
