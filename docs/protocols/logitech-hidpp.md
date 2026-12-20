# Logitech HID++ — read-only gaming mouse driver

Spec for a **read-only** Logitech G mouse driver: detect, firmware, battery, DPI, polling rate, active onboard profile.
It is built from source code and public documents.
It is not a capture of real traffic.
Nobody verified it on a real Logitech mouse with Mousy (see [Unknowns](#unknowns)).
Writes are out of scope (`.chef.md`: other brands stay read-only until validated on hardware). Write commands are listed only so the policy can refuse them.

## 1. Sources and licenses

| Source | Commit (date) | License | Use in Mousy |
|---|---|---|---|
| OpenMouse `mouse-protocol`, https://github.com/OpenMouse-Project/mouse-protocol | `69cc6b9d3476b5c5914bbe3df3c4b4162640a303` (2026-12-16) | AGPL-3.0 (`LICENSE` line 1) | **Code may be ported** (same license, keep the copyright notice). Main source. |
| libratbag, https://github.com/libratbag/libratbag | `f77322f9c8fa3d6ef27685628a5bed8080954ac9` (2026-12-07) | MIT (`COPYING` line 4) | **Code may be ported** with the MIT notice. |
| Solaar, https://github.com/pwr-Solaar/Solaar | `e7304c4c451cc9bb4f206a914844525e67856a28` (2026-08-18) | GPL-2.0. `LICENSE.txt` is GPLv2. `COPYRIGHT` says "version 2" only. The file headers (`base.py`, `hidpp10.py`, `hidpp20.py`, `receiver.py`, `settings_templates.py`, `hidpp20_constants.py`) say "version 2 … or any later version". | **Facts only.** The or-later headers would allow GPLv3 → AGPL-3.0 (GPLv3 §13), but `COPYRIGHT` contradicts them. Do not copy code. |
| Logitech `cpg-docs`, https://github.com/Logitech/cpg-docs | `f9107a4e3190d798f9be8c5d596f255f5e5741d2` (2020-07-02) | No license file | **Facts only.** Official Logitech text. Only `0x0000 IRoot` is written out. The rest is in a Google Drive folder (`README.rst` line 15), not read. |
| Linux `drivers/hid/hid-logitech-hidpp.c`, `hid-logitech-dj.c` | master `01501348095533e86c662735e2b45e32950f77a6` (2026-12-19) | GPL-2.0-only (SPDX line 1) | **Facts only.** |
| Microsoft Learn, "Sending HID reports" and "Obtaining HID reports" | read 2026-12-19 | docs | Windows I/O rules. |

Short names below: **OM** = `mouse-protocol/src`, **LR** = `libratbag/src`, **SO** = `Solaar/lib/logitech_receiver`, **CPG** = `cpg-docs/hidpp20`, **K** = Linux `drivers/hid`.

## 2. Framing

### 2.1 Reports

| Report ID | Name | Length (with report ID) | Layout | Source |
|---|---|---|---|---|
| `0x10` | short | 7 | `10 dev sub addr p0 p1 p2` | CPG `README.rst` 31-35, 76-85; LR `hidpp-generic.h:40-44`; K `hid-logitech-hidpp.c:44-49` |
| `0x11` | long | 20 | `11 dev sub addr p0..p15` | same |
| `0x12` | very long | up to 64 (length from the descriptor) | same as long | K `hid-logitech-hidpp.c:46, 50, 4644-4648`. Not used by the mice in this spec. |
| `0x20`, `0x21` | DJ (receiver) | 15, 32 | not HID++ | SO `base.py:97, 542-547`. Skip them. |

HID++ 2.0 names the bytes: `dev` = device index, `sub` = feature index, `addr` = function (high nibble) | software ID (low nibble) (CPG `README.rst` 12-20).
HID++ 1.0 names them: `sub` = sub-ID, `addr` = register.

### 2.2 Device index

| Index | Meaning | Source |
|---|---|---|
| `0xFF` | The receiver itself, or a corded / direct device | CPG `README.rst` 38-39; OM `logitech/index.ts:48-51` |
| `0x01..0x06` | Receiver pairing slot. Lightspeed uses `0x01`. Unifying and Bolt use 1..6. A G HUB "merge" can push the mouse off `0x01`. | OM `logitech/index.ts:48-53, 223-236`; SO `docs/devices.md` 51-73 |
| `0x07` | G Powerplay mat behind its receiver | LR `data/devices/logitech-g-powerplay.device:8` |
| `0x00` | A Bluetooth device may answer `0x00` instead of `0xFF` | SO `base.py:729` (`devnumber ^ 0xFF`) |

**The index cannot be read from the descriptors** (OM `hidpp.ts:679-694`). Probe it (section 3.2).
Real case: a PRO X Superlight answered HID++ 2.0 on `0xFF` with no sensor behind it, while the mouse was on `0x01` (OM `hidpp.ts:709-725`, `hidpp.test.ts:464-477`).

### 2.3 Software ID

The low nibble of `addr`. The device echoes it in the reply (CPG `README.rst` 64-68). Notifications use `0` (OM `logitech/index.ts:10-12`; SO `base.py:629-630`).

IDs already taken by other tools (SO `base.py:897-910`; OM `logitech/index.ts:12-13`; LR `hidpp20.c:130-132`; K `hid-logitech-hidpp.c:42`):

| ID | Tool |
|---|---|
| `0x1` | Linux kernel |
| `0x5` | OpenMouse (`0xF` as secondary) |
| `0x7` | OpenRGB |
| `0x8` | libratbag |
| `0xA` | LGSTrayEx |
| `0xB` | Solaar |
| `0xD` | Logitech G HUB |
| `0xF` | Logitech firmware (sub-device self-enumeration on wired links) |

**Mousy should use `0xC`.** It is free in this list and non-zero.

### 2.4 HID++ 1.0 (registers; receivers)

| Sub-ID | Meaning | Source |
|---|---|---|
| `0x80` | set short register (**write**) | LR `hidpp-generic.h:46-47` |
| `0x81` | get short register | LR `hidpp-generic.h:48-49` |
| `0x82` | set long register (**write**) | LR `hidpp-generic.h:50-51` |
| `0x83` | get long register | LR `hidpp-generic.h:52-53` |
| `0x8F` | error | LR `hidpp-generic.h:54` |

Solaar writes long registers as `0x2xx`: register `0x2B5` = sub-ID `0x83`, register `0xB5` (SO `hidpp10.py:55-66`).
A long-register read is a short request with a long reply: `10 FF 83 B5 <sub> 00 00` → `11 FF 83 B5 <sub> …` (OM `drivers/logitech/receiver-pairing.ts:74-84, 113-122`).

### 2.5 Errors

| Frame | Layout (after the report ID) | Source |
|---|---|---|
| HID++ 1.0 | `dev 8F <request sub> <request addr> <code> …`, report `0x10` | LR `hidpp20.c:180-184`; SO `base.py:731-735`; OM `logitech/index.ts:281-296` |
| HID++ 2.0 | `dev FF <request featureIndex> <request fn|sw> <code> …`. The kernel expects it in a long or very long report. | SO `base.py:747-749`; K `hid-logitech-hidpp.c:333-338`; OM `logitech/index.ts:285` |

Match an error to its request on the echoed bytes 2-3, not only on `0x8F`/`0xFF` (OM `logitech/index.ts:287-296`; LR `hidpp20.c:180-183`).

HID++ 1.0 codes (LR `hidpp-generic.h:56-68`; K `hid-logitech-hidpp.c:221-234`; OM `logitech/index.ts:251-265`):
`01` invalid sub-ID/command, `02` invalid address, `03` invalid value, `04` connect fail, `05` too many devices, `06` already exists, `07` busy, `08` unknown device, `09` resource error, `0A` request unavailable, `0B` invalid parameter value, `0C` wrong PIN.

HID++ 2.0 codes (LR `hidpp-generic.h:70-79`; K `hid-logitech-hidpp.c:236-246`; OM `logitech/index.ts:238-249`):
`01` unknown, `02` invalid argument, `03` out of range, `04` hardware error, `05` "Logitech internal" (LR, OM) / "not allowed" (K), `06` invalid feature index, `07` invalid function, `08` busy, `09` unsupported.

Busy (`07` 1.0, `08` 2.0): the kernel re-sends up to 3 times (K `hid-logitech-hidpp.c:356-379`).

## 3. Discovery

### 3.1 Which HID collection

| Link | Usage page / usage | Reports | Source |
|---|---|---|---|
| USB receiver or wired mouse | `0xFF00` / `0x0001` | short `0x10` | OM `logitech/index.ts:29-33`, `drivers/logitech/bolt.ts:28-32` |
| USB receiver or wired mouse | `0xFF00` / `0x0002` | long `0x11` | OM `drivers/logitech/bolt.ts:34-38` |
| Bluetooth | `0xFF43` / `0x0202` | long only | OM `logitech/index.ts:35-46`, `hidpp.test.ts:253-254, 505-516` |
| Newer USB mice (PRO X 3 Superstrike, cable and receiver) | `0xFF43` | — | OM `hidpp.ts:450-455` |

- libratbag accepts any page `0xFF00..0xFFFF` that declares report `0x10` or `0x11` (LR `hidpp-generic.c:282-306`).
- Some mice have no short report. Then send every request as long (LR `hidpp20.c:140-142`; OM `hidpp.ts:4073-4086`).
- Bolt (`0xC548`): device traffic answers on long reports only (OM `logitech/index.ts:124-131`, `hidpp.ts:4073-4085`).
- Interface number: Solaar marks `interface=1` for `0xC07D`, `0xC07E`, `0xC08B`, `0xC08E`, `0xC092`, `0xC332` (SO `descriptors.py:412-429`). Others are not stated.
- **On Windows each top-level collection is its own device path.** "On Windows, WebHID returns the short and long HID++ collections as separate devices and the long reply arrives on the long one" (OM `drivers/logitech/receiver-pairing.ts:136-138`). A short request on the usage-1 handle can be answered on the usage-2 handle.
- `0xFF00` is ≥ `0xFF00`, so today's `HidInterfaceInfo.IsVendorDefined` accepts it. HID++ uses **input and output** reports, not feature reports. Expect `FeatureReportByteLength == 0` on these collections (to confirm on hardware).

### 3.2 Device index probe

1. Send IRoot `getFeature(0x0003)` (root, function `0x00`) on each candidate index (OM `hidpp.ts:744-761`).
2. Candidates: known receiver PID → `01 02 03 04 05 06 FF`. Other PID → `FF 01` (OM `logitech/index.ts:232-236`; test `hidpp.test.ts:99-107`).
3. Only a HID++ 2.0 reply (success or `0xFF` error) counts. A HID++ 1.0 error means "nothing here" (OM `drivers/logitech/bolt.ts:94-106`).
4. On a receiver, check that the answering slot has a sensor: `getFeature(0x2202)` or `getFeature(0x2201)` returns a non-zero index. A keyboard answers too (OM `hidpp.ts:763-773, 709-734`).
5. A direct product whose `0xFF` answers without a sensor: try `0x01` next (OM `hidpp.ts:850-866`).

Real receiver answers, captured from a G HUB-merged G502 X PLUS receiver (OM `hidpp.test.ts:224-245`): an empty slot answers HID++ 1.0 `08` (unknown device); the receiver index `0xFF` answers `01` (invalid command).

Timeouts used by others:

| Case | Value | Source |
|---|---|---|
| Receiver itself (`0xFF` on a receiver) | 0.9 s | SO `base.py:128-129` |
| Device through the radio | 4 s (SO), 5 s (K), 6 s (OM) | SO `base.py:127-131`; K `hid-logitech-hidpp.c:318-320`; OM `hidpp.ts:351` |
| Long register read | ×2 | SO `base.py:699-701` |
| Bolt empty-slot probe | 800 ms | OM `drivers/logitech/bolt.ts:16-17` |
| Pairing-table register | 500 ms | OM `drivers/logitech/receiver-pairing.ts:66-67` |

Mousy proposal: 1 s for the receiver, 2 s for a device, one retry on timeout. Probe with the short timeout so 7 empty slots do not cost 28 s.

### 3.3 Ping, sleeping and unpaired devices

IRoot `getProtocolVersion` (function `0x10`) with `p2 = pingData` replies `[major, minor, pingData]` (CPG `features/0x0000-IRoot.rst` 86-118; SO `base.py:804-839`).
`major`: `0x8F` HID++ 1.0, `0x02` HID++ 2.0 legacy, `0x04` HID++ 2.0 (CPG `0x0000-IRoot.rst` 112-118). Solaar dumps of G mice show "HID++ 4.2" (SO `docs/devices/PRO X 2 40A9.text` line 19).

| Answer to a ping | Meaning | Source |
|---|---|---|
| matching reply | online, HID++ 2.0 | SO `base.py:833-839` |
| 1.0 error `01` | HID++ 1.0 device | SO `base.py:847-849`; LR `hidpp20.c:302-306` |
| 1.0 error `09` or `04` | paired but unreachable (asleep, off, out of range) | SO `base.py:850-851` |
| 1.0 error `08` | no device on that slot | SO `base.py:852-854` |
| nothing | timeout: asleep or no receiver path | SO `base.py:863`; OM `hidpp.ts:4154-4158` ("Move it or click a button") |

There is no wake command. Show "asleep, move the mouse" and retry later.

### 3.4 Receivers

Receiver PIDs (VID `0x046D`):

| Kind | PIDs | Max slots | Source |
|---|---|---|---|
| Lightspeed | `C539`, `C53A` (Powerplay), `C53D`, `C53F`, `C541`, `C543`, `C545`, `C547`, `C54D`, `C54F` | 1 (Solaar table) | SO `base_usb.py:171-178`, `docs/devices.md` 65-72; K `hid-logitech-dj.c:2089-2119`; OM `drivers/vendors.ts:849-873` |
| Unifying | `C52B`, `C532` | 6 | SO `base_usb.py:152-153`, `docs/devices.md` 58, 62 |
| Bolt | `C548` | 6 | SO `base_usb.py:47-55, 149` |
| Nano | `C518 C51A C51B C521 C525 C526 C52E C52F C531 C534 C535 C537` | 1-2 | SO `base_usb.py:156-167` |
| No HID++ | `C542` (Nano) | — | SO `docs/devices.md` 79; OM `drivers/vendors.ts:866-868` |
| PRO X 2 Superstrike pair | `40BD`, `C0A8` treated as receivers | — | OM `drivers/vendors.ts:823-825, 855, 857`, `hidpp.test.ts:84-90` |

**Bootloader PIDs — never open:** `0AD0`, `0AD2`, `0AD3`, `0AD6` (OM `drivers/vendors.ts:842-847`).

Registers read on the receiver (index `0xFF`). All are reads (SO `hidpp10_constants.py:164-212`; `receiver.py:86-126, 177-187, 266-296, 339-343, 502-505`):

| Purpose | Request (after `10`) | Reply params (`p0` = first byte after the register) | Source |
|---|---|---|---|
| Connected count | `FF 81 02 00 00 00` | `p1` = connected devices; `p2 - 5` = remaining pairings (`-1` = unlimited) | SO `receiver.py:97-100, 114-116, 339-343` |
| Receiver info | `FF 83 B5 03 00 00` | `p1..p4` serial, `p6` max devices | SO `receiver.py:91-94, 177-184` |
| Pairing info, slot n (Unifying/Lightspeed) | `FF 83 B5 <0x20+n-1> 00 00` | `p0` = echoed sub-register, `p2` report interval (ms), `p3..p4` **wireless PID (big-endian)**, `p7 & 0x0F` kind | SO `receiver.py:119-127, 271-276`; OM `drivers/logitech/receiver-pairing.ts:14-17, 121-125` |
| Extended pairing, slot n | `FF 83 B5 <0x30+n-1> 00 00` | `p1..p4` serial, `p9 & 0x0F` power switch place | SO `receiver.py:108-111, 287-290` |
| Codename, slot n | `FF 83 B5 <0x40+n-1> 00 00` | `p1` length, `p2..` ASCII | SO `receiver.py:103-105, 246-249` |
| Pairing info, slot n (Bolt) | `FF 83 B5 <0x50+n> 00 00` | `p1 & 0x0F` kind, wireless PID little-endian at `p2..p3` | SO `receiver.py:502-505`; OM `receiver-pairing.ts:16, 123` |
| Receiver firmware | `FF 81 F1 <sel> 00 00`, sel `01` | `p1.p2` = major.minor; sel `02` → build `p1 p2`; sel `03` other; sel `04` bootloader | SO `hidpp10.py:114-146`. OM saw `[1,7,2]`/`[2,0,17]` on a PRO LIGHTSPEED receiver and says this is not the G HUB package version (OM `hidpp.ts:4011-4019`). |

The pairing table is answered from the receiver's own memory: it works while the mouse sleeps (OM `receiver-pairing.ts:10-12`).
Empty-slot errors on `0xB5`: `02`, `03`, `08` (OM `receiver-pairing.ts:86-91`). A Nano receiver may lack the register (SO `receiver.py:277-286`).
Device kind (low nibble): `1` keyboard, `2` mouse, `3` numpad, `4` presenter, `7` remote, `8` trackball, `9` touchpad, `0A` tablet, `0B` gamepad, `0C` joystick, `0D` headset (OM `receiver-pairing.ts:35-48`).
Solaar matches replies to `0x83B5` and `0x81F1` on the first parameter too (SO `base.py:770-777`).

## 4. Features (HID++ 2.0)

Notation: function IDs are the wire values (high nibble). `fn|sw` = function | `0xC`. "Reply `p`" = bytes after `dev featIdx fn|sw`.

### 4.1 Root `0x0000` (always index 0)

| Fn | Name | Params | Reply | Source |
|---|---|---|---|---|
| `00` | getFeature | `idHi idLo` | `p0` index (0 = absent), `p1` type (bit7 obsolete, bit6 hidden, bit5 internal), `p2` version | CPG `0x0000-IRoot.rst` 32-76; LR `hidpp20.c:258-285`; SO `hidpp20_constants.py:243-248` |
| `10` | getProtocolVersion | `00 00 ping` | `major minor ping` | CPG `0x0000-IRoot.rst` 86-118; LR `hidpp20.c:287-314` |

Do not ask for feature `0x0000` (LR `hidpp20.c:244-246`).

### 4.2 Feature set `0x0001`

| Fn | Name | Params | Reply | Source |
|---|---|---|---|---|
| `00` | getCount | — | `p0` = features excluding root | LR `hidpp20.c:320-340`; SO test data `tests/logitech_receiver/fake_hidpp.py:107, 147` |
| `10` | getFeatureId | `index` | `p0..p1` feature ID, `p2` type, `p3` version | LR `hidpp20.c:321, 342-371`; SO `fake_hidpp.py:108-115` |

Mousy may use `getFeature` per needed ID instead (OM does, `hidpp.ts:843-849`). Read the full table once if the policy needs it (section 5).

### 4.3 Device info `0x0003`

| Fn | Name | Params | Reply | Source |
|---|---|---|---|---|
| `00` | getDeviceInfo | — | `p0` entity count; `p1..p4` unit ID; `p6` transport flags (`01` BT, `02` BLE, `04` wireless, `08` USB); `p7..p12` model ID = one 2-byte PID per set flag, in that order | SO `hidpp20.py:1821-1834`; OM `hidpp.ts:3948-3966` |
| `10` | getFwInfo | `entity` | `p0 & 0x0F` type (`0` firmware, `1` bootloader, `2` hardware, `3` other); `p1..p3` ASCII name; `p4` major; `p5` minor; `p6..p7` build (BE) | SO `hidpp20.py:1771-1798`, `common.py:625-629`; OM `hidpp.ts:3991-4009` |

Show the version as hex: `MPM 32.00.B0012` (SO `hidpp20.py:1786-1789`; dump `PRO X 2 40A9.text` line 25).
**Wired or wireless:** compare the USB PID of the open interface with the transport IDs. Equal to the USB ID → cable. Otherwise → radio (OM `hidpp.ts:428-444`). Example: model ID `40A9C09B0000` = wireless `40A9`, USB `C09B` (dump `PRO X 2 40A9.text` lines 22, 32).

### 4.4 Device name `0x0005`

| Fn | Name | Params | Reply | Source |
|---|---|---|---|---|
| `00` | getCount | — | `p0` name length | SO `hidpp20.py:1857-1859`; OM `hidpp.ts:3663-3664` |
| `10` | getName | `offset` | up to 16 bytes of UTF-8 | SO `hidpp20.py:1861-1870`; OM `hidpp.ts:3667-3672` |
| `20` | getType | — | `p0` kind: `0` keyboard, `1` remote, `2` numpad, `3` mouse, `4` touchpad, `5` trackball, `6` presenter, `7` receiver | SO `hidpp20.py:1836-1849`, `hidpp20_constants.py:251-259` |

### 4.5 Battery

Order of preference: `0x1004`, `0x1000`, `0x1001`, `0x1F20` (OM `hidpp.ts:880-890`).

| Feature | Fn | Reply | Decode | Source |
|---|---|---|---|---|
| `0x1004` unified | `10` getStatus | `p0` percent, `p1` level bits (`8` full, `4` good, `2` low, `1` critical), `p2` charging, `p3` external power | charging: `0` discharging, `1` charging, `2` charging slowly, `3` full, `4` charge fault. Percent > 100 = none. | OM `hidpp.ts:3675-3691`, `logitech/index.ts:314-331`; SO `hidpp20.py:2244-2265` |
| `0x1000` level status | `00` | `p0` level %, `p1` next level, `p2` status | `0` discharging, `1` charging, `2` almost full, `3` full, `4` charging slowly, `5` invalid battery, `6` thermal error, `7` charge error. Level `0` + status is still a reading. | OM `hidpp.ts:3693-3709`, `logitech/index.ts:333-344`; SO `hidpp20.py:2191-2204`, `common.py:640-647`; LR `hidpp20.c:426-427` |
| `0x1001` voltage | `00` | `p0..p1` mV (BE), `p2` flags | bit7 charging; charging and `flags & 3 == 2` → full; bit4 slow; bit3 fast; bit5 critical. Percent from the curve below. | OM `hidpp.ts:3711-3729`; SO `hidpp20.py:2207-2241`; LR `hidpp20.c:463-467` |
| `0x1F20` ADC | `00` | `p0..p1` mV (BE), `p2` flags | bit0 = reading valid, bit1 = charging | OM `hidpp.ts:3731-3743`; SO `hidpp20.py:1911-1917, 2271-2277` |

Voltage → percent, linear between points (OM `hidpp.ts:475-479`; same values in SO `hidpp20.py:2280-2292`):
`4186 100, 4067 90, 3989 80, 3922 70, 3859 60, 3811 50, 3778 40, 3751 30, 3717 20, 3671 10, 3646 5, 3579 2, 3500 0`.

The `0x1004` and `0x1000` charging enums differ. `2` and `4` mean different things (OM `hidpp.test.ts:145-168`). Solaar decodes `0x1004` with the `0x1000` enum (SO `hidpp20.py:2244-2250`). OM says that is a bug. Follow OM.

### 4.6 DPI

Prefer `0x2202`. Fall back to `0x2201` (OM `hidpp.ts:3505-3514`).

`0x2201` Adjustable DPI (LR `hidpp20.c:1508-1605`; OM `hidpp.ts:3530-3564`):

| Fn | Name | Params | Reply |
|---|---|---|---|
| `00` | getSensorCount | — | `p0` count |
| `10` | getSensorDpiList | `sensor` | `p0` sensor, then u16 BE values until `0000`. A value `≥ 0xE000` is a range step: `step = value & 0x1FFF`, from the previous value to the next one. |
| `20` | getSensorDpi | `sensor` | `p0` sensor, `p1..p2` current, `p3..p4` default. Current `0` → use default (SO `settings_templates.py:1079-1085`). |
| `30` | setSensorDpi | — | **write** |

`0x2202` Extended Adjustable DPI (SO `settings_templates.py:1088-1166, 1035-1058`; OM `hidpp.ts:1274-1326, 3791-3796, 3857-3862`):

| Fn | Name | Params | Reply |
|---|---|---|---|
| `10` | getSensorCapabilities | `sensor` | `p2` bit0 = separate Y, bit1 = lift-off |
| `20` | getDpiRanges | `sensor direction page` (direction `0` X, `1` Y) | `p3..` list in the `0x2201` encoding. Read pages `0,1,…` until a `0000` pair. |
| `50` | getDpi | `sensor` | `p1..p2` X, `p3..p4` default X, `p5..p6` Y, `p7..p8` default Y, `p9` lift-off (`0` low, `1` medium, `2` high in Solaar) |
| `60` | setDpi | — | **write** |
| `00`, `30`, `40`, `70+` | — | — | not documented: refuse |

The DPI list reply comes as a long report even when the request is short (LR reads 20 bytes, `hidpp20.c:162`; `hidpp20.c:1558` walks up to 16 bytes).
G309 exposes `0x2202` with "no lift-off" (OM `hidpp.ts:416-426`).

### 4.7 Report rate (polling)

Prefer `0x8061`. Fall back to `0x8060` (OM `hidpp.ts:3516-3525`).

`0x8060` Report Rate (LR `hidpp20.c:1705-1707`; SO `settings_templates.py:592-622`; OM `hidpp.ts:3585-3613`, `logitech/index.ts:298-309`):

| Fn | Name | Reply |
|---|---|---|
| `00` | getReportRateList | `p0` bitmap: bit i = `(i+1)` ms. `0x8B` = 1, 2, 4, 8 ms = 1000, 500, 250, 125 Hz (G402). |
| `10` | getReportRate | `p0` = interval in ms |
| `20` | setReportRate | **write** |

`0x8061` Extended Report Rate (SO `settings_templates.py:625-652`, `hidpp20.py:2125-2135`; OM `hidpp.ts:3864-3908, 1254-1272`):

| Fn | Name | Params | Reply |
|---|---|---|---|
| `00` | capability list (some firmware) | `connection` | `p0..p1` u16 BE mask |
| `10` | getReportRateList | `connection` (`0` cable, `1` Lightspeed) | `p0..p1` u16 BE mask: bit N = code N |
| `20` | getReportRate | `connection` | `p0` = code |
| `30` | setReportRate | — | **write** |

Codes: `0` 125 Hz, `1` 250, `2` 500, `3` 1000, `4` 2000, `5` 4000, `6` 8000 (OM `hidpp.ts:412`; SO `settings_templates.py:633-640`).
Without the connection byte a Superlight 2 returns the cable list, capped at 1000 Hz (OM `hidpp.ts:3864-3867, 3880-3882`). Solaar sends no parameter.
If function `10` stops at 1000 Hz on the radio, OM tries function `00`. An error there means the function is absent (OM `hidpp.ts:3884-3894`).
Notification: event `0` (`fn|sw = 00`) with `p0 = 01`, `p1 = code` when the rate changes (OM `hidpp.ts:569-577`).

### 4.8 Onboard profiles `0x8100` (read only)

| Fn | Name | Params | Reply | Kind | Source |
|---|---|---|---|---|---|
| `00` | getInfo | — | 16 bytes: memory model, **profile format**, macro format, profile count, OOB count, button count, sector count, sector size (u16 BE), mechanical layout, various info, 5 reserved | read | LR `hidpp20.c:1856-1883`, `hidpp20.h:895-908` |
| `10` | setMode | `01` onboard / `02` host | — | **write — DANGER** (persistent, bypasses the profiles; OM uses it in `ensureHostControl`, `hidpp.ts:3968-3989`) | LR `hidpp20.c:1795, 1809-1811` |
| `20` | getMode | — | `p0`: `1` onboard, `2` host | read | LR `hidpp20.c:2058-2080`; OM `hidpp.ts:3936-3939` |
| `30` | setCurrentProfile | — | — | **write** | LR `hidpp20.c:2197-2222` |
| `40` | getCurrentProfile | — | `p0..p1` u16 BE | read | LR `hidpp20.c:2109-2140`; OM `hidpp.ts:3941-3944`; SO `notifications.py:408` |
| `50` | memoryRead | `sectorHi sectorLo offHi offLo` | 16 bytes | read, not needed now | LR `hidpp20.c:1885-1929` |
| `60`, `70`, `80` | memory addr write / write / write end | — | — | **write — DANGER (flash)** | LR `hidpp20.c:1800-1802, 1948-2056` |
| `B0` | getCurrentDpiIndex | — | `p0` stage index | read | LR `hidpp20.c:2172-2195` |
| `C0` | setCurrentDpiIndex | — | — | **write** | LR `hidpp20.c:2142-2170` |

Read `getCurrentProfile` only when the mode is onboard (OM `hidpp.ts:3928-3946`).
**Profile number base is not uniform.** libratbag takes `p1` and subtracts 1 only for quirk `INDEX_OFFSET` devices: G502 Hero, G502 Hero Wireless, G502 Proteus Spectrum, G502 X Plus, G502 X Wireless (LR `hidpp20.c:2286-2294`; `data/devices/logitech-g502-*.device:8`). Solaar reads the value as a sector address. Show the raw value + 1-based guess until verified.

### 4.9 Features not read

`0x8090` mode status, `0x8070/0x8071/0x8081` lighting, `0x1B04` buttons, `0x2205` pointer speed, `0x2230` angle snapping, `0x8110` button spy, `0x1B0C` analog buttons (OM `hidpp.ts:358-395`). Out of scope.

## 5. DANGER — commands to blacklist

The policy cannot classify a HID++ 2.0 request from its bytes alone: byte 2 is a **feature index**, and the index of each feature differs per device. So `ICommandPolicy` for HID++ needs the device's index → feature ID table, built from the root/feature-set reads.

| Risk | Feature / register | Why | Source |
|---|---|---|---|
| **Firmware update** | `0x00C0` DFU control legacy, `0x00C1` unsigned, `0x00C2` signed, `0x00C3` DFU control, `0x00D0` DFU | Bootloader / flash. Wrong bytes brick the device. | CPG `README.rst` (feature list, "01 - Common"); SO `hidpp20_constants.py:48-52`; OM `drivers/logitech/dfu.ts:55-65` |
| **Reset** | `0x1802` device reset | Reboots / resets the device | SO `hidpp20_constants.py:60`; dump `PRO X 2 40A9.text` line 52 ("internal, hidden") |
| **Factory / OOB state** | `0x1805` OOB state, `0x1806` config device props | Factory state, device properties | SO `hidpp20_constants.py:61-62` |
| **Hidden features** | `0x1E00` enable hidden features, `0x1E02`, `0x1E22`, `0x1EB0`, `0x18A1`, `0x1801`, `0x1803`, `0x1817`, `0x1830`, `0x1861`, `0x1875`, `0x1890`, `0x18B1`, `0x1F1F` firmware properties | Engineering / manufacturing features | SO `hidpp20_constants.py:88-89`; dump `PRO X 2 40A9.text` lines 51-67 (flags "internal, hidden") |
| **Pairing** | `0x1500` force pairing, `0x1814` change host, `0x1816` BLE pre-pairing, `0x1DF0` remaining pairings (write fns) | Drops or changes the link | SO `hidpp20_constants.py:58, 63-65, 87` |
| **Onboard memory** | `0x8100` fns `10 30 60 70 80 C0` | Mode switch and flash writes | section 4.8 |
| **Live setting writes** | `0x2201` fn `30`, `0x2202` fn `60`, `0x8060` fn `20`, `0x8061` fn `30`, `0x1001` fn `10`, `0x0020` fn `10`, `0x0007` writes | Writes, out of scope | sections 4.5-4.7; SO `hidpp20.py:2156-2179` |
| **Receiver registers** | every `0x80`/`0x82` write; `0xB2` pairing (unpair, lock), `0xC0` Bolt discovery, `0x2C1` Bolt pairing, `0x00` notification flags, `0x02` write | Unpair / pairing / receiver state | SO `hidpp10_constants.py:171-182`, `receiver.py:251-255, 331-337` |
| **Bootloader PIDs** | `0AD0 0AD2 0AD3 0AD6` | Device already in DFU mode | OM `drivers/vendors.ts:842-847` |
| Any feature with type bit5 (internal) or bit6 (hidden) | — | Not meant for host software | CPG `0x0000-IRoot.rst` 58-76; SO `hidpp20_constants.py:243-248` |
| Unknown | any feature or function not in the allowlist | deny by default | — |

Allowlist for Mousy (deny everything else):

- Report `0x10`/`0x11` only. Software ID `0xC`.
- Root `0x0000`: fn `00`, `10`. Feature set `0x0001`: fn `00`, `10`.
- `0x0003`: `00`, `10`. `0x0005`: `00`, `10`, `20`.
- `0x1004`: `10`. `0x1000`: `00`. `0x1001`: `00`. `0x1F20`: `00`.
- `0x2201`: `00`, `10`, `20`. `0x2202`: `10`, `20`, `50`.
- `0x8060`: `00`, `10`. `0x8061`: `00`, `10`, `20`.
- `0x8100`: `00`, `20`, `40`, `B0`.
- Receiver index `0xFF`, HID++ 1.0: `81 02`, `81 F1 <01..04>`, `83 B5 <03 | 20-25 | 30-35 | 40-45 | 51-56>`.
- Before the feature table is known, only root fn `00`/`10` and register reads pass.

## 6. Test vectors

Software ID `0xC` unless stated. Each line is the full Windows buffer, report ID first. Pad short to 7 bytes and long to 20 bytes with `00`.

| # | What | Request | Reply | Origin |
|---|---|---|---|---|
| 1 | Ping, wired | `10 FF 00 1C 00 00 5A` | `10 FF 00 1C 04 02 5A` (HID++ 4.2) | derived: CPG `0x0000-IRoot.rst` 86-118; version from dump `PRO X 2 40A9.text` line 19 |
| 2 | getFeature(0x0003), Lightspeed slot 1 | `10 01 00 0C 00 03 00` | `.. 01 00 0C 02 00 04` (index 2, version 4) | derived: dump `PRO X 2 40A9.text` line 29 |
| 3 | getFeature(0x1004) | `10 01 00 0C 10 04 00` | `.. 01 00 0C 06 00 03` (index 6, v3) | derived: dump line 38 |
| 4 | getFeature(0x2202) / (0x8061) / (0x8100) | `10 01 00 0C 22 02 00` / `… 80 61 00` / `… 81 00 00` | index `09` / `0B` / `0C` | derived: dump lines 42, 44, 45 |
| 5 | Unified battery status (index 6) | `10 01 06 1C 00 00 00` | `.. 01 06 1C 60 LL 00 EE` → 96 %, discharging | derived: OM `hidpp.ts:3684-3691`; 96 % from dump line 39 (`LL`, `EE` not in the dump) |
| 6 | Extended report rate, Lightspeed (index 0x0B) | `10 01 0B 2C 01 00 00` | `.. 01 0B 2C 03` → 1000 Hz | derived: OM `hidpp.ts:3897-3908` |
| 7 | Extended DPI getDpi (index 9) | `10 01 09 5C 00 00 00` | `11 01 09 5C 00 06 40 dd dd 06 40 dd dd LL …` → 1600 × 1600 | derived: OM `hidpp.ts:3857-3862`; SO `settings_templates.py:1135-1147` |
| 8 | Legacy report-rate bitmap `0x8B` | — | → 125, 250, 500, 1000 Hz | **copied**: OM `hidpp.test.ts:109-112` |
| 9 | HID++ 1.0 error, SW ID 5 | — | data `FF 8F 0D 15 0A` → request unavailable for request `0D 15` | **copied**: OM `hidpp.test.ts:133-139` |
| 10 | HID++ 2.0 error, SW ID 5 | — | data `01 FF 0D 15 09` → unsupported | **copied**: OM `hidpp.test.ts:133-139` |
| 11 | Empty receiver slot, SW ID 5 | `10 02 00 05 00 03 00` | `10 02 8F 00 05 08 00` (unknown device) | **copied shape**: OM `hidpp.test.ts:221-237` (captured from a G502 X PLUS receiver) |
| 12 | Receiver index on a receiver, SW ID 5 | `10 FF 00 05 00 03 00` | `10 FF 8F 00 05 01 00` (invalid command) | same |
| 13 | Pairing info slot 1 | `10 FF 83 B5 20 00 00` | `11 FF 83 B5 20 x1 x2 40 A9 x5 x6 02 …` → wpid `40A9`, kind mouse | derived: OM `receiver-pairing.ts:74-84, 117-125`; SO `receiver.py:271-276` |
| 14 | Connected count | `10 FF 81 02 00 00 00` | `10 FF 81 02 x0 01 x2` → 1 device | derived: SO `receiver.py:114-116, 339-343` |
| 15 | Firmware entity 1 (index 2) | `10 01 02 1C 01 00 00` | `11 01 02 1C 00 4D 50 4D 32 00 00 12 …` → `MPM 32.00.B0012` | derived: SO `hidpp20.py:1782-1789`; values from dump line 25 |
| 16 | **DANGER**: any request whose feature index maps to `0x00C2`, `0x00D0`, `0x1802` | e.g. `10 01 1A 0C …` when index `0x1A` = `0x1E00` | must be refused before `WriteFile` | derived: section 5 |

## 7. Model PIDs

USB PID = cable / direct interface. Wireless PID = the ID the receiver reports (wpid). VID `0x046D`.

| Model | USB PID | Wireless PID | Source |
|---|---|---|---|
| G Pro X Superlight | `C094` | `4093` | LR `data/devices/logitech-g-pro-x-wireless-superlight.device:3`; SO `descriptors.py:408`, dump `PRO X Wireless 4093.txt` (model `4093C0940000`); K `hid-logitech-hidpp.c:4907-4908` |
| PRO X Superlight 2 | `C09B` | `40A9` | dump SO `docs/devices/PRO X 2 40A9.text` lines 5, 16, 22 (receiver `C54D`); K `hid-logitech-hidpp.c:4909-4910`; OM `logitech/index.ts:95` |
| PRO X Superlight 2 DEX | `C0A0` | unknown | OM `logitech/index.ts:96` |
| PRO X 2 Superstrike | `C0A8` | `40BD` | dump `PRO X 2 Superstrike 40BD.txt` (model `40BDC0A80000`); OM `hidpp.test.ts:76-90` |
| G Pro Wireless | `C088` | `4079` | LR `logitech-g-pro-wireless.device:3`; dump `G Pro Wireless Gaming Mouse 4079.txt` (model `4079C0880000`) |
| G PRO 2 LIGHTSPEED | `C09A` | unknown | K `hid-logitech-hidpp.c:4911-4912`; OM `logitech/index.ts:99, 119` |
| G Pro (wired, 2017) / G Pro Hero | `C085` / `C08C` | — | LR `logitech-g-pro.device:3`; OM `logitech/index.ts:79, 82` |
| G502 X | `C099` | — | LR `logitech-g502-x.device:3`; dump `G502 X C099.txt` |
| G502 X Lightspeed | `C098` | `409F` | LR `logitech-g502-x-wireless.device:3` |
| G502 X Plus | `C095` | `4099` | LR `logitech-g502-x-plus.device:3`; dump `G502 X PLUS 4099.txt` (model `4099C0950000`) |
| G502 Lightspeed | `C08D` | `407F` | LR `logitech-g502-hero-wireless.device:3`; dump `G502 Lightspeed … 407F.txt` (model `407FC08D0000`) |
| G502 Hero / SE Hero | `C08B` | — | LR `logitech-g502-hero.device:3`; SO `descriptors.py:419` |
| G502 Proteus Core / Spectrum | `C07D` / `C332` | — | LR `logitech-g502-proteus-core.device:3`, `logitech-g502-proteus-spectrum.device:3` |
| G305 / G304 | none (no data over USB) | `4074` | LR `logitech-g305.device:3`; dumps `G305 … 4074.text`, `G304 … 4074.txt` (model `407400000000`) |
| G303 Shroud Edition | `C097` | unknown | LR `logitech-g303-shroud.device:3`; OM `logitech/index.ts:70` |
| G303 Daedalus Apex | `C080` | — | LR `logitech-g303.device:4` |
| G703 / G703 Hero | `C087` / `C090` | `4070` / `4086` | LR `logitech-g703.device:3`, `logitech-g703-hero.device:3` |
| G903 / G903 Hero | `C086` / `C091` | `4067` / `4087` | LR `logitech-g903.device:3`, `logitech-g903-hero.device:3`; dump `G903 … 4087.txt` (model `4087C0910000`) |
| G403 / G403 Wireless / G403 Hero | `C083` / `C082` / `C08F` | — / `405D` / — | LR `logitech-g403.device:3`, `logitech-g403-wireless.device:3`, `logitech-g403-hero.device:3` |
| G102 / G203 | `C084` (G203 Prodigy), `C092` (shared by two mice), `C09D`, `C089` (G102 LIGHTSYNC) | — | LR `logitech-g102-g203.device:4`; SO `descriptors.py:424`; OM `logitech/index.ts:60-63` |
| G309 | unknown | unknown | only named in OM `hidpp.ts:416-419` (0x2202 without lift-off) |
| G705 | `C096` | `409D` (+ BT `B02E`) | LR `logitech-g705.device:3` |
| G900 | `C081` | `4053` | LR `logitech-g900.device:4` |
| MX518 Legendary | `C08E` | — | OM `logitech/index.ts:84`; SO `descriptors.py:421` |

### 7.1 Waiting for proof

User rule (2026-12-20): an id enters Mousy's catalog only with a hardware test record or a capture for that id. In the catalog, with their proof: `C0A8` (SO dump `PRO X 2 Superstrike 40BD.txt`, transport `usbid C0A8`), `C09B` and receiver `C54D` (SO dump `PRO X 2 40A9.text` lines 5, 22), `C094` (SO dump `PRO X Wireless 4093.txt`, model `4093C0940000`), receiver `C547` (SO dump `Lightspeed Receiver C547.txt`), `C088` (SO dump `G Pro Wireless Gaming Mouse 4079.txt`, model `4079C0880000`), receiver `C539` (SO dump `Lightspeed Receiver C539.txt`), `C087` (OM `docs/logitech-testing.md:123-131`, write probe passed on the cable unit, identity `C087`), `C091` (SO dump `G903 … 4087.txt`, model `4087C0910000`), `C08B` (SO dump `G502 SE Hero Gaming Mouse C08B.txt`). OpenMouse app's `supported` status (`supported-devices-data.ts`) is not counted: it is not defined as a hardware test.

| USB PID | Name | Id source |
|---|---|---|
| `C0A0` | PRO X Superlight 2 DEX | OM `logitech/index.ts:96` |
| `C09A` | G PRO 2 LIGHTSPEED | K `hid-logitech-hidpp.c:4911-4912`; OM `logitech/index.ts:99, 119` |
| `C543` | G PRO 2 LIGHTSPEED receiver | OM `docs/logitech-testing.md:12` (identifier list, no test) |
| `C090` | G703 Hero | LR `logitech-g703-hero.device:3` |
| `C086` | G903 | LR `logitech-g903.device:3` |
| `C098` | G502 X Lightspeed | LR `logitech-g502-x-wireless.device:3` |
| `C084` | G203 Prodigy | LR `logitech-g102-g203.device:4`; OM `logitech/index.ts:60-63` |
| `C092` | G203 Lightsync (shared with G102 Lightsync) | LR `logitech-g102-g203.device:4`; SO `descriptors.py:424` |
| `C09D` | G203 | LR `logitech-g102-g203.device:4`; OM `logitech/index.ts:60-63` |

## 8. Windows I/O and transport changes

Today Mousy only does 65-byte feature reports (`IHidTransport.SetFeatureAsync`/`GetFeatureAsync`, `src/Mousy.Core/Hid.cs:4-9`; `src/Mousy.Desktop/Hid/HidTransport.cs:50-73`). HID++ needs input and output reports.

Rules from Microsoft Learn:
- Send output reports with `WriteFile`. Use `HidD_SetOutputReport` only to set a current state: "some devices might not support HidD_SetOutputReport and become unresponsive" ("Sending HID reports").
- Read input reports with `ReadFile`. The HID class driver buffers them in a ring buffer. Overlapped I/O allows several pending reads. Do not poll with `HidD_GetInputReport`: reports can be lost and some devices hang ("Obtaining HID reports").

Changes needed:

1. **Enumeration.** Add `InputReportByteLength` and `OutputReportByteLength` to `HidInterfaceInfo` (both are in the `HIDP_CAPS` that `HidEnumerator.Describe` already reads). Expected: 7 on usage 1, 20 on usage 2 (to confirm on hardware).
2. **Pair the collections.** Group the usage-1 and usage-2 paths of the same device interface (same VID, PID, `MI_xx`, same parent instance; paths differ by `&col01`/`&col02`). Open both with `FILE_FLAG_OVERLAPPED`, shared read/write as today.
3. **New Core interface**, next to `IHidTransport` (do not widen it): one method to write a report (`WriteFile`, buffer = that collection's `OutputReportByteLength`, byte 0 = report ID) and one to read the next input report with a timeout (overlapped `ReadFile`, `CancelIoEx` on timeout). Route `0x10` to the usage-1 handle and `0x11` to usage-2. If there is no short collection, send short requests as long.
4. **Read both handles.** A reply can arrive on the other collection (section 3.1). Merge both read loops into one stream.
5. **Matcher (pure Core logic, unit-tested with section 6).** One request in flight per receiver. Drain old input before sending (SO `base.py:866-894`). Accept a reply when `dev`, feature index and `fn|sw` match. Accept an error when byte 1 is `8F`/`FF` and bytes 2-3 echo the request. For `83 B5`/`81 F1` also match the first parameter (SO `base.py:770-777`). Ignore everything else: software ID 0 events, sub-IDs `0x40-0x7F` (`0x40` disconnect/unpair, `0x41` connection, SO `common.py:714-718`, `notifications.py:189-198`), DJ `0x20`/`0x21`, other software IDs (G HUB, Solaar…).
6. **Timeouts and retries.** Section 3.2. Re-send on busy up to 3 times (K). A timeout on a receiver slot means "asleep / absent", not an error.
7. **Stateful policy.** `ICommandPolicy.Classify(report)` gets the index → feature ID table of the session. Unknown index → Forbidden.

## Unknowns

- **No hardware test.** Nothing here was run on a Logitech device by Mousy.
- **Windows collections of a Lightspeed receiver and of each wired mouse:** which `MI_xx`, whether usage 1 and 2 are both present, the exact input/output lengths, and `FeatureReportByteLength` (expected 0). Check with `HidEnumerator` before writing the driver.
- **Whether G HUB holds the collection** or competes for replies. Each handle should see every input report, but G HUB uses software ID `0xD` and may steal the request slot. Not tested.
- **Profile number base** of `0x8100` fn `40` (0- or 1-based, or sector) per model. libratbag needs a quirk list.
- **`0x8061` connection byte**: Solaar sends none, OM sends `0`/`1`. Which firmware needs which is not documented.
- **`0x8061` fn `00`**: only some firmware has it (OM comment). Meaning not documented.
- **`0x2202` fns `00`, `30`, `40`, `70`+**: not documented in the sources read.
- **`0x1004` charging enum**: OM and Solaar disagree. Logitech's spec was not read (Google Drive, not fetched).
- **Wireless PIDs** of Superlight 2 DEX, G PRO 2 LIGHTSPEED, G303 Shroud, G309, and the G309 USB PID.
- **Receiver firmware register `0xF1`**: Solaar decodes a version; OM says it does not match G HUB's version string.
- **HID++ 2.0 error report type**: the kernel expects long; Solaar accepts any. Accept both.
- **Short-request support**: libratbag says some mice lack it; which G mice is not listed.
- **`0x00` vs `0xFF`** device index in Bluetooth replies (Solaar note). Bluetooth is out of scope for now.
- Logitech's official HID++ PDFs (Google Drive folder in CPG `README.rst` line 15) were not read. Only IRoot is public in `cpg-docs`.
