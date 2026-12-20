namespace Mousy.Core.Protocols.WlMouse;

/// <summary>WLMOUSE receivers and mice speaking the CompX page/command protocol over feature report 0.</summary>
public sealed class WlMouseDriver : IMouseDriver
{
    private const int DefaultAttempts = 12;

    // OpenMouse reads optional receiver data with 2 attempts (hid.ts:124, 139).
    private const int OptionalAttempts = 2;
    private const int FastRetries = 3;
    private const int MaxDpiStages = 6;
    private static readonly TimeSpan ReplyDelay = TimeSpan.FromMilliseconds(30);
    private static readonly TimeSpan WakeDelay = TimeSpan.FromMilliseconds(300);

    private readonly GuardedTransport _transport;
    private readonly bool _isWireless;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly MouseLimits _limits;
    private readonly IReadOnlySet<DeviceFeature>? _listedFeatures;
    private readonly SemaphoreSlim _oneCommandAtATime = new(1, 1);

    /// <summary>
    /// writableFeatures: the features validated on this USB id, the only ones whose writes pass the allowlist.
    /// isWireless: the device is a receiver; a wired mouse has no receiver to read or set.
    /// limits: this model's DPI range and polling rates; null means WLMOUSE's.
    /// listedFeatures: the catalog features of this model, the only optional settings read; null reads them all.
    /// </summary>
    public WlMouseDriver(
        IHidTransport transport,
        IReadOnlySet<DeviceFeature> writableFeatures,
        bool isWireless,
        Func<TimeSpan, CancellationToken, Task> delay,
        MouseLimits? limits = null,
        IReadOnlySet<DeviceFeature>? listedFeatures = null)
    {
        ArgumentNullException.ThrowIfNull(writableFeatures);
        _transport = new GuardedTransport(transport, new WlMouseCommandPolicy(writableFeatures), writableFeatures.Count > 0);
        _isWireless = isWireless;
        _delay = delay;
        _limits = limits ?? WlMouseProtocol.Limits;
        _listedFeatures = listedFeatures;
    }

    /// <summary>The configuration collection: vendor-defined, feature report 0 of 64 data bytes.</summary>
    public static bool IsConfigInterface(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.IsVendorDefined && collection.FeatureReportLength == WlMouseProtocol.ReportLength;
    }

    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        // The first read tells whether the mouse is awake; Unsupported here would be a broken device, not a sleeping one.
        Reply? firmwareReply = await ExchangeReplyAsync(WlMouseProtocol.ReadFirmware, [], DefaultAttempts, cancellationToken).ConfigureAwait(false);
        if (firmwareReply is null)
        {
            return null;
        }

        string? firmware = WlMouseProtocol.DecodeFirmware(firmwareReply.Payload);
        BatteryStatus battery = WlMouseProtocol.DecodeBattery(await ExchangeAsync(WlMouseProtocol.ReadBattery, [], cancellationToken).ConfigureAwait(false));

        byte profile = await ReadProfileAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DpiStage> stages = await ReadDpiStagesAsync(profile, cancellationToken).ConfigureAwait(false);
        int activeStage = await ReadActiveStageAsync(profile, stages.Count, cancellationToken).ConfigureAwait(false);
        int pollingRate = await ReadPollingRateAsync(profile, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SettingStatus> settings = await ReadSettingsAsync(
            WlMouseProtocol.Settings.Where(setting => !setting.IsReceiverSetting && IsListed(setting.Feature)), profile, cancellationToken).ConfigureAwait(false);

        return new MouseStatus(firmware, battery, stages, activeStage, pollingRate, _limits, settings)
        {
            Profiles = IsListed(DeviceFeature.Profiles) ? await ReadProfilesAsync(profile, cancellationToken).ConfigureAwait(false) : null,
            Buttons = IsListed(DeviceFeature.ButtonRemap) ? await ReadButtonsAsync(profile, cancellationToken).ConfigureAwait(false) : [],
        };
    }

    public async Task<ReceiverStatus?> ReadReceiverAsync(CancellationToken cancellationToken)
    {
        if (!_isWireless)
        {
            return null;
        }

        // Optional, like every receiver read (spec 3.7 and 4.1): a silent receiver still gets its tile.
        Reply? firmwareReply = await ExchangeReplyAsync(WlMouseProtocol.ReadReceiverFirmware, [], OptionalAttempts, cancellationToken).ConfigureAwait(false);
        string? firmware = firmwareReply?.Status == ReplyStatus.Ok ? WlMouseProtocol.DecodeFirmware(firmwareReply.Payload) : null;
        ushort? pairedProduct = await ReadPairedProductAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SettingStatus> settings = await ReadSettingsAsync(
            WlMouseProtocol.Settings.Where(setting => setting.IsReceiverSetting && IsListed(setting.Feature)), profile: 0, cancellationToken).ConfigureAwait(false);
        return new ReceiverStatus(firmware, pairedProduct, settings);
    }

    // Other CompX brands may not answer WLMOUSE-only commands at all, so only the model's catalog features are read.
    private bool IsListed(DeviceFeature feature) => _listedFeatures?.Contains(feature) ?? true;

    /// <summary>Features this driver writes; the catalog may mark no other feature Editable for a WLMOUSE device.</summary>
    public static IReadOnlySet<DeviceFeature> WritableFeatures { get; } = new HashSet<DeviceFeature>(WlMouseProtocol.Writes.Keys);

    public async Task SetSettingAsync(DeviceFeature feature, int value, CancellationToken cancellationToken)
    {
        WlMouseSetting setting = WlMouseProtocol.Settings.FirstOrDefault(candidate => candidate.Feature == feature)
            ?? throw new NotSupportedException($"WLMOUSE has no {feature} setting.");
        if (!setting.Choices.Contains(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, $"WLMOUSE {feature} accepts only {string.Join(", ", setting.Choices)}.");
        }

        if (setting.IsReceiverSetting && !_isWireless)
        {
            throw new NotSupportedException($"A wired WLMOUSE has no receiver, so no {feature}.");
        }

        byte profile = setting.PerProfile ? await ReadProfileAsync(cancellationToken).ConfigureAwait(false) : (byte)0;
        if (await ReadSettingAsync(setting, profile, cancellationToken).ConfigureAwait(false) == value)
        {
            return;
        }

        byte[] args = setting.PerProfile ? [profile, .. setting.Encode(value)] : setting.Encode(value);
        _ = await ExchangeAsync(setting.Write, args, cancellationToken).ConfigureAwait(false);

        int stored = await ReadSettingAsync(setting, profile, cancellationToken).ConfigureAwait(false);
        if (stored != value)
        {
            throw new InvalidDataException($"WLMOUSE kept {feature} at {stored} after writing {value}.");
        }
    }

    public async Task SetDpiStagesAsync(IReadOnlyList<int> dpiPerStage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dpiPerStage);
        foreach (int dpi in dpiPerStage)
        {
            WlMouseProtocol.RequireValidDpi(dpi, _limits);
        }

        byte profile = await ReadProfileAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DpiStage> stages = await ReadDpiStagesAsync(profile, cancellationToken).ConfigureAwait(false);
        if (dpiPerStage.Count != stages.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(dpiPerStage), dpiPerStage.Count, $"WLMOUSE has {stages.Count} DPI stages; the stage count cannot be changed here.");
        }

        DpiStage[] updated = [.. dpiPerStage.Select(dpi => new DpiStage(dpi, dpi))];
        if (stages.SequenceEqual(updated))
        {
            return;
        }

        // The firmware only takes the whole table in one packet.
        byte[] args = WlMouseProtocol.EncodeDpiStages(profile, updated);
        _ = await ExchangeAsync(WlMouseProtocol.WriteDpiStages with { Length = (byte)args.Length }, args, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<DpiStage> stored = await ReadDpiStagesAsync(profile, cancellationToken).ConfigureAwait(false);
        if (!stored.SequenceEqual(updated))
        {
            throw new InvalidDataException("WLMOUSE did not keep the DPI stages that were written.");
        }
    }

    public async Task SetActiveDpiStageAsync(int stageIndex, CancellationToken cancellationToken)
    {
        byte profile = await ReadProfileAsync(cancellationToken).ConfigureAwait(false);
        int stageCount = (await ReadDpiStagesAsync(profile, cancellationToken).ConfigureAwait(false)).Count;
        if (stageIndex < 0 || stageIndex >= stageCount)
        {
            throw new ArgumentOutOfRangeException(nameof(stageIndex), stageIndex, $"WLMOUSE has {stageCount} DPI stages.");
        }

        if (await ReadActiveStageAsync(profile, stageCount, cancellationToken).ConfigureAwait(false) == stageIndex)
        {
            return;
        }

        // Stages are 1-based on the wire.
        _ = await ExchangeAsync(WlMouseProtocol.WriteActiveDpiStage, [profile, (byte)(stageIndex + 1)], cancellationToken).ConfigureAwait(false);

        int stored = await ReadActiveStageAsync(profile, stageCount, cancellationToken).ConfigureAwait(false);
        if (stored != stageIndex)
        {
            throw new InvalidDataException($"WLMOUSE stayed on DPI stage {stored + 1} after selecting stage {stageIndex + 1}.");
        }
    }

    public async Task SetPollingRateAsync(int hertz, CancellationToken cancellationToken)
    {
        if (!_limits.PollingRatesHz.Contains(hertz))
        {
            throw new ArgumentOutOfRangeException(nameof(hertz), hertz, $"This CompX link accepts only {string.Join(", ", _limits.PollingRatesHz)} Hz.");
        }

        byte code = WlMouseProtocol.EncodePollingRate(hertz);
        byte profile = await ReadProfileAsync(cancellationToken).ConfigureAwait(false);
        if (await ReadPollingRateAsync(profile, cancellationToken).ConfigureAwait(false) == hertz)
        {
            return;
        }

        _ = await ExchangeAsync(WlMouseProtocol.WritePollingRate, [profile, code], cancellationToken).ConfigureAwait(false);

        int stored = await ReadPollingRateAsync(profile, cancellationToken).ConfigureAwait(false);
        if (stored != hertz)
        {
            throw new InvalidDataException($"WLMOUSE kept {stored} Hz after writing {hertz} Hz.");
        }
    }

    public async Task SetActiveProfileAsync(int profile, CancellationToken cancellationToken)
    {
        if (profile is < 1 or > WlMouseProtocol.MaxProfiles)
        {
            throw new ArgumentOutOfRangeException(nameof(profile), profile, $"WLMOUSE profiles are numbered 1 to {WlMouseProtocol.MaxProfiles}.");
        }

        int count = WlMouseProtocol.DecodeProfileCount(await ExchangeAsync(WlMouseProtocol.ReadProfileCount, [], cancellationToken).ConfigureAwait(false))
            ?? throw new InvalidDataException($"WLMOUSE reported no profile count from 1 to {WlMouseProtocol.MaxProfiles}.");
        if (profile > count)
        {
            throw new ArgumentOutOfRangeException(nameof(profile), profile, $"WLMOUSE has {count} profiles.");
        }

        await WriteVerifiedAsync<int>(
            profile,
            async () => await ReadProfileAsync(cancellationToken).ConfigureAwait(false),
            () => ExchangeAsync(WlMouseProtocol.WriteActiveProfile, [(byte)profile], cancellationToken),
            "the active profile").ConfigureAwait(false);
    }

    public async Task SetProfileNameAsync(string name, CancellationToken cancellationToken)
    {
        WlMouseProtocol.RequireProfileName(name);
        byte profile = await ReadProfileAsync(cancellationToken).ConfigureAwait(false);

        // Written in the encoding the name already has, so restoring a factory name gives back the same bytes.
        byte[] current = await ExchangeAsync(WlMouseProtocol.ReadProfileName, [profile], cancellationToken).ConfigureAwait(false);
        byte[] encoded = WlMouseProtocol.EncodeProfileName(name, WlMouseProtocol.ProfileNameEncodingOf(current));
        byte[] args = [profile, (byte)encoded.Length, .. encoded];
        await WriteVerifiedAsync(
            name,
            () => ReadProfileNameAsync(profile, cancellationToken),
            () => ExchangeAsync(WlMouseProtocol.WriteProfileName with { Length = (byte)args.Length }, args, cancellationToken),
            $"the name of profile {profile}").ConfigureAwait(false);
    }

    public async Task SetButtonActionAsync(MouseButton button, ButtonAction action, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(button))
        {
            throw new ArgumentOutOfRangeException(nameof(button), button, "WLMOUSE remaps the left, right, middle, back and forward buttons only.");
        }

        byte[] encoded = WlMouseButtonActions.Encode(action);
        byte profile = await ReadProfileAsync(cancellationToken).ConfigureAwait(false);
        byte[] args = [profile, WlMouseButtonActions.IdOf(button), 0x00, .. encoded];
        await WriteVerifiedAsync(
            action,
            () => ReadButtonActionAsync(profile, button, cancellationToken),
            () => ExchangeAsync(WlMouseProtocol.WriteButtonAction with { Length = (byte)args.Length }, args, cancellationToken),
            $"the {button} button").ConfigureAwait(false);
    }

    public void Dispose()
    {
        _transport.Dispose();
        _oneCommandAtATime.Dispose();
    }

    // Read, skip when already set, write, read back: a value the device did not keep is an error.
    private static async Task WriteVerifiedAsync<T>(T value, Func<Task<T>> read, Func<Task> write, string what)
    {
        if (EqualityComparer<T>.Default.Equals(await read().ConfigureAwait(false), value))
        {
            return;
        }

        await write().ConfigureAwait(false);

        T stored = await read().ConfigureAwait(false);
        if (!EqualityComparer<T>.Default.Equals(stored, value))
        {
            throw new InvalidDataException($"WLMOUSE kept {what} at {stored} after writing {value}.");
        }
    }

    // Optional like the vendor app's reads (hid.ts:128-130): a mouse that does not answer the count has no profiles to show,
    // and one that does not answer a name shows none.
    private async Task<ProfileStatus?> ReadProfilesAsync(byte active, CancellationToken cancellationToken)
    {
        Reply? countReply = await ExchangeReplyAsync(WlMouseProtocol.ReadProfileCount, [], OptionalAttempts, cancellationToken).ConfigureAwait(false);
        if (countReply?.Status != ReplyStatus.Ok || WlMouseProtocol.DecodeProfileCount(countReply.Payload) is not { } count)
        {
            return null;
        }

        List<string> names = [];
        for (int profile = 1; profile <= count; profile++)
        {
            Reply? reply = await ExchangeReplyAsync(WlMouseProtocol.ReadProfileName, [(byte)profile], OptionalAttempts, cancellationToken).ConfigureAwait(false);
            if (reply?.Status != ReplyStatus.Ok)
            {
                return new ProfileStatus(active, count, [], WlMouseProtocol.MaxProfileNameBytes);
            }

            names.Add(WlMouseProtocol.DecodeProfileName(reply.Payload));
        }

        return new ProfileStatus(active, count, names, WlMouseProtocol.MaxProfileNameBytes);
    }

    private async Task<string> ReadProfileNameAsync(byte profile, CancellationToken cancellationToken) =>
        WlMouseProtocol.DecodeProfileName(await ExchangeAsync(WlMouseProtocol.ReadProfileName, [profile], cancellationToken).ConfigureAwait(false));

    // Optional too (hid.ts:179-180): a button the mouse does not answer for is left out.
    private async Task<IReadOnlyList<ButtonBinding>> ReadButtonsAsync(byte profile, CancellationToken cancellationToken)
    {
        List<ButtonBinding> bindings = [];
        foreach (MouseButton button in Enum.GetValues<MouseButton>())
        {
            Reply? reply = await ExchangeReplyAsync(WlMouseProtocol.ReadButtonAction, ButtonReadArgs(profile, button), OptionalAttempts, cancellationToken).ConfigureAwait(false);
            if (reply?.Status == ReplyStatus.Ok)
            {
                bindings.Add(new ButtonBinding(button, WlMouseButtonActions.Decode(reply.Payload)));
            }
        }

        return bindings;
    }

    private async Task<ButtonAction> ReadButtonActionAsync(byte profile, MouseButton button, CancellationToken cancellationToken) =>
        WlMouseButtonActions.Decode(await ExchangeAsync(WlMouseProtocol.ReadButtonAction, ButtonReadArgs(profile, button), cancellationToken).ConfigureAwait(false));

    private static byte[] ButtonReadArgs(byte profile, MouseButton button) => [profile, WlMouseButtonActions.IdOf(button), .. WlMouseProtocol.ReadButtonActionTail];

    // Profile-scoped commands must address the running profile, or the firmware ignores them.
    private async Task<byte> ReadProfileAsync(CancellationToken cancellationToken) =>
        (byte)WlMouseProtocol.DecodeActiveProfile(await ExchangeAsync(WlMouseProtocol.ReadActiveProfile, [], cancellationToken).ConfigureAwait(false));

    private async Task<IReadOnlyList<DpiStage>> ReadDpiStagesAsync(byte profile, CancellationToken cancellationToken) =>
        WlMouseProtocol.DecodeDpiStages(await ExchangeAsync(WlMouseProtocol.ReadDpiStages, [profile, MaxDpiStages], cancellationToken).ConfigureAwait(false));

    private async Task<int> ReadActiveStageAsync(byte profile, int stageCount, CancellationToken cancellationToken) =>
        WlMouseProtocol.DecodeActiveDpiStage(await ExchangeAsync(WlMouseProtocol.ReadActiveDpiStage, [profile], cancellationToken).ConfigureAwait(false), stageCount);

    // A model without a setting answers "unsupported" and the setting is left out. A receiver without a screen may not
    // answer screen commands at all, so those get few attempts and silence also means "no such setting".
    private async Task<IReadOnlyList<SettingStatus>> ReadSettingsAsync(IEnumerable<WlMouseSetting> settings, byte profile, CancellationToken cancellationToken)
    {
        List<SettingStatus> statuses = [];
        foreach (WlMouseSetting setting in settings)
        {
            int attempts = setting.IsReceiverSetting ? OptionalAttempts : DefaultAttempts;
            Reply? reply = await ExchangeReplyAsync(setting.Read, ReadArgs(setting, profile), attempts, cancellationToken).ConfigureAwait(false);
            if (reply is null && !setting.IsReceiverSetting)
            {
                throw NoAnswer(setting.Read);
            }

            if (reply?.Status == ReplyStatus.Ok)
            {
                statuses.Add(new SettingStatus(setting.Feature, setting.Decode(reply.Payload), setting.Choices));
            }
        }

        return statuses;
    }

    private async Task<int> ReadSettingAsync(WlMouseSetting setting, byte profile, CancellationToken cancellationToken) =>
        setting.Decode(await ExchangeAsync(setting.Read, ReadArgs(setting, profile), cancellationToken).ConfigureAwait(false));

    private static byte[] ReadArgs(WlMouseSetting setting, byte profile) => setting.PerProfile ? [profile, .. setting.ReadArgs] : setting.ReadArgs;

    private async Task<ushort?> ReadPairedProductAsync(CancellationToken cancellationToken)
    {
        Reply? reply = await ExchangeReplyAsync(
            WlMouseProtocol.ReadPairedProduct, WlMouseProtocol.ReadPairedProductArgs, OptionalAttempts, cancellationToken).ConfigureAwait(false);
        return reply?.Status == ReplyStatus.Ok ? WlMouseProtocol.DecodePairedProduct(reply.Payload) : null;
    }

    private async Task<int> ReadPollingRateAsync(byte profile, CancellationToken cancellationToken) =>
        WlMouseProtocol.DecodePollingRate(await ExchangeAsync(WlMouseProtocol.ReadPollingRate, [profile], cancellationToken).ConfigureAwait(false));

    private async Task<byte[]> ExchangeAsync(Command command, byte[] args, CancellationToken cancellationToken)
    {
        Reply reply = await ExchangeReplyAsync(command, args, DefaultAttempts, cancellationToken).ConfigureAwait(false)
            ?? throw NoAnswer(command);
        return reply.Status == ReplyStatus.Ok
            ? reply.Payload
            : throw new InvalidDataException($"WLMOUSE answered 'unsupported' to page 0x{command.Page:X2} code 0x{command.Code:X2}, which this device must support.");
    }

    /// <summary>The first Ok or Unsupported reply; null when the device never answered.</summary>
    private async Task<Reply?> ExchangeReplyAsync(Command command, byte[] args, int attempts, CancellationToken cancellationToken)
    {
        byte[] request = WlMouseProtocol.BuildRequest(command, args);
        await _oneCommandAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                Reply? reply = await SendOnceAsync(request, command, cancellationToken).ConfigureAwait(false);
                if (reply?.Status is ReplyStatus.Ok or ReplyStatus.Unsupported)
                {
                    return reply;
                }

                // A sleeping mouse needs the longer delay for the receiver to wake it.
                await _delay(attempt < FastRetries ? ReplyDelay : WakeDelay, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _ = _oneCommandAtATime.Release();
        }

        return null;
    }

    private static DeviceNotRespondingException NoAnswer(Command command) =>
        new($"WLMOUSE did not answer page 0x{command.Page:X2} code 0x{command.Code:X2}: the mouse may be asleep or out of range.");

    private async Task<Reply?> SendOnceAsync(byte[] request, Command command, CancellationToken cancellationToken)
    {
        await _transport.SetFeatureAsync(request, cancellationToken).ConfigureAwait(false);
        await _delay(ReplyDelay, cancellationToken).ConfigureAwait(false);
        byte[] response = await _transport.GetFeatureAsync(WlMouseProtocol.ReportId, cancellationToken).ConfigureAwait(false);
        return WlMouseProtocol.ParseReply(response, command);
    }
}
