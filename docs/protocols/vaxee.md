# VAXEE — HID configuration protocol (read-only in Mousy)

Desk study, 2026-12-19. No VAXEE device was contacted. Mousy reads only; every write is refused (`VaxeeCommandPolicy`, `VaxeeDriver`).

## 1. Sources

| Short name | Reference | Version | License |
|---|---|---|---|
| VCC | VAXEE Control Center, https://vcc.vaxee.cn, `api/paramter.js` and `api/api.js` (comments name each command) | 3.6, read 2026-12-19 | vendor code, facts only |
| OM | OpenMouse `mouse-protocol`, `src/vaxee/index.ts`, `src/drivers/vaxee/hid.ts`, `docs/vaxee-testing.md` | commit `69cc6b9` | AGPL-3.0 (ported with attribution) |

OM tested one path on hardware: a VAXEE E1 (mouse id `0x1010`) behind the VXD02 receiver `3057:2001` (`docs/vaxee-testing.md` lines 13-41). Its measured replies are Mousy's test vectors (`tests/Mousy.Core.Tests/VaxeeTests.cs`).

## 2. Transport

- Vendor id `0x3057` (shared with ZOWIE's OEM, see `top-100-mice.md`). Collection: usage page `0xFF05`, usage `0x01` (OM `index.ts` lines 2-6). It is vendor-defined, so `IHidOpener.OpenFeature` opens it.
- Feature report `0x0E`, 63 bytes after the report ID (VCC `paramter.js` `ReportId`; OM `index.ts` line 6).
- Request: `0E A5 <command> <type> <length> <data…>`, zero padded. Type `01` read, `02` write (VCC `paramter.js` `ReadOrWrite`). Length is the data length of the reply; a request carries data only for the DPI value read (the stage).
- Read reply: `0E A5 <command> 01 <length> <data…>`. Write acknowledgement: `A5 <command> 03 01 01` (OM `index.ts` lines 67-92). Windows keeps the report ID at byte 0.
- Timing: send, wait 100 ms, read report `0E`; a receiver may still answer an earlier request, so retry up to 3 times, 150 ms apart (OM `hid.ts` lines 10-12, 305-329). Mousy also drops a reply whose data does not start with the request data (the DPI stage echo, OM `hid.ts` lines 89-91).

## 3. Commands Mousy reads

| Cmd | Name | Reply data | Mousy | Source |
|---|---|---|---|---|
| `01` | Firmware version | u16 little-endian, shown as 4 hex digits (`59 00` = `0059`) | MouseStatus.Firmware | VCC `api.js` line 25; OM `hid.ts` lines 113-114 |
| `02` | Active DPI stage | `01`-`04` | ActiveDpiStage (0-based) | VCC `api.js` lines 48-50; OM `hid.ts` lines 83-86 |
| `04` | DPI value, data = stage | stage, DPI u16 little-endian | DpiStages (X = Y), 4 stages | VCC `api.js` lines 108-118; OM `hid.ts` lines 87-93 |
| `05` | Click latency (debounce) index | `01`-`05` = 2, 3, 4, 8, 0 ms | Debounce | VCC `api.js` lines 144-148; OM `hid.ts` lines 13, 102-106 |
| `07` | Report rate | `01`-`05` = 500, 1000, 2000, 4000, 8000 Hz (8000 "reserved") | PollingRateHz | VCC `api.js` lines 234-239; OM `index.ts` lines 110-115 |
| `08` | Tracking mode | one byte: `01` gaming, `02` standard, `03` gaming + Motion Sync, `04` standard + Motion Sync; ids `0x2002`, `0x1014`, `0x1015`: two bytes, mode then Motion Sync | MotionSync | VCC `api.js` lines 263-273; OM `hid.ts` lines 14, 264-278 |
| `0A` | Mouse product id (wireless only) | u16 little-endian | ReceiverStatus.PairedProductId | VCC `api.js` lines 341-345; OM `hid.ts` lines 81-82 |
| `0B` | Battery level (wireless only) | steps of 5 % (0-20) | Battery.Percent | VCC `api.js` lines 368-371; OM `hid.ts` line 118 |
| `10` | Charging status (wireless only) | `01` charging | Battery.IsCharging | VCC `api.js` lines 514-518; OM `hid.ts` line 119 |

Mousy reads battery, charging and the mouse id on receivers only: VCC says they answer in wireless mode only.

## 4. Never sent

Every write (type `02`), and these reads Mousy has no use for yet: `03` DPI stage on/off, `06` debounce index on/off, `09` lift-off (`01` low, `02` high, VCC `api.js` lines 312-317: no distance, so it does not fit Mousy's tenths of a millimetre), `0C` button / macro assignment, `0D` dongle firmware, `0E` high-speed USB firmware, `0F` wireless link status, `13` trajectory, `14`-`15` profiles. **Blacklisted for good:** `16` save setting to profile (writes flash) and `17` reset to factory default (VCC `api.js` lines 633-660).

## 5. Ids and limits

From VCC `paramter.js` (`DeviceProductId`, `DeviceNameObj`, `DeviceTypeObj`, `DefWireless`) and OM `index.ts` lines 15-30, `hid.ts` lines 64-68:

- Receivers (`dongle`): `0x0005` and `0x1001` "VAXEE Wireless", `0x1002` "VAXEE 4K Wireless", `0x2001` "VAXEE 4K Wireless 1.0" (4K/8K dongle VXD02), `0x2002` "VAXEE 8K Wireless".
- Mice of the top 100: `0x1003` XE, `0x1004` NP-01S (VCC: "ZYGEN NP-01S"), `0x1005` AX, `0x1006` NP-01 (VCC: "ZYGEN NP-01"), `0x1010` E1, `0x1012` XE V2, `0x1014` NP-01S V3, `0x1015` NP-01 Ergo. A mouse id is the mouse on its cable: the receivers report them as the paired mouse, and OM treats a non-receiver id as USB (`hid.ts` lines 130-131, 218-220). Only `0x1010` and `0x2001` are confirmed on hardware (section 5.1).
- Polling choices: `0x1002`, `0x2001`, `0x2002` 500-4000 Hz, every other id 500 and 1000 Hz (OM's safe subset; VCC calls `0x2002` an 8K receiver). DPI 100 to 26000 in steps of 50 (OM `index.ts` lines 8-12).

### 5.1 Waiting for proof

User rule (2026-12-20): an id enters Mousy's catalog only with a hardware test record or a capture for that id. In the catalog: the E1 on its cable `0x1010` and the VXD02 receiver `0x2001`, both tested by OM on Windows (`docs/vaxee-testing.md` lines 13-60). The ids below stay out until a capture or a hardware report covers them.

| PID | Name | Id source |
|---|---|---|
| `0x1012` | XE V2 | VCC `paramter.js`; OM `index.ts` lines 15-30 |
| `0x1004` | NP-01S | VCC `paramter.js`; OM `index.ts` lines 15-30 |
| `0x1014` | NP-01S V3 | VCC `paramter.js`; OM `index.ts` lines 15-30 |
| `0x1003` | XE | VCC `paramter.js`; OM `index.ts` lines 15-30 |
| `0x1005` | Outset AX | VCC `paramter.js`; OM `index.ts` lines 15-30 |
| `0x1015` | NP-01 Ergo | VCC `paramter.js`; OM `index.ts` lines 15-30 |
| `0x1006` | NP-01 | VCC `paramter.js`; OM `index.ts` lines 15-30 |
| `0x0005` | VAXEE receiver (1K) | VCC `paramter.js`; OM `index.ts` lines 15-30 |
| `0x1001` | VAXEE receiver (1K) | VCC `paramter.js`; OM `index.ts` lines 15-30 |
| `0x1002` | VAXEE 4K receiver | VCC `paramter.js`; OM `index.ts` lines 15-30 |
| `0x2002` | VAXEE 8K receiver | VCC `paramter.js`; OM `index.ts` lines 15-30 |

## 6. Unknowns

- Whether a wired VAXEE answers on this collection at all, and under which id: linux-hardware.org shows one generic "VAXEE Wired" `3057:0004` that no source maps to a model.
- What a receiver answers while its mouse sleeps. Mousy treats three invalid replies to the first read (active stage) as asleep.
- Other VCC ids (`0x1007` XE-S, `0x1008` XE-S-L, `0x1009` Sora, `0x1011` NP-01S V2, `0x1013` NP-01S Ergo) are outside the top 100 and not in the catalog; a receiver paired with one shows its raw id.
