using Mousy.Core;

namespace Mousy.Desktop.ViewModels;

internal sealed record ButtonActionChoice(string Label, ButtonAction Action);

/// <summary>The actions a button menu offers, in menu order. Offering a new action is one more row.</summary>
internal static class ButtonActionChoices
{
    // HID modifier bits.
    private const int Ctrl = 0x01;
    private const int Alt = 0x04;

    /// <summary>Codes are HID usages: keyboard page 07, consumer page 0C.</summary>
    public static IReadOnlyList<ButtonActionChoice> All { get; } =
    [
        Click("Left click", MouseButton.Left),
        Click("Right click", MouseButton.Right),
        Click("Middle click", MouseButton.Middle),
        Click("Back", MouseButton.Back),
        Click("Forward", MouseButton.Forward),
        Kind("DPI up", ButtonActionKind.DpiUp),
        Kind("DPI down", ButtonActionKind.DpiDown),
        Kind("DPI cycle", ButtonActionKind.DpiCycle),
        Kind("Next profile", ButtonActionKind.ProfileCycle),
        Kind("Next polling rate", ButtonActionKind.PollingCycle),
        Media("Media: play / pause", 0xCD),
        Media("Media: next track", 0xB5),
        Media("Media: previous track", 0xB6),
        Media("Media: volume up", 0xE9),
        Media("Media: volume down", 0xEA),
        Media("Media: mute", 0xE2),
        Key("Key: Enter", 0x28),
        Key("Key: Escape", 0x29),
        Key("Key: Space", 0x2C),
        Key("Key: Tab", 0x2B),
        Key("Key: Page up", 0x4B),
        Key("Key: Page down", 0x4E),
        Key("Key: F13", 0x68),
        Key("Key: Ctrl+C (copy)", 0x06, Ctrl),
        Key("Key: Ctrl+V (paste)", 0x19, Ctrl),
        Key("Key: Ctrl+Z (undo)", 0x1D, Ctrl),
        Key("Key: Alt+Tab", 0x2B, Alt),
        Kind("Disabled", ButtonActionKind.Disabled),
    ];

    /// <summary>The menu for a button: the listed actions, with the current one first when the list lacks it.</summary>
    public static IReadOnlyList<ButtonActionChoice> For(ButtonAction current) =>
        All.Any(choice => choice.Action == current) ? All : [new(DeviceText.UnlistedActionOf(current), current), .. All];

    /// <summary>Other actions (macros, double click...) are shown, never sent.</summary>
    public static bool CanAssign(ButtonAction action) => action.Kind != ButtonActionKind.Other;

    private static ButtonActionChoice Click(string label, MouseButton button) => new(label, new ButtonAction(ButtonActionKind.MouseButton, (int)button));

    private static ButtonActionChoice Kind(string label, ButtonActionKind kind) => new(label, new ButtonAction(kind));

    private static ButtonActionChoice Media(string label, int usage) => new(label, new ButtonAction(ButtonActionKind.Consumer, usage));

    private static ButtonActionChoice Key(string label, int usage, int modifiers = 0) => new(label, new ButtonAction(ButtonActionKind.Keyboard, usage, modifiers));
}
