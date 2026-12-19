namespace Mousy.Core;

public static partial class DeviceCatalog
{
    private const ushort LogitechVendorId = 0x046D;
    private const string LightspeedReceiver = "Lightspeed receiver";

    // A property, not a field: All, in another part of this class, reads it while the type initializes.

    /// <summary>
    /// The top-100 Logitech mice with a confirmed USB id (docs/protocols/top-100-mice.md, docs/protocols/logitech-hidpp.md
    /// sections 3.4 and 7): each wireless mouse is listed by its cable id, and its receiver where one is confirmed.
    /// Left out: models without a confirmed id (G305 receiver, Superlight 2c), and the PRO X3 Superstrike (C0A9, receiver
    /// C54F), whose HID++ collection is on page 0xFF43, which the family does not open.
    /// </summary>
    private static KnownDevice[] LogitechMice =>
    [
        Logitech(0xC0A8, "Logitech G Pro X2 Superstrike", WiredConnection),
        Logitech(0xC09B, "Logitech G Pro X Superlight 2", WiredConnection),
        Logitech(0xC54D, "Logitech G Pro X Superlight 2", $"{LightspeedReceiver}, shared with Superlight 2 DEX"),
        Logitech(0xC0A0, "Logitech G Pro X Superlight 2 DEX", WiredConnection),
        Logitech(0xC094, "Logitech G Pro X Superlight", WiredConnection),
        Logitech(0xC547, "Logitech G Pro X Superlight", LightspeedReceiver),
        Logitech(0xC09A, "Logitech G Pro 2 Lightspeed", WiredConnection),
        Logitech(0xC543, "Logitech G Pro 2 Lightspeed", LightspeedReceiver),
        Logitech(0xC088, "Logitech G Pro Wireless", WiredConnection),
        Logitech(0xC539, "Logitech Lightspeed receiver", $"{LightspeedReceiver} of the HERO-era mice"),
        Logitech(0xC087, "Logitech G703", WiredConnection),
        Logitech(0xC090, "Logitech G703 Hero", WiredConnection),
        Logitech(0xC086, "Logitech G903", WiredConnection),
        Logitech(0xC091, "Logitech G903 Hero", WiredConnection),
        Logitech(0xC098, "Logitech G502 X Lightspeed", WiredConnection),
        Logitech(0xC08B, "Logitech G502 Hero", WiredConnection),
        Logitech(0xC084, "Logitech G203 Prodigy", WiredConnection),
        Logitech(0xC092, "Logitech G203 Lightsync (shared with G102 Lightsync)", WiredConnection),
        Logitech(0xC09D, "Logitech G203", WiredConnection),
    ];

    // Read-only: the HID++ driver reads these and writes nothing until validated on a real Logitech mouse.
    private static KnownDevice Logitech(ushort productId, string name, string connection) =>
        new(LogitechVendorId, productId, name, DeviceKind.Mouse, connection,
        [
            new(DeviceFeature.DpiStages, FeatureState.NotValidated),
            new(DeviceFeature.PollingRate, FeatureState.NotValidated),
            new(DeviceFeature.Profiles, FeatureState.NotValidated),
        ]);
}
