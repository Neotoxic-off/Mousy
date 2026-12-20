# HyperX (HP) mice — HID configuration protocol (read-only in Mousy)

Desk study, 2026-12-20. No HyperX device was contacted. Mousy reads only; every write is refused (`HyperXCommandPolicy`, `HyperXDriver`).

## 1. Sources

| Short name | Reference | Version | License |
|---|---|---|---|
| OM | OpenMouse `mouse-protocol`, https://github.com/OpenMouse-Project/mouse-protocol: `src/hyperx/universal.ts`, `src/hyperx/index.ts`, `src/drivers/hyperx/universal-hid.ts`, `src/drivers/hyperx/hid.ts` | commit `69cc6b9d` (2026-12-16) | AGPL-3.0 (ported with attribution) |
| LRB | libratbag `data/devices/` | commit `f77322f9` | MIT; no HyperX entry |

OM cross-references PMarinov1994/ngenuity-linux-cli and verified the NGENUITY 3.x ("universal") protocol on a Pulsefire Haste 2 S (`03F0:0BB8`); its four product rows are marked verified (`universal.ts` lines 1-23, 75-156). No capture exists; Mousy's test vectors are built from OM's decoder offsets.

## 2. Transport (NGENUITY 3.x)

- Vendor id `0x03F0` (HP). Collection per model: Haste 2 S on usage page `0xFF90` usage `0xFF00`; Haste 2 Wireless on usage page `0xFF00` usage `0x0001` (`universal.ts` lines 33-36). Both vendor-defined, so `IHidOpener.OpenReports` opens it; Mousy also requires 64-byte output reports.
- Request: output report id = command, then sub-command, then payload, 63 bytes after the id (`universal.ts` lines 10-15, 197-209).
- Reply: input report id = command + 1, byte 1 = sub-command (`universal.ts` lines 235-242). ACKs on report `0xFF` answer writes only; Mousy never waits for one.
- Timeout 600 ms per request (`universal-hid.ts` line 60). No reply to the first read means the mouse is asleep or out of range: the status is null.

## 3. Commands read

Offsets are OM's: from the sub-command byte (Windows' report byte minus one).

| Request | Reply | Fields | Mousy | Source |
|---|---|---|---|---|
| `32 02 00` DPI table, live slot 0 | `33 02` | 1 polling code (`40` 125 … `08` 1000 … `01` 8000 Hz), 2 enabled-stage mask, 3 active slot, 4 + 5i: u16 LE DPI / 50 - 1, RGB | DpiStages (enabled slots, X = Y), ActiveDpiStage, PollingRateHz | `universal.ts` lines 390-505; `universal-hid.ts` lines 280-288 |
| `10 01` device info | `11 01` | 46-47 mouse firmware, u16 LE BCD (0x1101 = 1.1.0.1) | Firmware | `universal.ts` lines 244-300 |
| `50 02` battery | `51 02` | 1 percent (above 100 unknown), 2 charge state (1 charging) | Battery | `universal.ts` lines 314-365 |

An unknown polling code, an empty stage mask or an active slot that is not enabled throws `InvalidDataException`. Limits: 50-26000 DPI step 50, 125-1000 Hz (`universal.ts` lines 85-89). Not read: connection `52 01`, sensor `36 02` (Motion Sync, lift-off), lighting, key pages, the receiver firmware.

## 4. Never sent

Mousy sends only `10 01`, `32 02 00` and `50 02`, zero padded. **Never sent and never built:** `32 01` DPI table write and `36 01` sensor write (both write flash on slot 1), `40 01` brightness, `42 02` lighting, `50 01` battery alert, `20 01`-`20 04` key assignments and `20 05` key reset (`universal.ts` lines 172-190, 1053), and every first-generation command, including `D0`-`D4` writes and `DE` save to flash (`index.ts` lines 58-87, 378-387).

## 5. Ids

- In the catalog (OM, verified there): Pulsefire Haste 2 S on its cable `0x0AB8` and receiver `0x0BB8`; Pulsefire Haste 2 Wireless on its cable `0x0D97` and receiver `0x0F98` (`universal.ts` lines 27-31).
- Left out, first generation (NGenuity2: unnumbered 64-byte reports on usage page `0xFF00` usage 1, `index.ts` lines 1-30): Pulsefire Haste `0951:1727`, `03F0:0F8F`, `03F0:048E`, `03F0:028E` (`index.ts` lines 33-49). The protocol has no polling read (OM shows a fixed 1000 Hz, `hid.ts` line 280), OM's driver claims any HyperX device with that collection rather than these ids (`hid.ts` lines 61-77), and the ids come from community reverse engineering (evan-razzaque/open-pulsefire-haste, license not checked).
- Not in the catalog: every other HyperX mouse (Pulsefire Dart, FPS Pro, Core, Raid, Surge, Haste 2 Mini, Haste 2 Pro…): no USB id in OM or LRB. Keyboards (Alloy): out of scope.

## 6. Unknowns

- Whether the Haste 2 Wireless receiver answers the DPI table while the mouse sleeps (OM reads `52 01` first; Mousy treats no reply as asleep).
- Whether the Haste 2 S cable link answers the battery read.
- Whether NGENUITY running at the same time takes the replies.
