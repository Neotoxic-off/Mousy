# Endgame Gear KB65HE — protocol notes

Status: **incomplete**. The HID wire format (report ID, report length, opcodes, checksum) is **not** in managed code. It lives in native C++ (`DevicePlus.dll`, loaded by `DeviceDaemon.exe`). The .NET layer gives the API surface, the payload structs passed to the native layer, value ranges and UI rules. The HID framing and command ids come from static analysis of `DevicePlus.dll` (section "Wire format") and are now cross-confirmed by the device's own MCU1 firmware image (dispatcher, checksum, report descriptor — see "Firmware-side confirmation"). Still not checked on live hardware: do not send anything to the keyboard based on this file alone.

Obtained by decompiling the user's installed vendor software for interoperability (EU directive 2009/24/EC art. 6). No vendor code is copied here; layouts are described in our own words.

## Source

| Item | Value |
|---|---|
| Vendor shell | `C:\Program Files\Endgame\GamingUtility\ENDGAME GEAR.exe`, file version 1.0.0.01180; `version.txt` says "ENDGAME GEAR Version 1.0.19.06232" |
| Device plugin folder | `C:\ProgramData\Endgame\GamingUtility\Endgame\` |
| Device map | `C:\ProgramData\Endgame\GamingUtility\Configs.xml` (sw version 1.0.0.08221) |
| Device UI (managed, read) | `KG657U_US.dll` 1.9.0.0 (US layout), `KG657U_UK.dll` 1.9.0.0 (UK layout). Internal model name: **KG657U** |
| API bridge (native, statically analysed) | `DaemonApi.dll` 1.0.0.1 (SHA-256 `073f5ed2…1e21f`), exports `DeviceApi_*`; packs each call into (API id, byte buffer) and sends it to the daemon over an Apache Thrift named pipe (channel name `ENDGAME{771F2A1B-6709-48FD-B072-37355432642C}`) |
| Daemon (native, statically analysed) | `DeviceDaemon.exe` 1.0.0.8081 (SHA-256 `4429f6f0…6a272`). SetupDi enumeration, picks the `DevicePlus.dll` class, forwards (API id, buffer) unchanged. It sends **no** HID report itself: its only `WriteFile` calls are the pipe and the log |
| Protocol plugin (native, statically analysed in IDA, see "Wire format") | `DevicePlus.dll` 1.0.0.8081 (contains the PID strings; imports `CreateFileW`, `WriteFile`, `ReadFile`, `DeviceIoControl`, `HidD_GetAttributes`) |
| Firmware tools (native, not read) | `Tools\FwUpdate.exe`, `FwUpdateDll.dll`, `SPIUpdate.exe`, `DevUpdate.exe`, `UsbHid_v1.2.6.dll`; launcher `Tools\DeviceUpdate.exe` (.NET) |

Managed types read: `DeviceUI.SDK.Device_SDK` (P/Invoke table + structs), `DeviceUI.SDK.DeviceApi_KeyCollaboration_Case` (SOCD + RT4 structs), `DeviceUI.SDK.kmp_SDK` (legacy structs, imports `kmpDaemonSDK.dll`, which is not shipped: dead code), `DeviceUI.ParentUI` (UI selection), `DeviceUI.DeviceSOCD_1K` and `DeviceUI.DeviceSOCD` (UI logic), `DeviceSOCD_1K.xaml` (key panel `rabKeyPanel`, slider ranges).

## Architecture

```
KG657U_US.dll (.NET UI)  --P/Invoke-->  DaemonApi.dll  --Thrift named pipe-->  DeviceDaemon.exe  -->  DevicePlus.dll  --HID-->  keyboard MI_02
```

The device path string passed to every `DeviceApi_*` call is the HID interface path of `vid_3367&pid_5026&mi_02` (from `Configs.xml` `<id>`).

## Transport

| Field | Value | Evidence |
|---|---|---|
| Interface | MI_02 (vendor-defined) | `Configs.xml` `<id>` for every KB65HE PID |
| Usage page / usage | **0xFF01 / 0x01** | **Confirmed**: the HID report descriptor of interface 2 in the MCU1 firmware image (`KG657U_MCU1_US_68_20250612_V0328.hex`, descriptor at image `0xDFD4`): `06 01 FF 09 01 A1 01 09 02 … 81 02 09 03 … 91 02 C0` = usage page 0xFF01, usage 1, one 64-byte Input and one 64-byte Output report, **no Report ID item** |
| Report kind | **Interrupt output report out (ep 0x04), interrupt input report in (ep 0x83)**, both 64 bytes | **Confirmed** from the firmware's USB config descriptor (interface 2, two interrupt endpoints, 64-byte max packet). Matches the earlier `WriteFile` / `ReadFile` reading of `DevicePlus.dll`. Not feature reports |
| Report ID | `00` prefix byte, 65-byte buffer on the Win32 side, 64 bytes on the wire | **Confirmed**: the descriptor has no Report ID item, so Windows HID requires a leading `00` in every `WriteFile`/`ReadFile` buffer; the device sees 64 bytes. Matches the `DevicePlus.dll` builders |
| Report length | 64-byte packet (template `px::_CMD_DATA_PACKET_USB_BT<64>`), 65 bytes on the wire with the ID byte | static analysis, not verified on hardware |
| Response read / timeouts | A reader thread posts each input report; the sender waits on an event, **2000 ms**, up to **5 attempts** (see "Wire format") | static analysis, not verified on hardware |

## Wire format (from DevicePlus.dll 1.0.0.8081, static analysis)

Every item in this section is **static analysis, not verified on hardware**. Addresses are in `DevicePlus.dll` 1.0.0.8081 (image base `0x180000000`, SHA-256 `b7a6a665939af7995b6692b1879019048298b35cc1a2c884d16b41f8a97a1a19`). The code comes from a shared vendor SDK (class `px::CPxUsbBt24GDev<CPxDev<CPxHidInterrupt>, _CMD_DATA_PACKET_USB_BT<64>>`).

### Firmware-side confirmation (MCU1 image, static analysis in IDA)

The USB device itself is the MCU1 firmware `KG657U_MCU1_US_68_20250612_V0328.hex` (Cortex-M, load base `0x4000`, SPI-flash config store). Its HID command dispatcher is `sub_641A`. It **confirms the wire format** decoded from `DevicePlus.dll`:
- command id = byte 1 `& 0x3F` (`LSLS #0x1A; LSRS #0x1A`);
- checksum = byte 63, verified as `0x55 - sum(bytes 0..62)` (`sub_C4BC`); a bad checksum is dropped;
- framing mode = byte 1 `>> 6`; multi-packet reassembly uses byte 3 (length), byte 4 nibbles (mode 1) exactly as described.

The firmware handles **more ids than the PC software sends**. Extra ids: `0x09` (`sub_93D0`, a multi-step op that ends by signalling status 158 = "reload profile"; purpose not decoded), `0x1C`/`0x1D` (single-key remap write/read, 4-byte records `layer,key,vk_lo,vk_hi` → key table, persisted; the PC software instead rewrites the whole `0x1A` table), `0x3F` (ping / no-op), and **`0x3E` = system reset**: `sub_91F6` writes a magic byte to a no-init RAM flag then `AIRCR = 0x05FA0004` (SYSRESETREQ) and spins — a reboot, almost certainly into the bootloader. See DANGER.

### Device classes

`PlusIn_CreateFDO` (`0x18004C9A0`) picks a C++ class from an id string. The daemon builds that string (`DeviceDaemon.exe` `0x140016640`): it reads `HidD_GetAttributes().VersionNumber` (bcdDevice) and appends `_v2` when PID 0x5025/0x5026 has bcdDevice **> 0x0226**, or PID 0x5035/0x5036 has bcdDevice **> 4**. Same thresholds as the managed UI (fw >= 551 → SOCD UI). Confidence: high.

| Id string | Class | C++ type | API dispatcher | Sync (writes) | Load (reads) |
|---|---|---|---|---|---|
| `vid_3367&pid_5026` / `5036` (old fw) | 0 | `CDevice<KEYBOARD_DATA_68>` (ctor `0x18000BDB0`) | `0x180028CA0` → `0x1800260E0` | `0x180018FC0` | not mapped |
| `vid_3367&pid_5025` / `5035` (old fw) | 1 | `CDevice<KEYBOARD_DATA_69>` (ctor `0x18000C000`) | `0x180028D90` → `0x1800274C0` | not mapped | not mapped |
| `vid_3367&pid_5036_v2`, `5035_v2` | 2, 3 | `CAdvDevcie<KEYBOARD_ADV_DATA_68>`, `<…_69>` (8K) | not mapped | not mapped | not mapped |
| **`vid_3367&pid_5026_v2`** | **4** | **`CAdvDevcie<KEYBOARD_ADV_DATA_68_1K>`** (ctor `0x18000B6C0`, vtable `0x1800B7648`) | **`0x1800289D0` → `0x180020810` → `0x1800224C0`** | **`0x180016DD0`** | **`0x180031AF0`** |
| `vid_3367&pid_5025_v2` | 5 | `CAdvDevcie<KEYBOARD_ADV_DATA_69_1K>` (UK, 69 keys) | not mapped | not mapped | not mapped |

A current KB65HE (US, bcdDevice 0x0328) is **class 4**. The user's profile file is named `vid_3367&pid_5026_v2.dat`, which only class 4 creates. Everything below describes class 4 unless marked "legacy". Legacy classes 0/1 use a **different payload for the same command ids** (see "Legacy command ids").

**8K (classes 2/3) and UK (class 5)** — partly resolved from the firmware images (`DevicePlus.dll` leaves these classes unmapped). The 8K firmware `KG657U-E_US_5528_68_V0007_20250417.bin` is a plain Cortex-M image (SP `0x20030000`, load base `0x10000`) and its init (`sub_11F7C`) sets **the same lighting defaults and config-block layout** as class 4 (light on, effect 1, brightness 9, speed 2, same structs). So classes 2/3 use the same payload shapes as class 4 for lighting/SOCD/RT/key table; the 8K difference is the report/polling path, not the config blocks (not exhaustively mapped). UK (`KG657U_UK.dll`, 69-key ISO) shares the same protocol; only the key-index map gains one key.

### How the software talks to the keyboard

The API dispatcher never sends HID reports directly. It edits an in-memory profile (`PROFILE_TYPE`, 148 017 bytes, see "Profile layout"), then calls the sync routine (vtable slot +184). Sync compares each block with a cached copy of what the keyboard holds and sends **only the blocks that changed**, in this order: lighting `0x18`, per-key data `0x20` type 1, DKS `0x20` type 0, key table `0x1A`, rapid trigger `0x30`, SOCD `0x34`, trigger layer `0x00`. The load routine (vtable slot +96) reads the keyboard once at open.

### Packet (64 bytes, both directions)

| Off | Size | Field | Notes |
|---|---|---|---|
| 0 | 1 | `0x00` | never set by the builders |
| 1 | 1 | bits 0–5: command id; bits 6–7: framing mode (0–3) | replies are matched to requests by `cmd & 0x3F` |
| 2 | 1 | status | `0x00` in requests; see status table in replies |
| 3 | 1 | length of bytes 4.. used in this packet (payload + index bytes) | |
| 4 | … | mode-dependent index bytes, then payload | see framing modes |
| 63 | 1 | checksum | `0x55 - (sum of bytes 0..62)`, modulo 256; so all 64 bytes sum to `0x55`. Re-confirmed in the send routine `0x180043F10`: bytes 0–47 summed with SSE, 48–62 in a loop, result stored at byte 63; the same formula checks byte 63 of each reply (`CheckSum is incorrect` → status 6). The report-ID prefix byte is **not** included. Confidence: high (static) |

Builder of the mode and packet count: `0x180020400`; send/wait/retry: `0x180043F10`.

### Framing modes (multi-packet transfers)

The mode is chosen from the total payload size `N` (smallest mode that fits):

| Mode (bits 6–7 of byte 1) | Used when | Index bytes at offset 4 | Payload offset | Payload per packet | Byte 3 |
|---|---|---|---|---|---|
| 0 | `N <= 59` | none | 4 | 59 | payload length |
| 1 | up to 15 packets of 58 | byte 4: high nibble = packet count, low nibble = packet index (0-based) | 5 | 58 | payload length + 1 |
| 2 | up to 255 packets of 57 | byte 4 = packet count, byte 5 = packet index | 6 | 57 | payload length + 2 |
| 3 | up to 65535 packets of 55 | bytes 4–5 = packet count (u16 LE), bytes 6–7 = packet index (u16 LE) | 8 | 55 | payload length + 4 |

Each packet is a separate request/reply exchange. Reply payloads are concatenated in the same way (`0x18001D830`, `0x18001DD60`, `0x180045450`).

### Reply status (byte 2) and retries

| Status | Name in the vendor log | Sender reaction |
|---|---|---|
| 0 | OK | copy reply, done |
| 1 | `CMD_STATUS_BUSY` | sleep 500 ms, retry (attempts capped to 1 more) |
| 2 | `CMD_STATUS_UNEXCEPT` | sleep 1000 ms, retry |
| 3 | `CMD_STATUS_NOT_SUPPORT` | fail |
| 4 | `CMD_STATUS_DEVICE_OFFLINE` | fail |
| 5 | `CMD_STATUS_BAD_DEVICE` | fail |
| 6 | `CMD_STATUS_BAD_DATA` | fail (also used locally for a bad reply checksum) |
| 7 | `CMD_STATUS_DEVICE_NOT_EXISTED` | fail |
| 8 | `CMD_STATUS_NO_MORE_DATA` | fail |
| 9 | `CMD_STATUS_NO_SPACE` | fail |
| no reply in 2000 ms | `Timeout` | retry, 5 attempts in total |

### Command ids

These are **all** the command ids `DevicePlus.dll` sends: every call site of the transfer helpers (`0x180045450` write, `0x18001D830` read with request, `0x18001DD60` read) and of the send routine was decoded. Convention: even id = write, odd id = read of the same block. Offsets "data +N" are offsets in the 148 017-byte `PROFILE_TYPE` (see "Profile layout").

**Class 4 (current KB65HE firmware, `pid_5026_v2`)**. Writes from sync `0x180016DD0`, reads from load `0x180031AF0`:

| Id | Dir | Payload (request → reply) | Meaning | Confidence |
|---|---|---|---|---|
| `0x00` | write | `00 <layer>` (2 bytes), layer 0 or 1 | set current trigger layer = low-latency mode (data +148016) | high (code), meaning medium |
| `0x01` | read | → 2 bytes; bit 0 of byte 1 = current trigger layer | get low latency | high |
| `0x05` | read | → 20 bytes | configuration stamp. If its first u32 equals the cached one, load skips every other read. Each write reply refreshes the cached stamp | medium |
| `0x0C` | write | ASCII string | **writes a device identity string** (random UUID from `BCryptGenRandom`) when `0x0D` fails. Load `0x180031AF0` line "identity" | high (code path) |
| `0x0D` | read | → up to 33 bytes | get device identity string | high |
| `0x18` | write | 26 bytes = `DEVICE_LIGHT_INFO` (data +147980) | set lighting | high |
| `0x19` | read | → 26 bytes | get lighting | high |
| `0x1A` | write | 272 bytes = whole key table (data +0), always sent complete | 2 layers × 68 keys × u16. Low byte = function id, high byte = parameter index | high |
| `0x1B` | read | → 272 bytes | get key table | high |
| `0x20` type 1 | write | 217 bytes: `01`, slot (`layer*68 + key`), 215 bytes | per-key function parameters (macro). The 215 bytes are the **last** 215 of the key's 1075-byte block (data +272 + 1075·slot + 860). Sent only for keys whose block starts with a non-zero u16 | high (layout), meaning medium |
| `0x20` type 0 | write | 25 bytes: `00`, DKS slot (0–19), `17 00`, 21 bytes `KEY_MAGNETISM_INFO` (data +146472 + 21·slot) | write one DKS slot. Slot with first byte `0xFF` = unused, never sent | high (layout); `17 00` constant, meaning unknown (looks like a u16 length) |
| `0x21` | read | request `01 <param index>` → 215 bytes; request `00 <slot>` → 23 bytes (`17 00` + 21-byte DKS) | read macro parameters / DKS slot. Load reads type 1 only for keys with function 152 (`0x98`, macro) and type 0 only for keys with function 217/218 (`0xD9`/`0xDA`) | high |
| `0x30` | write | N × 11 bytes: `00`, key index (0–67), `08`, 8-byte `KEY_MAGNETISM_RT4_INFO`. Only changed keys. If all 68 entries changed and are equal, **one** record with key index `0xFF` (= all keys) | set rapid-trigger entries of the **current** trigger layer only | high (layout) |
| `0x31` | read | request 748 bytes = 68 × `00 <key> 00…` (11 bytes each) → same shape, bytes 3–10 = entry | get RT entries of the current layer. The other layer is not read; load fills it with defaults | high (layout) |
| `0x34` | write | 10 bytes = `GAMING_SOCD_XUN_JIE_MODE_DATA` (data +148006) | **set SOCD** | high |
| `0x35` | read | → 10 bytes | get SOCD | high |

Write order inside one sync: `0x18`, `0x20` type 1, `0x20` type 0, `0x1A`, `0x30`, `0x34`, `0x00`. Each block is sent only if it differs from the cache. A trigger-layer change sends the new layer's RT entries (`0x30`) **before** `0x00`: the keyboard seems to hold one RT table, and the software rewrites it on each low-latency toggle (inferred, medium).

**Legacy command ids** (classes 0/1, bcdDevice ≤ 0x0226; sync `0x180018FC0`). Same ids, different payloads. Never send these to a `_v2` keyboard: legacy `0x34` would land in the SOCD block.

| Id | Legacy payload | Meaning |
|---|---|---|
| `0x00` | `00 <layer>` (2 bytes) when MCU2 fw >= 0x22; else the whole 136-byte u16 table of the current layer | trigger layer / old RT table |
| `0x20` | 216 bytes: slot, 215 bytes | per-key parameters |
| `0x30` | N × 4 bytes: key, `02`, u16 LE | RT value (u16 per key, not the 8-byte entry) |
| `0x34` / `0x35` | 22 bytes: DKS slot, 21 bytes / 21-byte reply | DKS slot |

No legacy class handles SOCD (API 52/53 fall to the default branch of `0x1800260E0`).

**No command exists** in `DevicePlus.dll` for polling rate, calibration, flash commit, factory reset, bootloader or firmware update. Firmware version is not a command: see "API to wire map".

### Test vectors (computed from the format above, not captured)

Bytes shown without the report-ID prefix; on the wire prepend `00`. Unlisted bytes are `00`.

1. Read lighting (`0x19`, no payload): byte 1 = `19`, byte 3 = `00`, byte 63 = `0x55 - 0x19` = `3C`.
2. Read configuration stamp (`0x05`): byte 1 = `05`, byte 63 = `50`.
3. Set trigger layer 1 (`0x00`, payload `00 01`): bytes 0–5 = `00 00 00 02 00 01`, byte 63 = `0x55 - 0x03` = `52`.
4. Write key function table (`0x1A`, 272 bytes): mode 1, 5 packets. Packet k (0–4): byte 1 = `5A`, byte 4 = `0x50 | k`, payload 58 bytes from offset 5, byte 3 = `3B`; last packet carries 40 bytes, byte 3 = `29`.
5. Set trigger layer 0 (`0x00`, payload `00 00`): bytes 0–5 = `00 00 00 02 00 00`, byte 63 = `53`.
6. Set SOCD on, pair 1/3 (`0x34`, class 4): bytes 0–13 = `00 34 00 0A 00 00 00 01 01 00 01 03 00 00`, byte 63 = `11`.
7. RT entry for key W (index 17), RT on, actuation 12, press/release 3 (`0x30`, class 4): bytes 0–14 = `00 30 00 0B 00 11 08 03 0C 00 03 03 0C 00 00`, byte 63 = `E0`.
8. Same entry for all 68 keys (key index `FF`): bytes 0–14 = `00 30 00 0B 00 FF 08 03 0C 00 03 03 0C 00 00`, byte 63 = `F2`.
9. DKS slot 0 with UI defaults (mode 3, positions 20/36/36/20, actions 0) (`0x20` type 0, 25 bytes): bytes 0–28 = `00 20 00 19 00 00 17 00 03 14 24 24 14` then 16 × `00`, byte 63 = `92`.

## API surface (DaemonApi.dll exports)

All return `bool` success unless stated. First argument is always the device path (UTF-16).

| Export | Extra arguments | Used by KB65HE UI |
|---|---|---|
| `DeviceApi_OpenDevice` / `CloseDevice` | progress callback | yes |
| `DeviceApi_GetFirmwareVersion` | 4-byte out buffer | yes |
| `DeviceApi_GetRapidTriggle` / `SetRapidTriggle` | buffer, size, `bool lowLatency` | yes |
| `DeviceApi_SetAllRapidTriggle` | `byte make`, `byte break`, `bool lowLatency` | yes |
| `DeviceApi_GetLowLatency` / `SetLowLatency` | 1-byte out / `int 0|1` | yes |
| `DeviceApi_GetKeyCollaboration` / `SetKeyCollaboration` | SOCD buffer, size | yes |
| `DeviceApi_GetKeyFunction` / `SetKeyFunction` | layer, key index, function id, param buffer, size | yes |
| `DeviceApi_GetKeyDKSFunction` / `SetKeyDKSFunction` | layer, key index, function id, buffer, size | yes |
| `DeviceApi_GetPrefinedLight` / `SetPrefinedLight` | light buffer, `byte size` | yes |
| `DeviceApi_GetProfileCount`, `GetProfileName`, `SetProfileName`, `GetCurrentProfile`, `SetCurrentProfile`, `GetProfile`, `SetProfile`, `AddProfile`, `DeleteProfile`, `ImportProfile`, `ExportProfile` | profile name strings | yes |
| `DeviceApi_RestoreFactory` | `byte type` | yes (DANGER) |
| `DeviceApi_Apply` | `int code` | declared, no caller found |
| `DeviceApi_GetProfileCapacity`, `GetCustomData`, `SetCustomData` | ? | exported, not declared in the plugin |

### API to wire map (class 4)

`DaemonApi.dll` turns each export into an **API id** plus one byte buffer (`0x180013AF0`, ids read at each call site). The daemon forwards both unchanged; the class-4 dispatcher (`0x180020810`, then `0x1800224C0`) edits the profile; sync `0x180016DD0` sends the changed blocks. API ids are **not** HID command ids, even where the numbers match.

| Export (DaemonApi addr) | API id | Buffer sent to the daemon | Profile bytes touched (data +N) | HID commands sent | Confidence |
|---|---|---|---|---|---|
| `SetLowLatency` (`0x18000FF30`) | 0 | 1 byte: mode | +148016 = mode & 1 | `0x30` (RT of the new layer, if it differs), then `0x00 00 <mode>` | high |
| `GetLowLatency` (`0x18000EDB0`) | 1 | — → 1 byte | reads +148016 (cache) | none | high |
| `GetFirmwareVersion` (`0x18000E710`) | 2 | — → u16 | none | **none**: `HidD_GetAttributes().VersionNumber` (bcdDevice), `0x18001E420`; falls back to the cached value | high |
| `RestoreFactory` (`0x18000F6D0`) | 9 | 1 byte: type | see "RestoreFactory types" | the changed blocks | high |
| `SetPrefinedLight` (`0x18000FFF0`) | 24 | 26 bytes | +147980..+148005 | `0x18` | high |
| `GetPrefinedLight` (`0x18000EE90`) | 25 | — → 26 bytes | cache | none | high |
| `SetKeyFunction` (`0x18000FD20`) | 28 | `layer, key, function id`, then up to 1075 param bytes | +2·slot = function id; +2·slot+1 = slot if params given, else 0; params → +272 + 1075·slot. If the key was DKS (217/218), its DKS slot is freed (first byte `0xFF`) | `0x1A` (272 bytes), `0x20` type 1 if the block's last 215 bytes changed | high |
| `GetKeyFunction` (`0x18000EB40`) | 29 | `layer, key` → function id + params | cache | none | high |
| `SetKeyDKSFunction` (`0x18000FB10`) | 32 | `layer, key, function id (217 or 218)`, 21-byte `KEY_MAGNETISM_INFO` | finds a free DKS slot (0–19) or reuses the key's slot; +2·slot = function id, +2·slot+1 = DKS slot; 21 bytes → +146472 + 21·dksSlot. Fails when all 20 slots are used | `0x20` type 0, `0x1A` | high |
| `GetKeyDKSFunction` (`0x18000E8D0`) | 33 | `layer, key` → function id + 21 bytes | cache | none | high |
| `SetProfile` / `GetProfile` | 36 / 37 | name (UTF-16, NUL) + 148 017 bytes | whole profile; sync only if it is the active one | changed blocks | high |
| `SetCurrentProfile` | 38 | name | switches the active software profile | all blocks that differ | high |
| `Apply` | 39 | 4 bytes | none: id 39 hits the default branch, returns false | none | high |
| `SetRapidTriggle` (`0x1800104C0`) | 48 | `layer` (= the managed `lowLatency` bool), then N × 9 bytes `key, 8-byte entry` | +146892 + 544·layer + 8·key. Key `0xFF` = copy the entry to all 68 keys; layer `0xFF` with key `0xFF` = both layers (`0x180015320`) | `0x30` only if `layer` is the current trigger layer | high |
| `SetAllRapidTriggle` (`0x18000F790`) | 48 | 3 bytes: `lowLatency, make, break` | **nothing**: the class-4 wrapper rejects buffers shorter than 10 bytes and returns false. Only legacy class 0 handles it | none | high (static). Use `SetRapidTriggle` with key `0xFF` instead |
| `SetCustomData` / `GetCustomData` | 48 / 49 | same ids as RT | same as RT | — | high |
| `GetRapidTriggle` (`0x18000F2C0`) | 49 | `layer`, N × 9 bytes (`key`, 8 ignored) → N × 9 bytes | cache | none | high |
| `SetKeyCollaboration` (`0x18000FA50`) | 52 | 10 bytes | **only bytes 0–7** are copied to +148006 (an 8-byte copy); bytes 8–9 (`cbKeyIndex[2..3]`) keep the old value | `0x34` (10 bytes) | high |
| `GetKeyCollaboration` (`0x18000E7F0`) | 53 | — → 10 bytes | cache | none | high |
| `AddProfile`, `DeleteProfile`, `GetCurrentProfile`, `GetProfileName`, `SetProfileName`, `GetProfileCount`, `GetProfileCapacity`, `ImportProfile`, `ExportProfile` | 64, 65, 66, 67, 68, 70, 71, 72, 73 | names, files | software profiles in `C:\ProgramData\Endgame\GamingUtility\vid_3367&pid_5026_v2.dat` (capacity is a constant 32) | none, except import of the active profile (sync) | high |

All "Get" calls read the daemon's cache, filled by the load routine at open. The keyboard holds one configuration; software profiles are pushed to it by the same diff sync.

Load sequence at open (class 4, `0x180031AF0`): `0x0D` (if it fails: `0x0C` identity write), `0x05`; if the stamp is unchanged, stop. Else `0x19`, `0x1B`, `0x21` for each macro / DKS key, `0x01`, `0x31`, `0x35`.

### RestoreFactory types (class 4)

All types only edit the software profile, then run the normal sync. None sends a special command. Confidence: high (static).

| Type | Effect (dispatcher `0x1800224C0` / wrapper `0x180020810`) | Wire |
|---|---|---|
| 1 | Key table of both layers ← built-in default (the VK map below), all 136 per-key parameter blocks ← 0, all 20 DKS slots ← empty | `0x1A`; `0x20` only for blocks that change |
| 2 | Lighting ← default: on, effect 1, brightness 9, speed 2, colour slot 0, colours white, red, green, blue, yellow, magenta, cyan | `0x18` |
| 3 | RT entries of both layers ← default (`0x180043C30`): flag 3, layer 0: actuation 15, other distances 10; layer 1: actuation 16, other distances 12; `wDeadZone` unchanged. Trigger layer ← 0 | `0x30`, `0x00` |
| 4 | SOCD ← copy of the default profile's SOCD block | `0x34` |
| `0xFF` | Deletes every software profile except the onboard one, then copies the default profile over the active one | all changed blocks |
| 0, 5–254 | nothing, returns false | none |

No type touches calibration, identity or firmware.

## UI selection by firmware

`ParentUI` reads the firmware version, then picks the UI:

| PID | Condition | UI class |
|---|---|---|
| 0x5026 / 0x5025 | fw >= 551 (0x0227) | `DeviceSOCD_1K` |
| 0x5026 / 0x5025 | fw < 551 | `Device` (older layout, no SOCD) |
| 0x5036 / 0x5035 | fw >= 5 | `DeviceSOCD` |
| 0x5036 / 0x5035 | fw < 5 | `Device` |

Latest bundled firmware for 0x5026: MCU1 0x0328 (808), MCU2 0x22. So a current KB65HE uses `DeviceSOCD_1K`. The rest of this file describes that path.

## Payload structs (packed, Pack = 1, little-endian)

All layouts below are the byte buffers handed to `DaemonApi.dll`. They are **not** HID reports.

### Firmware version
Out buffer of 4 bytes. Version = `byte0 | byte1 << 8` (uint16 LE). Bytes 2–3 unused by the UI. The value is the USB bcdDevice from `HidD_GetAttributes` (`DevicePlus.dll` `0x18001E420`), not a HID command. A second version (MCU2) is not returned by any API. Confidence: high.

### Profile layout (`PROFILE_TYPE` of class 4, 148 017 bytes)

The buffer of `GetProfile` / `SetProfile`, and the memory the sync routine diffs. In the daemon each profile record has a 34-byte header (u16, 32-byte name) before it. Offsets from the class-4 dispatcher, sync and load; confidence high.

| Data offset | Size | Content | HID block |
|---|---|---|---|
| 0 | 272 | key table: 2 layers × 68 keys × 2 bytes. Byte 0 = function id, byte 1 = parameter index | `0x1A` / `0x1B` |
| 272 | 146 200 | 136 per-key parameter blocks × 1075 bytes (slot = layer·68 + key). Only bytes 860–1074 of each block go to the keyboard | `0x20` / `0x21` type 1 |
| 146 472 | 420 | 20 DKS slots × 21 bytes `KEY_MAGNETISM_INFO`; byte 0 `0xFF` = free | `0x20` / `0x21` type 0 |
| 146 892 | 1 088 | 2 trigger layers × 68 keys × 8-byte `KEY_MAGNETISM_RT4_INFO` (layer 0 = low latency off, layer 1 = on) | `0x30` / `0x31` (current layer only) |
| 147 980 | 26 | `DEVICE_LIGHT_INFO` | `0x18` / `0x19` |
| 148 006 | 10 | `GAMING_SOCD_XUN_JIE_MODE_DATA` | `0x34` / `0x35` |
| 148 016 | 1 | current trigger layer (0/1) | `0x00` / `0x01` |

### Key index map (68 keys, layer 0 "normal")
Key index = position of the key in the UI panel `rabKeyPanel`. Second number = default function code (Windows virtual-key code; 245 = Fn).

| Idx | Key | VK | Idx | Key | VK | Idx | Key | VK | Idx | Key | VK |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 0 | Esc | 27 | 17 | W | 87 | 34 | F | 70 | 51 | M | 77 |
| 1 | 1 | 49 | 18 | E | 69 | 35 | G | 71 | 52 | , | 188 |
| 2 | 2 | 50 | 19 | R | 82 | 36 | H | 72 | 53 | . | 190 |
| 3 | 3 | 51 | 20 | T | 84 | 37 | J | 74 | 54 | / | 191 |
| 4 | 4 | 52 | 21 | Y | 89 | 38 | K | 75 | 55 | RShift | 161 |
| 5 | 5 | 53 | 22 | U | 85 | 39 | L | 76 | 56 | Up | 38 |
| 6 | 6 | 54 | 23 | I | 73 | 40 | ; | 186 | 57 | End | 35 |
| 7 | 7 | 55 | 24 | O | 79 | 41 | ' | 222 | 58 | LCtrl | 162 |
| 8 | 8 | 56 | 25 | P | 80 | 42 | Enter | 13 | 59 | Win | 91 |
| 9 | 9 | 57 | 26 | [ | 219 | 43 | PgDn | 34 | 60 | LAlt | 164 |
| 10 | 0 | 48 | 27 | ] | 221 | 44 | LShift | 160 | 61 | Space | 32 |
| 11 | - | 189 | 28 | \ | 220 | 45 | Z | 90 | 62 | RAlt | 165 |
| 12 | = | 187 | 29 | PgUp | 33 | 46 | X | 88 | 63 | Fn | 245 |
| 13 | Backspace | 8 | 30 | Caps | 20 | 47 | C | 67 | 64 | RCtrl | 163 |
| 14 | Del | 46 | 31 | A | 65 | 48 | V | 86 | 65 | Left | 37 |
| 15 | Tab | 9 | 32 | S | 83 | 49 | B | 66 | 66 | Down | 40 |
| 16 | Q | 81 | 33 | D | 68 | 50 | N | 78 | 67 | Right | 39 |

Source: US plugin XAML. UK layout (`KG657U_UK.dll`, PID 0x5025/0x5035) not compared.

Layer argument: 0 = normal layer, 1 = Fn layer (`list_KeyModel.SelectedIndex`).

### Per-key magnetic / rapid trigger entry (`KEY_MAGNETISM_RT4_INFO`, 8 bytes)

| Off | Size | Field | Meaning (from UI code) |
|---|---|---|---|
| 0 | 1 | `cbFlag` | 3 = rapid trigger on, 2 = rapid trigger off |
| 1 | 1 | `cbMakePos` | actuation point (slider `cbRTKey`) |
| 2 | 1 | `cbTriggerDistance` | read from device, written back unchanged by the UI. Meaning unknown |
| 3 | 1 | `cbBreakDistance` | RT release sensitivity |
| 4 | 1 | `cbMakeDistance` | RT press sensitivity |
| 5 | 1 | `cbBreakPos` | set equal to `cbMakePos` by the 1K UI |
| 6 | 2 | `wDeadZone` | uint16 LE, read from device, written back unchanged. Unit unknown |

Per-key write: `DeviceApi_SetRapidTriggle(path, buf, len, false)` where `buf` is N × `RapidTriggersStruct` = 1-byte key index + the 8-byte entry above (9 bytes per key). The UI sends one struct for one key, or an array for a multi-key selection.

Per-key read: `DeviceApi_GetRapidTriggle` with a 9-byte buffer whose byte 0 is the key index.

`DaemonApi.dll` prefixes the buffer with one byte: the `lowLatency` argument, used as the trigger-layer index (0/1) of the table to edit. On the wire each entry becomes an 11-byte record `00 <key> 08 <8 bytes>` (see `0x30`).

Global RT write: `DeviceApi_SetAllRapidTriggle(path, make, break, lowLatency)` is a **no-op returning false** on class-4 firmware (the wrapper `0x180020810` needs at least one 9-byte record). Use `SetRapidTriggle` with key index `0xFF`, which copies one entry to all 68 keys. On legacy class 0 the 3-byte form sets bytes 3 and 4 (release, press) of every entry.

Defaults found in code (raw values): `RestoreFactory(3)` sets flag 3, actuation 15, `cbBreakPos` 15 and distances 10 (layer 0), or actuation 16 and distances 12 (layer 1). At load, the layer not read from the keyboard is filled with 10 (layer 0) or 12 (layer 1) in every byte field. Firmware semantics of `cbTriggerDistance` and `wDeadZone` are not visible in the PC software: it only stores and forwards them.

Value ranges (UI sliders, raw integers, the UI displays the raw value with no conversion):

| Mode | Min | Max | Step |
|---|---|---|---|
| Low latency off | 1 | 40 | 1 |
| Low latency on | 4 | 40 | 4 |

Unit: **not stated in code**. No layer (UI, `DaemonApi.dll`, daemon, `DevicePlus.dll`) scales the value: the raw byte goes to the keyboard unchanged. Endgame Gear advertises 0.1–4.0 mm actuation and 0.1 mm RT resolution for the KB65HE, which matches raw × 0.1 mm (1–40). Treat as an assumption (low-medium) until a test on hardware confirms it.

### Low latency mode
`DeviceApi_SetLowLatency(path, 1|0)`; `DeviceApi_GetLowLatency` returns 1 byte. The UI also uses that byte as `cbCurrentTriggerLayer`: index 0 or 1 into the two RT tables kept in the profile (one table per mode). On the wire: the RT entries of the new layer (`0x30`), then `0x00 00 <mode>`. Exact firmware meaning of the mode unknown.

### Polling rate
No polling-rate API, UI control, API id or HID command exists in any of the four binaries (`KG657U_US.dll`, `DaemonApi.dll`, `DeviceDaemon.exe`, `DevicePlus.dll`). Not configurable through this software. Confidence: high.

### Lighting (`DEVICE_LIGHT_INFO`, 26 bytes)

| Off | Size | Field | Meaning |
|---|---|---|---|
| 0 | 1 | `cbLightOn` | on/off |
| 1 | 1 | `cbLightEffect` | effect = index of the `comLightEff` list (see list below) |
| 2 | 1 | `cbLightBrightness` | level, raw byte. A draggable **slider** (thumb on a track, `BrightnessThumb`), not an enum; value stored raw. Default 9 |
| 3 | 1 | `cbLightSpeed` | level, raw byte. Draggable slider (`sldLightSpeed`). Default 2 |
| 4 | 1 | `cbCurrentledColorIndexe` | selected color slot |
| 5 | 21 | `LedColor[7]` | 7 × RGB (R, G, B) |

Write: `DeviceApi_SetPrefinedLight(path, buf, 26)`. Read: `DeviceApi_GetPrefinedLight`.

Effect list (`comLightEff` in `Device.xaml`, `cbLightEffect` = position, 6 effects):

| Idx | Name (zh original) | Meaning | Uses the single colour |
|---|---|---|---|
| 0 | 光谱循环 | Spectrum cycle | no |
| 1 | 常亮 | Steady / static (default) | yes |
| 2 | 左冲浪 | Wave (left) | no |
| 3 | 呼吸 | Breathing | yes |
| 4 | 蛇形跑灯 | Snake / running light | no |
| 5 | 磁力辐射 | Reactive ("magnetic radiation", per keypress) | yes |

"Uses the single colour" = effect tag 1 or 2 in XAML; those effects paint the one selected colour slot, the others cycle. Brightness and speed are continuous sliders, so no fixed level count exists.

### SOCD (`GAMING_SOCD_XUN_JIE_MODE_DATA`, 10 bytes)

| Off | Size | Field | UI value |
|---|---|---|---|
| 0 | 1 | `cbLayoutIndex` | passthrough |
| 1 | 1 | `cbGamingMode.cbCheckFlag` | passthrough |
| 2 | 1 | `cbGamingMode.cbDisable` | passthrough |
| 3 | 1 | `cbMode` | always 1 |
| 4 | 1 | `cbCheckFlag` | 1 = SOCD on, 0 = off |
| 5 | 1 | `cbAlternativeToFlag` | passthrough |
| 6 | 4 | `cbKeyIndex[4]` | [0], [1] = the SOCD key pair; [2], [3] unused |

The pair values are indices into the UI's SOCD checkbox list (`ckSOCDList`), **not** proven equal to the 68-key map. Write: `DeviceApi_SetKeyCollaboration(path, buf, 10)`. The daemon stores only bytes 0–7 of it, then sends all 10 bytes of its copy as HID `0x34` (class 4 only). Legacy firmware has no SOCD.

Firmware side (MCU1 `sub_6338` for `0x34`, `sub_63C0` for `0x35`):
- `0x34` write: packet byte 8 (`cbCheckFlag`) → SOCD on/off; packet bytes 10,11 (`cbKeyIndex[0]`,`[1]`) → the key pair; stored to RAM and persisted to flash via `sub_5140(215, …)`. The pair bytes are kept verbatim and fed to the firmware's SOCD engine as list indices; the engine was not traced to a physical-key table, so the index→key map stays an assumption.
- `0x35` read **request payload is ignored**: `sub_63C0` overwrites the buffer with a fixed 10-byte reply built from RAM (byte 3 = length 10), then returns it. So the read takes no input beyond the command id.

### Key remap (`SetKeyFunction`)
`DeviceApi_SetKeyFunction(path, layer, keyIndex, functionId, null, 0)`.

- `functionId` = Windows VK code of the target key (see map). Stored as byte 0 of the key's 2-byte entry in the `0x1A` table; byte 1 = parameter index (0 when no param buffer).
- 152 (`0x98`) = macro: the param buffer is a `MACRO_DATA_EX` from `MacroUI.dll`, up to 1075 bytes. Only its bytes 860–1074 (215 bytes = the `DEVICE_DATA_ITEM`, truncated) reach the keyboard (`0x20` type 1). See "Macro wire block".
- 217 / 218 (`0xD9` / `0xDA`) = DKS function ids. **Resolved**: the immediate 217 appears nowhere in the MCU1 firmware; only 218 is acted on by the key-evaluation loops (`sub_5CA8`, `sub_AD5A`). 217 is a PC-side alias with no distinct firmware behaviour — the firmware recognises only 218 as the DKS marker. Byte 1 = DKS slot.
- Reset a key: send its default VK from the map.

### DKS (dynamic keystroke)
`DeviceApi_SetKeyDKSFunction(path, layer, keyIndex, 218, buf, 21)`. `buf` = `KEY_MAGNETISM_INFO`:

| Off | Size | Field |
|---|---|---|
| 0 | 1 | `cbDKSMode` (UI default 3) |
| 1 | 4 | `cbTriggerPosition[4]` (UI defaults 20, 36, 36, 20) |
| 5 | 16 | 4 × { `wStatus` uint16 LE, `cbFunctionIndex`, `cbFunctionParam` } |

The `17 00` constant that precedes the 21 bytes in the `0x20` type-0 packet is a **u16 LE size/length header** (`0x0017` = 23), a `DEVICE_DATA_HEAD.wSize`-style field written ahead of the DKS record. The firmware reads past it to the 21-byte body; exact field still inferred.

### Macro wire block (215 bytes, `0x20` type 1)

These are bytes 860–1074 of `MACRO_DATA_EX` (`MacroUI.dll`, `MacroAPI.cs`, `Pack = 1`): the `DEVICE_DATA_ITEM`, cut to 215 bytes.

| Off | Size | Field | Meaning |
|---|---|---|---|
| 0 | 2 | `wSize` | u16 LE size header |
| 2 | 32 | `chName` | macro name (byte string) |
| 34 | 1 | `cbFlag` | repeat: 254 = toggle (run until key pressed again), 255 = repeat while held, else = run count N |
| 35 | 180 | `KeyTable[60]` | 60 × `MACRO_KEY_DATA` (3 bytes each) |

`MACRO_KEY_DATA` = `cbVkCode` (1) + `wHeigSpanTime_LowKeyState` (u16 LE): bits 0–14 = time span, displayed ×5 (so ms, step 5); bit 15 = key state (down/up). Max 60 events per key.

### Profiles
- Onboard profile name sent to the daemon is the literal UTF-16 string `板载配置` ("onboard configuration"), whatever the UI language.
- Select: `DeviceApi_SetCurrentProfile(path, name)`. Read: `DeviceApi_GetCurrentProfile` (name, max 32 chars).
- Full profile read: `DeviceApi_GetProfile(path, name, buf, size)`, with `buf` = `PROFILE_TYPE_SOCD` (148 017 bytes, see "Profile layout").
- No "save to flash" or commit command exists in any layer, native included. **Resolved (from MCU1 firmware)**: the firmware persists each block itself. Every write handler (`0x1A` `sub_5CA8`, `0x34` `sub_6338`, `0x20` `sub_6690`, `0x1C` `sub_5F3E`, …) ends by calling the SPI-flash store (`sub_4C62` / `sub_4ECC` → page-erase `sub_4C4C`, write-enable `sub_4BD6`, 256-byte page program `sub_4B98`, each with a busy-wait for completion). `update_config.ini` also declares `program_type=SPI`. So block writes survive power cycles with no extra commit.

## Sequencing (managed layer)

1. `DeviceApi_OpenDevice(path, callback)` once.
2. `GetFirmwareVersion` → choose UI path (table above).
3. `GetProfileName` loop, `GetCurrentProfile`, `GetLowLatency`, `GetProfile`.
4. Each UI change calls one `Set*` immediately. After `RestoreFactory` the UI waits 200–500 ms, then re-reads the profile.
5. `DeviceApi_CloseDevice` on exit.

## DANGER — blacklist

Static analysis of `DevicePlus.dll`, `DeviceDaemon.exe` and `DaemonApi.dll` found **no** firmware-update, bootloader-jump, flash-erase, factory-reset or calibration command. The daemon and the API bridge send no HID report of their own. Firmware updates go through the separate `Tools\*` executables (not analysed). `RestoreFactory` is software-side: it rewrites the profile and sends ordinary block writes (see "RestoreFactory types"). Confidence: high for these three binaries.

Every write command stores configuration in the keyboard (assumed persistent). Commands that write to the keyboard, for the blacklist:

| Command | Writes | Risk |
|---|---|---|
| `0x3E` | **system reset** — firmware `sub_91F6` writes a magic to a no-init RAM flag then `AIRCR = 0x05FA0004` (SYSRESETREQ) and spins. Reboots, near-certainly into the bootloader | **never send**: the PC software never uses it; likely a firmware-update entry |
| `0x09` | firmware `sub_93D0`, a multi-step op ending in status 158; effect not decoded | never send; the PC software never uses it |
| `0x1C` | single-key remap write (4-byte records → key table, persisted) | firmware-only; not used by the PC software. Would edit the key table outside the `0x1A` path |
| `0x0C` | device identity string | **identity**: never send |
| `0x00`, `0x18`, `0x1A`, `0x20`, `0x30`, `0x34` | configuration blocks (layer, light, key table, macro/DKS, RT, SOCD) | normal settings; allow only with the class-4 payload shapes above |
| legacy `0x00` (136 bytes), legacy `0x20` (216 bytes), legacy `0x30` (4-byte records), legacy `0x34` (22 bytes) | same blocks on bcdDevice ≤ 0x0226 firmware | wrong shape on current firmware: legacy `0x34` would overwrite SOCD; block |
| none | calibration, firmware, bootloader | no such command found |

Block, in Mousy's allowlist:

| Action | Managed entry point | Notes |
|---|---|---|
| Reset key remaps | `DeviceApi_RestoreFactory(type = 1)` | "DIY reset" button. Software-side; sends `0x1A`, `0x20` |
| Reset lighting | `RestoreFactory(type = 2)` | sends `0x18` |
| Reset magnetic / RT settings | `RestoreFactory(type = 3)` | sends `0x30`, `0x00`. Does **not** touch calibration (no calibration data or command in the software) |
| Reset SOCD | `RestoreFactory(type = 4)` | sends `0x34` |
| `RestoreFactory(0xFF)` | not called by the UI | deletes all software profiles except the onboard one, resets it to defaults, sends every changed block. No calibration, identity or firmware effect |
| Other `RestoreFactory` types (0, 5–254) | not called by the UI | no effect, returns false |
| `DeviceApi_Apply(code)` | declared, never called | API id 39; no handler in class 4, returns false |
| Firmware update | UI starts `Tools\DeviceUpdate.exe`, which drives `FwUpdate.exe` / `SPIUpdate.exe` / `DevUpdate.exe` | all native; files `*.hex` (MCU1), `*.enc` (MCU2, SPI, encrypted), `*.bin` (8K) |
| Bootloader devices | VID 0x1A81 PID 0x2070; VID 0x3367 PID 0x5033, 0x5034 (MI_02) | never open these |
| Device identity write | command `0x0C` | the vendor software writes a random UUID to the keyboard when none is stored; never send it |
| Any command id not in the "Command ids" table | ids other than `0x00`, `0x01`, `0x05`, `0x0C`, `0x0D`, `0x18`–`0x1B`, `0x20`, `0x21`, `0x30`, `0x31`, `0x34`, `0x35` | unknown effect: firmware may implement more ids than the vendor software uses |
| Old-firmware `0x00` with 136 bytes | command `0x00`, payload length ≠ 2 | overloaded id; only the 2-byte form is understood |

## Test vectors (payload layer only)

These are the exact buffers passed to `DaemonApi.dll`, derived from the struct layouts. They are **not** HID reports and must not be written to the device directly.

1. Firmware version buffer `28 03 00 00` → version 0x0328 (808).
2. Per-key RT, key W (index 17 = 0x11), RT on, actuation 12, press 3, release 3, triggerDistance 0, deadZone 0:
   `11 03 0C 00 03 03 0C 00 00`
3. Same key, RT off, actuation 20, press 1, release 1, deadZone 0x0102:
   `11 02 14 00 01 01 14 02 01`
4. Lighting on, effect 0, brightness 4, speed 2, color slot 0, slot 0 red, others black:
   `01 00 04 02 00 FF 00 00` followed by 18 × `00`.
5. SOCD on, pair = list entries 1 and 3, other fields 0:
   `00 00 00 01 01 00 01 03 00 00`
6. Daemon-level buffer of vector 2 (what `DaemonApi.dll` sends as API id 48, low latency off): `00 11 03 0C 00 03 03 0C 00 00`. HID result: wire vector 7.

## Firmware images

| Image | Format | Verdict |
|---|---|---|
| `KG657U_MCU1_*_V0328.hex` (US/UK) | Intel HEX, plain Cortex-M (load base `0x4000`, CRP word at `0x2FC`, SPI-flash config store) | **plain**; loaded in IDA (ARM Thumb). This is the main USB firmware — HID dispatcher `sub_641A`, report descriptor, command handlers all read |
| `KG657U-E*_5528_*.bin` (US/UK, 8K) | plain Cortex-M (SP `0x20030000`, base `0x10000`) | **plain**; loaded in IDA. Shares class-4 config structs/defaults |
| `usb_hid_app_v1.0.0_*.enc` (MCU2) | **encrypted** (`update_config.ini`: `encryption_en=1`; high-entropy bytes, hash-suffixed name) | not analysable — stopped as instructed |

Conversion scripts (kept outside the repo): Intel HEX to raw binary, and an ELF wrapper for IDA.

## Unknowns

- HID framing, report ID `0x00` prefix and checksum are now confirmed on the **device side** by the MCU1 firmware (`sub_641A`, `sub_C4BC`). Still worth a USBPcap capture of the vendor app before enabling any write.
- Physical unit of RT/actuation values (0.1 mm assumed from marketing; no scaling in the PC software). Firmware stores the 8-byte RT entry to flash (`sub_5394`) and feeds it to the analog actuation engine, which was not traced — so `cbTriggerDistance`, `wDeadZone`, `cbBreakPos` units remain undecoded.
- Mapping of SOCD pair indices to physical keys: firmware keeps the indices verbatim; the SOCD engine was not traced to a key table.
- Effect of firmware-only ids `0x09` (`sub_93D0`) — handled but not decoded.
- MCU2 `.enc` image: encrypted, not analysed.
- `Tools\*` firmware updaters: not analysed.

## Other Endgame Gear devices in this software

| Name | VID | PID | UI plugin |
|---|---|---|---|
| KB65HE (US) | 0x3367 | 0x5026 | `KG657U_US.dll` |
| KB65HE (UK) | 0x3367 | 0x5025 | `KG657U_UK.dll` |
| KB65HE 8K (US) | 0x3367 | 0x5036 | `KG657U_US.dll` |
| KB65HE 8K (UK) | 0x3367 | 0x5035 | `KG657U_UK.dll` |
| Bootloader | 0x1A81 | 0x2070 | `BootLoader.dll` |
| Bootloader (SOCD fw) | 0x3367 | 0x5033, 0x5034 | `BootLoaderUpSOCD.dll` |

No mouse (OP1, XM2, etc.) is listed in `Configs.xml`. Those use a separate Endgame Gear application not installed here.
