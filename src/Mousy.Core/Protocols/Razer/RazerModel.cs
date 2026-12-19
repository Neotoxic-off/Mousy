namespace Mousy.Core.Protocols.Razer;

internal enum RazerBattery
{
    None,

    /// <summary>AA-powered: a level, no charging command (openrazer never sends one to these).</summary>
    Level,
    LevelAndCharging,
}

/// <summary>The one HID collection a Razer model answers on. Interface and usage must match exactly, so a keyboard collection never does.</summary>
internal readonly record struct RazerControlCollection(int InterfaceNumber, ushort UsagePage, ushort Usage)
{
    /// <summary>MI_00, Generic Desktop Mouse: every model but the two below (docs/protocols/razer.md 2.2).</summary>
    public static RazerControlCollection Mouse { get; } = new(0, 0x0001, 0x0002);

    /// <summary>MI_03, Consumer Control: Basilisk V3 and Basilisk V3 35K.</summary>
    public static RazerControlCollection Consumer { get; } = new(3, 0x000C, 0x0001);

    public bool Matches(HidInterfaceInfo collection) =>
        collection.InterfaceNumber == InterfaceNumber && collection.UsagePage == UsagePage && collection.Usage == Usage;
}

/// <summary>
/// One Razer USB id and how it speaks (docs/protocols/razer.md sections 5 and 7). TransactionId: a wrong one gets no
/// reply at all. ReplyWait: openrazer's wait between the request and the reply read for this id.
/// </summary>
internal sealed record RazerModel(
    ushort ProductId,
    string Name,
    string Connection,
    byte TransactionId,
    int MaxDpi,
    IReadOnlyList<int> PollingRatesHz,
    TimeSpan ReplyWait,
    RazerBattery Battery)
{
    public RazerControlCollection Control { get; init; } = RazerControlCollection.Mouse;

    /// <summary>A few models answer the DPI stage read on another transaction id (spec 5.1).</summary>
    public byte DpiStagesTransactionId { get; init; } = TransactionId;

    /// <summary>Store byte of the current-DPI read: VARSTORE 0x01, or NOSTORE 0x00 on the DeathAdder V2.</summary>
    public byte DpiStore { get; init; } = 0x01;

    /// <summary>Ask the extended (HyperPolling) polling command first; the other one is the fallback.</summary>
    public bool PrefersExtendedPolling { get; init; }
}
