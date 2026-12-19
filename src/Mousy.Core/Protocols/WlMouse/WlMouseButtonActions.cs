namespace Mousy.Core.Protocols.WlMouse;

/// <summary>One action type on the wire: what it accepts, its data bytes, and how a read is turned back into it.</summary>
internal sealed record WlMouseButtonAction(
    ButtonActionKind Kind,
    byte Type,
    Func<ButtonAction, bool> Accepts,
    Func<ButtonAction, byte[]> Encode,
    Func<byte[], ButtonAction?> Decode);

/// <summary>Button action codec, docs/protocols/wlmouse.md section 4.10. A new action is one more row.</summary>
internal static class WlMouseButtonActions
{
    private const byte DpiType = 0x07;

    // Profile and polling-rate cycles take the argument 03 (beast-x-v2.ts:286-465).
    private const byte CycleArgument = 0x03;

    // Reply payload: profile, button, 00, type, data length, then the data.
    private const int TypeIndex = 3;
    private const int DataIndex = 5;

    /// <summary>
    /// The actions Mousy reads and writes. Double click, lift-off cycle, DPI lock, DPI cycle-down and macros
    /// (blocked, they need macro flash) read as Other and are never written.
    /// </summary>
    public static IReadOnlyList<WlMouseButtonAction> Supported { get; } =
    [
        Fixed(ButtonActionKind.Disabled, 0x00),
        new(
            ButtonActionKind.MouseButton,
            0x01,
            action => Enum.IsDefined((MouseButton)action.Code) && action.Modifiers == 0,
            action => [IdOf((MouseButton)action.Code)],
            data => data.Length >= 1 && ButtonOf(data[0]) is { } button ? new ButtonAction(ButtonActionKind.MouseButton, (int)button) : null),
        new(
            ButtonActionKind.Keyboard,
            0x04,
            action => action.Code is >= 1 and <= byte.MaxValue && action.Modifiers is >= 0 and <= byte.MaxValue,
            action => [(byte)action.Modifiers, (byte)action.Code],
            data => data.Length >= 2 && data[1] != 0 ? new ButtonAction(ButtonActionKind.Keyboard, data[1], data[0]) : null),
        new(
            ButtonActionKind.Consumer,
            0x05,
            action => action.Code is >= 1 and <= ushort.MaxValue && action.Modifiers == 0,
            action => [(byte)(action.Code >> 8), (byte)action.Code],
            data => data.Length >= 2 && (data[0] | data[1]) != 0 ? new ButtonAction(ButtonActionKind.Consumer, (data[0] << 8) | data[1]) : null),
        Fixed(ButtonActionKind.DpiUp, DpiType, 0x01),
        Fixed(ButtonActionKind.DpiDown, DpiType, 0x02),
        Fixed(ButtonActionKind.DpiCycle, DpiType, 0x06),
        Fixed(ButtonActionKind.ProfileCycle, 0x08, CycleArgument),
        Fixed(ButtonActionKind.PollingCycle, 0x0D, CycleArgument),
    ];

    /// <summary>The read reply; an action no row decodes is Other, with the wire type as its code.</summary>
    public static ButtonAction Decode(byte[] payload)
    {
        WlMouseProtocol.RequireLength(payload, DataIndex, "button action");
        byte type = payload[TypeIndex];
        byte[] data = payload[DataIndex..];
        return Supported.Where(row => row.Type == type).Select(row => row.Decode(data)).FirstOrDefault(action => action is not null)
            ?? new ButtonAction(ButtonActionKind.Other, type);
    }

    /// <summary>Type, data length, then the data, as the write sends them after profile, button and 00.</summary>
    public static byte[] Encode(ButtonAction action)
    {
        WlMouseButtonAction row = Supported.FirstOrDefault(candidate => candidate.Kind == action.Kind && candidate.Accepts(action))
            ?? throw new ArgumentOutOfRangeException(nameof(action), action, "WLMOUSE cannot assign this action to a button.");
        byte[] data = row.Encode(action);
        return [row.Type, (byte)data.Length, .. data];
    }

    /// <summary>Button ids on the wire: Left 1, Right 2, Middle 3, Back 4, Forward 5.</summary>
    public static byte IdOf(MouseButton button) => (byte)((int)button + 1);

    // Scroll up 16 and down 17 are action targets Mousy does not offer: they read as Other.
    private static MouseButton? ButtonOf(byte id) => Enum.IsDefined((MouseButton)(id - 1)) ? (MouseButton)(id - 1) : null;

    private static WlMouseButtonAction Fixed(ButtonActionKind kind, byte type, params byte[] data) => new(
        kind,
        type,
        action => action.Code == 0 && action.Modifiers == 0,
        _ => data,
        received => received.AsSpan().StartsWith(data) ? new ButtonAction(kind) : null);
}
