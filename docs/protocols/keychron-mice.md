# Keychron mice — HID configuration protocol (read-only in Mousy)

Desk study, 2026-12-20. No Keychron device was contacted. Mousy reads only; every write is refused (`KeychronCommandPolicy`, `KeychronDriver`). Keychron keyboards (VIA + Keychron extension on `0xFF60`, see `other-brands.md` §3) are out of scope.

## 1. Sources

| Short name | Reference | Version | License |
|---|---|---|---|
| OM | OpenMouse `mouse-protocol`: `src/keychron/index.ts`, `src/drivers/keychron/launcher-mouse.ts`, `src/drivers/keychron/mouse-8k-hid.ts` (+ `.test.ts`), `src/drivers/vendors.ts` | commit `69cc6b9` | AGPL-3.0 (ported with attribution) |
| OMA | OpenMouse app: `src/device/keychron-keyboard.test.ts` | commit `a569d0a` | AGPL-3.0 |

OM decoded the protocols from Keychron Launcher (`main.be11320b2a72b61b.js`, webpack module 20706). Only the M6 (`0xD060`, firmware 1.0.3, cable and Link-KM) was checked on hardware by OM (`index.ts:7-10`, `mouse-8k-hid.ts:151-153`). Mousy's test vectors are OM's M6 fake (`mouse-8k-hid.test.ts:40-68, 211, 253-281`).

## 2. Generations

Launcher picks the protocol from the collection a device exposes, not from its id: `0xFFC1`, then `0x8C`, then `0xFF0A` (`index.ts:19-25`).

| Generation | Collection | Framing | Models | Mousy |
|---|---|---|---|---|
| "8k" | usage page `0xFFC1`, usage 1 | output `0xB3` / input `0xB4` (63 bytes), output `0xB5` / input `0xB6` (20 bytes) (`index.ts:11-18`, `mouse-8k-hid.ts:59-80`) | most M-, G-, LM-series; M6 `0xD060` confirmed | **Read-only, cabled mice** |
| "1k" | usage page `0x8C` | feature reports `0x51` (20 bytes) and `0x52` (64) (`index.ts:26-29`) | the same model table; which models use it is not recorded | Not supported: `0x8C` is not vendor-defined |
| "4k" | usage page `0xFF0A` | Nordic DMS v1, 64-byte report 0, `0xA1` checksum (`index.ts:133-153`) | M4 4K `D040`, M6 4K `D046`, M3 4K `D03C`, M3 Mini 4K `D037`/`D041`, M2 4K `D045` | Not yet: another protocol, unconfirmed on hardware |
| "8k_nordic" | usage page `0xFF0A` | DMS v2 (`index.ts:154-173`) | G3 Air `D077`, LM7 Air `2801`; receivers `D05B`, `D078` | Not yet: another protocol |
| Nape Pro | usage page `0xFF60`, usage `0x61` | VIA raw HID, 32 bytes (`index.ts:1-6`, `vendors.ts:629-634`) | Nape Pro `0440` | Not supported: `0xFF60` is the keyboards' VIA page |

## 3. Ids

- Vendor `0x3434` (`vendors.ts:280`).
- Mice: the 56 Keychron rows of `KEYCHRON_LAUNCHER_MICE` (`index.ts:63-119`), from Launcher's per-model configs (`launcher.keychron.com/static/device/<vid << 16 | pid>/json/v3.json`). Mousy's catalog takes them all, with the DPI range of each row; the family attaches only when the `0xFFC1` collection is present, so a model that turns out to speak "1k" is listed but not opened.
- Left out:
  - `0xD085` "JamesDonkey RSR7 Ultra+" (`index.ts:120`): another brand on Keychron's vendor id.
  - Receivers (`index.ts:122-132`): `D024` CANDYSIGN Link, `D026` Link-KM, `D027` Receiver, `D028` Ultra-Link 8K, `D029` Link-KM Type C, `D030`/`D031` Link, `D05A` TurboLink 8K. Link-KM is shared with keyboards, and through a receiver the active link byte and the paired model need the `0xB5 0x02` and `0x03` reads (`mouse-8k-hid.ts:826-858`).
- A Keychron keyboard (e.g. `040C`, OMA `keychron-keyboard.test.ts:10`) is never claimed: the family needs a mouse whose id is in the model table (`KeychronFamily`, tests in `KeychronTests`).

## 4. Commands Mousy reads

Windows keeps the report id at byte 0, so every OM offset below is +1 in the Windows report.

| Report | Cmd | Request | Reply (`0xB4`, OM offsets) | Mousy | Source |
|---|---|---|---|---|---|
| `0xB3` | `0x06` | `B3 06`, zero padded to 64 | status, see below | DPI stages, active stage, polling, battery, polling choices | `mouse-8k-hid.ts:155-174, 1006-1008` |
| `0xB3` | `0x04` | `B3 04 <workMode = 0>`, zero padded | `[1]` length, ASCII from `[2]` | Firmware (printable characters, trimmed) | `mouse-8k-hid.ts:832`, `launcher-mouse.ts:154-164` |

Status report (`0x06`), OM offsets (`mouse-8k-hid.ts:155-169`, `launcher-mouse.ts:61-86`):

| Byte | Meaning | Mousy |
|---|---|---|
| 1 | active onboard profile, zero-based | not read |
| 2, 3, 4 | USB, 2.4 GHz, Bluetooth: DPI stage (low nibble), polling gear (high nibble) | USB byte: stage clamped to the stage count, gear |
| 5-14 | five DPI slots, little-endian 16-bit | the first *stage count* slots, X = Y |
| 15 | lift-off code (bits 0-1), ripple (2), angle snapping (3), motion sync (4), reversed scroll (6) | not read |
| 16 | DPI stages in use (1-5; 0 or more means 5) | stage count |
| 17, 18 | debounce ms, sleep minutes | not read |
| 19 | battery percent (bits 0-6, above 100 = unknown), charging (bit 7) | battery |
| 40-42 | DPI ceiling and step, only when flagged | not read: the model table's range, step 50 (`launcher-mouse.ts:21`) |
| 43-48 | polling gears, indexes into `[125, 500, 1000, 2000, 4000, 8000]` (`launcher-mouse.ts:17`) | polling rate of the active gear; choices = the gears in use |
| 49 | gears in use (0 means 6) | gear count |
| 50 | profile count | not read |

A gear that points outside the rate table raises `InvalidDataException` (OM falls back to 1000 Hz, `mouse-8k-hid.ts:290`).

## 5. Never sent

`KeychronCommandPolicy` lets through only `B3 06` and `B3 04` with a zero payload, 64 bytes long. Everything else is refused before it reaches the device, including:

| Command | What it does | Source |
|---|---|---|
| `0xB5` `0x40`-`0x43`, `0x0A`, `0x0E`, `0x24`, `0x4A` | DPI, polling, sensor, debounce, sleep, profile, lighting, polling-set writes | `mouse-8k-hid.ts:59-80`, `launcher-mouse.ts:26-35` |
| `0xB3` `0x48`, `0x52` | X/Y DPI and button writes | `mouse-8k-hid.ts:59-67` |
| `0xAA`, `0xAB`, `0xA7 0x11` | wireless DFU, factory test, factory reset (Keychron firmware) | `other-brands.md` §3.5 and §5 (Keychron QMK `keychron_raw_hid.h:31-32`, `keychron_raw_hid.c:198,252-262`) |

No such command exists as a constant in Mousy's code.

## 6. Unknowns

- Nothing is checked on a real Keychron mouse by Mousy; OM checked only the M6 `0xD060`.
- Firmware that flags separate X/Y DPI (`0x49`) or per-link polling sets (`0x4B`) (feature bytes in the status before protocol 6, in the `0xB5 0x02` answer from 6, `mouse-8k-hid.ts:56-57, 864-866, 886-959`): Mousy shows the status DPI slots and gear table, which may not be the live values there.
- Bluetooth: Mousy reads the USB slot of bytes 2-4; a Bluetooth link would need the `0x02` work mode.
- Windows output report length of the `0xFFC1` collection: assumed 64 (`0xB3` is the longest output report). If it differs, the family does not attach.
- Which catalog models expose `0x8C` only ("1k"); OM's "1k" fixtures use `D033`, `D058`, `D063` (`mouse-1k-hid.test.ts:13, 260, 277`), not a hardware report.
