namespace LabApi.Features.Wrappers;

public sealed class Player
{
    public bool IsDestroyed { get; set; }

    public uint NetworkId { get; set; }

    public TestConnection? ConnectionToClient { get; set; }

    public bool IsAlive { get; set; }
}
