using System;

public static class StaticUnityMethods
{
    public static event Action? OnUpdate;

    public static int Subscribers => OnUpdate?.GetInvocationList().Length ?? 0;

    public static void Tick() => OnUpdate?.Invoke();
}
