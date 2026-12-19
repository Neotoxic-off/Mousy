namespace Mousy.Core;

/// <summary>What a bento tile shows; its size on the grid follows from it (TileSpans).</summary>
public enum TileKind
{
    /// <summary>An on/off switch.</summary>
    Toggle,

    /// <summary>A slider and its value.</summary>
    Slider,

    /// <summary>Up to 4 segmented choices.</summary>
    ChoicesFew,

    /// <summary>5 to 8 segmented choices, such as polling rates.</summary>
    ChoicesSome,

    /// <summary>More than 8 segmented choices, such as the 16 debounce times.</summary>
    ChoicesMany,

    /// <summary>One line per DPI stage: radio, slider and number box.</summary>
    DpiStages,

    /// <summary>The onboard profile chips and the active profile's name box.</summary>
    Profiles,

    /// <summary>One menu per mouse button, in two columns when wide.</summary>
    Buttons,

    /// <summary>A feature Mousy cannot change: its state and the reason.</summary>
    Feature,

    /// <summary>Home: the mouse picture, name, firmware, active DPI and polling rate.</summary>
    DevicePicture,

    /// <summary>Home: the battery level.</summary>
    Battery,

    /// <summary>Home: the receiver, or the connection of a mouse without one.</summary>
    Receiver,

    /// <summary>Home: DPI stage and polling rate chips.</summary>
    QuickSettings,

    /// <summary>Home: a keyboard, a receiver alone or a mouse that could not be read, on one line.</summary>
    DeviceCard,
}

/// <summary>The size of each kind of tile on a grid of BentoGrid.MaxColumns columns: small for a switch, full width for a long row of choices.</summary>
public static class TileSpans
{
    /// <summary>Up to this many choices fit a one-column tile.</summary>
    public const int FewChoices = 4;

    /// <summary>Up to this many choices fit a two-column tile; more take the full width.</summary>
    public const int SomeChoices = 8;

    private static readonly TileSpan Small = new(1, 1);
    private static readonly TileSpan Wide = new(2, 1);
    private static readonly TileSpan Full = new(BentoGrid.MaxColumns, 1);
    private static readonly TileSpan Large = new(2, 2);

    private static readonly Dictionary<TileKind, TileSpan> Spans = new()
    {
        [TileKind.Toggle] = Small,
        [TileKind.Slider] = Wide,
        [TileKind.ChoicesFew] = Small,
        [TileKind.ChoicesSome] = Wide,
        [TileKind.ChoicesMany] = Full,
        [TileKind.DpiStages] = Full,
        [TileKind.Profiles] = Wide,
        [TileKind.Buttons] = Full,
        [TileKind.Feature] = Small,
        [TileKind.DevicePicture] = Large,
        [TileKind.Battery] = Small,
        [TileKind.Receiver] = Small,
        [TileKind.QuickSettings] = Wide,
        [TileKind.DeviceCard] = Full,
    };

    public static TileSpan Of(TileKind kind) => Spans[kind];

    /// <summary>The kind of a segmented choice tile, by how many choices it holds.</summary>
    public static TileKind ChoicesKindFor(int choiceCount) => choiceCount switch
    {
        <= FewChoices => TileKind.ChoicesFew,
        <= SomeChoices => TileKind.ChoicesSome,
        _ => TileKind.ChoicesMany,
    };
}
