# Report-8 flash family (Pulsar, VXE / ATK, G-Wolves, GravaStar) — read-only in Mousy

Desk study, 2026-12-19. No device of this family was contacted. Mousy reads only; every write is refused before it is
sent (`Report8CommandPolicy`, `Report8Driver`, `src/Mousy.Core/Protocols/Report8/`).

## 1. Sources

| Short name | Reference | Version | License |
|---|---|---|---|
| OM | OpenMouse `mouse-protocol` https://github.com/OpenMouse-Project/mouse-protocol: `src/pulsar/index.ts`, `src/gwolves/index.ts`, `src/atk/index.ts`, `src/drivers/pulsar/pulsar-hid.ts`, `src/drivers/gwolves/hid.ts` and `products.ts`, `src/drivers/atk/hid.ts` and `products.ts`, `src/drivers/gravastar/` | commit `69cc6b9d` (2026-12-16) | AGPL-3.0 (codecs ported with attribution) |
| CAP | OM `captures/vxe-r1-pro/receiver-atk-hub.txt`: ATK HUB driving a VXE R1 Pro (firmware 1.20) through its `3554:F58A` receiver | same commit | AGPL-3.0 |
| CAPX | OM `captures/atk-x1-pro-max/receiver.json`: OpenMouse reading, then writing and restoring, an ATK X1 Pro Max | same commit | AGPL-3.0 |
| LH | linux-hardware.org, `usb:3710-3414` ("Pulsar X2 CrazyLight") and `usb:3710-5406` ("Pulsar 8Kdx Dongle") | read 2026-12-19 | data |

libratbag (`f77322f`) has no device file for vendors `3710`, `3554` or `33E4`.

OM marks the G-Wolves path as checked on hardware (HTX Ultra `33E4:5618` and the `33E4:3854` receiver, `src/gwolves/index.ts`
lines 17-22). The CAP frames are Mousy's test vectors (`tests/Mousy.Core.Tests/Report8Tests.cs`).

## 2. Transport

- Output and input report `0x08` on a vendor-defined collection (G-Wolves: usage page `0xFF02`, `src/drivers/gwolves/hid.ts`
  `isSupported`). Mousy opens the first vendor-defined collection whose input and output reports are both 17 bytes (report
  ID + 16) through `IHidOpener.OpenReports`. No new opener method.
- Frame (after the report ID): `command, status, address high, address low, length, data[10], checksum`. The checksum makes
  the report ID plus the 16 bytes sum to `0x55` (OM `pulsar/index.ts` lines 36-40). Replies use the same frame; status `0`
  is success.
- Every value in flash is followed by a check byte, `0x55` minus the value. A DPI stage record is
  `x, y, flags, check`, with the four bytes summing to `0x55`.
- One request at a time; the reply is the first input report with the same command (and, for a flash read, the same
  address and length). Timeout 1.2 s (OM `pulsar-hid.ts` `exchange`). A report starting with `0x0A` is a mouse notification
  (OM `gwolves/index.ts` line 61) and never matches.
- No handshake: OM's ATK and G-Wolves drivers read with no `0x01` or `0x03` first (CAPX trace, `gwolves/hid.ts`
  `readStatus`).

## 3. Commands Mousy reads

| Cmd | Request | Reply data | Mousy | Source |
|---|---|---|---|---|
| `0x08` | flash `0x0000`, 6 bytes | polling code, stage count, active stage (0-based), each with its check byte | polling Hz, stage count (1-8), active stage | OM `PULSAR_FLASH`, `GWOLVES_ADDRESS`; CAP `08 00 00 00 0a 01 54 04 51 03 52 …` |
| `0x08` | flash `0x000C + 4 × stage`, 4 bytes | DPI record | `DpiStage(x, y)` | OM `pulsar/index.ts` lines 66-78; CAP `07 07 00 47` = 400 DPI |
| `0x08` | flash `0x000A`, 2 bytes | lift-off code | `3` 0.7 mm, `1` 1 mm, `2` 2 mm | OM `teevolutionDecodeLiftOff` |
| `0x08` | flash `0x00A9`, 4 bytes | debounce ms, Motion Sync 0/1 | debounce 0-15, Motion Sync | OM `PULSAR_FLASH`; CAP `04 51 00 55` |
| `0x04` | — | percent, charging (1), voltage | battery; percent above 100 is unknown | OM `gwolvesParseBattery`; CAP `14 00 0d fa` = 20 % |
| `0x12` | — | major, minor | firmware `major.minor` (minor in hex) | OM `pulsar-hid.ts` `decodeVersion`; CAP `01 20` = 1.20 |
| `0x1D` | — | major, minor | receiver firmware, receivers only | OM `getDongleVersion`; CAP: a status `01` reply on F58A (no firmware) |

Polling codes: `8` 125, `4` 250, `2` 500, `1` 1000, `16` 2000, `32` 4000, `64` 8000 Hz (OM `gwolvesDecodePollingRate`).
Any other code is invalid data.

DPI per axis (flags: x in the low nibble, y in the high nibble; bits 2-3 extend the value byte, `code = bits<<8 | byte`):

- Ten-step (Pulsar vendor `3710`): bit 1 clear `(code + 1) × 10`, bit 1 set `10050 + code × 50`; bit 0 doubles
  (OM `pulsarDecodeDpi`, `atkDecodeDpiAxis`).
- Fifty-step (G-Wolves, GravaStar, VGN-made receivers): `(code + 1) × 50`, bits 0 and 1 each double (OM
  `teevolutionDecodeDpi`; G-Wolves never sets them, `gwolvesDecodeDpi`).
- PAW3395SE (VXE R1 SE family): the value byte is a code from 1 to 235 minus 35 skipped codes; the n-th valid code is
  `n × 50`; bit 1 doubles above 5,000 (OM `src/atk/index.ts` lines 63-69 and 148-155).

The policy also requires the unused bytes to be zero and refuses any flash read past `0x00B9`, the end of the settings
block OM reads (`PULSAR_FLASH.performanceTime + 2`).

## 4. Not read

Sleep time (`0xAD`), angle snapping (`0xAF`), ripple control (`0xB1`), performance mode (`0xB5`), the button table, the
profile (`0x0E`), receiver lighting (`0x15`), signal strength (`0x2B`) and the model id (`0x10`, or the `0x01` handshake
reply on Pulsar). Mousy has no use for them yet, so the policy refuses them too.

## 5. Never sent

Every one of these is `Forbidden` in `Report8CommandPolicy`, as is any command not in section 3:

| Cmd | Meaning | Why | Source |
|---|---|---|---|
| `0x07` | write flash at any address | every setting write is a raw flash write | OM `PULSAR_COMMAND.writeFlashData` |
| `0x01` | "encryption data" handshake | meaning unknown; Pulsar's driver sends random bytes | OM `pulsar-hid.ts` `readDeviceInfo` |
| `0x03` | host control on/off, mouse online | changes receiver state; its reply carries the radio identity (CAP header) | OM `setDeviceOnline`, `ATK_COMPX_COMMAND` |
| `0x05`, `0x06`, `0x13` | pairing, pairing result / macro key, leave pairing | pairing | OM `src/atk/index.ts` lines 357-370 |
| `0x09` | restore factory settings | factory reset | same |
| `0x0D` | enter USB upgrade mode | DFU | same |
| `0x0F` | set current profile | write | same |
| `0x14` | receiver lighting write | write | OM `PULSAR_COMMAND.setDongleRgb` |
| `0x2E` | sensor calibration | write | OM `GWOLVES_COMMAND.calibrate` |
| `0x5A`, `0x5B` | upgrade error / status reports | firmware upgrade | OM `src/atk/index.ts` lines 368-369 |
| `0x17` | unknown (ATK HUB sends it) | meaning unknown | CAP |

## 6. Ids and limits

Only models with hardware proof are in the catalog (user rule, 2026-12-20: a hardware test record or a USB capture of that
model; a vendor table or a bare id is not proof).

| Model | USB id | Link | DPI format | Limits | Source | Proof |
|---|---|---|---|---|---|---|
| VXE Dragonfly R1 SE+ | `3554:F58F` | cable | PAW3395SE | 200-18,000 DPI, 250-1,000 Hz | OM `drivers/atk/hid.ts` lines 88-89, `ATK_SENSORS`, `ATK_VXE_R1_POLLING_RATES` | OM `drivers/atk/products.ts:89` (`"2,32"` R1 SE+, `verified: true`), `hid.ts:2278-2281` (verified wired transport) |
| VXE Dragonfly R1 SE+ | `3554:F58E` | receiver | PAW3395SE | same | same | OM `docs/atk-testing.md:342-352` (hardware probes on report `0x08`, page `0xFF02`) |
| G-Wolves 8K receiver | `33E4:3854` | receiver shared by the XVI:0 models | fifty-step | 50-26,000 DPI, 125-8,000 Hz | OM `drivers/gwolves/products.ts` line 64 | same line, `verified: true` |

### 6.1 Waiting for proof

| Model | USB id | Link | DPI format | Limits | Where the id came from |
|---|---|---|---|---|---|
| Pulsar X2 CrazyLight | `3710:3414` | cable | ten-step | 10-32,000 DPI, 125-8,000 Hz | LH product string only; OM tests map `3414` to other models by CID/MID (`pulsar-hid.test.ts:92`) |
| Pulsar X2 CrazyLight | `3710:5406` | 8K receiver ("8Kdx Dongle") | ten-step | same | LH; OM `pulsar-hid.ts` line 180 (name only) |
| G-Wolves Hati-S Plus | `33E4:5418`, `33E4:5419` | cable | fifty-step | 50-26,000 DPI, 125-8,000 Hz | OM `drivers/gwolves/products.ts` lines 77, 81 (`verified: false`) |

With both Pulsar rows out, no Pulsar is in the catalog: the ten-step DPI format and its tests stay for the day one is proven.

Every feature is `NotValidated`; macros are `Blocked` (flash writes). The family matches by catalog USB id, not by vendor:
`3554` is CompX's id, shared with brands on other protocols.

Not in the catalog:

- GravaStar Mercury M2 and Mercury X Pro: ids `3554:F54B`, `F575`, `F548`, `F577` (receivers) and `F576`, `F549` (cable) come
  from GravaStar's Control Hub `cfg.json` (OM `drivers/gravastar/products.ts`), but no source says which model has which.
  The catalog also names brands per vendor id, and `3554` reads as VXE here; a GravaStar row needs a per-row brand first.
- Pulsar eS FS-1, ZywOo The Chosen Mouse Gen.2, X2N CrazyLight: only the firmware CID/MID is known (OM `model-names.ts`).
- Pulsar Xlite V3 eS, eS Xlite, Xlite V4 eS, ZywOo The Chosen Mouse: no id and no protocol source. The ZywOo The Chosen X
  (`3710:7401`) and the Pro adapter (`3710:5405`) speak Pulsar's other "Pro" protocol (report 0, 64 bytes, OM
  `pulsar/index.ts` lines 19-34), not this one.
- VXE R1 SE/SE+ 1K receiver `373B:1085` (Beken MCU): same frame, but it keeps the polling rate in a live-settings row at
  `0x0070` (OM `src/atk/index.ts` lines 306-351), which this driver does not read.

## 7. Unknowns

- Whether Pulsar (`3710`) mice answer flash reads without OM's `0x01` handshake and `0x03` host-control session. OM's
  Pulsar driver always sends both; its ATK and G-Wolves drivers send neither. If a Pulsar mouse stays silent, Mousy shows it
  as asleep.
- `3710:5406` may speak Pulsar's XS-1 protocol (report 0, 64 bytes) instead: OM picks XS-1 only when the dongle has no
  report-8 collection (`pulsar-xs1-hid.ts` `isSupported`). Without that collection Mousy opens nothing.
- Windows sees no report ID per collection: if a device has two vendor collections with 17-byte reports (OM's ATK A9 Plus
  NearLink capture shows reports `0x08` and `0x13` on page `0xFF02`), Mousy opens the first one.
- The VXE R1 SE+ receiver's polling list, the Hati-S Plus 4K edition's receiver id, and whether `5418` and `5419` differ.
- Lift-off: the PAW3395 has only 1 mm and 2 mm (OM `gravastar/hid.ts`); Mousy offers the three stops for every model.
- Battery on a cable link: the driver asks and shows what the mouse answers.
