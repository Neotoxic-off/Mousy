# WLMOUSE Beast Miao — HID configuration protocol

Spec for the WLMOUSE **Beast Miao** through its 8K receiver (USB VID `0x36A7`, PID `0xA866`), and the same mouse wired (PID `0xA867`).
It is extracted from the OpenMouse driver.
It is not a capture of real traffic.
Nobody verified it on a real Beast Miao (see [Unknowns](#unknowns)).

## 1. Source

| Item | Value |
|---|---|
| License | AGPL-3.0-or-later (both repos; `mouse-protocol/LICENSE`, `package.json` `"license"`) |
| App repo | https://github.com/OpenMouse-Project/openmouse @ `a569d0a53ef2eeff24082001c274f6ce30917bb2` (2026-12-18). It pins `@openmouse/protocol` `0.88.0`. |
| Protocol repo (driver code) | https://github.com/OpenMouse-Project/mouse-protocol @ `69cc6b9d3476b5c5914bbe3df3c4b4162640a303` (2026-12-16). The driver lives here, not in `openmouse`. |

Files read in `mouse-protocol` (line ranges at the commit above):

| File | Lines | Content |
|---|---|---|
| `src/drivers/vendors.ts` | 264, 911-943, 1240-1250 | VID, `WLMOUSE_PRODUCTS` (`0xa866`/`0xa867` = "Beast Miao"), `WLMOUSE_MAX_POLLING_HZ`, WebHID filter `{ vendorId: 0x36a7 }` |
| `src/drivers/registry.ts` | 51-52, 194-195 | Driver selection: `WLMouseBeastX4kHidClient` (score 6), then `WLMouseHidClient` (score 5) |
| `src/drivers/wlmouse/hid.ts` | 1-1554 (all) | `WLMouseHidClient`: the driver used for `0xa866`/`0xa867` |
| `src/compx/codec.ts` | 1-58 (all) | Packet framing `compaxEncodeRequest`, shared decoders |
| `src/wlmouse/index.ts` | 1-9 (all) | `WLMOUSE_VENDOR_ID`, `WLMOUSE_POLLING_RATES` |
| `src/wlmouse/beast-x-v2.ts` | 1-830 (all) | LOD, button, macro, colour, BHop, sensor position, Dynamic DPI and LCD codecs |
| `src/drivers/wlmouse/hid.test.ts` | 1-203 (all) | Fake-device tests: source of the copied test vectors |

Files checked in `openmouse`:

- `src/device/wlmouse.ts`: UI helpers only, no protocol.
- `src/features/hardware-test/supported-devices-data.ts:282-287`: Beast Miao is **not** in the supported-devices table (not a hardware test record, see section 8). The listed WLMouse models are Beast X, Beast Mini, Beast X Pro, Sword X and Beast Max.

### Which driver handles the Beast Miao

- `hid.ts:74` `DESKTOP_SOFTWARE_ONLY_PRODUCTS = {0xa887}` holds only the Beast X 4K. That model uses a different "report 4" protocol (`beast-x-4k-hid.ts`). It does not concern the Beast Miao.
- `0xA866`/`0xA867` go to **`WLMouseHidClient`**, through the generic CompX "page/command" protocol shared with Lamzu receivers.
- `0xA866`/`0xA867` are **not** in `WLMOUSE_BEAST_X_V2_PIDS` (`{0xa856, 0xa857}`, `beast-x-v2.ts:11-14`). So `isBeastXV2()` is false (`hid.ts:355-357`), which has these effects:
  - DPI limits are 50..30000 step 50 (`hid.ts:84-85, 359-364`). They are not 50..50000 step 1.
  - The lift-off write sends 1 value byte, with no mode byte (`hid.ts:580`).
  - `readStatus` does not read stage colours, profile names, BHop, sensor position, Dynamic DPI, the dongle screen or button mappings (`hid.ts:453-480`).
  - The setters for those features exist and are not gated by model. They send the commands anyway.

## 2. Transport

| Item | Value | Source |
|---|---|---|
| HID interface | The interface whose collection declares a **feature report with report ID 0** that is **64 bytes** long. Reject an interface that has only a 512-byte report-0 feature (the LCD channel of Beast X V2/Huan dongles). | `hid.ts:258-297` |
| Usage page / usage | **Not specified by the code.** The WebHID filter is the VID only (`vendors.ts:1246`). Find the interface by its feature-report size. | — |
| Report ID | `0` (unnumbered) | `codec.ts:11` `COMPX_REPORT_ID = 0` |
| Report length | 64 data bytes. Win32: the buffer is 65 bytes, `buf[0] = 0x00` (report ID), then the 64 bytes. `FeatureReportByteLength` should be 65. | `codec.ts:12` |
| Direction | **Feature reports in both directions**: `sendFeatureReport(0, packet)`, then `receiveFeatureReport(0)` (Win32 `HidD_SetFeature` / `HidD_GetFeature`). There are no output reports. | `hid.ts:1468-1470` |
| Checksum | **None.** No byte of the packet is computed from the others. | `codec.ts:22-31` |
| Notifications | A sibling HID interface with the same VID/PID sends **input report ID 4**. If `data[0]` is `0x03`, `0x06` or `0x08`, the device state changed. The driver re-reads the status after a 200 ms debounce. The meaning of each kind is unknown. | `hid.ts:233-235, 320-344` |

### Request frame (64 bytes, report ID not included)

| Offset | Field | Value |
|---|---|---|
| 0 | status | `0x00` = request |
| 1 | reserved | `0x00` |
| 2 | target | `0x00` = receiver (dongle), `0x01` = receiver's "pairing" target (info about the paired mouse), `0x02` = mouse (pass-through) |
| 3 | length | Number of arg bytes for writes. For reads it is the expected payload length (see the tables). |
| 4 | page | `0x00` device, `0x01` profile/sensor, `0x02` lighting, `0x03` buttons, `0x04` macros, `0x05` LCD |
| 5 | command | Read commands have bit 7 set (`0x80 \| write`) |
| 6..63 | args | For profile-scoped writes `args[0]` = 1-based profile number. Unused bytes are `0x00`. |

Source: `codec.ts:22-31`, `hid.ts:88-103`, `hid.ts:1375-1378`.

### Response frame

The driver accepts the reply at **frame offset `o` = 0 or 1**. Some hosts keep the report-ID byte in the reply (`hid.ts:80, 1471`). With Win32 `HidD_GetFeature`, drop `buf[0]` and still try both offsets.

| Offset | Field |
|---|---|
| `o+0` | status: `0xA1` ok, `0x02` also ok (seen on LCD replies), `0xA0` pending, `0xA2` unsupported, `0xA3` busy |
| `o+2` | target (not checked) |
| `o+3` | payload length |
| `o+4` | page (must equal the request) |
| `o+5` | command (must equal the request) |
| `o+6..` | payload: `payload[i]` below means byte `o+6+i` |

The payload is `reply[o+6 .. o+6+min(len, available)]` (`hid.ts:1479-1484`).

## 3. Sequencing rules

1. **One command at a time.** All requests go through one promise queue (`hid.ts:1445-1449`). A failed request does not block the queue.
2. **Exchange loop** (`hid.ts:1457-1489`), repeated up to `attempts` times (default **12**, some reads **2**; `hid.ts:76, 1465`):
   1. `SetFeature(packet)`.
   2. Wait **30 ms**.
   3. `GetFeature`.
   4. If page/cmd match at offset 0 or 1: status `0xA2` means stop with "unsupported" (no retry). Status `0xA1` or `0x02` means success. Any other status means retry.
   5. If no match, wait **30 ms** (first 3 attempts) or **300 ms** (attempt 4 and later), then **re-send the whole request**.
   6. After the last attempt the error is "no answer, the mouse may be asleep or out of range". Worst case for 12 attempts is about 3.2 s.
3. **Mouse asleep / out of range:** there is no wake command. The longer 300 ms retry delays give the receiver time to wake the mouse (`WAKE_DELAY_MS`, `hid.ts:78`). The test "a sleeping mouse gets the command re-sent" (`hid.test.ts:86-90`) feeds `0xA0` replies and expects re-sends.
4. **Always address the active profile.** Before every profile-scoped write or read, read the active profile (`0x00/0x85`) and use `max(1, payload[0])`. Writes to another profile than the running one are "silently ignored" (`hid.ts:417-422, 1369-1373`; test `hid.test.ts:92-111`).
5. **Write, then read back.** Every setter writes, then reads the same setting and fails if the value differs (`hid.ts:561-574, 1194-1210` and the rest). There is **no separate save/apply/commit command** in the code. Settings go straight to the onboard profile.
6. **DPI table:** the count and all stages are written as **one packet**. To change one stage: read the table, edit it, write the whole table back (`hid.ts:1347-1356`). Turning separate X/Y axes off also rewrites every stage with `y = x` (`hid.ts:667-681`).
7. **Handshake at connect** (order of `readStatus`, `hid.ts:407-439`):
   1. Firmware `0x00/0x81` (mandatory).
   2. Dongle firmware (wireless only).
   3. Serial.
   4. Battery.
   5. Active profile.
   6. Sleep, debounce, DPI stages, active stage, polling, LOD, separate axes, angle snapping, motion sync, ripple, hyper, turbo, angle tuning, button combination.
   7. Paired product (wireless only).

   Optional reads use `.catch(() => null)`: a failure there is not fatal. Firmware, battery, DPI stages, active stage, polling and LOD are mandatory.
8. **Live refresh** reads only battery and polling rate (`hid.ts:550-559`).

## 4. Commands

Notation:
- `T` = target, `P` = page, `C` = command, `L` = length byte, `prof` = active profile (1-based).
- "Payload" = response payload bytes.
- Multi-byte values are **big-endian** unless stated otherwise.

### 4.1 Device info

| Function | Request (T P C L args) | Response payload | Encoding | Source |
|---|---|---|---|---|
| Mouse firmware | `02 00 81 10` — | `[2]`=major, `[3]`=minor | Shown as `"{p[2]}.{p[3]}"` (decimal). Fewer than 4 bytes means unavailable. | `hid.ts:123`, `codec.ts:64-66` |
| Receiver firmware (wireless only) | `00 00 81 10` —, attempts 2 | same | same | `hid.ts:124, 413-414` |
| Serial / unit ID | `02 00 82 02` — | printable ASCII bytes `0x20..0x7E`, trimmed | Odd: L = 2 (see Unknowns) | `hid.ts:125, 1537-1545` |
| Paired mouse PID (wireless only) | `01 00 8b 06 02`, attempts 2 | `[4..5]` = PID, big-endian | Expected `a8 66` for the Miao | `hid.ts:136-139, 1522-1527` |

### 4.2 Battery

| Request | Response payload | Encoding | Source |
|---|---|---|---|
| `02 00 83 02` — | `[0]` = charging flag, `[1]` = percent | `[0] == 1` means Charging, anything else Discharging. `[1]` from 0 to 100; above 100 means unknown (null). | `hid.ts:126, 500-501` |

### 4.3 Onboard profile

| Function | Request | Response / range | Source |
|---|---|---|---|
| Read active profile | `02 00 85 01` — | `[0]` = profile (1-based; 0 is treated as 1) | `hid.ts:127, 421` |
| Set active profile | `02 00 05 01 <prof>` | prof 1..8. The driver reads back `0x85`. | `hid.ts:750-769` |
| Profile count | `02 00 86 01` —, attempts 2 | `[0]` = count 1..8 (default 3). The driver only reads it on Beast X V2. | `hid.ts:128, 458-462` |
| Read profile name | `02 00 8e 3a <prof>`, attempts 2 | `[1]` = byte length, `[2..]` = UTF-8 (GBK fallback), trailing zeros trimmed | `hid.ts:129-130, 1321-1341` |
| Write profile name | `02 00 0e <n+2> <prof> <n> <utf8 bytes…>` | n ≤ 56; an empty name becomes `Profile{prof}` | `hid.ts:771-793` |

### 4.4 DPI

DPI limits that the code applies to the Miao (non-V2): **min 50, max 30000, step 50** (`hid.ts:84-85, 1305-1310`). Stage count: **1..6** (`DPI_STAGE_MAX = 6`, `hid.ts:229`).

| Function | Request | Response payload | Encoding | Source |
|---|---|---|---|---|
| Read stages | `02 01 81 0a <prof> 06` | `[0]` = profile echo, `[1]` = count N, then N × `xH xL yH yL` from `[2]` | u16 BE per axis | `hid.ts:149-150`, `codec.ts:33-44` |
| Write stages | `02 01 01 <1+1+4N> <prof> <N> {xH xL yH yL}×N` | read back with `0x81` | u16 BE; the whole table at once | `hid.ts:1348-1356` |
| Read active stage | `02 01 82 02 <prof>` | `[1]` = stage, **1-based** | index = `clamp([1], 1, N) - 1` | `hid.ts:151-152, 1390-1392` |
| Set active stage | `02 01 02 02 <prof> <stage+1>` | read back | 1-based on the wire | `hid.ts:1291-1303` |
| Read separate X/Y | `02 01 8d 02 <prof>` | `[1] == 1` means on | | `hid.ts:157-158` |
| Set separate X/Y | `02 01 0d 02 <prof> <0\|1>` | read back. Turning it off rewrites the stages with y = x. | **page 1** (page 0 cmd `0x0d` is reset-profile, see DANGER) | `hid.ts:667-681` |

### 4.5 Polling rate

| Function | Request | Response payload | Source |
|---|---|---|---|
| Read | `02 01 80 02 <prof>` | `[1]` = code | `hid.ts:153-154` |
| Write | `02 01 00 02 <prof> <code>` | read back, must match | `hid.ts:561-574` |

Code table (`index.ts:5-8`). The write uses the first match, so 1000 Hz is sent as `0x01`. Reading `0x10` also means 1000 Hz. An unknown code is an error (`codec.ts:46-50`).

| Hz | 125 | 250 | 500 | 1000 | 1000 (alt, read only) | 2000 | 4000 | 8000 |
|---|---|---|---|---|---|---|---|---|
| code | `0x08` | `0x04` | `0x02` | `0x01` | `0x10` | `0x20` | `0x40` | `0x80` |

How the allowed rates are chosen (`hid.ts:381-392`):
- Start from all rates (125..8000).
- Remove the ones above the "max Hz", if a max is known.
- The max is `WLMOUSE_MAX_POLLING_HZ[pid]`. Only `0xa882` (1K receiver) → 1000 is listed (`src/drivers/vendors.ts:939-941`). Mousy's per-row limits (`DeviceCatalog.Compx.cs`) would hold it (125-1000 Hz: the UI offers only those rates and the driver rejects any other before sending), but A882 waits for proof (section 8), so it is not in the catalog.
- Otherwise the driver takes `(\d+)K` from the USB product string, for example "8K" → 8000.
- With no match there is no limit.
- The code has **no wired vs wireless difference**: the same table and command apply to `0xA866` and `0xA867`.

### 4.6 Lift-off distance (LOD)

| Function | Request | Response payload | Source |
|---|---|---|---|
| Read | `02 01 88 03 <prof>` | `[1]` = LOD code, `[2]` = mode (V2: `0x03` standard, `0x0B` precise) | `hid.ts:155-156` |
| Write, preset (the Miao path) | `02 01 08 02 <prof> <code>` | read back | `hid.ts:576-589` |
| Write, preset (Beast X V2) | `02 01 08 03 <prof> <code> 03` | read back | `hid.ts:580` |
| Write, exact height | `02 01 08 03 <prof> <code> <03\|0B>` | read back, ±0.05 mm | `hid.ts:592-620` |

Presets (`hid.ts:107-111`): Low = `0x87` (0.7 mm), Medium = `0x01` (1.0 mm), High = `0x02` (2.0 mm).

LOD byte encoding (`beast-x-v2.ts:52-79`):
- Below 1.0 mm: `0x80 | tenths` (0.7 → `0x87`, 0.8 → `0x88`, 0.9 → `0x89`).
- 1.0 → `0x01`, 2.0 → `0x02`.
- 1.1..1.9: `(1<<4) | tenths%10` (1.1 → `0x11` … 1.9 → `0x19`).
- `0x00` = unset.
- Valid range is 0.7..2.0 mm in 0.1 mm steps.

The decode into Low/Medium/High: below 1 mm is Low, below 2 mm is Medium, otherwise High (`hid.ts:1504-1510`).

### 4.7 Debounce

| Function | Request | Response | Range | Source |
|---|---|---|---|---|
| Read | `02 00 88 02 <prof>` | `[1]` = ms | | `hid.ts:145-146` |
| Write | `02 00 08 02 <prof> <ms>` | read back | integer 0..15 ms (`DEBOUNCE_MAX_MS`) | `hid.ts:1212-1224` |

Debounce is on **page 0** but still profile-scoped.

### 4.8 Sensor flags (all: page 1, write `[prof, 0|1]`, read `[1] == 1` means on, read back after the write)

| Setting | Write C | Read C | Source |
|---|---|---|---|
| Angle snapping | `0x04` | `0x84` | `hid.ts:159-160, 632-634` |
| Motion sync | `0x09` | `0x89` | `hid.ts:161-162, 636-638` |
| Ripple control | `0x0A` | `0x8A` | `hid.ts:163-164, 640-642` |
| Hyper ("high-speed") mode | `0x0B` | `0x8B` | `hid.ts:165-166, 644-646` |
| Turbo mode (20K FPS; needs hyper on, otherwise it can read back off) | `0x13` | `0x93` | `hid.ts:167-168, 648-654` |
| Button combinations (**page 3**) | `0x01` | `0x81` | `hid.ts:177-178, 656-665`; test `hid.test.ts:165-175` |

Request form: `02 01 <C> 02 <prof> <0|1>` (page `03` for button combinations).

A model without the feature answers status `0xA2` (unsupported). The driver then shows it as absent (`hid.ts:433-438`).

### 4.9 Other sensor settings

| Setting | Write | Read | Encoding / range | Source |
|---|---|---|---|---|
| Angle tuning | `02 01 14 02 <prof> <deg>` | `02 01 94 02 <prof>` → `[1]` | signed int8 (two's complement), integer −30..+30° | `hid.ts:683-696, 1513-1515` |
| Sleep timeout | `02 00 07 03 <prof> <sH> <sL>` | `02 00 87 03 <prof>` → `[1..2]` | u16 BE seconds, 0..65535. UI options 30/60/120/300/600/1800. `0xFFFF` = disabled. On read, `0` or ≥ `0xFF00` means disabled. | `hid.ts:81-82, 232, 1226-1239`, `codec.ts:58-62` |
| Sensor position (V2) | `02 01 15 03 <prof> <y> <x>` | `02 01 95 03 <prof>` → `[1]`=y, `[2]`=x | int8, −5..5, **Y first** | `beast-x-v2.ts:134-163`, `hid.ts:698-709` |
| Dynamic DPI (V2) | `02 01 1a <len> <prof> <en> 00 <n> {spdH spdL ratH ratL}×n` | `02 01 9a 09 <prof>` → `[1]`=enabled, `[5]`=n, points from `[6]` | speed u16 0..250. Ratio = round(r×100) as u16, r from 0.10 to 8.00. n is 1..12. | `beast-x-v2.ts:169-221`, `hid.ts:726-736` |
| BHop wheel (V2, **page 0**) | `02 00 24 05 <prof> <dir> 00 <wH> <wL>` | `02 00 a4 05 <prof>` → `[1]`=dir, `[3..4]`=window | dir 0 off / 1 both / 2 up / 3 down. Window 0..750 ms, u16 BE. | `beast-x-v2.ts:89-128`, `hid.ts:711-723` |

### 4.10 Button mapping (page 3)

Button IDs (`beast-x-v2.ts:266-274`): Left 1, Right 2, Middle 3, Back 4, Forward 5. Scroll Up 16 and Scroll Down 17 exist only as action targets.

| Function | Request | Response |
|---|---|---|
| Read | `02 03 80 0f <prof> <btn> 00 ff 0a`, attempts 2 (`hid.ts:179-180`) | `[3]` = action type, data from `[5]` (`beast-x-v2.ts:467-531`) |
| Write | `02 03 00 <4+1+k> <prof> <btn> 00 <type> <k> <data×k>`, read back; the type must match (`hid.ts:890-912`) | |

| Action | type | data |
|---|---|---|
| Disabled | `0x00` | — |
| Mouse button | `0x01` | `[buttonId]` (1..5, 16, 17) |
| Double click | `0x02` | `[01, btn, count, intH, intL]` (default btn 1, count 2, 100 ms) |
| Keyboard | `0x04` | `[modifiers, HID keycode]` |
| Consumer | `0x05` | `[usageH, usageL]` (e.g. play/pause `00 cd`, vol+ `00 e9`, vol− `00 ea`, mute `00 e2`) |
| DPI | `0x07` | `[sub]`: up 1, down 2, cycle-up 6, cycle-down 7. DPI lock: `[05, xH, xL, yH, yL]`. |
| Profile cycle | `0x08` | `[03]` |
| Polling-rate cycle | `0x0D` | `[03]` |
| LOD cycle | `0x0E` | `[03]` |
| Macro N times | `0x10` | `[idH, idL, times 1..255]` |
| Macro toggle | `0x11` | `[idH, idL]` |
| Macro hold | `0x12` | `[idH, idL]` |

Source: `beast-x-v2.ts:286-465`. Reset to defaults = write `mouse button` with the button's own ID for the 5 buttons (`hid.ts:914-919`).

### 4.11 Lighting (V2: DPI stage colours, page 2)

| Function | Request | Response |
|---|---|---|
| Read | `02 02 81 13 <prof>`, attempts 2 | 6 × `R G B` from `[1]` |
| Write | `02 02 01 13 <prof> R G B ×6` | read back |

All 6 colours are always sent. Defaults: `#ff0000 #0000ff #00ff00 #ff00ff #ffff00 #ffffff` (`beast-x-v2.ts:227-260`, `hid.ts:834-864`).

### 4.12 Macros (page 4, 4 slots; out of scope for the app, listed for completeness)

| Command | Request | Notes |
|---|---|---|
| Read slot ids | `02 04 85 08 00 04` | ids u16 BE from `[4]` |
| Read data size | `02 04 81 06 <slotH> <slotL>` | size u32 BE in `[2..5]` |
| Read data chunk | `02 04 83 <7+n> <slotH> <slotL> <off u32 BE> <n≤50>` | data from `[7]` |
| Allocate | `02 04 01 06 <slotH> <slotL> <size u32 BE>` | Sent before the data |
| Write data chunk | `02 04 03 <7+n> <slotH> <slotL> <off u32 BE> <n≤51> <bytes>` | |
| Delete | `02 04 02 02 <slotH> <slotL>` | |
| Read name / write name | `02 04 86 3a <slot> 38` / `02 04 06 <n+2> <slot> <n> <utf8>` | n ≤ 56 |

Macro event bytes (`beast-x-v2.ts:599-689`):
- Key down/up: `02/03 kc`.
- Modifier key down/up: `09/0a kc`.
- Mouse: `01 mask` (Left 1, Right 2, Middle 4, Back 8, Forward 0x10).
- Scroll: `10 01|ff`.
- Delay: `20 b`, `21 u16`, `22 u24` or `23 u32`.

### 4.13 Receiver screen settings (target `00`, page `05`; receivers with a screen only)

Source: `mouse-protocol` `hid.ts:213-226, 1055-1113`, `beast-x-v2.ts:695-707`. Sent on the 512-byte collection when the receiver has one, else on the 64-byte one. Replies carry the value at `payload[0]` (no profile byte). The Beast Miao 8K receiver has no screen and does not answer these (see Unknowns).

| Function | Request | Response payload | Encoding |
|---|---|---|---|
| Read screen state | `00 05 86 01` — | `[0]` | `0` off, anything else on |
| Set screen state | `00 05 06 01 <0\|1>` | read back with `86` | |
| Read default screen | `00 05 8A 01` — | `[0]` | `1` mouse stats, `2` USB monitor, `3` media (OpenMouse reads anything else as 1) |
| Set default screen | `00 05 0A 01 <1..3>` | read back with `8A` | |
| Read touch double-tap | `00 05 8C 03 00 01` | `[0]` | `1` on |
| Set touch double-tap | `00 05 0C 03 <0\|1> 01 02` | read back with `8C` | the `01 02` tail is sent as is by the vendor app; meaning unknown |

Image upload, locate, finish and delete (`00`, `04`, `05`, `09`) write the receiver's flash: see section 5.

## 5. DANGER — commands to blacklist

The code has **no firmware-update, DFU or bootloader command** for this driver. Searched `src/drivers/wlmouse/*`, `src/wlmouse/*` for `dfu|boot|ota|upgrade|update|flash|erase|reset|pair`.
Blacklist on the pair **(page, command)**, never on the command byte alone. `0x00`, `0x01`, `0x05` and `0x0D` are safe on other pages.

| Risk | Target | Page | Cmd | Args | Effect | Source |
|---|---|---|---|---|---|---|
| **Factory reset (mouse)** | `02` | `00` | `00` | `c0 01` (L=2) | Resets the mouse and reboots it with no reply. The driver sends it write-only. | `hid.ts:808-821` |
| **Factory reset (receiver/pairing)** | `01` | `00` | `00` | `c0 02` (L=2), then `c0` (L=**0**) | Resets the receiver side. **May drop the pairing** (not stated in the code). | `hid.ts:816-818, 823-832` |
| Reset profile | `02` | `00` | `0D` | `<prof>` (L=1) | Wipes one onboard profile to defaults | `hid.ts:795-806` |
| LCD delete images | `00` | `05` | `09` | `02` (L=1) | Erases user images in receiver flash | `hid.ts:1189-1192` |
| LCD write image / locate / finish | `00` | `05` | `00` / `04` / `05` | see `hid.ts:1119-1146`, `beast-x-v2.ts:763-809` | Writes receiver flash, up to 13 MiB | idem |
| LCD set state / default screen / double-tap | `00` | `05` | `06` / `0A` / `0C` | | Writes receiver settings | `hid.ts:1078-1113` |
| Macro allocate / data / delete | `02` | `04` | `01` / `03` / `02` | | Writes macro flash | `hid.ts:974-1052` |
| Unknown | any | any | any write not listed in this spec | | Treat as unsafe: the firmware may hide factory or DFU commands | — |

Allowlist in Mousy (`WlMouseCommandPolicy`), deny by default. A write passes only when its feature is validated on that very USB id (`DeviceCatalog`):
- Target `00` (receiver): read page 0 `81`; page 5 reads `86 8A 8C`, writes `06 0A 0C`.
- Target `01`: read page 0 `8B` only.
- Target `02` (mouse): page 0 reads `81 83 85 86 87 88 8E`, writes `07 08`, plus `05 0E` (profile switch and name) once Profiles is validated; page 1 reads `80 81 82 84 88 89 8A 8B 93 94`, writes `00 01 02 04 08 09 0A 0B 13 14`; page 3 reads `80 81`, write `01`, plus `00` (button mapping) once ButtonRemap is validated.
- Profiles and ButtonRemap are NotValidated on the Beast Miao (`0xA866`, `0xA867`) until tested by write, read back, restore: the app reads the profile count, names and button actions, and the policy refuses their writes. Adding both features to `BeastMiaoValidated` in `DeviceCatalog` opens them.
- Mousy renames only the active profile (rule 4 above) and writes button actions of the active profile. It reads and shows double click, LOD cycle, DPI lock, DPI cycle-down, scroll targets and macro actions but never writes them; a name is 1 to 56 UTF-8 bytes (no GBK fallback).
- Not allowed although safe: separate X/Y (page 1 `0D`), V2-only commands. Every DANGER row above stays forbidden.

## 6. Test vectors

Each 64-byte data block is shown up to its last non-zero byte; **pad with `00` to 64 bytes**. For Win32 `HidD_SetFeature`, prepend the report ID `00` (65 bytes in total).

| # | Setting (active profile = 1 unless stated) | Request data bytes | Origin |
|---|---|---|---|
| 1 | Read battery | `00 00 02 02 00 83` | derived, `hid.ts:126` + `codec.ts:22-31` |
| 2 | Read active profile | `00 00 02 01 00 85` | derived, `hid.ts:127` |
| 3 | Polling rate 8000 Hz | `00 00 02 02 01 00 01 80` | derived, `hid.ts:567, 1375-1378`, `index.ts:7` |
| 4 | Polling rate 1000 Hz | `00 00 02 02 01 00 01 01` | derived (first table match) |
| 5 | DPI stages 400 / 800 / 1600 (x = y) | `00 00 02 0e 01 01 01 03 01 90 01 90 03 20 03 20 06 40 06 40` | derived, `hid.ts:1348-1352`; layout checked by `hid.test.ts:138-140` |
| 6 | Active DPI stage = index 1 (2nd stage) | `00 00 02 02 01 02 01 02` | derived, `hid.ts:1295` |
| 7 | Lift-off Low (0.7 mm), Miao path | `00 00 02 02 01 08 01 87` | derived, `hid.ts:107-111, 580` |
| 8 | Lift-off exact 1.5 mm, precise | `00 00 02 03 01 08 01 15 0b` | derived, `beast-x-v2.ts:59-68`, `hid.ts:596` |
| 9 | Debounce 4 ms | `00 00 02 02 00 08 01 04` | derived, `hid.ts:1217`; profile byte checked by `hid.test.ts:92-111` |
| 10 | Motion sync on | `00 00 02 02 01 09 01 01` | derived, `hid.ts:1203` |
| 11 | Angle snapping off | `00 00 02 02 01 04 01 00` | derived |
| 12 | Ripple control on | `00 00 02 02 01 0a 01 01` | derived |
| 13 | Angle tuning −12° | `00 00 02 02 01 14 01 f4` | **copied**: `hid.test.ts:151-158` asserts byte 7 = `0xf4` |
| 14 | Sleep 300 s | `00 00 02 03 00 07 01 01 2c` | derived, `hid.ts:1231` |
| 15 | Back button → Forward | `00 00 02 06 03 00 01 04 00 01 01 05` | derived, `hid.ts:894-900` |
| 16 | Read DPI stages, profile 2 | `00 00 02 0a 01 81 02 06` | derived; profile 2 at byte 6 as in `hid.test.ts:108` |
| 17 | Switch to profile 2 | `00 00 02 01 00 05 02` | derived, `hid.ts:755-761` |
| 18 | Read paired mouse PID | `00 00 01 06 00 8b 02` | derived, `hid.ts:139` |
| 19 | **DANGER** mouse factory reset (must be blocked) | `00 00 02 02 00 00 c0 01` | derived, `hid.ts:815, 823-831` |

Response vectors (offset 0, shapes taken from the fake device in `hid.test.ts:48-71`):

- Battery, charging, 100 %: `a1 00 02 02 00 83 01 64` → Charging, 100.
- Active profile 2: `a1 00 02 02 00 85 02 00` → profile 2.
- One stage 1600: `a1 00 02 06 01 81 01 01 06 40 06 40` → stages `[{1600,1600}]`.
- Same reply shifted by one byte (`00 a1 00 02 06 01 81 …`) must decode the same (`hid.test.ts:79-84`).
- Sleeping mouse: `a0 …` (page/cmd zero) → retry.
- Unsupported: `a2 00 02 00 01 8b` → stop, feature absent.

## Unknowns

- **Beast Miao verification (2026-12-19, 8K receiver `0xA866`, receiver firmware 2.6).** Verified on real hardware with the app's driver: config collection is `MI_02`, page `0xFFFF`, 65-byte feature report; reads of firmware, battery, active profile, DPI stages (6 stages, up to 30000), active stage and polling (code `0x20` = 2000 Hz) decode as specified; polling write 2000 → 1000 → 2000 Hz and DPI table write (stage 2: 800 → 850 → 800) were read back unchanged; set active stage (stage 2 -> 3 -> 2) was read back too. A sleeping mouse answers `A0` until moved. Everything else in this spec (wired `0xA867`, LOD, buttons, other settings) is still unverified.
- **Beast Miao wired and settings (2026-12-19, wired `0xA867`, mouse firmware 2.11).** Verified with the app's driver, each value written, read back, then restored, final state equal to the start: DPI table (stage 2: 800 → 850 → 800), polling 1000 → 500 → 1000 Hz, active stage 2 → 1 → 2, lift-off preset 1.0 → 0.7 mm (`08`, Miao path), debounce 0 → 1 ms, motion sync, angle snapping, ripple control, hyper mode, button combinations (page 3), angle tuning 0 → −30°, sleep 60 → 30 s, turbo off → on → off with hyper mode on. Every setting of sections 4.6 to 4.9 except the V2-only ones answered on the wired link. The same pass through the 8K receiver `0xA866` (receiver firmware 2.6, mouse wireless) passed too, every value read back and restored. Then, through the receiver: active profile 1 → 2 → 1 (3 profiles), rename of the active profile `Profile 1` → `UniTest` → `Profile 1`, Forward button mouse-button 5 → 4 → 5; final state equal. **The factory profile names are UTF-16LE** (`50 00 72 00 …`, count byte 17, the last zero cut), not UTF-8: the vendor app decodes them as UTF-8 and the zeros do not show. Mousy reads both (a zero byte inside the name means UTF-16LE) and writes a name in the encoding it already has.
- **8K receiver `0xA866` (firmware 2.6).** Its collections: MI_00 (mouse), MI_01 (keyboard, consumer, system, vendor `0xFFA0` and `0xFFFF` usage 1, no feature report), MI_02 `0xFFFF` usage 0 with the 65-byte feature report. **No 512-byte collection.** The paired-product read (`01 00 8B 06 02`) answers `A8 67` (the wired PID of the Miao). The screen commands (target `00`, page `05`: `86`, `8A`, `8C`) get no answer on MI_02: this receiver has no screen.
- **HID usage page / usage** of the config interface are not in the code. Identify the interface on Windows by `FeatureReportByteLength == 65` on report ID 0. Check whether the 8K receiver also exposes a 512-byte LCD interface.
- **Real DPI limits of the Miao.** The code applies the non-V2 limits 50..30000 step 50 by default. The sensor may allow more (u16 allows up to 65535) or finer steps.
- **8000 Hz wired vs wireless.** The code has no difference. The max rate comes from the USB product string (`(\d+)K`). The real string of `0xA866`/`0xA867` is unknown, so the 8K limit and the wired 8K support are not confirmed.
- **Length byte on reads.** Its meaning is unclear: the DPI-stage read sends `0x0a`, but a 6-stage reply needs 26 bytes. The firmware probably ignores it or uses it only as a hint.
- **Serial read** asks for length 2, but the driver decodes the payload as ASCII text. The real format is unknown.
- **Profile echo.** In responses `payload[0]` is assumed to echo the profile (from the fake device). The real firmware is not shown.
- **Save / persistence.** No save or commit command exists in the code. It is not clear whether writes go to flash at once or only in RAM until a sleep or power cycle.
- **Factory-reset side effects** on pairing. The receiver packet with L=0 is also not explained.
- **Notification kinds** `0x03`, `0x06`, `0x08` on input report 4 are not named.
- **V2-only features** (colours, sensor position, Dynamic DPI, BHop, profile names, macros, LCD) on the Miao: unknown. A `0xA2` reply means unsupported.
- `setDynamicDpiPreview` (`hid.ts:739-748`) sends `02 01 1a 09 00 <en> 64`, with profile byte `0`. Its purpose is not documented. Do not use it.
- `mouse-protocol` `package.json` says version `0.1.0` at HEAD, but `openmouse` pins the published `0.88.0`. HEAD may differ from what the app ships.

## 7. Lamzu (same CompX protocol, read-only)

Mousy's WLMOUSE driver also reads the Lamzu models of the top-100 list (`docs/protocols/top-100-mice.md` rows 20, 38, 50, 56, 65, 74, 96). Source: OpenMouse `mouse-protocol` commit `69cc6b9` (AGPL-3.0). No Lamzu was tested on hardware: every feature stays NotValidated, macros Blocked. Since the proof audit only the rows of section 8.1 are in the catalog; sections 7 and 7.1 describe the protocol and every id found.

- **Same commands.** The generic Lamzu driver (`src/drivers/lamzu/hid.ts` lines 96-160) uses targets `00`/`01`/`02`, the 64-byte report 0 frame and the reads of sections 4.1, 4.2, 4.3 (active profile), 4.4, 4.5, 4.6, 4.7, 4.8 (`01 84`, `01 89`, `01 8A`, `01 8B`) and the sleep read of 4.9 (`00 87`), plus the paired-product read (`01 00 8B`). Lift-off codes (`87`/`01`/`02`, `hid.ts` lines 109-113), polling codes (`src/lamzu/index.ts` lines 250-253) and the DPI table (`src/compx/codec.ts` lines 24-35) decode as here. These Lamzu models need no `mouseTarget` override (`index.ts` lines 148-152).
- **Not sent to Lamzu.** It never reads turbo (`01 93`, which it calls "competitive mode"), angle tuning (`01 94`), button combinations, profile count and names, button mapping or receiver screens. Mousy reads only the features the catalog lists for a model (`WlMouseDriver` `listedFeatures`), so none of these reach a Lamzu.
- **Per-model limits** (`index.ts` lines 32-33, 185-236): wired and 1K receivers 125-1000 Hz, 8K receivers 500-8000 Hz, DPI 50 to 30000 in steps of 50 (`hid.ts` lines 87-89); the 54H20 Thorn V2 and the shared `0x002E` receiver go to 50000. Held in `DeviceCatalog.Compx.cs`.
- **Vendor ids** (`index.ts` lines 31, 136-146): `0x373E` is the CompX ODM id shared with CRDRAKO and Attack Shark (CRDRAKO's wired KO-ONE puts the mouse on target `00`, so only listed Lamzu ids are added); `0x37B0` is Lamzu's own id. Bootloader ids `0x0002`, `0x0004`, `0x0008`, `0x000A` (`index.ts` lines 178-183) are never listed.
- **Differs, not modelled.** Lamzu's sleep choices are 10, 30, 60, 300, 600 and 1800 s (`hid.ts` line 79), WLMOUSE's 30 s to 30 min and never. Read-only, so a 10 s value only shows outside the WLMOUSE choices.
- **Left out.** Atlantis Mini 4K (`0x3554`, report-8 flash protocol, `src/lamzu/atlantis.ts`).

### 7.1 Wave 3 (2026-12-20): every other CompX page/command model with a confirmed id

Same source, same rules: read-only, macros Blocked, limits per row in `DeviceCatalog.Compx.cs`. Every id below is in `src/lamzu/index.ts`, the table the generic Lamzu driver accepts (`src/drivers/lamzu/hid.ts` lines 200-207); none was tested on hardware.

- **Lamzu, `0x37B0`** (`index.ts` lines 185-236): Tachi `0005`/`000B`/`000C`, Paro Aurora `0007`/`000D`/`000E`, Tachi Lite `001C`/`001E`, Atlantis OG Champion `0025`/`0027`, Maya M (54H20) `002C`, DM198 (54H20) `0034`, DM198_OP (54H20) `0038`, Aurora 54H20 8K receiver `0036`, Maya X (54H20) `003A`/`003B`, Maya (54H20) `003C`, Atlantis Mini (54H20) `003E`/`003F` (receiver 125, 500-8000 Hz), Thorn V2 (54H20 3955) `0040`, Orcus `0042`, Maya X (LM20) `0044`, Mini (LM20) `0046`/`0054`, Aurora LM20 8K receiver `0048`, Maya (LM20) `0050`, Maya M (LM20) `0052`, Orcus V2 (LM20) `0056`, LX11 (LM20) `0058`, Inca V2 (LM20) `005A`. Rates as listed there; DPI to 50000 where `maxDpi: 50000`.
- **Other brands on `0x373E`** (`index.ts` lines 63-135): CRDRAKO KO-ONE receiver `006B` (125-8000 Hz), Attack Shark R5 Ultra `0046`/`0047`, R6 `0021`/`0022`, R8 `003A`/`003B` (wired 125-1000, receiver 125-8000, DPI 42000), RAWM Leviathan V4 GT `0098`/`0099` (125-8000, DPI 45000), Vancer Akitsu Medium 3950 `0066`/`0067` and Akitsu 3395 `0009`/`000A` (wired 500-1000, receiver 500-8000, 3395 DPI 26000; hyper mode not listed, the Web HUB disables it, lines 55-59). OpenMouse's web app lists CRDRAKO KO-ONE, Attack Shark R5 Ultra/R6/R8 with these ids (`openmouse` commit `a569d0a`, `src/features/hardware-test/supported-devices-data.ts` lines 111, 123-124, 310). Attack Shark's own driver hands these ids to the Lamzu driver (`src/drivers/attackshark/hid.ts` lines 672-673).
- **Brand.** Several brands share `0x373E`, so each row carries its brand and `DeviceCatalog.BrandOf(KnownDevice)` returns it; `BrandOf(vendorId)` stays the vendor default ("Lamzu").
- **Left out.** CRDRAKO KO-ONE wired `006A`, LunaFury LUNA33 wired `0032` and TYPE33 wired `0054`: the mouse answers on target `00` (`mouseTarget: 0x00`, `index.ts` lines 78-99, used at `hid.ts` line 1096), Mousy's driver always sends `02`. LunaFury LUNA33 `0033` and TYPE33 `0084`: their DPI table, active stage and sleep use LunaFury codecs (`hid.ts` lines 306, 357-362, 585). Bootloader ids of `index.ts` lines 37-40 and 178-183. Scyrox and Zaopin (`0x3554`, report-8 flash, `src/scyrox/index.ts` lines 4-10). Attack Shark X3 (page `0x000B`, ids shared). GravaStar (no per-model id).

## 8. Catalog proof (2026-12-20)

User rule (2026-12-20): a model stays in the catalog only with concrete proof that it speaks this protocol (a hardware test record or a USB capture of that model). A vendor model table, a bare id list or "same family" is not proof. Sources: OM = `mouse-protocol` commit `69cc6b9`, OMA = `openmouse` commit `a569d0a` `src/features/hardware-test/supported-devices-data.ts`. OMA's `supported` status is not proof: that table is re-checked against the driver registry (file header), and it lists as `supported` ids OM itself marks untested (Inca `000F`).

### 8.1 Kept

| VID:PID | Model | Proof |
|---|---|---|
| `36A7:A866`, `A867` | WLMOUSE Beast Miao (8K receiver, cable) | Validated by the user on hardware (2026-12-19) |
| `37B0:0009`, `0010` | Lamzu Inca (cable, 8K receiver) | OM `src/lamzu/index.ts:149-150`, `docs/lamzu-inca-testing.md:20` |
| `37B0:0001` | Lamzu Aurora 8K receiver | OM `src/lamzu/index.ts:173-174` |
| `373E:0046`, `0047` | Attack Shark R5 Ultra | OM `src/lamzu/index.ts:43` ("Only the R5 Ultra has been seen on hardware") |
| `373E:0066`, `0067` | Vancer Akitsu Medium 3950 | OM `src/lamzu/index.ts:45-46`; OM `captures/vancer-akitsu-medium/` |

### 8.2 Waiting for proof

| VID:PID | Model | Where the id came from |
|---|---|---|
| `36A7:A864`, `A863` | WLMOUSE Huan (cable, 8K receiver shared with Huan M) | OM `src/drivers/vendors.ts:911-936` (`WLMOUSE_PRODUCTS`); WLMOUSE Hub `env-models.json` |
| `36A7:A859` | WLMOUSE Huan M (cable) | WLMOUSE Hub `env-models.json` only |
| `36A7:A873`, `A872` | WLMOUSE Strider | OM `vendors.ts:911-936` |
| `36A7:A875`, `A874` | WLMOUSE Ying | OM `vendors.ts:911-936` |
| `36A7:A869`, `A868` | WLMOUSE Beast Mini Pro | OM `vendors.ts:911-936` |
| `36A7:A861`, `A860` | WLMOUSE Beast G | OM `vendors.ts:911-936` |
| `36A7:A857`, `A856` | WLMOUSE Beast X V2 | OM `vendors.ts:911-936`; `src/wlmouse/beast-x-v2.ts:11-14` (checked against the WLMOUSE Hub, not hardware) |
| `36A7:A879`, `A878` | WLMOUSE Sword X | OM `vendors.ts:911-936`; OMA:285 `supported` only |
| `36A7:A886`, `A885` | WLMOUSE Beast Mini | OM `vendors.ts:911-936`; OMA:283 `supported` only |
| `36A7:A881`, `A880` | WLMOUSE Beast Max | OM `vendors.ts:911-936`; OMA:286 `supported` only |
| `36A7:A884`, `A883` | WLMOUSE Beast X | OM `vendors.ts:911-936`; OMA:282 `supported` only |
| `36A7:A871`, `A870` | WLMOUSE Beast X Pro | OM `vendors.ts:911-936`; OMA:284 `supported` only |
| `36A7:A882` | WLMOUSE 1K receiver (125-1000 Hz) | OM `vendors.ts:932, 940` (`WLMOUSE_MAX_POLLING_HZ`) |
| `373E:001C`, `001D`, `001E` | Lamzu Maya X (cable, 1K receiver, 8K receiver) | OM `src/lamzu/index.ts:75-77`; OMA:306 `supported` only |
| `373E:006B` | CRDRAKO KO-ONE 8K receiver | OM `src/lamzu/index.ts:82-85`; OMA:310 `supported` only |
| `373E:0016`; `37B0:001F` | Lamzu Maya X V2 (8K receiver; cable) | OM `src/lamzu/index.ts:74, 205` |
| `37B0:000F` | Lamzu Inca 1K receiver | OM `src/lamzu/index.ts:195`; "NOT exercised on hardware" (lines 162-166) |
| `37B0:0003` | Lamzu Aurora 1K receiver | OM `src/lamzu/index.ts:187` |
| `37B0:0005`, `000B`, `000C` | Lamzu Tachi | OM `src/lamzu/index.ts:188-190` |
| `37B0:0007`, `000D`, `000E` | Lamzu Paro Aurora | OM `src/lamzu/index.ts:191-193` |
| `37B0:0011`, `0013`, `0015` | Lamzu Maya | OM `src/lamzu/index.ts:197-199`; the Maya tested by OM is on `3554:F50F`/`F510` (`docs/lamzu-maya-testing.md:13-16`) |
| `37B0:0017`, `0019`, `001B` | Lamzu Thorn | OM `src/lamzu/index.ts:200-202`; the Thorn tested by OM is on `3554:F510` (`docs/lamzu-thorn-testing.md:11-13`) |
| `37B0:001C`, `001E` | Lamzu Tachi Lite | OM `src/lamzu/index.ts:203-204` |
| `37B0:0021`, `0023` | Lamzu Thorn V2 | OM `src/lamzu/index.ts:206-207` |
| `37B0:0025`, `0027` | Lamzu Atlantis OG Champion | OM `src/lamzu/index.ts:208-209`; OM's Atlantis OG capture is `25A7:FA7B`/`FA7C` |
| `37B0:0028`, `002A`, `002B` | Lamzu Atlantis Mini | OM `src/lamzu/index.ts:210-212` |
| `37B0:002C` | Lamzu Maya M (54H20) | OM `src/lamzu/index.ts:213` |
| `37B0:002E` | Lamzu 8K receiver shared by Maya M and Thorn V2 | OM `src/lamzu/index.ts:214` |
| `37B0:0030`, `0032` | Lamzu Thorn V2 (54H20) | OM `src/lamzu/index.ts:215-216` |
| `37B0:0034`, `0038` | Lamzu DM198, DM198_OP (54H20) | OM `src/lamzu/index.ts:217, 219` |
| `37B0:0036` | Lamzu Aurora 54H20 8K receiver | OM `src/lamzu/index.ts:218` |
| `37B0:003A`, `003B` | Lamzu Maya X (54H20) | OM `src/lamzu/index.ts:220-221` |
| `37B0:003C` | Lamzu Maya (54H20) | OM `src/lamzu/index.ts:222` |
| `37B0:003E`, `003F` | Lamzu Atlantis Mini (54H20) | OM `src/lamzu/index.ts:223-224` |
| `37B0:0040` | Lamzu Thorn V2 (54H20 3955) | OM `src/lamzu/index.ts:225` |
| `37B0:0042` | Lamzu Orcus | OM `src/lamzu/index.ts:226` |
| `37B0:0044`, `0046`, `0054`, `0050`, `0052`, `0056`, `0058`, `005A` | Lamzu Maya X, Mini (cable, 8K receiver), Maya, Maya M, Orcus V2, LX11, Inca V2 (all LM20) | OM `src/lamzu/index.ts:227-235` |
| `37B0:0048` | Lamzu Aurora LM20 8K receiver | OM `src/lamzu/index.ts:229` |
| `373E:0021`, `0022` | Attack Shark R6 | OM `src/lamzu/index.ts:44` ("only the R5 Ultra has been seen on hardware"); OMA:123 `likely` |
| `373E:003A`, `003B` | Attack Shark R8 | OM `src/lamzu/index.ts:44`; OMA:124 `likely` |
| `373E:0098`, `0099` | RAWM Leviathan V4 GT | OM `src/lamzu/index.ts:64-65` ("not yet tried on hardware") |
| `373E:0009`, `000A` | Vancer Akitsu 3395 | OM `src/lamzu/index.ts:50-52` (Arbiter Web HUB table) |

The per-row limits code (`CompxLimitsOf`) and its tests stay; a row moves back with its limits once a capture or a hardware report names the model.
