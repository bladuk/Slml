using System.Collections.Generic;

namespace LabApi.Features.Console;

public static class Logger
{
    public static List<string> Errors { get; } = new();

    public static void Error(object error) => Errors.Add(error.ToString() ?? "");
}
