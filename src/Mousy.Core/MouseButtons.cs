namespace Mousy.Core;

/// <summary>The physical buttons of a mouse that can be remapped.</summary>
public enum MouseButton
{
    Left,
    Right,
    Middle,
    Back,
    Forward,
}

public enum ButtonActionKind
{
    Disabled,
    MouseButton,
    Keyboard,
    Consumer,
    DpiUp,
    DpiDown,
    DpiCycle,
    ProfileCycle,
    PollingCycle,

    /// <summary>An action the device reports but Mousy does not assign (macro, double click, ...).</summary>
    Other,
}

/// <summary>
/// What a button does. MouseButton: Code is a MouseButton value (the click it sends). Keyboard: Code is the HID keyboard usage and Modifiers
/// the HID modifier bits (1 Ctrl, 2 Shift, 4 Alt, 8 Windows). Consumer: Code is the HID consumer usage (0xCD play/pause).
/// Other: Code is the device's own action type. The other kinds carry no value.
/// </summary>
public readonly record struct ButtonAction(ButtonActionKind Kind, int Code = 0, int Modifiers = 0);

public readonly record struct ButtonBinding(MouseButton Button, ButtonAction Action);
