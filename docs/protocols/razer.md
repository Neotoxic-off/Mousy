# Razer mice — HID configuration protocol (read-only driver)

Spec for a **read-only** Razer mouse driver: detect, firmware, serial, battery (percent and charging), DPI (current and stages), polling rate.
Writes are out of scope until validated on real hardware (`.chef.md`).
Write commands are listed only so the code can block them (see [DANGER](#8-danger--write-commands-to-block)).
It is extracted from open-source drivers and from captures made by others.
Nobody verified it on hardware for Mousy (see [Unknowns](#unknowns)).

## 1. Sources and licenses

| Source | Commit (date) | License | Verdict for Mousy (AGPL-3.0) |
|---|---|---|---|
| OpenMouse `mouse-protocol` (TypeScript, WebHID + node-hid) — https://github.com/OpenMouse-Project/mouse-protocol | `69cc6b9d3476b5c5914bbe3df3c4b4162640a303` (2026-12-16) | AGPL-3.0-or-later (`LICENSE`, `package.json:5`) | **Port allowed.** Same license. Keep the copyright notice. |
| openrazer (Linux kernel driver + daemon) — https://github.com/openrazer/openrazer | `d2ef6275b0a4b8accc30df10993dd0c2ed7f26dd` (2026-12-08) | GPL-2.0-or-later (`LICENSES/GPL-2.0-or-later.txt`; SPDX header in every driver file, e.g. `driver/razermouse_driver.c:1`) | **Facts only.** "Or later" makes a port legal (take it as GPL-3.0, then AGPL-3.0 §13 allows the combination), but the ported files would stay GPL-3.0, not AGPL. Keep the repo single-license: re-implement from facts. |
| OpenRGB `RazerController` — https://gitlab.com/CalcProgrammer1/OpenRGB | `b387c49fbfc329152f8b4977105b5cdb3ac41cb9` (2026-12-18) | GPL-2.0-or-later (SPDX, `Controllers/RazerController/RazerController/RazerController.cpp:9`) | **Facts only**, same reason. |
| librazermacos — https://github.com/1kc/librazermacos | `556f186b43e88a764571103688c7a9894f6ea471` (2026-04-08) | GPL-2.0-or-later (header, `src/lib/razermouse_driver.c:2-5`) | **Facts only.** It is a macOS port of openrazer. It sends raw USB control requests (`src/lib/razercommon.c:20-27, 66-73`), not HID calls. Nothing new for Windows. |
| hidapi (used by OpenRGB and node-hid) — https://github.com/libusb/hidapi | `2df47a9c5eb9e8d2ebd39aa2db9a64591eb2fff3` (2026-12-02) | GPL-3.0 / BSD / HIDAPI (`LICENSE.txt`) | Cited for Windows behavior only. |
| Razer | — | — | No public documentation of this protocol. The Chroma SDK covers lighting only. |

Main files read (line numbers at the commits above):

| File | Content |
|---|---|
| openrazer `driver/razercommon.h:78-136` | Status codes, `struct razer_report`, field comments |
| openrazer `driver/razercommon.c:20-143` | SET_REPORT / GET_REPORT control transfers, CRC, report init |
| openrazer `driver/razerchromacommon.c` | Request builders (lines per command below) |
| openrazer `driver/razermouse_driver.c:33-185` | Interface index and wait per PID, retry loop, status handling |
| openrazer `driver/razermouse_driver.c:805-4356` | Per-PID transaction id and decoding of every read used here |
| openrazer `driver/razermouse_driver.h:61-143` | PIDs, waits, max DPI stages |
| openrazer `daemon/openrazer_daemon/hardware/mouse.py` | `DPI_MAX`, `POLL_RATES` per model |
| OpenMouse `src/razer/codec.ts:1-700, 857-874` | Frame, read/write commands, decoders (verified on a Viper V3 Pro, firmware 1.12) |
| OpenMouse `src/razer/devices.ts:1-761` | Per-PID table: transaction id, transport, max DPI, rates, verified flag |
| OpenMouse `src/drivers/razer/hid.ts` | Interface choice, exchange loop, status reads |
| OpenMouse `src/drivers/razer/protocol.test.ts` | Test vectors |
| OpenMouse `docs/razer-testing.md`, `captures/razer-deathadder-v3-pro/` | Hardware sessions, **including Windows 11 over hidapi** |
| OpenRGB `Controllers/RazerController/*` | Windows interface choice, Synapse mutex |

## 2. Transport

### 2.1 USB level (what Linux and macOS send)

| Item | Value | Source |
|---|---|---|
| Vendor ID | `0x1532` | openrazer `razercommon.h:26` |
| Request | Host-to-device `SET_REPORT` (`bmRequestType 0x21`, `bRequest 0x09`), then device-to-host `GET_REPORT` (`0xA1`, `0x01`) | `razercommon.c:26-35, 78-87` |
| `wValue` | `0x0300` = report type **Feature**, report ID **0** | `razercommon.c:30, 82` |
| `wIndex` | USB interface number. **0** for most mice. **3** for Basilisk V3 `0x0099`, Basilisk V3 35K `0x00CB`, Naga X, Viper V4 Pro `0x00E5`/`0x00E6` | `razermouse_driver.c:36, 106-117` |
| Length | 90 bytes, no report-ID byte on the wire | `razercommon.h:137` (`static_assert(sizeof == 90)`) |

### 2.2 Windows level (hid.dll)

| Item | Value | Source |
|---|---|---|
| Collection (default) | Interface `MI_00`, top-level collection **Generic Desktop Mouse** (usage page `0x0001`, usage `0x0002`) | OpenRGB `RazerControllerDetect.cpp:382, 415` (interface `0x00`, page `0x01`, usage `0x02`); OpenMouse `hid.ts:183-197`; `captures/razer-deathadder-v3-pro/README.md:3-6` |
| Collection (Basilisk V3 / 35K) | Interface `MI_03`, **Consumer Control** (usage page `0x000C`, usage `0x0001`) | OpenRGB `RazerControllerDetect.cpp:361-362` |
| Vendor collection | Some models also answer on a vendor collection (usage page `>= 0xFF00`): OpenMouse accepts one for its `STANDARD` (Chroma-era) preset, the HyperPolling dongle `0x00B3` and the Viper V3 Pro SE `0x00DE`/`0x00DF` | OpenMouse `devices.ts:128-129, 300-311, 552, 628, 637`; `hid.ts:199-206` |
| Buffer | **91 bytes**: `buf[0] = 0x00` (report ID), then the 90-byte frame. OpenRGB's struct puts `report_id` first and sends `sizeof` = 91 | OpenRGB `RazerController.h:236-250`, `RazerController.cpp:2090-2101` |
| Calls | `HidD_SetFeature(91 bytes)`, wait, `HidD_GetFeature(91 bytes, buf[0] = 0)` | OpenRGB `RazerController.cpp:2090-2101` (`hid_send_feature_report` / `hid_get_feature_report`) |
| Several interfaces | The mouse shows 4 interfaces. On a receiver, 2 carry a mouse collection; only one answers. Pick by interface number (`&mi_00`), not by name. | OpenMouse `docs/razer-testing.md:59-64` |

## 3. Windows feasibility (critical point)

### 3.1 Evidence

1. **Windows owns mouse collections exclusively.** An app can still open the device interface **with zero access rights** and call `HidD_Xxx` routines.
   Source: Microsoft Learn, "HID architecture" (https://learn.microsoft.com/windows-hardware/drivers/hid/hid-architecture): "If RIM opens a device in exclusive mode, the user can still open a HID device interface without requesting read and write permissions and obtain HID device information via HIDClass support routines (HidD_GetXxx)."
2. **hidapi relies on it for feature reports.** It first opens read/write. If that fails, it reopens with `dwDesiredAccess = 0`, with the comment "System devices, such as keyboards and mice, cannot be opened in read-write mode … However, feature reports can still be sent and received."
   Source: hidapi `windows/hid.c:363-366` (`desired_access = open_rw ? (GENERIC_WRITE | GENERIC_READ) : 0`), `windows/hid.c:1014-1023`.
3. **It works on real hardware on Windows 11.** OpenMouse drove a DeathAdder V3 Pro (receiver `0x00B7` and cable `0x00B6`, firmware 2.1) from Node over hidapi (node-hid) on Windows 11. Control interface: `MI_00`, the Generic Desktop Mouse collection. 486 feature reports each way, every reply status `0x02`. Synapse was quit.
   Source: `captures/razer-deathadder-v3-pro/README.md:1-6`, `docs/razer-testing.md:206-216`.
   The Viper V3 HyperSpeed `0x00B8` was also driven on Windows 11 over hidapi (`docs/razer-testing.md:131-135`).
4. **OpenRGB** (Windows build uses hidapi, `OpenRGB.pro:337, 397`) opens the same mouse collection for all its Razer mice (`RazerControllerDetect.cpp:257-497`). It never reads input on it.
5. **Synapse is a conflict, not a requirement.** No source needs Synapse. OpenMouse says: "Quit Razer Synapse first — it holds the control interface open and reads then time out" (`docs/razer-testing.md:3-4`). Razer services "can return unrelated `0x0f/0x03` feature reports" (`docs/razer-testing.md:35-36`).
   OpenRGB serializes with Synapse through a named mutex: `CreateMutex(&sa, FALSE, "Global\\RazerLinkReadWriteGuardMutex")`, held around each send (`RazerDeviceGuard.cpp:50-61`, `RazerController.cpp:2098-2099`).

### 3.2 Verdict per family

| Family | Windows collection | Works through hid.dll? | Blocked by Mousy's rule today? |
|---|---|---|---|
| Modern mice and HyperSpeed receivers (DeathAdder V2/V3/V4, Viper V2/V3, Cobra, Naga V2, Basilisk V3 Pro/X, Orochi V2 USB) | `MI_00` mouse `0x0001/0x0002` | **Yes**, zero-access handle, feature reports only. Verified on DA V3 Pro and Viper V3 HyperSpeed (Windows 11). | **Yes** |
| Basilisk V3 / V3 35K (`wIndex 3`) | `MI_03` consumer `0x000C/0x0001` | Yes (OpenRGB). Not verified by OpenMouse on Windows. | **Yes** |
| HyperPolling dongle `0x00B3`, Viper V3 Pro SE, Chroma-era wired mice | vendor `>= 0xFF00` on some revisions, else `MI_00` mouse | Yes | Only if they expose a vendor collection; which revision does is unknown |
| Orochi V2 Bluetooth `0x0095` | Bluetooth HID | Unknown; not the USB control channel | Out of scope |

### 3.3 Rule change needed

The rule "vendor usage page `>= 0xFF00` only" (`Devices.cs:33-35`, `HidTransport.cs:27-30`) blocks almost every Razer mouse. The minimal safe exception:

1. **Vendor `0x1532` only**, and only a PID in the Razer model table (section 7).
2. **Only the control collection of that PID:** `MI_00` with usage `0x0001/0x0002`, or `MI_03` with usage `0x000C/0x0001` for the PIDs in 2.1. Never a keyboard collection (`0x0001/0x0006`).
3. **Open with `dwDesiredAccess = 0`** (share read + write), like `HidEnumerator.Describe` already does. With zero access, `ReadFile`/`WriteFile` cannot succeed, so input can never be read.
4. **Only `HidD_SetFeature` / `HidD_GetFeature`**, report ID 0, 91-byte buffers. Never `HidD_GetInputReport`, `HidD_SetOutputReport`, `ReadFile` or `WriteFile`.
5. **Command allowlist**: only the exact read commands of section 6 (command id bit 7 set **and** listed). Everything else is refused before `HidD_SetFeature`.
6. Hold `Global\RazerLinkReadWriteGuardMutex` (wait with a timeout) around each set+get pair, so Synapse and OpenRGB do not interleave.

`HidTransport.Open` today opens `GENERIC_READ | GENERIC_WRITE` (`HidTransport.cs:32-39`). That fails on a mouse collection. The Razer path needs its own zero-access open.

## 4. Report frame (90 bytes, report ID not included)

| Offset | Field | Value | Source |
|---|---|---|---|
| 0 | status | Request: `0x00` (new command). Reply: see below. | `razercommon.h:108-115, 126` |
| 1 | transaction id | Per model and command (section 5.1). Bits: device `[2:0]`, id `[7:3]`. A reply echoes it. | `razercommon.h:92-98, 127`; OpenMouse `codec.ts:13-35` |
| 2-3 | remaining packets | u16 **big-endian**, `0x0000` | `razercommon.h:128` |
| 4 | protocol type | `0x00` | `razercommon.h:129` |
| 5 | data size | Argument byte count, max 80 | `razercommon.h:117, 130` |
| 6 | command class | e.g. `0x00` device, `0x04` DPI, `0x07` power | `razercommon.h:131` |
| 7 | command id | Bit 7 = direction: `1` = get (device to host), `0` = set. Get = set `\| 0x80`. | `razercommon.h:100-106, 119` |
| 8-87 | arguments | 80 bytes, unused = `0x00` | `razercommon.h:133` |
| 88 | CRC | XOR of bytes **2..87** (bytes 0 and 1 excluded) | `razercommon.c:104-124`; OpenMouse `codec.ts:49-52, 563-567` |
| 89 | reserved | `0x00` | `razercommon.h:135` |

### Reply status (byte 0)

| Value | Meaning | Source |
|---|---|---|
| `0x00` | new command (no answer yet) | `razercommon.h:108-109` |
| `0x01` | busy | `razercommon.h:80` |
| `0x02` | success | `razercommon.h:81` |
| `0x03` | failure | `razercommon.h:82` |
| `0x04` | no response / timeout | `razercommon.h:83, 112` |
| `0x05` | not supported | `razercommon.h:84` |

## 5. Sequencing rules

### 5.1 Transaction id

- Three values exist: `0xFF`, `0x3F`, `0x1F` (also `0x08` and `0x80` in rare openrazer paths). They do not follow family, age or connection. openrazer picks one per PID and per command (`razermouse_driver.c`, e.g. `824` `0x1f`, `887` `0x3f`, `905` `0xFF` in the firmware read).
- **A wrong id gets no reply at all** (OpenMouse `codec.ts:20-22`, `devices.ts:25-27, 219-222`).
- **The id can differ per command class on one mouse.** Viper Mini: reads `0xFF`, lighting `0x3F`, keymap `0x1F` (OpenMouse `viper-mini-hid.ts:51, 65, 120`). Cobra: reads `0xFF`, lighting `0x1F` (`cobra-hid.ts:31, 75`). This is why OpenRGB (lighting only) lists `0x1F`/`0x3F` where openrazer reads use `0xFF`/`0x3F`.
- **Within the reads**, a few models use another id for some commands (openrazer, models in section 7):
  - DPI stages `0x04/0x86`: `0xFF` on DA V2 Pro, DA V2 Mini, DA V2 Lite, Viper Mini, Viper 8K, Basilisk V3, Cobra (`razermouse_driver.c:3394`).
  - Idle time `0x07/0x83`: `0xFF` on DA V2 Pro and Orochi V2 (`razermouse_driver.c:3469-3569`).
  - Low battery threshold `0x07/0x81`: `0xFF` on DA V2 Pro, DA V2 X HyperSpeed, Viper V2 Pro, HyperPolling dongle, Basilisk V3 Pro (all), Cobra Pro, Orochi V2 (`razermouse_driver.c:3684-3782`).
- How to pick: use the table value per (PID, command). For a PID not in the table, do not guess: leave it unsupported. (A read probe over `0x1F`, `0x3F`, `0xFF` would be harmless, but is untested.)

### 5.2 Exchange loop

openrazer (`razermouse_driver.c:127-185`):
1. Compute the CRC. Send. Sleep a per-PID **wait** (table below). Get.
2. The reply must match request remaining-packets, class and command id. Else retry.
3. Status `0x02` → ok. Status `0x01` (busy) is **also treated as ok**, "some commands respond with 'busy' but succeed" (`:152-155`). For a read, a busy reply's arguments may be stale: Mousy should not accept busy as data.
4. Else wait 10 ms and retry, 5 attempts. Final status `0x03` → error, `0x05` → not supported, `0x04` → timed out.

OpenMouse (`hid.ts:106-107, 1321-1397`, `codec.ts:589-608`), verified on hardware:
1. Up to **6 sends**. After each send, up to **6 reads**, each after **100 ms**.
2. Reject a reply of the wrong length or bad CRC (resend). Busy → read again, no resend. `0x05` → unsupported, stop. Class/id mismatch on a getter → stale reply, resend.
3. Getters can be repeated safely. Setters are never auto-resent.
4. Failure text: "The mouse stayed busy — it may be asleep or out of range."

OpenRGB (`RazerController.cpp:1169-1195`): 3 sends × 25 reads, 2 ms apart; accept when transaction id, class and command match and status is not `0x00` or `0x01`.

Measured: DA V3 Pro on receiver, 16 exchanges in about 850 ms (`docs/razer-testing.md:214-216`).

### 5.3 Wait between set and get (openrazer, `razermouse_driver.h:138-141`, `razermouse_driver.c:33-122`)

| Wait | PIDs (section 7 subset) |
|---|---|
| 600 µs (`RAZER_MOUSE_WAIT_US`, default) | DA V2 `0x0084`, DA V2 Mini, DA V2 Lite, DA V3 `0x00B2`, Viper Mini, Viper 8K, Cobra, Basilisk V3 / 35K (on `wIndex 3`) |
| 31 ms (`RAZER_NEW_MOUSE_RECEIVER_WAIT_US`) | DA V2 X HyperSpeed, Viper V2 Pro, Cobra HyperSpeed, Cobra Pro, DA V3 Pro (+ALT), DA V3 HyperSpeed, Basilisk V3 Pro (all), Naga V2 Pro, Naga V2 HyperSpeed, Basilisk V3 X HyperSpeed, DA V4 Pro, Viper V3 Pro **wired**, Viper V3 Pro SE **wired** |
| 59.9 ms (`RAZER_VIPER_MOUSE_RECEIVER_WAIT_US`) | DA V2 Pro, Viper Mini SE, HyperPolling dongle `0x00B3`, Viper V3 HyperSpeed, Viper V3 Pro **wireless**, Viper V3 Pro SE **wireless**; Viper V4 Pro (on `wIndex 3`) |
| 400 ms (`RAZER_ATHERIS_RECEIVER_WAIT_US`) | Orochi V2 receiver `0x0094`, Bluetooth `0x0095`, 2026 `0x00E0` |

### 5.4 Wireless

- Each HyperSpeed receiver has **its own PID** (the "wireless" PIDs of section 7). The cable has another. The same mouse is two devices (`docs/razer-testing.md:66-68`).
- The receiver relays the same 90-byte frame to the mouse. No address byte. Same commands as wired.
- Busy replies are relayed traffic in progress (OpenRGB `RazerController.cpp:2104-2107` comment: devices behind a receiver "report busy while the command is relayed and drop any command sent in the meantime"; also `:1127`).
- Some commands differ by link. Viper V3 Pro: legacy polling `0x00/0x85` answers `0x05` on wireless; extended polling `0x00/0xC0` answers `0x05` on wired (`codec.ts:857-874`, `protocol.test.ts:142-150`).
- **Sleeping mouse:** no source documents the exact reply. OpenMouse just runs out of attempts. Status `0x04` ("no response") is the likely answer; unverified.

### 5.5 Handshake order (read-only)

From OpenMouse `readStatus` (`hid.ts:366-393`), reduced to the read-only scope:
1. Firmware `0x00/0x81` (mandatory; no reply = wrong id or wrong interface).
2. Serial `0x00/0x82` (optional).
3. If the model has a battery: battery `0x07/0x80`, then charging `0x07/0x84` (optional).
4. DPI `0x04/0x85`.
5. DPI stages `0x04/0x86` (optional).
6. Polling: try the model's preferred command, then the other one (`hid.ts:1283-1300`).

Battery and polling are enough for a live refresh.

## 6. Read commands (allowlist)

`T` = transaction id. Arguments are request bytes from offset 8. "Reply args" are reply bytes from offset 8.

| Function | Class / id | Data size | Request args | Reply args | Decode | Source |
|---|---|---|---|---|---|---|
| Firmware | `00` / `81` | `02` | — | `[0]` major, `[1]` minor | `"v{a0}.{a1}"` decimal | `razerchromacommon.c:67`; `razermouse_driver.c:960`; `codec.ts:98, 610-612` |
| Serial | `00` / `82` | `16` (22) | — | 22 ASCII bytes | Stop at `0x00`, trim. OpenRGB replaces non-printable bytes. | `razerchromacommon.c:59`; `razermouse_driver.c:1604-1606`; OpenRGB `RazerController.cpp:1142-1160` |
| Battery level | `07` / `80` | `02` | — | `[1]` = 0..255 | percent = `round(a1 * 100 / 255)` | `razerchromacommon.c:1057`; `razermouse_driver.c:1722`; `codec.ts:623-625`; daemon `dbus_methods/mamba.py:18-22` |
| Charging | `07` / `84` | `02` | — | `[1]` | `1` = charging, else not | `razerchromacommon.c:1067`; `razermouse_driver.c:1834`; `codec.ts:645-647` |
| DPI (current) | `04` / `85` | `07` | `[0]` = store: `0x00` NOSTORE or `0x01` VARSTORE | `[0]` store echo, `[1..2]` X, `[3..4]` Y | u16 **big-endian** | `razerchromacommon.c:1234`; `razermouse_driver.c:2944-2947`; `codec.ts:104, 183-185, 662-664` |
| DPI stages | `04` / `86` | `26` (38) | `[0]` = store | `[0]` store, `[1]` active stage (**1-based**), `[2]` count N, then N records of 7 bytes from `[3]`: `[stage no.] [xH xL] [yH yL] [00 00]` | max 5 stages | `razerchromacommon.c:1317`; `razermouse_driver.c:3337, 3420-3460`; `codec.ts:105, 193, 672-684` |
| Polling (legacy) | `00` / `85` | `01` | — | `[0]` divisor of 1000 | `0x01` 1000, `0x02` 500, `0x04` 250, `0x08` 125 Hz | `razerchromacommon.c:1092`; `razermouse_driver.c:2140-2150`; `codec.ts:106, 861-864` |
| Polling (extended, HyperPolling) | `00` / `C0` | openrazer `01`; OpenMouse `02` with `[0] = 0x00` | see left | `[0]` echo, `[1]` divisor of 8000 | `0x01` 8000, `0x02` 4000, `0x04` 2000, `0x08` 1000, `0x10` 500, `0x20` 250, `0x40` 125 Hz | `razerchromacommon.c:1138`; `razermouse_driver.c:2037-2075` (request at `:2048`); `codec.ts:107, 871-874` |
| Device mode | `00` / `84` | `02` | — | `[0]` mode, `[1]` param | `0x00` normal, `0x03` driver mode, `0x02` factory test | `razerchromacommon.c:10-57`; `razermouse_driver.c:4352-4353` |
| Idle time | `07` / `83` | `02` | — | `[0..1]` seconds, big-endian | range 60..900 | `razerchromacommon.c:1329`; `razermouse_driver.c:3567`; `codec.ts:102, 653-655` |
| Low battery threshold | `07` / `81` | openrazer `01`; OpenMouse `02` | — | `[0]` on the 0..255 scale | percent = `round(a0 * 100 / 255)`. `0x4D` = 30 %. | `razerchromacommon.c:1357`; `razermouse_driver.c:3781`; `codec.ts:103, 627-639` |

Store byte:
- openrazer reads DPI with **NOSTORE** `0x00` on every model in section 7 (`razermouse_driver.c:2802, 2872, 2891`), and DPI stages with **VARSTORE** `0x01` (`:3337`).
- OpenMouse (verified on Viper V3 Pro and DA V3 Pro) reads DPI with `0x01` and stages with `0x00` (`codec.ts:81, 104-105`). The DA V2 generation needs `0x00` for DPI (`codec.ts:74-80, 177-185`; `devices.ts:521`).
- For reads, either store returned the same DPI on firmware 1.12 (`codec.ts:75-77`). Pick per model; default `0x01` for V3-generation, `0x00` for V2.

Charging without a cell: openrazer answers `0` without asking for AA-battery models: DA V2 X HyperSpeed, Viper V3 HyperSpeed, Basilisk V3 X HyperSpeed, Orochi V2, Naga V2 HyperSpeed (`razermouse_driver.c:1742-1753`). Do not send `0x07/0x84` to them.

## 7. Models

`T` = transaction id for firmware, serial, battery, DPI, polling (exceptions in 5.1). Polling: `L` = legacy `00/85`, `X` = extended `00/C0`. Battery: `B` = level, `C` = charging command exists.
openrazer sources: PIDs `razermouse_driver.h:61-129`; T and commands `razermouse_driver.c:805-4356`; DPI and rates `daemon/.../hardware/mouse.py` (line given). OpenMouse: `devices.ts` (line given), `docs/razer-testing.md:14-29` for "verified".

| Model | Link | PID | T | Polling | Rates (Hz) | Max DPI | Battery | Verified by OpenMouse | Sources |
|---|---|---|---|---|---|---|---|---|---|
| DeathAdder V2 | wired | `0x0084` | `3F` | L | 125-1000 | 20000 | — | no | mouse.py:1207; devices.ts:521 (DPI store `0x00`) |
| DeathAdder V2 Pro | wired / receiver | `0x007C` / `0x007D` | `3F` | L | 125-1000 | 20000 | B C | no | mouse.py:1230-1254; devices.ts:581-582 |
| DeathAdder V2 Mini | wired | `0x008C` | `3F` | L | 125-1000 | 8500 | — | no | mouse.py:1371; devices.ts:523 |
| DeathAdder V2 Lite | wired | `0x00A1` | `1F` | L | 125-1000 | 8500 | — | no | mouse.py:1898; devices.ts:528 |
| DeathAdder V2 X HyperSpeed | receiver (AA) | `0x009C` | `1F` | L | 125-1000 | 14000 | B | no | mouse.py:1503; devices.ts:677 |
| DeathAdder V3 | wired | `0x00B2` | `1F` | X | 125-8000 | 30000 | — | no | mouse.py:1632; devices.ts:539 |
| DeathAdder V3 Pro | wired / HyperSpeed receiver | `0x00B6` / `0x00B7` | `1F` | L | 125-1000 | 35000 (openrazer) / 30000 (OpenMouse) | B C | **yes**, fw 2.1, Windows 11 | mouse.py:1650-1667; devices.ts:697, 710 |
| DeathAdder V3 Pro (alt. SKU) | wired / receiver | `0x00C2` / `0x00C3` | `1F` | wired L, `0x00C3` X (`razermouse_driver.c:2041-2048`) | `0x00C3`: 125-8000 | as above | B C | no | mouse.py:1675-1682; devices.ts:731-732 |
| DeathAdder V3 HyperSpeed | wired / receiver | `0x00C4` / `0x00C5` | `1F` | L | 125-1000 | 26000 | B C | no | mouse.py:2116-2134; devices.ts:733-734 |
| DeathAdder V4 Pro | wired / receiver | `0x00BE` / `0x00BF` | `1F` | X | 125-8000 | 45000 | B C | no | mouse.py:2032-2050; devices.ts:723-724 |
| HyperPolling Wireless Dongle (4K/8K, sold for DA V3 Pro / Viper V3 Pro) | receiver | `0x00B3` | `1F` | X | 125-8000 | 30000 | B C | no | mouse.py:1853; devices.ts:552 |
| Viper Mini | wired | `0x008A` | `FF` | L | 125-1000 | 8500 | — | **yes** (own driver) | mouse.py:10-29; viper-mini-hid.ts:45-51 |
| Viper Mini Signature Edition | wired / receiver | `0x009E` / `0x009F` | `1F` | X | wired 125-1000, wireless 125-8000 | 30000 | B C | no | mouse.py:1416-1435; devices.ts:583-584 |
| Viper 8KHz | wired | `0x0091` | `FF` | X | 125-8000 | 20000 | — | no | mouse.py:1395; devices.ts:527 |
| Viper V2 Pro | wired / receiver | `0x00A5` / `0x00A6` | `1F` | L (openrazer); OpenMouse uses X on `0x00A6` | 125-1000 | 30000 | B C | **yes** | mouse.py:1536-1553; devices.ts:451-452 |
| Viper V3 HyperSpeed | receiver (AA) | `0x00B8` | `1F` | L | 125-1000 | 30000 | B | **yes**, Windows 11 | mouse.py:1963; devices.ts:604 |
| Viper V3 Pro | wired / receiver | `0x00C0` / `0x00C1` | `1F` | wired L, wireless X | wired 125-1000, wireless 125-8000 | 35000 | B C | **yes**, fw 1.12 | mouse.py:2061-2079; devices.ts:453, 459 |
| Viper V3 Pro SE | wired / receiver | `0x00DE` / `0x00DF` | `1F` | as Viper V3 Pro (subclass) | — | 35000 | B C | no | mouse.py:2091-2108; devices.ts:251-256, 628, 637 |
| Basilisk V3 | wired, `MI_03` | `0x0099` | `1F` | L | 125-1000 | 26000 | — | no | mouse.py:1173; devices.ts:566 |
| Basilisk V3 35K | wired, `MI_03` | `0x00CB` | `1F` | L | 125-1000 | 35000 | — | no | mouse.py:1818; devices.ts:567 |
| Basilisk V3 Pro | wired / receiver | `0x00AA` / `0x00AB` | `1F` | L | 125-1000 | 30000 | B C | no | mouse.py:1691-1727; devices.ts:682-683 |
| Basilisk V3 Pro 35K | wired / receiver | `0x00CC` / `0x00CD` | `1F` | L | 125-1000 | 35000 | B C | no | mouse.py:1735-1771; devices.ts:737-738 |
| Basilisk V3 Pro 35K Phantom Green | wired / receiver | `0x00D6` / `0x00D7` | `1F` | L | 125-1000 | 35000 | B C | no | mouse.py:1779-1810 |
| Basilisk V3 X HyperSpeed | receiver (AA) | `0x00B9` | `1F` | L | 125-1000 | 18000 | B | no | mouse.py:1980; devices.ts:711 |
| Cobra | wired | `0x00A3` | `FF` | L | 125-1000 | 8500 | — | **yes** (own driver) | mouse.py:1922; cobra-hid.ts:25-31 |
| Cobra Pro | wired / receiver | `0x00AF` / `0x00B0` | `1F` | L | 125-1000 | 30000 | B C | no | mouse.py:1561-1590; devices.ts:684-685 |
| Cobra HyperSpeed | wired / receiver | `0x00DA` / `0x00DB` | `1F` | L | 125-1000 | 26000 | B C | no | mouse.py:1597-1624; devices.ts:686-687 |
| Orochi V2 | receiver (AA) / Bluetooth | `0x0094` / `0x0095` | `1F` | L | 125-1000 | 18000 | B | no | mouse.py:1300-1319; devices.ts:571 |
| Orochi V2 (2026) | receiver | `0x00E0` | `1F` | L | 125-1000 | 18000 | B | no | mouse.py:1326; devices.ts:572 |
| Naga V2 Pro | wired / receiver | `0x00A7` / `0x00A8` | `1F` | L | 125-1000 (hard-coded) | 30000 | B C | **yes**, fw 1.3 | mouse.py:995-1020; devices.ts:678-679; razer-testing.md:38 |
| Naga V2 HyperSpeed | receiver (AA) | `0x00B4` | `1F` | L | 125-1000 | 30000 | B | **yes**, fw 1.1 | mouse.py:1945; devices.ts:693 |

More PIDs (Chroma-era mice, Viper Ultimate, Basilisk V2, Naga Pro, Pro Click, Viper V4 Pro, Mouse Dock Pro …) are in openrazer `razermouse_driver.h` and OpenMouse `devices.ts:224-266` (transaction-id lists for 107 products). Add them as data, from the same sources.

### 7.1 Waiting for proof

User rule (2026-12-20): an id enters Mousy's catalog only with a hardware test record or a capture for that id. In the catalog: `0x00B6` / `0x00B7` (OM `devices.ts:697, 710`; capture `captures/razer-deathadder-v3-pro`), `0x00A5` / `0x00A6` / `0x00C0` / `0x00C1` (`devices.ts:451-465`, presets `verified: true` at lines 425 and 439), `0x00B8` (`devices.ts:604`; capture `captures/razer-viper-v3-hyperspeed`), `0x00B4` (`devices.ts:693`), `0x008A` and `0x00A3` (OM `docs/razer-testing.md:943-953` and `987-992`, "verified on hardware", own drivers). openrazer is not counted as proof: its README (lines 44-48) lists supported devices, with no per-model hardware test record.

The rows below stay out of the catalog until a capture or a hardware report covers them. Their codec facts are in the table above.

| PID | Name | Id source |
|---|---|---|
| `0x0084` | DeathAdder V2 | openrazer `mouse.py:1207`; OM `devices.ts:521` (OM `razer-testing.md:725`: not yet hardware-tested) |
| `0x007C` / `0x007D` | DeathAdder V2 Pro (wired / receiver) | openrazer `mouse.py:1230-1254`; OM `devices.ts:581-582` |
| `0x00B2` | DeathAdder V3 | openrazer `mouse.py:1632`; OM `devices.ts:539` |
| `0x00C2` / `0x00C3` | DeathAdder V3 Pro, alt. SKU (wired / receiver) | openrazer `mouse.py:1675-1682`; OM `devices.ts:731-732` |
| `0x00C4` / `0x00C5` | DeathAdder V3 HyperSpeed (wired / receiver) | openrazer `mouse.py:2116-2134`; OM `devices.ts:733-734` |
| `0x00BE` / `0x00BF` | DeathAdder V4 Pro (wired / receiver) | openrazer `mouse.py:2032-2050`; OM `devices.ts:723-724` |
| `0x009E` / `0x009F` | Viper Mini Signature Edition (wired / receiver) | openrazer `mouse.py:1416-1435`; OM `devices.ts:583-584` |
| `0x0099` | Basilisk V3 | openrazer `mouse.py:1173`; OM `devices.ts:566` (OM `razer-testing.md:1069-1071`: not verified) |
| `0x00CB` | Basilisk V3 35K | openrazer `mouse.py:1818`; OM `devices.ts:567` |
| `0x00AA` / `0x00AB` | Basilisk V3 Pro (wired / receiver) | openrazer `mouse.py:1691-1727`; OM `devices.ts:682-683` |
| `0x00CC` / `0x00CD` | Basilisk V3 Pro 35K (wired / receiver) | openrazer `mouse.py:1735-1771`; OM `devices.ts:737-738` |
| `0x00B9` | Basilisk V3 X HyperSpeed | openrazer `mouse.py:1980`; OM `devices.ts:711` |
| `0x0094` | Orochi V2 (receiver) | openrazer `mouse.py:1300-1319`; OM `devices.ts:571` |
| `0x00E0` | Orochi V2 (2026) (receiver) | openrazer `mouse.py:1326`; OM `devices.ts:572` |

## 8. DANGER — write commands to block

No source documents a firmware-update, bootloader, DFU, flash-erase or factory-reset command for Razer mice. Razer's updater is closed. So **block by allowlist**: send only the 11 reads of section 6. Everything below is a known write; all are blocked in the read-only driver.

| Class / id | Effect | Risk | Source |
|---|---|---|---|
| `00` / `04` | **Set device mode**. `0x03` = driver mode (buttons stop acting normally), `0x02` = factory test mode | **DANGER**. openrazer itself refuses mode `0x02` | `razerchromacommon.c:10-49` |
| `00` / `46`, `00` / `41` | **HyperPolling dongle pairing** (step 1, step 2 with mouse PID) | **DANGER**: can unpair the mouse | `razerchromacommon.c:1669-1695`; `razermouse_driver.c:6036-6068` |
| `00` / `42` | **HyperPolling dongle unpair** (sent on `0xFF`) | **DANGER** | `razerchromacommon.c:1697`; `razermouse_driver.c:6070-6100` |
| `00` / `05`, `00` / `40` | Set polling (legacy / extended; the extended one is sent twice, args `0x00` then `0x01`) | The receiver re-links; replies can be garbage meanwhile | `razerchromacommon.c:1104, 1153`; `codec.ts:135-147`; `hid.ts:1331-1337` |
| `04` / `05`, `04` / `06`, `04` / `01` | Set DPI, DPI stage table (fixed 38-byte payload), byte DPI | Stored on the mouse. A wrong length can corrupt stored settings | `razerchromacommon.c:1211, 1246, 1281`; `codec.ts:122-131` |
| `07` / `01`, `07` / `03` | Set low-battery threshold, idle time | Persist across power cycles | `razerchromacommon.c:1341, 1369`; `docs/razer-testing.md:231-233` |
| `07` / `02`, `07` / `10`, `07` / `15` | Dock brightness, dongle LED modes | Low | `razerchromacommon.c:1653-1735` |
| `02` / `0C`, `02` / `02`, `02` / `06`, `02` / `14..17` | Button mapping / keymap, scroll wheel modes | Persistent; can disable a button. Some writes report OK but do nothing on the wrong id | `codec.ts:37-47, 141-167`; `razerchromacommon.c` (class `0x02` builders) |
| `0B` / `05`, `0B` / `0B` | Lift-off, sensor setting / calibration | Changes tracking | `codec.ts:137-138, 818-838` |
| `03` / `xx`, `0F` / `02..04`, `0E` / `04` | Lighting | Low; outside scope | `razerchromacommon.c` (class `0x03`, `0x0F`, `0x0E` builders) |

Rule for the code: refuse any command whose id has bit 7 clear, and any read not in section 6.

## 9. Test vectors

Bytes are the 90-byte frame; trailing zero bytes omitted; `crc` = byte 88. On Windows prepend `00` (report ID).

From a real Windows 11 session, DeathAdder V3 Pro on its receiver `0x00B7`, firmware 2.1 (`captures/razer-deathadder-v3-pro/write-roundtrip-2026-09-15.hex`, line numbers):

| # | Request | Reply | Meaning | Lines |
|---|---|---|---|---|
| 1 | `00 1f 00 00 00 02 00 81`, crc `83` | `02 1f 00 00 00 02 00 81 02 01`, crc `80` | firmware v2.1 | 5-6 |
| 2 | `00 1f 00 00 00 16 00 82`, crc `94` | `02 1f 00 00 00 16 00 82 <22 bytes>` | serial (redacted in capture) | 7-8 |
| 3 | `00 1f 00 00 00 02 07 80`, crc `85` | `02 1f 00 00 00 02 07 80 00 40`, crc `c5` | battery `0x40` = 25 % | 9-10 |
| 4 | `00 1f 00 00 00 02 07 84`, crc `81` | `02 1f 00 00 00 02 07 84 00 00`, crc `81` | not charging | 11-12 |
| 5 | `00 1f 00 00 00 02 07 83`, crc `86` | `02 1f 00 00 00 02 07 83 01 2c`, crc `ab` | idle 300 s | 13-14 |
| 6 | `00 1f 00 00 00 02 07 81`, crc `84` | `02 1f 00 00 00 02 07 81 4d`, crc `c9` | low battery 30 % | 15-16 |
| 7 | `00 1f 00 00 00 07 04 85 01`, crc `87` | `02 1f 00 00 00 07 04 85 01 06 40 06 40`, crc `87` | DPI 1600 × 1600 | 17-18 |
| 8 | `00 1f 00 00 00 01 00 85`, crc `84` | `02 1f 00 00 00 01 00 85 01`, crc `85` | polling 1000 Hz | 19-20 |

Same mouse on the cable `0x00B6`: battery `02 1f 00 00 00 02 07 80 00 43` (crc `c6`); charging `02 1f 00 00 00 02 07 84 00 01` (crc `80`) = charging (`wired-write-roundtrip-2026-09-15.hex:9, 11`).

From OpenMouse unit tests (Viper V3 Pro, firmware 1.12; `src/drivers/razer/protocol.test.ts`):

| Case | Bytes | Expected | Line |
|---|---|---|---|
| Captured firmware reply, CRC from hardware | `02 1f 00 00 00 02 00 81 01 0c`, crc `8e` | v1.12 | 84-88, 135-140 |
| Not supported (legacy polling over wireless) | `05 1f 00 00 00 01 00 85` | status `0x05` | 142-150 |
| Reply for another command | `02 1f 00 00 00 02 07 80 00 fa` to a firmware request | rejected | 152-156 |
| Bad CRC | firmware reply with crc `00` | rejected | 158-162 |
| Battery | `… 07 80 00 fa` / `… 07 80 00 fd` | 98 % / 99 % | 164-170 |
| DPI stages | `02 1f 00 00 00 26 04 86 00 03 05 01 01 90 01 90 00 00 02 03 20 03 20 00 00 03 06 40 06 40 00 00 04 0c 80 0c 80 00 00 05 19 00 19 00 00 00` | active 3 of 5: 400, 800, 1600, 3200, 6400 | 294-308 |
| Extended polling | `02 1f 00 00 00 02 00 c0 00 04` | 2000 Hz (arg `[0]` is an echo, ignore it) | 434-450 |
| Transaction id outside the CRC | DPI request on `0x1F` and `0x3F` | same crc | 111-119 |

CRC check: firmware request: `0x02 ^ 0x81 = 0x83`. Firmware reply `02 01`: `0x02 ^ 0x81 ^ 0x02 ^ 0x01 = 0x80`.

## Unknowns

- **`FeatureReportByteLength` of the `MI_00` mouse collection on Windows.** OpenMouse says Razer does not declare the report in its descriptor and only WebHID skips the check (`codec.ts:4-7`, `docs/razer-testing.md:53-57`). hidapi notes that `HidD_SetFeature` truncates to `FeatureReportByteLength` (`windows/hid.c:1332-1336`), and the Windows 11 sessions worked, so 91 is expected. Check it with the existing zero-I/O enumeration before relying on it. `HidTransport.SetFeatureAsync` refuses a report longer than that length.
- **Zero-access handle.** The Windows evidence is hidapi's fallback plus working sessions. It is not proven that node-hid took the zero-access path rather than a read/write open.
- **Synapse running.** Reads time out while Synapse holds the interface (`docs/razer-testing.md:3-4`). Whether taking `Global\RazerLinkReadWriteGuardMutex` is enough to coexist is unverified.
- **Sleeping or absent mouse behind a receiver:** exact status (`0x01` forever or `0x04`) is undocumented.
- **Transaction id conflicts:** Viper Ultimate (openrazer `0xFF`, OpenMouse `0x3F` from a hardware report, `devices.ts:227-232`); DeathAdder Essential family (`devices.ts:233-238`). Ids for PIDs outside section 7 are unaudited.
- **Polling command for Viper V2 Pro wireless `0x00A6`:** openrazer uses legacy, OpenMouse (verified) uses extended. Try one, then the other.
- **DeathAdder V3 Pro max DPI:** 35000 (openrazer `mouse.py:1650`) vs 30000 (OpenMouse). Possibly a firmware update. Read-only code does not need the ceiling.
- **Store byte on reads:** openrazer stages VARSTORE, OpenMouse stages NOSTORE; DPI the reverse. Both answered on tested models.
- **Data size of extended polling and low-battery reads:** `0x01` (openrazer) vs `0x02` (OpenMouse, verified). The 0..255 scale of the threshold comes from OpenMouse only.
- **Stage numbering:** replies number stages from 1; openrazer and OpenMouse write them from 0 (`razerchromacommon.c:1281-1310`, `codec.ts:225-227`). Irrelevant for reads.
- **Basilisk V3 on `MI_03`** and Viper V4 Pro: not verified on Windows by anyone in these sources.
- **Firmware update / bootloader / factory reset commands:** not found in any source. Hence the allowlist.
- **Bluetooth** (`0x0095` Orochi V2, Basilisk V3 Pro BT): not the USB control channel; out of scope.
