# Endgame Gear OP1 8K v2 — HID configuration protocol (read-only in Mousy)

Desk study, 2026-12-19. No Endgame Gear mouse was contacted. Mousy reads only; every write is refused (`EndgameOp1CommandPolicy`, `EndgameOp1Driver`).

## 1. Sources

| Short name | Reference | Version | License |
|---|---|---|---|
| OM | OpenMouse `mouse-protocol`, `src/endgame-gear/op1.ts`, `src/drivers/endgame/egg-op1-hid.ts`, `egg-op1-hid.test.ts`, `egg-op1-protocol.test.ts`, `docs/endgame-gear-devices.md` | commit `69cc6b9` | AGPL-3.0 (ported with attribution) |
| OP1W | johanneszab/endgame-op1w `re/PROTOCOL.md` (vendor tool decompiled and USB captures of the OP1w 4K v2, same config protocol) https://github.com/johanneszab/endgame-op1w | commit `8b43440` (2026-12-06) | facts only |
| UEMC | niansa/UnofficialEGGMouseConfig `device.hpp`, `device.cpp` (wired OP1 8K / XM2 8K tool) https://github.com/niansa/UnofficialEGGMouseConfig | commit `98c48d3` (2026-08-22) | public domain (Unlicense) |

OP1W section 9 compares its decode with UEMC: report ids, the load (`0x12`) and factory-reset (`0x13`) commands, the polling divider, lift-off, motion sync, stage count and the stage table agree.
Test vectors: the config block OM took from a cabled OP1w 4K v2 diagnostics report (`egg-op1-hid.test.ts` lines 10-20) and OM's firmware vectors (`egg-op1-protocol.test.ts` lines 131-145).

## 2. Transport

- Vendor id `0x3367` (the KB65HE keyboard's vendor). The top-100 model is the OP1 8K v2 `0x1978`, wired (OM `op1.ts` lines 186-198; OP1W section 9; UEMC). It is not in the catalog (section 2.1).
- Collection: usage page `0xFF01`, usage `0x02` (OP1W section 1 table, the vendor tool matches on it, `FUN_004034e0`; OM test devices). It is vendor-defined, so `IHidOpener.OpenFeature` opens it. Mousy also requires a feature report length of at least 1041 bytes.
- Feature report `0xA1`: 64-byte command and reply. Feature report `0xA0`: 1041 bytes, the 1024-byte config block (OP1W section 2; OM `op1.ts` lines 246-250).
- Request: `A1 <operation> 00 …`, zero padded to 64 bytes. Mousy sends only operations with no argument.
- Reply: byte 0 is the report byte, byte 1 the status (`01` OK, `03` busy, `07` rejected, `08` wedged), payload from byte 16 (OP1W section 2). The device keeps its last reply until the next command.
- Timing: one command at a time; send, wait 80 ms (config) or 50 ms (firmware), read; retry up to 3 times, 200 ms apart, while the reply is busy or invalid (OM `egg-op1-hid.ts` `readConfigRaw`, `readFirmware`; OP1W section 2 retry rules).

### 2.1 Waiting for proof

User rule (2026-12-20): an id enters Mousy's catalog only with a hardware test record or a capture for that id. OM has neither for this id (no `verified` flag in `op1.ts`, no capture), and OP1W's captures are of the OP1w 4K v2, another model. The catalog lists no OP1 mouse; the driver and its tests stay.

| PID | Name | Id source |
|---|---|---|
| `0x1978` | OP1 8K v2 (wired) | OM `op1.ts` lines 186-198; OM `docs/endgame-gear-devices.md` line 29; UEMC |

## 3. Commands Mousy reads

| Op | Name | Reply | Mousy | Source |
|---|---|---|---|---|
| `12` | Load config (reply on report `0xA0`) | 1024-byte block from byte 16 | see below | OM `op1.ts` lines 252-260, `egg-op1-hid.ts` `readConfigRaw`; OP1W section 4 (`0x12`); UEMC `loadConfig` |
| `02` | Firmware version | BCD patch at byte 17, major at 18 (`37 01` = 1.37) | MouseStatus.Firmware | OM `op1.ts` `eggFormatFirmwareVersion`; UEMC `getVersion` |

Config fields read (buffer offsets, report byte at 0; OM `EGG_OFFSET`, `op1.ts` lines 263-279):

| Offset | Field | Mousy |
|---|---|---|
| 21 | polling divider: 8000 / divider Hz (125-8000) | PollingRateHz |
| 25 | lift-off index: normal 0.7-1.7 mm in 0.1 mm steps; glass mode 1 or 2 mm | LiftOffDistance (tenths of a mm) |
| 28 | Motion Sync, 0 or 1 | MotionSync |
| 30 | enabled stage count, 1-4 | DpiStages count |
| 51 + 5 × stage | split flag, X u16 LE, Y u16 LE | DpiStages |
| 127 | glass mode, non-zero = on | picks the lift-off list |

A config is accepted only with status OK, 1-4 stages, a divider giving a listed rate and a first-stage DPI the sensor accepts (10-30000, steps of 10 up to 10000, 50 above; OM `isValidConfig`, `eggIsValidCpi`).
Active DPI stage: the wired firmware does not keep the stage in use (OM `egg-op1-hid.ts` `readStatus`), so Mousy shows stage 1, like OM.

## 4. Never sent

Every write, and the reads Mousy has no use for: `0D` dongle info, `0E` mouse info, `0F` connection probe, `72` pair data, `B4` battery (4K wireless only). **Blacklisted for good:** `11` store config on report `0xA0` (writes onboard memory), `13` factory reset, `14` / `15` / `16` block writes (sensor, power, buttons), `70` re-pair, `71` pair default (OP1W section 3; OM `op1.ts` lines 252-260). The command policy accepts only `A1 02` and `A1 12` followed by zeros.

## 5. Not read

Angle snapping (26), ripple control (27), angle tuning (128), force max FPS (129), LED on lift-off (24), click filters (22) and the button table (77-126) are in the block but outside the features Mousy reads for other brands. Battery: wired mouse, none.

## 6. Unknowns

- The OP1 8K v2's own descriptor: the usage page and report sizes come from the OP1w 4K v2 (OP1W) and OM's test devices; no source dumps the wired 8K v2 descriptor. If it differs, `EndgameOp1Family` finds no config collection and the mouse stays unread.
- Windows pads every feature write to the collection's longest feature report (1041 bytes); whether the firmware accepts a 1041-byte `0xA1` write is untested (OM normalizes oversized replies on some OP1 8K descriptors, `op1.ts` `eggNormalizeFeatureReport`).
- The 8K v2's firmware reply layout is taken from UEMC and the 4K v2; the config vector is from a 4K v2.
- Other ids on the same protocol (OP1 8K `0x1964`, XM2 8K `0x1966`, OP1 8K Purple Frost `0x1976`, XM2 8K v2 `0x1980`, EL1 `0x1988`, the 4K wireless models and dongle `0x1970`) are outside the top 100 and not in the catalog.
