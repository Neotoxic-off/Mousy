# Other brands — survey of the next protocols to support

Ranked survey of the keyboard and mouse brands that Mousy could support after WLMOUSE, Endgame Gear KB65HE, Razer and Logitech.
It is a desk study of open source code and vendor pages, made on 2026-12-19.
Nobody tested anything here on real hardware, and no device was contacted.
The "value" column in the ranking is a judgment, not measured market data.

## 1. Sources

All repositories were read at the commit below (shallow clones, read only).

| Reference | Commit (date) | License | Port into AGPL-3.0? |
|---|---|---|---|
| OpenMouse `mouse-protocol` https://github.com/OpenMouse-Project/mouse-protocol | `69cc6b9d3476b5c5914bbe3df3c4b4162640a303` (2026-12-16) | AGPL-3.0 | Yes |
| OpenMouse app, `src/features/hardware-test/supported-devices-data.ts` https://github.com/OpenMouse-Project/openmouse | `a569d0a53ef2eeff24082001c274f6ce30917bb2` | AGPL-3.0 | Yes |
| QMK `qmk_firmware` https://github.com/qmk/qmk_firmware | `8c04f471f6ddb0aefb06230c090d297ef00cfdda` (2026-12-17) | GPL-2.0-or-later (`quantum/via.h:3-6`) | Yes (take it as GPL-3.0) |
| VIA app https://github.com/the-via/app | `3f1ddca4ebf6b37033f001529787269798a4fa9d` (2026-12-14) | GPL-3.0 (`package.json` `"license"`) | Yes |
| VIA keyboard definitions https://github.com/the-via/keyboards | `9a9b0e35ebf2987eea28e195108d9c30ca495a32` (2026-12-14) | GPL-3.0 | Yes (data) |
| Vial GUI https://github.com/vial-kb/vial-gui | `aef8222a2d0429a183b2ed692d5f9efcfd383f08` (2026-05-25) | GPL-2.0-or-later (SPDX headers in `src/main/python/protocol/*.py`) | Yes |
| Keychron QMK fork https://github.com/Keychron/qmk_firmware branch `2025q3` | `57e682caa0a821e6de1b589e6f983f266151ab02` | GPL-2.0-or-later (`keyboards/keychron/common/keychron_raw_hid.c` header) | Yes |
| rivalcfg https://github.com/flozz/rivalcfg | `189ff05f4022d58b9bac5cf388ad4a4b4892fc7f` (2026-11-16) | WTFPL-2 | Yes |
| libratbag https://github.com/libratbag/libratbag | `f77322f9c8fa3d6ef27685628a5bed8080954ac9` (2026-12-07) | MIT | Yes |
| OpenRGB https://gitlab.com/CalcProgrammer1/OpenRGB (`master`, one file checked) | — | GPL-2.0-or-later (`Controllers/CorsairPeripheralV2Controller/CorsairPeripheralV2Controller.cpp:9`) | Yes |
| ckb-next https://github.com/ckb-next/ckb-next | `e22eaf2fba7f93764b4c6d4413bb83eeca75d10a` (2026-10-21) | GPL-2.0, "version 2" only (`README.md:7`, no "or later" in sources) | **No — facts only** |
| Wooting RGB SDK https://github.com/WootingKb/wooting-rgb-sdk | `b969abe7f1da578e144fbfd9c69cbbed3f6c1cec` (2026-12-04) | MPL-2.0 (no "Incompatible With Secondary Licenses" notice) | Yes, as a Larger Work (MPL-2.0 §3.3); MPL files stay MPL |
| Wooting Analog SDK https://github.com/WootingKb/wooting-analog-sdk | `be35a629bd79967012da4dcb731fa9e5a6d3c132` (2026-07-02) | MPL-2.0 | Same as above |
| libwootility https://github.com/meeuw/libwootility ("Wooting d0da protocol") | not cloned | No license file (GitHub reports none) | **No — facts only** |

Paths below are relative to the repository root of each reference.
`OM:` means OpenMouse `mouse-protocol`.
`OM-app:` means the OpenMouse app file `src/features/hardware-test/supported-devices-data.ts`.

## 2. Key finding: OpenMouse already implements almost every mouse brand

OpenMouse `src/drivers/` has a driver folder for every mouse brand in this survey except Zowie.
Its code is AGPL-3.0, the same license as Mousy, so the codecs can be ported directly.
Mousy already ported its WLMOUSE driver (see [wlmouse.md](wlmouse.md)).

The app catalog `OM-app:` lists each model with a status.
`supported` means the driver claims the model. It does not always mean someone tested it on hardware: several codec headers say "not verified on physical hardware" (for example `OM:src/steelseries/aerox-3-wireless-gen2.ts:67-69`, `OM:src/endgame-gear/ot.ts:19-20`).
`driver` means a driver exists but the model is unconfirmed. `pr` means a pending pull request.

| Brand | OM vendor id (`OM:src/drivers/vendors.ts`) | OM driver folder | OM-app catalog lines | Catalog count |
|---|---|---|---|---|
| SteelSeries | `:293` (`0x1038`) | `src/drivers/steelseries/` (22 drivers) | 215-226 | 12 supported, 4 pending |
| Corsair | `:287` (`0x1b1c`) | `src/drivers/corsair/hid.ts`, `bragi-hid.ts` | 227-236 | 1 supported, 8 driver, 1 pr |
| Wooting | `:289` (`0x31e3`) | `src/drivers/wooting/hid.ts` (read-only) | not listed (mouse catalog) | 60HE+ only, `verified: false` (`OM:src/wooting/index.ts:52-54`) |
| Keychron (mice) | `:280` (`0x3434`) | `src/drivers/keychron/` (1K, 4K, 8K, 8K Nordic, Nape, receiver) | 326-378 | 2 supported, 51 pr |
| Glorious | `:294`, `:297`, `:300` (`0x093a`, `0x258a`, `0x3794`) | `src/drivers/glorious/` (Pixart, classic, core2, Model I, SinoWealth) | 237-243 | 5 supported, 2 pr, 7 likely |
| Pulsar | `:262` (`0x3710`) | `src/drivers/pulsar/` (CompX, Pro, XS1, Areson) | 288-292 | 5 supported, 2 pr |
| Lamzu | `:265` (`0x373e`) + Inca vid | `src/drivers/lamzu/`, `src/drivers/lamzu-atlantis/` | 306-307 | 2 supported, 1 likely |
| ATK / VXE | `:278` (`0x373b`) | `src/drivers/atk/` | 266-279 | ATK 4 supported, VXE 2 supported |
| VGN | `:277` (`0x3554`) | `src/drivers/vgn/` | 281 | 1 supported |
| Finalmouse | `:279` (`0x361d`) | `src/drivers/finalmouse/hid.ts` | 319 | 1 supported (Starlight-12 / ULX), 2 pending |
| Endgame Gear mice | `:263` (`0x3367`) | `src/drivers/endgame/` (OP1/K26 family, OT, WE) | 251-265 | 15 supported |
| HyperX | `:321-322` (Kingston and HP vids) | `src/drivers/hyperx/hid.ts`, `universal-hid.ts` | 210-214 | 4 driver, 1 likely |
| ASUS ROG | `:253` (`0x0b05`) | `src/drivers/asus/hid.ts` | 379-384 | 1 supported, 5 driver |
| Roccat / Turtle Beach | `:328` | `src/drivers/roccat/hid.ts`, `kone-xp-hid.ts` | 76-82 | 2 supported, 5 driver |
| Zowie | none | none | 761-762 | 2 pending |

Consequence for mice: for most brands the work is a port of an AGPL TypeScript codec to C#, the same task as the WLMOUSE port.
The keyboard side is different: OpenMouse is mouse-focused, so keyboards need QMK/VIA, OpenRGB or vendor-specific sources.

## 3. VIA / QMK / Vial keyboards (special weight)

One open protocol, one HID interface, hundreds of models from many vendors (Keychron, GMMK Pro/GMMK 2, many custom boards).

### 3.1 Transport

| Item | Value | Source |
|---|---|---|
| Usage page / usage | `0xFF60` / `0x61` (vendor page, matches Mousy's ≥ `0xFF00` rule) | `tmk_core/protocol/usb_descriptor_common.h:45,49`; Vial `src/main/python/util.py:71` |
| Report | Raw HID, no report ID, **32-byte output report** request, **32-byte input report** reply on the same interface | `tmk_core/protocol/usb_descriptor.h:304` `RAW_EPSIZE 32`; `usb_descriptor.c:459-475` |
| Win32 framing | `WriteFile` 33 bytes (`buf[0] = 0x00`, then 32), `ReadFile` 33 bytes | Vial `util.py:55` writes `b"\x00" + msg`, `util.py:58` reads 32 |
| Reply | The firmware echoes the command byte; unknown commands answer `id_unhandled = 0xFF` | `quantum/via.h:76` |
| Protocol version | `VIA_PROTOCOL_VERSION 0x000D` (current QMK); read with `0x01` | `quantum/via.h:42`, `quantum/via.c:301` |
| Vial detection | USB serial number contains `vial:f64c2b3c` | Vial `util.py:20` |
| Layout data | VIA: JSON definition per board, fetched by the VIA app from `/definitions/v3/<vpid>.json` (`vpid` = VID<<16 \| PID). Vial: the board sends its own LZMA-compressed JSON (`0xFE 0x02`) | VIA app `src/utils/device-store.ts:78,126`; Vial `protocol/keyboard_comm.py:114-144` |

### 3.2 Commands (`quantum/via.h:55-76`, handler `quantum/via.c:290-480`)

| Id | Name | Kind | Notes |
|---|---|---|---|
| `0x01` | get_protocol_version | read | Safe probe |
| `0x02` | get_keyboard_value | read | Sub-ids `via.h:80-85`: uptime `0x01`, layout options `0x02`, switch matrix state `0x03`, firmware version `0x04`, keycodes version `0x06` |
| `0x03` | set_keyboard_value | write | Layout options; device indication `0x05` (blinks the board) |
| `0x04` / `0x05` | dynamic_keymap get / set keycode | read / **write to EEPROM at once** | `via.c:404-405` calls `dynamic_keymap_set_keycode` → `nvm_dynamic_keymap_update_keycode` |
| `0x07` / `0x08` / `0x09` | custom set / get / save | write RAM / read / **save to EEPROM** | Channels `via.h:88-94`: backlight, rgblight, rgb_matrix, audio, led_matrix |
| `0x0C`-`0x0F` | macro count / size / get / set buffer | read / write EEPROM | |
| `0x11` / `0x12` / `0x13` | layer count / get / set keymap buffer | read / write EEPROM | Bulk keymap read in 28-byte chunks (Vial `constants.py:55`) |
| `0x14` / `0x15` | encoder get / set | read / write EEPROM | |
| `0xFE xx` | Vial prefix | mixed | `constants.py:30-43`: keyboard id, definition, unlock, QMK settings, dynamic entries (tap dance, combos, key overrides) |

Readable: protocol version, firmware version (only if the board sets it), uptime, keymap, layers, lighting values, macros.
Not available in the protocol: battery, polling rate (QMK boards are wired 1000 Hz unless a vendor extension adds it).

### 3.3 Keychron extension (on top of VIA, same `0xFF60` interface)

`keyboards/keychron/common/keychron_raw_hid.h:23-88`: `0xA0` protocol version, `0xA1` firmware version, `0xA2` feature bitmap, `0xA3` default layer, `0xA7` misc group (debounce, snap click, wireless low-power, **report rate get/set**, NKRO, DIP switch), `0xA8` Keychron RGB, `0xA9` analog matrix (HE boards).
This gives Keychron wireless and HE boards the polling rate and firmware version that plain VIA lacks.

### 3.4 Coverage

- `the-via/keyboards`: 2032 `v3/**/*.json` definitions at the commit above (102 under `v3/keychron/`, 6 under `v3/gmmk/`).
- `vial-kb/vial-qmk`: at least 633 `keymaps/vial/vial.json` files (git tree count, branch `vial`).
- QMK mainline: 1119 keyboard folders (not all have VIA enabled; VIA keymaps moved to `the-via/qmk_userspace_via`).

### 3.5 Dangers

| Command | Effect | Action |
|---|---|---|
| `0x0A` eeprom_reset | Marks VIA EEPROM invalid: keymap, macros and lighting reset at next boot (`via.c:419-420`) | Blacklist |
| `0x0B` bootloader_jump | Reboots into the bootloader. Removed from QMK mainline `via.c`, still sent by Vial (`keyboard_comm.py:442-443`), still handled by some forks | Blacklist |
| `0x06` keymap reset, `0x10` macro reset | Erase the user keymap / macros | Blacklist (or confirm dialog) |
| `0x05`, `0x0F`, `0x13`, `0x15` | Write to EEPROM on every call: flash wear on repeated writes | Write only on explicit user apply, never from a slider |
| Keychron `0xAA` wireless DFU, `0xAB` factory test, misc `0x11` factory reset | Firmware update / test mode / reset (`keychron_raw_hid.h:31-32`, `keychron_raw_hid.c:198,252-262`) | Blacklist |
| Vial `0xFE 0x06`/`0x07` unlock | Unlocks bootloader and other guarded actions | Never send |

## 4. Mouse brands

Fields per brand: protocol family and reference, transport, readable, writable, flash, dangers, port license, models.

### 4.1 SteelSeries

- **References:** rivalcfg (WTFPL, Python, 32 device profiles, 84 `product_id` entries in `rivalcfg/devices/*.py`); OpenMouse `OM:src/steelseries/` (22 per-model codecs); libratbag `driver-steelseries.c` (MIT, 10 `.device` files).
- **Transport:** output reports, report ID `0x00`, on a fixed USB interface per model (`"endpoint": 3` for the Rival 3, `rivalcfg/devices/rival3.py:11`). OpenMouse matches usage page `0xFFC0` for the Aerox 3 Wireless (`OM:src/drivers/steelseries/aerox3-wireless-hid.ts:46`). Some models use feature reports instead (`rivalcfg/mouse.py:306-308` picks by `report_type`).
- **Readable:** firmware (`0x10 0x00` on Rival 3, `0x90 0x00` on Aerox Gen 2), battery on wireless models (`0x92`) (`OM:src/steelseries/aerox-3-wireless-gen2.ts:74-81`; `rivalcfg/mouse.py:129-170`). DPI and polling are **write-only** on most models.
- **Writable:** DPI presets, polling rate, buttons, lighting, sleep.
- **Flash:** settings are live (RAM); a separate save command writes flash (`0x09 0x00` Rival 3, `rivalcfg/devices/rival3.py:144-147`; `0x11 0x00` Aerox 3 Wireless Gen 2).
- **Dangers:** `restore_factory_default` `0x91` (Aerox Gen 2, `OM:src/steelseries/aerox-3-wireless-gen2.ts:64`).
- **Keyboards (Apex):** lighting via OpenRGB (GPL-2.0-or-later); no DPI-like settings. Not studied in detail.
- **Port:** yes (WTFPL, MIT, AGPL).

### 4.2 Corsair

- **Two families:**
  - Legacy NXP (pre-2019 mice and K-series keyboards): 64-byte **feature** reports, report ID 0, usage page `0xFFC2` usage 4 (`OM:src/corsair/index.ts:1-26`). SET has no reply; confirm with GET.
  - Bragi (post-2019, all wireless/SLIPSTREAM): **output** reports without ID on usage page `0xFF42`, 64 bytes (128 on Scimitar RGB Elite), reply as input report. Request `[0x08|slot] [cmd] [property] 0 [value LE]` (`OM:src/corsair/bragi.ts:1-34`).
- **Readable (Bragi properties, ckb-next `src/daemon/bragi_proto.h:7-48`, facts only):** app/bootloader/radio firmware `0x13`-`0x16`, battery `0x0F`/`0x10`, polling `0x01`, DPI X/Y `0x21`/`0x22`, DPI index `0x1E`, VID/PID `0x11`/`0x12`.
- **Writable:** polling, DPI stages, brightness, angle snap, hardware/software mode `0x03`.
- **Flash:** NXP byte 3 = 0 is live and lost at power-off (`OM:src/corsair/index.ts:84-89`); hardware profiles are written through Bragi file handles (`0x06`/`0x07` write data).
- **Dangers:** NXP `FIELD_RESET 0x02`, `FIELD_FW_START 0x0C`, `FIELD_FW_DATA 0x0D` (ckb-next `src/daemon/nxp_proto.h:12-17`); Bragi write-data to file handles. Software mode `0x02` takes over lighting and keys: restore hardware mode on exit.
- **Keyboards:** ckb-next covers about 89 Corsair PIDs (`src/daemon/usb.h`), keyboards and mice, but it is **GPL-2.0 only: facts only**. OpenRGB (GPL-2.0-or-later) and OpenMouse (AGPL) can be ported.
- **Models:** OpenMouse catalog 10 mice; ckb-next ~89 PIDs.

### 4.3 Wooting (keyboards, analog Hall-effect)

- **Official open code:** RGB SDK and Analog SDK (MPL-2.0). They cover lighting and analog key reads only. The settings protocol of Wootility (actuation, rapid trigger, profiles) has **no official documentation**.
- **Transport:** config interface on usage page `0xFF55` usage 1 (v3, HE/ARM boards) or `0x1337` (older) (`wooting-rgb-sdk src/wooting-usb.c:60-61,436-451`). Commands are 8-byte **feature** reports `[reportIndex, 0xD0|0xD1, 0xDA, cmd, p3, p2, p1, p0]`; replies as input reports, up to 256 or 2046 bytes (`wooting-usb.c:21-24`; `OM:src/wooting/index.ts:1-17`). The analog stream is `0xFF53` (`OM:src/wooting/index.ts:39`).
- **Readable (`OM:src/wooting/index.ts:69-84`):** version `0x01`, serial `0x03`, active profile `0x0B`, device config `0x13`, keyboard profile `0x27`, actuation profile `0x31`, settings `0x33` (protobuf).
- **Writable:** not mapped in open code; OpenMouse is read-only on purpose.
- **Dangers:** `reset_to_bootloader 0x02`, `keys_off 0x15`, `do_soft_reset 0x19` (`OM:src/wooting/index.ts:63-68`).
- **Models:** 15 PIDs in the RGB SDK (`wooting-usb.c:33-56`): One, Two, Two LE/HE, 60HE (+ARM, +), 80HE, UwU.
- **Port:** SDK yes (MPL-2.0 Larger Work); OpenMouse yes; libwootility (no license) facts only.

### 4.4 Keychron

- **Keyboards:** VIA + Keychron extension, see §3. Best value per line of code in this survey.
- **Mice:** OpenMouse `OM:src/keychron/` and `OM:src/drivers/keychron/` (1K, 4K, 8K, 8K Nordic, Nape). 8K driver uses usage page `0xFFC1`, 20-byte packets (`OM:src/drivers/keychron/mouse-8k-hid.ts:50,148`). Catalog: 2 supported, 51 pr.
- **Port:** yes.

### 4.5 Glorious

- **Three generations:**
  - Model O 2 / I 2 (Pixart, VID `0x093a`): 256-byte config written as four 64-byte **feature** reports, report ID `0x03`, interface 1, usage page `0xFF00`. **Write-only**: the firmware never echoes settings (`OM:src/glorious/index.ts:1-7`). Reference: zeppybabe/gloriousctl-linux.
  - Classic Model O/D (SinoWealth, VID `0x258a`) and core2 (Model O 2 PRO 4K/8K): feature reports, report ID 0, 64 bytes, usage page `0xFFFF`; status bytes `0xA1` ok, `0xA0` busy, `0xA2` failed, `0xA4` asleep (`OM:src/glorious-core2/index.ts:46-49,111`).
  - Model O3 (VID `0x3794`, CORE v2) (`OM:src/drivers/vendors.ts:300`).
- **Readable:** core2: DPI stages (max 6, 100-26000 step 50), polling, debounce, profiles (`OM:src/glorious-core2/index.ts:214-311`). Pixart: nothing.
- **Dangers:** write-only family: a bad 256-byte block cannot be verified. Keep a known-good factory block (`OM:src/drivers/glorious/core2-hid.ts:66-72` keeps factory DPI/polling).
- **Keyboards:** GMMK Pro / GMMK 2 run QMK (`keyboards/gmmk/`) and VIA (6 definitions) → covered by §3. GMMK 3 uses Glorious CORE: not studied.
- **Port:** OpenMouse yes; libratbag `driver-sinowealth.c` (MIT) yes.

### 4.6 Pulsar, Lamzu, VGN, ATK / VXE, Endgame Gear WE (CompX / Areson ODM families)

These brands buy firmware from the same ODMs. Two wire protocols cover them:

1. **CompX page/command** (feature report 0, 64 bytes, status `0xA1`): already implemented in Mousy for WLMOUSE ([wlmouse.md](wlmouse.md)). Lamzu VID `0x373e`, CRDRAKO, Attack Shark and Lamzu Inca use it (`OM:src/lamzu/index.ts:136-143`). **Near-free**: add PIDs and per-model limits. Done read-only for Lamzu, CRDRAKO (receiver), Attack Shark R5 Ultra/R6/R8, RAWM Leviathan V4 GT and Vancer Akitsu; LunaFury and target-`00` models left out ([wlmouse.md](wlmouse.md) section 7.1).
2. **"Report 8" flash family**: report ID `0x08`, 16 bytes, checksum makes the frame sum to `0x55` (`OM:src/pulsar/index.ts:1-3,39-45`; `OM:src/endgame-gear/wireless.ts:4-6`). Commands: battery `0x04`, **write flash `0x07`**, read flash `0x08`, current config `0x0E`, version `0x12`, dongle version `0x1D`, RSSI `0x2B` (`OM:src/pulsar/index.ts:5-10`). Settings live at flash offsets (`PULSAR_FLASH`, `:12-17`). Used by Pulsar 4K (VID `0x3710`), VGN/Teevolution and Lamzu Atlantis (VID `0x3554`, `OM:src/lamzu/atlantis.ts:10-25`), ATK A9 family and VXE R1 (`OM:src/atk/index.ts:1-14`), Endgame Gear OP1we/XM2we.
- Pulsar "Pro" (ZYWOO The Chosen, Pro adapter `0x5405`): report 0, 64 bytes, direct commands `0xA0`-`0xC6` incl. `saveAllow 0xC3` (`OM:src/pulsar/index.ts:19-34`).
- **Readable:** battery, firmware, DPI, polling, LOD, debounce, motion sync (all from flash).
- **Flash:** every setting write is a raw flash write.
- **Dangers:** `0x07` takes any address: whitelist the known offsets only, never write outside `PULSAR_FLASH`/`LAMZU_ATLANTIS_FLASH` fields. ATK `restoreFactory 0x09` (`OM:src/atk/index.ts:362`). `encryptionData 0x01` handshake meaning unknown.
- **Models:** Pulsar 7 (catalog), Lamzu 3, ATK 4 + VXE 2, VGN 1, plus Attack Shark (13 "bridge"). OpenVXE (BuSd777/OpenVXE) is cited for VXE polling; license not checked.
- **Port:** yes (AGPL).

### 4.7 Endgame Gear mice (OP1 8K, XM2 8K and siblings)

- **Reference:** OpenMouse `OM:src/endgame-gear/op1.ts` (K26/W26 family), `ot.ts` (XM1r/OP1/OP1 RGB), `wireless.ts` (OP1we/XM2we, report-8 family above).
- **OP1 8K / XM2 8K transport:** feature reports, config report `0xA0`, command report `0xA1`, event input report `0x03` (`OM:src/endgame-gear/op1.ts:246-250`). Config is one block; fields at fixed offsets (polling divider 21, LOD 25, motion sync 28, CPI levels 30, buttons 77, glass mode 127; `:263-279`). PIDs `0x1964` OP1 8K, `0x1966` XM2 8K, `0x1976` OP1 8K Purple Frost; 4K dongle `0x1970`.
- **OT platform:** 64-byte feature reports, report 0, usage page `0xFFA1` usage `0xA5`; session opens with a fixed 32-char password then firmware query (`OM:src/endgame-gear/ot.ts:11-17,110-128`).
- **Readable:** firmware (`0x02`), mouse info through dongle (`0x0E`), whole config block.
- **Flash:** `store 0x11` writes onboard memory (`op1.ts:252-260`).
- **Dangers:** `factoryReset 0x13`; OT `kComResetFirmware` (`0x0BADF00D` magic, `ot.ts:284-285,681-684`) and the OT firmware-update flow (`otEncodeFirmwareSetup`, `ot.ts:639`).
- **Models:** 15 in catalog. Same vendor as the KB65HE already supported: users who own one often own the other.
- **Port:** yes.

### 4.8 Finalmouse

- **Transport:** output reports on usage page `0xFF00`, 63 bytes; ULX dongle report `0x02`, mouse `0x04`, replies `0x03`/`0x05`; Starlight X `0x01`/`0x02` (inferred, unverified) (`OM:src/finalmouse/index.ts:1-14,65`; `OM:src/drivers/finalmouse/hid.ts:60-80`).
- **Readable / writable:** DPI 16, polling 17, motion sync 18, LOD 21, click mode 31, uptime 32, TMR actuation 53 (`OM:src/finalmouse/index.ts:16-40`).
- **Dangers:** `nrfReset 1`, `lpcReboot 8`, `pairingClear 42`, TMR calibration capture 27/28.
- **Models:** ULX / Starlight-12 (supported), Starlight X (pending). Small range.
- **Port:** yes.

### 4.9 HyperX (HP)

- **Gen 1 (Pulsefire Haste, NGenuity2):** 64-byte output reports, input replies, usage page `0xFF00` usage 1, no feature report. `SAVE 0xDE` (`0xDE 0xFF` all, `0xDE 0x03` DPI only) writes flash (`OM:src/hyperx/index.ts:1-16,83,379-385`). Reference: evan-razzaque/open-pulsefire-haste, santeri3700/hyperx_pulsefire_dart_reverse_engineering (licenses not checked).
- **Gen 2 (NGENUITY 3.x, Haste 2 S `03F0:0BB8`):** numbered reports, report ID = command, 63 bytes, usage page `0xFF90` usage `0xFF00`; replies on ID+1, ACK on `0xFF` (`OM:src/hyperx/universal.ts:1-16`). Reference: PMarinov1994/ngenuity-linux-cli.
- **Dangers:** `KEY_RESET 0x20/0x05` (`universal.ts:178`); any save in a loop.
- **Keyboards (Alloy):** lighting via OpenRGB. Not studied.
- **Models:** 5 in catalog, none confirmed.

### 4.10 ASUS ROG

- **References:** libratbag `driver-asus.c` (MIT, 23 `.device` files) and OpenMouse `OM:src/asus/` (MIT notice for the libratbag parts, `index.ts:1-25`).
- **Transport:** usage page `0xFF01` usage 1, report 0, 64 bytes (`OM:src/asus/index.ts:33-39`). ROG Omni receiver: usage page `0xFF02`, report 1, 63 bytes (`OM:src/asus/omni.ts:22-28`).
- **Readable:** settings block (DPI stages, polling 125-8000, debounce, sleep, low-battery warning), battery, firmware.
- **Dangers:** factory reset per model (`OM:src/drivers/asus/hid.ts:972`); Omni `0xB0 0x00 "reset"` (`omni.ts:82`).
- **Keyboards:** Aura lighting via OpenRGB. Not studied.

### 4.11 Roccat / Turtle Beach

- **Protocols differ per model.** Kone Pro Air: unnumbered 64-byte output reports on `0xFF00` (dongle) or `0xFF13` (cable), read op `0x90`, write op `0x10`, status `0xAC` accepted / `0xFA` refused (`OM:src/roccat/index.ts:1-15`). Kone XP: numbered feature reports on `0xFF01` (`OM:src/roccat/kone-xp.ts:1-12`).
- **Dangers:** Kone XP factory reset on SET; OpenMouse never builds `0x09`, `0x0A`, `0x10`, `0x12`, `0x13` (`kone-xp.ts:35`).
- **Other references:** libratbag `driver-roccat*.c` (MIT, 3 devices).
- **Value:** low; Turtle Beach is folding the brand. Per-model work for few users.

### 4.12 Zowie (BenQ)

No host configuration protocol: Zowie mice are driverless and change DPI, polling and LOD with buttons on the mouse ([ZA13-DW page](https://zowie.benq.com/en-us/mouse/za13-dw.html), [RTINGS review](https://www.rtings.com/mouse/reviews/benq/zowie-za13-dw)). The only software is a firmware/receiver pairing tool ([EC1-CW support](https://zowie.benq.com/en-us/support/products/mouse/ec1-cw.html)). Nothing to implement; a read-only "detected" entry at most.

## 5. Commands to blacklist across brands

| Brand | Command | Why |
|---|---|---|
| VIA/QMK | `0x0A` eeprom_reset, `0x0B` bootloader_jump, `0x06` keymap reset, `0x10` macro reset | Data loss / bootloader |
| Keychron | `0xAA` wireless DFU, `0xAB` factory test, `0xA7 0x11` factory reset | Firmware / reset |
| Vial | `0xFE 0x06`, `0xFE 0x07` unlock | Unlocks guarded actions |
| SteelSeries | `0x91` restore factory default | Reset |
| Corsair | NXP field `0x02` reset, `0x0C`/`0x0D` firmware; Bragi `0x06`/`0x07` write data | Reset / firmware / flash files |
| Wooting | `0x02` reset_to_bootloader, `0x15` keys_off, `0x19` soft reset | Bootloader / disables keys |
| Report-8 family | `0x07` write flash outside whitelisted offsets; ATK `0x09` restore factory | Raw flash |
| Endgame Gear | `0x13` factory reset; OT `kComResetFirmware`, firmware setup | Reset / firmware |
| Finalmouse | `1` nrfReset, `8` lpcReboot, `42` pairingClear, `27`/`28` TMR calibration | Reboot / unpair / calibration |
| HyperX | `0x20/0x05` key reset; `0xDE` save only on apply | Reset / flash wear |
| ASUS | factory reset; Omni `"reset"` | Reset |
| Roccat | Kone XP `0x09`, `0x0A`, `0x10`, `0x12`, `0x13` | Reset |

General rule from all sources: commands that write flash must run once per user "Apply", never on each slider tick.

## 6. Ranking

Effort: S = port of an existing codec close to code Mousy already has; M = new transport or several model generations; L = several protocols or no portable code.
Value: judged share among enthusiast users (not measured).

| Order | Brand | Effort | Value | Risk | Why |
|---|---|---|---|---|---|
| 1 | VIA / QMK (+ Vial, + Keychron ext.) keyboards | M | Very high | Low | One stable, open, GPL-2.0+ protocol on `0xFF60` covers 2000+ VIA definitions and 600+ Vial boards, Keychron and GMMK included. |
| 2 | Lamzu / CRDRAKO / Attack Shark (CompX page/command) | S | Medium | Low | Same wire protocol as the WLMOUSE code already in Mousy; mostly a PID and limits table. |
| 3 | SteelSeries mice | S | High | Low | Simple output reports, WTFPL + MIT + AGPL references, 84 PIDs, explicit save command. |
| 4 | Endgame Gear mice (OP1 8K, XM2 8K) | S | Medium | Medium | AGPL codec with 15 catalog models; same vendor as the KB65HE; block config with `store`/`factoryReset` to guard. |
| 5 | Pulsar / VGN / Lamzu Atlantis / ATK / VXE (report-8 flash family) | M | High | Medium | One codec covers many popular 4K/8K mice, but every write is a raw flash write: whitelist offsets. |
| 6 | Keychron mice | M | Medium | Low | AGPL drivers exist for 1K/4K/8K; pairs well with Keychron keyboards from step 1. |
| 7 | Glorious | M | Medium | Medium | Three generations; the Pixart one is write-only, so no read-back check. Keyboards largely covered by step 1. |
| 8 | Wooting | M | High (HE keyboards) | Medium | Official SDK is MPL-2.0 but covers only RGB/analog; settings are read-only in open code (protobuf, undocumented writes). |
| 9 | Corsair | L | High | Medium | Two protocols (NXP, Bragi) and software-mode takeover; best reference ckb-next is GPL-2.0-only (facts only); port from OpenRGB/OpenMouse. |
| 10 | HyperX | M | Medium | Medium | Two generations, no model confirmed on hardware in OpenMouse. |
| 11 | ASUS ROG | M | Medium | Low | MIT libratbag + AGPL OpenMouse, 23+ mice; keyboards are lighting-only via OpenRGB. |
| 12 | Finalmouse | S | Low | Medium | Small range, limited stock; reboot/unpair commands next to the settings ones. |
| 13 | Roccat / Turtle Beach | L | Low | Medium | Different protocol per model and a fading brand. |
| 14 | Zowie | — | — | — | No configuration protocol exists; nothing to build. |

## Unknowns

- No catalog status in OpenMouse proves a hardware test; treat every codec as unverified until tested on a real device.
- The `the-via/keyboards` count includes several definitions per board (revisions, layouts). The number of distinct physical models is lower.
- The Vial count may be partial: the git tree API was not checked for truncation.
- Licenses of the smaller reverse-engineering repos cited by OpenMouse (open-pulsefire-haste, ngenuity-linux-cli, gloriousctl-linux, OpenVXE) were not checked. Port from OpenMouse (AGPL), not from them, until checked.
- SteelSeries Apex, HyperX Alloy, ASUS Aura and Roccat Vulcan keyboard protocols were not studied beyond "OpenRGB has lighting support".
- Glorious GMMK 3 / CORE keyboard protocol not studied.
- Whether QMK forks shipped on retail boards still honour VIA `0x0B` bootloader_jump is board-specific.
