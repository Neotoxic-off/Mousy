# SteelSeries mice — HID configuration protocol (read-only in Mousy)

Desk study, 2026-12-20. No SteelSeries device was contacted. Mousy reads only; every write is refused (`SteelSeriesCommandPolicy`, `SteelSeriesDriver`).

## 1. Sources

| Short name | Reference | Version | License |
|---|---|---|---|
| RC | rivalcfg, `rivalcfg/mouse.py`, `rivalcfg/devices/*.py` | commit `189ff05` | WTFPL (ported) |
| OM | OpenMouse `mouse-protocol`, `src/steelseries/*.ts`, `src/drivers/steelseries/*-hid.ts` | commit `69cc6b9` | AGPL-3.0 (ported with attribution) |
| LR | libratbag `src/driver-steelseries.c`, `data/devices/steelseries-*.device` | clone of 2026-12-19 | MIT (facts only) |

OM transcribes RC for every model Mousy lists (OM `src/steelseries/aerox3-wireless.ts` lines 3-9). OM verified only the Aerox 3 Wireless (`183A`, `1838`) on hardware (OM `src/steelseries/devices.ts` lines 389-415); Mousy verified none.

## 2. Transport

- Vendor id `0x1038`. Every request is an HID **output report**, report id `0x00`, zero padded (RC `mouse.py` lines 264-300 `_hid_write`, `report_id=0x00`). The reply is the next **input report** on the same collection; RC reads `response_length` bytes with a 200 ms timeout (RC `mouse.py` lines 141 and 182). Windows keeps the report id `00` at byte 0, so Mousy reads the reply from byte 1.
- Configuration interface: USB interface 3 (RC `"endpoint": 3` in every file Mousy uses, e.g. `devices/rival3.py` line 11). Its collection is usage page `0xFFC0`, the only one with a 64-byte output report, on the Aerox 3 Wireless (OM `src/drivers/steelseries/aerox3-wireless-hid.ts` lines 46-53 and 147-148). For the other models OM says the collection shape was never captured (e.g. OM `src/drivers/steelseries/rival3-wireless-hid.ts` line 47).
- Mousy opens only a vendor-defined collection (`>= 0xFF00`) on interface 3 with input and output reports, and sizes each request to that collection's output report length. A model whose configuration collection turns out not to be vendor-defined gets no driver.
- 2.4 GHz receivers of the Aerox and Prime Wireless lines relay a command with `0x40` OR-ed into its first byte (RC `devices/aerox3_wireless_wireless.py` lines 3-17 `_patch_command`; OM `aerox3-wireless.ts` lines 7-9). The Rival 3 Wireless receivers use one profile with no such flag (RC `devices/rival3_wireless.py`).

## 3. Commands Mousy reads

| Request (after report id) | Reply (data bytes) | Decode | Models | Source |
|---|---|---|---|---|
| `92` (cable), `D2` (receiver) | 2 bytes | byte 1: bit 7 = charging, bits 0-6 = level, percent = (level − 1) × 5, capped at 100; level 0 = unknown | Aerox 3/5/9 Wireless, Prime Wireless, Prime Mini Wireless | RC `devices/aerox3_wireless_wired.py` lines 165-171 (same in `aerox5_wireless_wired.py` 174, `aerox9_wireless_wired.py` 137, `prime_wireless_wired.py` 128); cap from OM `src/steelseries/aerox5-wireless.ts` lines 375-378 (a full mouse sends `0x7F`) |
| `AA 01` | 3 bytes | byte 0 = percent (above 100 = unknown), byte 2 non-zero = charging | Rival 3 Wireless, Rival 3 Wireless Gen 2 | RC `devices/rival3_wireless.py` lines 71-77, `devices/rival3_wireless_gen2.py` lines 72-78 |
| `10 00` | 2 bytes | bytes in decimal joined by dots (`01 21` = "1.33") | Rival 3 | RC `devices/rival3.py` lines 148-152, `mouse.py` `firmware_version` |
| `90 00` | 2 bytes | same | Rival 3 Wireless | RC `devices/rival3_wireless.py` lines 82-86 |

The first read of a model is the probe: no reply within 200 ms means asleep or out of range (null status). The battery read comes first on models that have one.

**DPI and polling are write-only** on every SteelSeries model (OM `src/steelseries/devices.ts` lines 120-124: `settingsReadable: false` for all of them; RC defines no getter). Mousy's status has no DPI stage and 0 Hz; the app shows them as not readable. The catalog lists DPI stages and polling as "not validated".

## 4. Never sent

The policy builds the model's own read requests (section 3) at the collection's report length and passes them byte for byte; every other report is Forbidden. Never sent, from RC and OM:

- Setters: `2D` DPI presets, `2B` polling, `21`/`22`/`26`/`27` lighting, `29` sleep, `23` dim timer, `2A` buttons (with their receiver forms `6x`), and every older-model setter (`03`, `04`, `05`, `0B`, `31`, `34`, ...).
- Save to flash: `09` (Rival 3, Rival 3 Wireless), `11 00` (Aerox / Prime Wireless), `51 00` through a receiver (RC `save_command` entries).
- `91` restore factory default (OM `src/steelseries/aerox-3-wireless-gen2.ts` line 64). No firmware update, DFU or bootloader command appears in RC or OM; any such command is denied by default.

## 5. Ids

In the catalog (RC `rivalcfg/devices/*.py`), only with a hardware proof that the model exposes the interface 3 vendor page (user decision, 2026-12-20):

| Model | Cable | Receiver | Reads | Proof |
|---|---|---|---|---|
| Aerox 3 Wireless | `183A` | `1838` | battery `92` | OM `src/steelseries/devices.ts` lines 389-415 (`verified: true`, "every setting exercised on hardware"), OM `docs/steelseries-testing.md` lines 69-70 |

### 5.1 Waiting for proof

These ids and reads come from RC device profiles, which carry no hardware test record (RC's `test/devices` specs check the bytes sent, not a mouse). OM lists each with `verified: false` (OM `src/steelseries/devices.ts`; OM `docs/steelseries-testing.md` line 7: "none hardware-verified yet" for the Rival 3). OpenMouse's app marks several "supported", a status its code never defines as a hardware test (`supported-devices-crosscheck.ts` lines 15-24), so it is not proof. Each enters the catalog once a capture or a hardware report shows its interface 3 vendor page.

| Model | Cable | Receiver | Reads | Id source |
|---|---|---|---|---|
| Aerox 3 Wireless CS2 Dragon Lore Edition | `187A` | `1878` | battery `92` | RC `aerox3_wireless_wired.py`, `aerox3_wireless_wireless.py`; OM `docs/steelseries-testing.md` lines 71-72 ("unverified") |
| Aerox 5 Wireless | `1854` | `1852` | battery `92` | RC `aerox5_wireless_wired.py`, `aerox5_wireless_wireless.py` |
| Aerox 5 Wireless Destiny 2 Edition | `185E` | `185C` | battery `92` | same |
| Aerox 5 Wireless Diablo IV Edition | `1862` | `1860` | battery `92` | same |
| Aerox 9 Wireless | `185A` | `1858` | battery `92` | RC `aerox9_wireless_wired.py`, `aerox9_wireless_wireless.py` |
| Aerox 9 Wireless WOW Edition | `1876` | `1874` | battery `92` | same |
| Prime Wireless | `1842` | `1840` | battery `92` | RC `prime_wireless_wired.py`, `prime_wireless_wireless.py` |
| Prime Mini Wireless | `184A` | `1848` | battery `92` | RC `prime_wireless_wired.py` line 19, `prime_wireless_wireless.py` line 31 |
| Rival 3 | `1824`, `184C` (firmware 0.37) | — | firmware `10 00` | RC `rival3.py` |
| Rival 3 Wireless | — | `1830` | battery `AA 01`, firmware `90 00` | RC `rival3_wireless.py` |
| Rival 3 Wireless Gen 2 | — | `1872` | battery `AA 01` | RC `rival3_wireless_gen2.py` |

The reads of section 3 stay in Mousy's code and tests for these models; only their ids are out of the catalog.

Not done:

| Model | Ids | Reason |
|---|---|---|
| Aerox 3 (wired), Aerox 5 (wired), Prime, Prime+, Prime Mini, Rival 3 Gen 2, Rival 5 | `1836`, `1850`, `182E`/`182A`/`1856`, `182C`, `184D`, `1870`, `183C`/`183E` | RC defines no read at all. OM adds a `90` / `90 00` firmware string read for Prime Mini, Rival 3 Gen 2 and Rival 5 (OM `src/steelseries/prime-mini.ts` lines 42 and 63, `rival-3-v2.ts` line 86) with a 15-byte reply RC does not confirm; next step if wanted. Prime, Prime+, Rival 5 are also on interface 0. |
| Aerox 3 Wireless Gen 2 | `1892` (cable), `1890` (receiver) | Ids and commands only from OM's transcription of SteelSeries GG files (OM `src/steelseries/aerox-3-wireless-gen2.ts` lines 1-30); RC has no profile. Battery is a raw percent with an undocumented status byte (lines 267-280), firmware a 12-byte string (`90 00`). Next generation to add once a second source or a capture confirms it. |
| Rival 100, 110, 300, 300S, 310, 500, 600, 650, 700, 95, Sensei 310, Sensei RAW, Sensei TEN, Kana v2, Kinzu v2 | RC `rival100.py` ... `kinzuv2.py` | Configuration on USB interface 0 (RC `"endpoint": 0`), several with feature reports (RC `mouse.py` lines 306-308); the collection's usage page is unknown (OM `rival-100-hid.ts` line 50 and siblings: "shape has not been captured"). Older, outside the top 100 (no SteelSeries mouse is in `top-100-mice.md`). |
| Apex keyboards | — | Out of scope here (lighting only, OpenRGB GPL). |

## 6. Unknowns

- The usage page of interface 3 on every model except the Aerox 3 Wireless (`0xFFC0`). If it is not vendor-defined, Mousy does not attach.
- Byte 0 of the `92` reply (RC and OM ignore it; probably the echoed command). Mousy ignores it too, so any input report on the collection within 200 ms is taken as the reply.
- What a receiver answers while its mouse sleeps: RC treats no reply as "off". A level of 0 is shown as unknown, not 0 %.
- Whether 200 ms is enough through a receiver (RC uses it for both links).
