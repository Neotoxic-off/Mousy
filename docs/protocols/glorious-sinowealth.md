# Glorious SinoWealth — HID configuration protocol (read-only in Mousy)

Desk study, 2026-12-19. No Glorious device was contacted. Mousy reads only; every write is refused (`GloriousSinowealthCommandPolicy`, `GloriousSinowealthDriver`).

## 1. Sources

| Short name | Reference | Version | License |
|---|---|---|---|
| OM | OpenMouse `mouse-protocol`, `src/glorious-sinowealth/index.ts`, `src/drivers/glorious/sinowealth-hid.ts` and its test | commit `69cc6b9` | AGPL-3.0 (ported with attribution) |
| LRB | libratbag `src/driver-sinowealth.c`, `data/devices/glorious-model-o-eternal.device` | commit `f77322f` | MIT (facts only) |
| ORGB | OpenRGB `Controllers/SinowealthController/SinowealthControllerDetect.cpp` https://gitlab.com/CalcProgrammer1/OpenRGB | commit `b387c49` | GPL-2.0-or-later (facts only) |

Neither OM nor Mousy tested a Glorious SinoWealth mouse on hardware (OM marks the Eternal `verified: false`, `index.ts` line 64). Test vectors come from OM's test block (`sinowealth-hid.test.ts` lines 23-45, 149-156) and LRB's firmware key `1009` (`glorious-model-o-eternal.device`).

## 2. Transport

- Model O Eternal: USB `3794:A000` (LRB `DeviceMatch=usb:3794:a000`; OM `index.ts` line 64). Wired only.
- Usage page `0xFF00` (OM `index.ts` line 44; ORGB registers the Model O `258a:0036` on `0xFF00`, lines 445-446). It is vendor-defined, so `IHidOpener.OpenFeature` opens it.
- Windows enumerates several top-level collections on that page, one per report (ORGB lines 98-104). Mousy opens two: the command collection (feature length 6, report 5) and the settings collection (feature length at least 123, 520 on the Model O, report 4). ORGB sends the command on one handle and reads report 4 on the other (`DetectSinowealthMouse`, lines 296-315).
- Command: report 5, 6 bytes `05 <command> <argument> 00 00 00` (LRB `SINOWEALTH_CMD_SIZE`, lines 33, 65). Short answers come back on report 5; the settings block on report 4 (LRB `sinowealth_query_read`, lines 921-955; OM `requestConfig`).
- Timing: send, wait 60 ms, read; 3 attempts, 150 ms apart (OM `sinowealth-hid.ts` lines 45-47).

### 2.1 Waiting for proof

User rule (2026-12-20): an id enters Mousy's catalog only with a hardware test record or a capture for that id. OM marks the Eternal `verified: false` (`index.ts` line 64) and has no capture of it; a libratbag `.device` file alone is not proof. The catalog lists no Glorious SinoWealth mouse; the driver and its tests stay.

| PID | Name | Id source |
|---|---|---|
| `0xA000` | Model O Eternal (wired) | LRB `glorious-model-o-eternal.device`; OM `index.ts` line 64 |

## 3. Commands Mousy reads

| Cmd | Name | Reply | Mousy | Source |
|---|---|---|---|---|
| `11` | Settings block, profile 1 | report 4: `04 11 …`, sensor `[0x09]`, polling `[0x0A]` low nibble 1-4 = 125/250/500/1000 Hz (bit 7: independent X/Y), stages `[0x0B]` low nibble count, high nibble active (1-based among enabled), disabled-slot mask `[0x0C]`, 8 DPI slots from `[0x0D]` (1 byte, or x and y) | DpiStages, ActiveDpiStage, PollingRateHz, Limits | OM `index.ts` lines 75-101, 270-300; LRB lines 243-275 |
| `01` | Firmware version | `05 01` then 4 ASCII characters (`1009` on the Eternal) | MouseStatus.Firmware | LRB lines 1036-1057, 1725-1729 |
| `1A` | Debounce | `05 1A n`: n × 2 ms, 4 to 16 ms | Debounce | LRB lines 1060-1076; OM `index.ts` lines 103-104 |

DPI: sensor `0x06` PMW3360 (the Eternal, LRB `SensorType=PMW3360`) and `0x0E` PMW3327 store `dpi / 100 - 1`; `0x08` PMW3212 and `0x0F` PMW3389 store `dpi / 100` (OM `index.ts` lines 106-112). An unknown sensor byte fails the read instead of guessing. Limits: 400 DPI (vendor software floor) to the sensor's maximum, steps of 100.

## 4. Never sent

Every command with a non-zero argument, and every report other than 5. In particular:

- Settings write: the block on report 4 (or 6) with byte 3 = block size − 8 (LRB lines 410-412, 1955; OM `gloriousSinowealthEncodeConfigWrite`). It rewrites the stored profile.
- `1A` with an argument: debounce write (LRB lines 1082-1110).
- `02` with an argument: switch the active profile (LRB lines 1016-1030).
- `30` macros (writes flash, LRB line 51): Macros is **Blocked** when a model enters the catalog.
- `75` DFU (LRB line 59): bootloader. Blacklisted for good.
- Reads with no use yet: `02` active profile, `12`/`22`/`32` button tables, `21`/`31` profiles 2 and 3, `1B` angle snapping and lift-off on "long" firmwares (LRB lines 40-55).

## 5. Unknowns

- The Eternal's descriptor is not in any source: Mousy assumes the Model O's layout (two `0xFF00` collections, reports 5 and 4). A descriptor with both reports in one collection, or a "long" firmware answering on report 6 (LRB lines 1892-1898), is not served.
- Whether report 5 answers can be read on Windows: OM notes a firmware may stall that read (`sinowealth-hid.ts` lines 118-121; a browser case, not seen on Windows). A stalled read fails the whole status read.
- Lift-off and Motion Sync: the Eternal's short block has neither (lift-off exists only on "long" firmwares, command `1B`).
- Models outside the top 100 on the same protocol (Model O / O- `258a:0036`, Model D / D- `258a:0033`) are not in the catalog.
