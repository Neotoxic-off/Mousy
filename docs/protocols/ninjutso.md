# Ninjutso Sora V2 — HID configuration protocol (read-only in Mousy)

Desk study, 2026-12-19. No Ninjutso device was contacted. Mousy reads only; every write is refused (`NinjutsoCommandPolicy`, `NinjutsoDriver`).

## 1. Sources

| Short name | Reference | Version | License |
|---|---|---|---|
| OM | OpenMouse `mouse-protocol`, `src/ninjutso/index.ts`, `src/drivers/ninjutso/hid.ts`, `src/drivers/ninjutso/hid.test.ts` | commit `69cc6b9` | AGPL-3.0 (ported with attribution) |
| NF | NinjaForce WebHID panel, https://www.ninjaforce.co, bundles `_nuxt/CaGpxWb-.js` (device filter), `_nuxt/YfBuKAA-.js` (settings read), `_nuxt/CF1K2IOL.js` (firmware read), `_nuxt/BiYPX5p0.js` (writes) | read 2026-12-19 | vendor code, facts only |

OM says its Ninjutso layouts come from NF and are not hardware-verified (OM `README.md` lines 111-114). Mousy's test vectors are OM's fixtures (`hid.test.ts` lines 188-303), with the report id and echoed command NF expects.

## 2. Transport

- Vendor id `0x1915` (the Sora V2 "legacy" protocol). The Sora V3 and TEN (vendor `0x093A`, report 6) are another protocol and outside the top 100.
- Feature report 5: 31-byte commands. Feature report 4: the settings block, 73 bytes on the compact firmware (NF: product name "Ninjutso Sora V2 8K"), 703 otherwise. Mousy picks the length from the collection's feature report length (74 or 704 with the id), since it does not see the product string.
- Collection: NF opens the first collection with feature reports and filters by VID/PID only. OM's fixtures give usage page `0xFFA0` usage 1 for the 8K receiver and `0x00FF` for the cabled mouse. Mousy opens only a vendor-defined collection (`>= 0xFF00`) with room for report 4; if the cabled mouse really is on `0x00FF`, the family does not attach to it.
- Request (report 5): `05 <cmd> 00 00 01 00 <profile> <arg> 00 <value…>`. Reply: `05 <cmd> …`, value from byte 9; every reply echoes the command at byte 1 (OM `index.ts` lines 104-110). Mousy drops a reply without the echo.
- Settings (report 4): request `04 26 00 00 01 00 <profile>`, zero padded; reply `04 26 …`, data from byte 9, checksum = sum of bytes 0 to length − 4, little-endian in the last two bytes (NF `YfBuKAA-.js`).
- Timing: 15 ms after a command, 90 ms after the settings request, 5 ms after the paired-id request (NF). Up to 3 attempts, 60 ms apart (OM `hid.ts` `RETRY_DELAY_MS`).

## 3. Commands Mousy reads

| Report | Cmd | Request bytes 5-7 | Reply | Mousy | Source |
|---|---|---|---|---|---|
| 5 | `0D` (13) | `00 00 16` | byte 9: active profile, non-zero | profile for the settings read; no answer = asleep (null status) | NF `YfBuKAA-.js` `b`; OM `hid.ts` `readLegacySettings` |
| 4 | `26` (38) | `00 <profile>` | settings block | see below | NF `YfBuKAA-.js` `D`; OM `hid.ts` `readLegacySettings` |
| 5 | `09` | `00 00 <selector>` | bytes 12, 11, 10, 9 as hex (`AE010F03`); byte 12 must be `AE` | Firmware (selector 0 = the mouse behind a receiver, 4 = cabled mouse or the receiver) | NF `CF1K2IOL.js` `A`; OM `hid.ts` `readLegacyFirmware` |
| 5 | `28` (40) | `00 00 02` | bytes 9-10: paired mouse id, little-endian | ReceiverStatus.PairedProductId (receivers only) | NF `BiYPX5p0.js` `L`; OM `hid.ts` `ensureEffectiveProductId` |

Settings data (byte 9 + n): `7` battery % (null above 100), `8` charging (receivers; NF shows a cabled mouse as charging), `11` stage count (1-4), `12 + 2i` DPI of stage i, u16 little-endian, DPI = (value + 1) × 50, `20` active stage, `23` Motion Sync (1 = on), `24` polling code `0`-`3` = 1000, 2000, 4000, 8000 Hz on the 8K receivers `AE8C`/`AE8A` only; every other link is 1000 Hz (NF `YfBuKAA-.js`, OM `hid.ts` lines 417-466).

Read but left out: `22` lift-off (Low / Medium / High, no distance: it does not fit Mousy's tenths of a millimetre), `25` slam-click level (three levels, not milliseconds, so not Debounce), `21` system mode, `26` angle tuning (PAW3950 revision), `26-53` buttons, `54-60` macro state.

## 4. Never sent

Mousy's policy passes the four requests above byte for byte and nothing else. Never sent, from NF `BiYPX5p0.js` and OM `hid.ts`:

- Report 5 setters: `01` button table (3 frames), `05` DPI stages, `06` Motion Sync, `0A` polling, `0B` lift-off, `0E` active stage, `17` system mode, `24` slam click.
- Report 5 commands NF sends without naming them: `0C`, `19` (value 1), `29` (no argument), `2D`. Treated as dangerous (possible reset or pairing).
- Report 4 `07`: macro table write (flash). Report 4 `10`: macro read (not needed).
- Report 3 control frames (`1B 1A …`, `1C 1B …`, OM `setControl`) and every report 6 / 7 command (Sora V3 / TEN protocol).
- No firmware update, DFU or factory reset command appears in NF or OM for this protocol; any such command is denied by default.

## 5. Ids

From OM `index.ts` lines 2-8 and NF `CaGpxWb-.js` (filter `vendorId 6421` = `0x1915`):

- Mice on their cable: `AE11`, `AE12`, `AE13` (black, white, pink), `AE14`, `AE15`, `AE16` (same colours, PAW3950 revision, OM `SORA_V2_3950_IDS`). NF treats only the receivers as wireless. **Not in the catalog:** the only descriptor any source gives for them (OM `drivers/ninjutso/hid.test.ts` lines 204-212, `1915:AE11`) puts the configuration collection on usage page `0x00FF`, which is not vendor-defined (`>= 0xFF00`), and only Razer has an exception. Add them once a capture shows a vendor-defined page.
- Receivers: `AE1C` (1K), `AE8C` and `AE8A` (8K, OM `LEGACY_HIGH_RATE_RECEIVERS`).
- Limits: DPI 50 to 30000 in steps of 50 (OM `ninjutsoLegacyEncodeDpi`); polling 1000 Hz, 1000-8000 Hz on the 8K receivers.

### 5.1 Waiting for proof

User rule (2026-12-20): an id enters Mousy's catalog only with a hardware test record or a capture for that id. OM marks every Ninjutso id `verified: false` (`index.ts` lines 17-33, asserted in `index.test.ts` line 19) and has no Ninjutso capture, so the catalog lists none.

| PID | Name | Id source |
|---|---|---|
| `AE1C` | Sora V2 receiver (1K) | OM `index.ts` lines 2-8; NF `CaGpxWb-.js` |
| `AE8C` | Sora V2 8K receiver | OM `index.ts` lines 2-8 (`LEGACY_HIGH_RATE_RECEIVERS`); NF `CaGpxWb-.js` |
| `AE8A` | Sora V2 8K receiver | OM `index.ts` lines 2-8 (`LEGACY_HIGH_RATE_RECEIVERS`); NF `CaGpxWb-.js` |

## 6. Unknowns

- The usage page of the cabled mouse's configuration collection (see section 2). Not confirmed by any capture.
- Whether Windows accepts report 5 padded to the collection's 704-byte feature length (`HidTransport` pads to it).
- What a receiver answers while its mouse sleeps. Mousy treats three replies without the echo or with profile 0 as asleep; NF retries once on profile 0 and then uses it.
- Whether the compact firmware is tied to the 8K receivers only or also to the "8K" cabled mice (NF checks the product string, Mousy the report length).
