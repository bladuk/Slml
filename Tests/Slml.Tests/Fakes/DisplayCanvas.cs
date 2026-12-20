using System;
using System.Collections.Generic;
using DisplayKit.Enums;
using Mirror;

namespace DisplayKit.Elements;

public sealed class DisplayCanvas : DisplayElement
{
    public static List<DisplayCanvas> Live { get; } = new();

    public static bool FailNextSpawn { get; set; }

    public bool Destroyed { get; private set; }

    public bool IsGloballySpawned { get; private set; }

    public int? Recipient { get; private set; }

    public Dictionary<int, ObserverStatus> Observers { get; } = new();

    public event Action<NetworkConnectionToClient>? OnPlayerCanvasConstructed;

    public int ConstructionListeners => OnPlayerCanvasConstructed?.GetInvocationList().Length ?? 0;

    public int StyleWrites { get; set; }

    public static DisplayCanvas Create()
    {
        var canvas = new DisplayCanvas();
        canvas.Root = canvas;
        Live.Add(canvas);
        return canvas;
    }

    public void Spawn()
    {
        CheckSpawn();
        IsGloballySpawned = true;
    }

    public void Spawn(int recipient)
    {
        CheckSpawn();
        Recipient = recipient;
        Observers.Add(recipient, ObserverStatus.Constructing);
    }

    public void AcknowledgeConstruction(int recipient)
    {
        Observers[recipient] = ObserverStatus.Constructed;
        OnPlayerCanvasConstructed?.Invoke(new NetworkConnectionToClient { connectionId = recipient });
    }

    public void Destroy()
    {
        Destroyed = true;
        Observers.Clear();
        Live.Remove(this);
    }

    private static void CheckSpawn()
    {
        if (!FailNextSpawn)
            return;

        FailNextSpawn = false;
        throw new InvalidOperationException("Simulated spawn failure.");
    }
}
