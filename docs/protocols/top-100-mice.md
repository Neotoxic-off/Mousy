# Top 100 gaming mice — ids and protocol families

Desk study made on 2026-12-19 to plan which mice Mousy adds next.
Nobody tested anything here on real hardware, and no device was contacted.
An id is listed only when a source below gives it. "unknown" means no source was found.

## 1. Sources

### Popularity sources (read 2026-12-19)

| Source | URL | What it gives |
|---|---|---|
| ProSettings.net mouse list | https://prosettings.net/gear/lists/mice/ | Mouse used by each of 2462 tracked pro players |
| Amazon US best sellers, PC Gaming Mice, pages 1-2 | https://www.amazon.com/gp/bestsellers/videogames/402052011 | Sales rank 1-60 (mouse pads and mouse feet left out) |
| RTINGS best gaming mouse, "Popular" list | https://www.rtings.com/mouse/reviews/best/by-usage/gaming | 20 most viewed mouse reviews (2 office mice left out) |
| PC Gamer best gaming mouse (modified 2026-10-29) | https://www.pcgamer.com/the-best-gaming-mouse/ | 9 picks |
| Tom's Guide best gaming mouse (modified 2026-10-05) | https://www.tomsguide.com/best-picks/best-gaming-mouse | 8 picks |

Not used: eloshapes and r/MouseReview. Neither has a ranked list that can be read without a browser.
Newegg and Best Buy best-seller pages refused the automated fetch.

### Id and protocol sources

All repositories are shallow clones, read only, nothing was run.

| Short name | Reference | Commit (date) | License |
|---|---|---|---|
| OM | OpenMouse `mouse-protocol` https://github.com/OpenMouse-Project/mouse-protocol (paths under `src/`) | `69cc6b9d` (2026-12-16) | AGPL-3.0 |
| OMA | OpenMouse app `src/features/hardware-test/supported-devices-data.ts` https://github.com/OpenMouse-Project/openmouse | `a569d0a5` (2026-12-18) | AGPL-3.0 |
| OR | openrazer `driver/razermouse_driver.h` https://github.com/openrazer/openrazer | `d2ef6275` (2026-12-08) | GPL-2.0-or-later (SPDX header) |
| LRB | libratbag `data/devices/*.device` https://github.com/libratbag/libratbag | `f77322f9` (2026-12-07) | MIT |
| SOL | Solaar `docs/devices.md`, `docs/devices/*`, `lib/logitech_receiver/base_usb.py` https://github.com/pwr-Solaar/Solaar | `e7304c4c` (2026-08-18) | GPL-2.0-or-later |
| LH | linux-hardware.org search, read 2026-12-19 | — | data |
| UID | usb.ids, version 2026.11.25, http://www.linux-usb.org/usb.ids | — | data |
| CAT | Mousy `src/Mousy.Core/DeviceCatalog.cs` (WLMOUSE env-models.json) | — | AGPL-3.0 |
| KP | Linux patch "HID: logitech-dj: Add support for G Pro X Superlight 2 receiver" https://patchew.org/linux/20251108141300.3402380-1-nathan@nathanrossi.com | 2025-11-08 | GPL-2.0 (facts only) |

rivalcfg (WTFPL-2, `189ff05f`) was also cloned. No top-100 SteelSeries mouse needed it.

## 2. Method

1. Collapse names into one row per model. Colorways, signature editions of the same shell and wired/wireless versions that share a name merge. Distinct generations stay apart (EC2-CW, EC2-DW and EC2-EW are three rows). ZOWIE wired revisions (EC2-A/B/C) merge into one "wired" row.
2. Score each row with rank points per source: `weight × (N − rank + 1) / N`. Weights: ProSettings 100 (top 120 rows), Amazon 100 (60 rows), RTINGS, PC Gamer and Tom's Guide 50 each. Add the points.
3. Sort by score, ties by pro usage. Keep the first 100. One Amazon item with no model name was dropped.
4. For each row, look up ids in OM, OMA, OR, LRB, SOL, CAT, then LH and UID. Three web searches covered the highest unknowns (Harpe II Ace, Sabre V2 Pro, Superlight 2c/DEX).

Consequence: pro usage favors light esports mice (ZOWIE, VAXEE, Pulsar). Amazon adds budget mice (Redragon, unbranded). Few SteelSeries and Corsair mice make the cut.

Column notes:
- VID and PID are hex. "w" = mouse on its cable, "rx" = the receiver, "wl" = the mouse PID seen through its receiver (Razer and others enumerate the dongle with its own PID).
- Logitech: "wpid" is the HID++ wireless device id behind a Lightspeed receiver, not a USB PID.
- Pulsar: "CID/MID" is the model id the firmware returns, not a USB PID. OM's Pulsar driver claims every PID under VID 3710 and names the model by CID/MID (`OM drivers/pulsar/pulsar-hid.ts:108`, `drivers/pulsar/model-names.ts:1-5`).

## 3. The 100 rows

| # | Brand | Model | Conn. | VID | PIDs | Family | Id source |
|---|---|---|---|---|---|---|---|
| 1 | Razer | Viper V4 Pro | Wireless | 1532 | w 00E5, wl 00E6 | Razer | OR:128-129; OMA:138 |
| 2 | Logitech | G Pro X2 Superstrike | Wireless | 046D | w C0A8; wpid 40BD; rx unknown | Logitech HID++ 2.0 | OM drivers/vendors.ts:822-829; SOL docs/devices.md:214; LH 046d:c0a8 |
| 3 | Logitech | G Pro X3 Superstrike | Wireless | 046D | rx C54F; w C0A9; wpid unknown | Logitech HID++ 2.0 | OM drivers/vendors.ts:826-829; OM drivers/logitech/onboard-profiles.ts:1056 |
| 4 | Logitech | G Pro X Superlight 2 (incl. SE) | Wireless | 046D | w C09B; rx C54D; wpid 40A9 | Logitech HID++ 2.0 | OM logitech/index.ts:95; SOL docs/devices/PRO X 2 40A9.text; KP |
| 5 | Logitech | G305 | Wireless | 046D | wpid 4074; rx unknown (OM calls C539 "HERO-era") | Logitech HID++ 2.0 | LRB logitech-g305.device; SOL docs/devices/G305 …4074.text |
| 6 | Razer | Viper V3 Pro | Wireless | 1532 | w 00C0, wl 00C1 | Razer | OR:106-107 |
| 7 | Logitech | G703 (and G703 Hero) | Wireless | 046D | w C087, wpid 4070; Hero w C090, wpid 4086 | Logitech HID++ 2.0 (C087 in the catalog; C090 not in the catalog: no hardware proof) | LRB logitech-g703.device, logitech-g703-hero.device |
| 8 | Logitech | G203 | Wired | 046D | C084 (Prodigy), C092 (Lightsync), C09D | Logitech HID++ 2.0 (not in the catalog: no hardware proof) | LRB logitech-g102-g203.device; OM logitech/index.ts:61-63 |
| 9 | Logitech | G502 Hero | Wired | 046D | C08B | Logitech HID++ 2.0 | LRB logitech-g502-hero.device; UID |
| 10 | Logitech | G502 X Lightspeed | Wireless | 046D | w C098; wpid 409F | Logitech HID++ 2.0 (not in the catalog: no hardware proof) | LRB logitech-g502-x-wireless.device; OM logitech/index.ts:90 |
| 11 | Razer | Basilisk V3 | Wired | 1532 | 0099 | Razer (not in the catalog: no hardware proof) | OR:82 |
| 12 | Razer | DeathAdder V3 HyperSpeed | Wireless | 1532 | w 00C4, wl 00C5 | Razer (not in the catalog: no hardware proof) | OR:110-111 |
| 13 | Razer | Basilisk V3 Pro (and 35K) | Wireless | 1532 | w 00AA, wl 00AB; 35K w 00CC, wl 00CD | Razer (not in the catalog: no hardware proof) | OR:93-94, 115-116 |
| 14 | Glorious | Model O Eternal | Wired | 3794 | A000 | Glorious SinoWealth (not in the catalog: no hardware proof; `glorious-sinowealth.md`) | LRB glorious-model-o-eternal.device; OM glorious-sinowealth/index.ts:64 |
| 15 | Logitech | G Pro X Superlight | Wireless | 046D | w C094; wpid 4093; rx C547 | Logitech HID++ 2.0 | LRB logitech-g-pro-x-wireless-superlight.device; OM drivers/vendors.ts:823 |
| 16 | Redragon | M612 Predator | Wired | 04D9 | FC61 | Redragon (Holtek) | OM redragon/m612.ts:26; OM redragon/holtek.ts:19 |
| 17 | Razer | DeathAdder V4 Pro | Wireless | 1532 | w 00BE, wl 00BF | Razer (not in the catalog: no hardware proof) | OR:104-105 |
| 18 | Razer | DeathAdder V3 Pro | Wireless | 1532 | w 00B6, wl 00B7; alt w 00C2, wl 00C3 | Razer (00B6, 00B7 in the catalog; alt 00C2, 00C3 not in the catalog: no hardware proof) | OR:100-101, 108-109 |
| 19 | Corsair | Sabre V2 Pro | Wireless | 1B1C | rx 2B2A; w unknown | Corsair (protocol not confirmed; not in the catalog) | LH 1b1c:2b2a |
| 20 | Lamzu | Maya X | Wireless | 373E | w 001C, rx 1K 001D, rx 8K 001E | CompX page/command (not in the catalog: no hardware proof) | OM lamzu/index.ts:75-77 |
| 21 | Logitech | G Pro Wireless | Wireless | 046D | w C088; wpid 4079 | Logitech HID++ 2.0 | LRB logitech-g-pro-wireless.device; SOL docs/devices |
| 22 | Razer | Viper V3 HyperSpeed | Wireless | 1532 | wl 00B8 | Razer | OR:102; OM razer/devices.ts:604 |
| 23 | Razer | Viper V2 Pro | Wireless | 1532 | w 00A5, wl 00A6 | Razer | OR:89-90 |
| 24 | ZOWIE | EC2-CW | Wireless | unknown | unknown | none | — |
| 25 | ZOWIE | EC2-DW | Wireless | unknown | unknown | none | — |
| 26 | Logitech | G Pro X Superlight 2 DEX | Wireless | 046D | w C0A0; rx C54D; wpid unknown | Logitech HID++ 2.0 (C0A0 not in the catalog: no hardware proof; rx C54D in the catalog) | OM logitech/index.ts:96; OM drivers/vendors.ts:822 |
| 27 | Finalmouse | UltralightX | Wireless | 361D | w 0102, rx 0100 | Finalmouse (not in the catalog: no hardware proof) | OM finalmouse/index.ts:61-62; LH 361d:0100 |
| 28 | Redragon | M908 Impact | Wired | 04D9 | FC4D | Redragon (Holtek) | OM redragon/m908.ts:36; UID |
| 29 | ZOWIE | EC2 (wired: EC2, -A, -B, -C) | Wired | unknown | unknown | none | — |
| 30 | Pulsar | eS FS-1 | Wireless | 3710 (implied) | USB PID unknown; CID/MID 575B | Report-8 flash | OM drivers/pulsar/model-names.ts:96 |
| 31 | Razer | Basilisk V3 X HyperSpeed | Wireless | 1532 | wl 00B9 | Razer (not in the catalog: no hardware proof) | OR:103 |
| 32 | Logitech | G Pro X Superlight 2c | Wireless | 046D | unknown | Logitech HID++ 2.0 | — |
| 33 | VAXEE | E1 | Wireless | 3057 | 1010 | VAXEE | OM vaxee/index.ts:22-27 |
| 34 | Razer | Viper Mini Signature Edition | Wireless | 1532 | w 009E, wl 009F | Razer (not in the catalog: no hardware proof) | OR:85-86 |
| 35 | Razer | Viper Ultimate | Wireless | 1532 | w 007A, wl 007B | Razer | OR:62-63; UID |
| 36 | VAXEE | XE V2 | Wireless | 3057 | 1012 | VAXEE (not in the catalog: no hardware proof) | OM vaxee/index.ts:22-27 |
| 37 | Razer | Orochi V2 | Wireless | 1532 | rx 0094; 2026 rx 00E0 | Razer (not in the catalog: no hardware proof) | OR:78, 127 |
| 38 | Lamzu | Maya | Wireless | 37B0 | w 0011, rx 1K 0013, rx 8K 0015 | CompX page/command (not in the catalog: no hardware proof) | OM lamzu/index.ts:197-199 |
| 39 | Pulsar | Xlite V3 eS | Wireless | unknown | unknown | unknown (Pulsar) | — |
| 40 | Finalmouse | Starlight-12 | Wireless | unknown | unknown (OMA:319 pairs it with ULX on 0100, unconfirmed) | unknown | — |
| 41 | WLMOUSE | Beast X | Wireless | 36A7 | w A884, rx 8K A883, rx 1K A882; Beast X 4K A887 (other protocol) | CompX page/command (not in the catalog: no hardware proof) | CAT; OMA:282, 287 |
| 42 | ZOWIE | U2-DW | Wireless | unknown | unknown | none | — |
| 43 | Razer | Naga V2 HyperSpeed | Wireless | 1532 | rx 00B4 | Razer | OR:99 |
| 44 | ASUS | ROG Harpe Ace 2 (Harpe II Ace) | Wireless | 0B05 | unknown | ASUS ROG (not in the catalog: PID unknown) | — |
| 45 | Razer | DeathAdder Essential | Wired | 1532 | 006E, 0071 (White), 0098 (2021) | Razer | OR:54, 57, 81 |
| 46 | VAXEE | NP-01S | Both | 3057 | wl 1004; "VAXEE Wired" 0004 (model not named) | VAXEE (not in the catalog: no hardware proof) | OM vaxee/index.ts:22-27; LH 3057:0004 |
| 47 | ZOWIE | EC2-EW | Wireless | unknown | unknown | none | — |
| 48 | VAXEE | NP-01S V3 | Wireless | 3057 | 1014 | VAXEE (not in the catalog: no hardware proof) | OM vaxee/index.ts:22-27 |
| 49 | Pulsar | X2 CrazyLight | Wireless | 3710 | w 3414; 8K rx 5406; CID/MID 571B, 5746 | Report-8 flash (not in the catalog: no hardware proof) | LH 3710:3414; OM drivers/pulsar/pulsar-hid.ts:180; OM drivers/pulsar/model-names.ts:32, 75 |
| 50 | Lamzu | Maya X V2 | Wireless | 373E / 37B0 | wl 373E:0016; w 37B0:001F | CompX page/command (not in the catalog: no hardware proof) | OM lamzu/index.ts:74, 205 |
| 51 | Pulsar | ZywOo The Chosen Mouse Gen.2 | Wireless | 3710 (implied) | USB PID unknown; CID/MID 5744, 5745, 5764 | Report-8 flash | OM drivers/pulsar/model-names.ts:73-74, 105 |
| 52 | SOLAKAKA | SM600 | Wireless | unknown | unknown | unknown | — |
| 53 | Pulsar | X2N CrazyLight | Wireless | 3710 (implied) | USB PID unknown; CID/MID 5719, 571A (Mini), 574D, 574E (Medium) | Report-8 flash | OM drivers/pulsar/model-names.ts:30-31, 82-83 |
| 54 | Finalmouse | Ultralight 2 | Wired | unknown | unknown | none known | — |
| 55 | GravaStar | Mercury M2 | Wireless | 3554 | one of rx F54B, F575, F548, F577 / w F576, F549; per-model split unknown | Report-8 flash | OM drivers/gravastar/products.ts |
| 56 | Lamzu | Inca | Wireless | 37B0 | w 0009, rx 1K 000F, rx 8K 0010 | CompX page/command (rx 1K 000F not in the catalog: no hardware proof) | OM lamzu/index.ts:194-196 |
| 57 | VAXEE | XE | Wireless | 3057 | wl 1003; wired unknown | VAXEE (not in the catalog: no hardware proof) | OM vaxee/index.ts:22-27 |
| 58 | VAXEE | Outset AX | Wireless | 3057 | wl 1005 ("AX Wireless"); wired unknown | VAXEE (not in the catalog: no hardware proof) | OM vaxee/index.ts:22-27 |
| 59 | Logitech | G Pro 2 Lightspeed | Wireless | 046D | w C09A; rx C543; wpid unknown | Logitech HID++ 2.0 (not in the catalog: no hardware proof) | OM logitech/index.ts:99; OM drivers/vendors.ts:822; LH 046d:c09a |
| 60 | Aula | SC620 | Wireless | unknown | unknown | unknown | — |
| 61 | ZOWIE | FK1 (wired: FK1, -B, -C, +) | Wired | unknown | unknown | none | — |
| 62 | ZOWIE | U2-EW | Wireless | unknown | unknown | none | — |
| 63 | Redragon | M810 Pro (Taipan Pro) | Wireless | unknown | unknown | Redragon (OMA lists a driver, no id) | OMA:91 |
| 64 | Pulsar | eS Xlite | Wireless | unknown | unknown | unknown (Pulsar) | — |
| 65 | Lamzu | Thorn V2 | Wireless | 37B0 | w 0021, wl 0023; 54H20 w 0030; shared rx 002E | CompX page/command (not in the catalog: no hardware proof) | OM lamzu/index.ts:206-207, 214-215 |
| 66 | Redragon | M602 | Wired | 04D9 | FC38 (usb.ids: "M602-RGB") | Redragon (Holtek) | UID |
| 67 | ZOWIE | FK2-DW | Wireless | unknown | unknown | none | — |
| 68 | ZOWIE | EC3-DW | Wireless | unknown | unknown | none | — |
| 69 | ATK / VXE | Dragonfly R1 SE+ | Wireless | 3554 / 373B | 3554: F58E, F58F; 373B: 1085 (R1 SE/SE+ 1K rx) | Report-8 flash | OMA:270; OM drivers/atk/products.ts:118; OM atk/index.ts:9 |
| 70 | Pulsar | Xlite V4 eS | Wireless | unknown | unknown (3710:3401 is the non-eS "Xlite v4", LH) | unknown (Pulsar) | — |
| 71 | Logitech | G903 (and G903 Hero) | Wireless | 046D | w C086, wpid 4067; Hero w C091, wpid 4087 | Logitech HID++ 2.0 (C091 in the catalog; C086 not in the catalog: no hardware proof) | LRB logitech-g903.device, logitech-g903-hero.device |
| 72 | Razer | Viper Mini | Wired | 1532 | 008A | Razer | OR:72; UID |
| 73 | VAXEE | NP-01 Ergo | Wireless | 3057 | 1015 | VAXEE (not in the catalog: no hardware proof) | OM vaxee/index.ts:22-27 |
| 74 | Lamzu | Thorn | Wireless | 37B0 | w 0017, rx 1K 0019, rx 8K 001B | CompX page/command (not in the catalog: no hardware proof) | OM lamzu/index.ts:200-202 |
| 75 | Endgame Gear | OP1 8k V2 | Wired | 3367 | 1978 | Endgame Gear OP1 (not in the catalog: no hardware proof; `endgame-op1.md`) | OM endgame-gear/op1.ts:186-188 |
| 76 | WLMOUSE | Beast X Mini ("Beast Mini") | Wireless | 36A7 | w A886, rx 8K A885, rx 1K A882 | CompX page/command (not in the catalog: no hardware proof) | CAT; OMA:283 |
| 77 | UtechSmart | Venus Pro | Wireless | unknown | unknown (wired Venus is 04D9:FC55) | unknown | OM utechsmart/venus.ts:20-21 (wired Venus only) |
| 78 | WLMOUSE | Beast X Pro | Wireless | 36A7 | w A871, rx 8K A870 | CompX page/command (not in the catalog: no hardware proof) | CAT; OMA:284 |
| 79 | Ninjutso | Sora V2 | Wireless | 1915 | mouse AE11-AE16; rx AE1C, AE8C, AE8A | Ninjutso (not in the catalog: no hardware proof; `ninjutso.md`; cabled mouse also has config page 0x00FF) | OM ninjutso/index.ts:2-8; NinjaForce panel CaGpxWb-.js |
| 80 | Attack Shark | X3 | Wireless | 1D57 / 25A7 | rx FA60, w FA61, shared with R1, X11, X6 (model id 0x4D only in receiver messages); 25A7 PID unknown | Attack Shark (not in the catalog: no unique PID, config on page 0x000B, write-only) | OM drivers/attackshark/hid.ts:100-108, 315-317; OM docs/attackshark-x3-testing.md |
| 81 | ZOWIE | S2-DW | Wireless | unknown | unknown | none | — |
| 82 | Pulsar | ZywOo The Chosen Mouse | Wireless | unknown | unknown | unknown (Pulsar) | — |
| 83 | Razer | DeathAdder V3 | Wired | 1532 | 00B2 | Razer (not in the catalog: no hardware proof) | OR:97 |
| 84 | ZOWIE | EC1-CW | Wireless | unknown | unknown | none | — |
| 85 | G-Wolves | Hati-S+ 4K | Wireless | 33E4 | "HTS Plus" w 5418, 5419; rx unknown | Report-8 flash (not in the catalog: no hardware proof) | OM drivers/gwolves/products.ts:77, 81 |
| 86 | Finalmouse | Starlight Pro | Wireless | unknown | unknown | none known | — |
| 87 | Razer | Cobra | Wired | 1532 | 00A3 | Razer | OR:88 |
| 88 | Razer | DeathAdder V2 Pro | Wireless | 1532 | w 007C, wl 007D | Razer (not in the catalog: no hardware proof) | OR:64-65 |
| 89 | Finalmouse | Starlight X | Wireless | 361D | w 0310, 0311; rx 0300, 0301 | Finalmouse (not in the catalog: no hardware proof) | OM finalmouse/index.ts:57-60 |
| 90 | Razer | DeathAdder Elite | Wired | 1532 | 005C | Razer | OR:43; UID |
| 91 | TMKB | Falcon M1 | Wireless | unknown | unknown | unknown | — |
| 92 | Finalmouse | Air58 Ninja | Wired | unknown | unknown | none known | — |
| 93 | Redragon | M916 Pro | Wireless | unknown | unknown | Redragon (OMA lists a driver, no id) | OMA:86 |
| 94 | ZOWIE | S2 (wired) | Wired | unknown | unknown | none | — |
| 95 | VAXEE | NP-01 | Both | 3057 | wl 1006; wired unknown | VAXEE (not in the catalog: no hardware proof) | OM vaxee/index.ts:22-27 |
| 96 | Lamzu | Atlantis Mini | Wireless | 37B0 / 3554 | 37B0: w 0028, rx 8K 002A, rx 1K 002B; older 4K: 3554 w F50F, wl F50D, F510 | CompX (37B0) / Report-8 flash (3554) (not in the catalog: no hardware proof) | OM lamzu/index.ts:210-212; OM lamzu/atlantis.ts:235-237 |
| 97 | GravaStar | Mercury X Pro | Wireless | 3554 | same id set as row 55; per-model split unknown | Report-8 flash | OM drivers/gravastar/products.ts |
| 98 | Razer | Naga V3 Pro | Wireless | 1532 | w 00E7, wl 00E8 | Razer | OM razer/devices.ts:680-681 |
| 99 | Razer | DeathAdder V2 | Wired | 1532 | 0084 | Razer (not in the catalog: no hardware proof) | OR:68; UID |
| 100 | ZOWIE | FK2-EW | Wireless | unknown | unknown | none | — |

Rows 101-105, for reference: WLMOUSE Beast X Max (36A7 A881/A880, CAT), Logitech G502 X (wired, 046D C099), MCHOSE G3 V2 Pro, ZOWIE ZA13-DW, Razer Basilisk V3 35K (1532 00CB).

## 4. Protocol families

| Family | Rows | Count | Code that implements it |
|---|---|---|---|
| Razer | 1, 6, 11, 12, 13, 17, 18, 22, 23, 31, 34, 35, 37, 43, 45, 72, 83, 87, 88, 90, 98, 99 | 22 | OM `razer/codec.ts`, `razer/devices.ts`, `drivers/razer/*.ts`; OR `driver/razerchromacommon.c` |
| Logitech HID++ 2.0 | 2, 3, 4, 5, 7, 8, 9, 10, 15, 21, 26, 32, 59, 71 | 14 | OM `drivers/logitech/hidpp.ts`, `onboard-profiles.ts`; SOL `lib/logitech_receiver/hidpp20.py`; LRB `src/driver-hidpp20.c` |
| None (no configuration protocol) | ZOWIE 24, 25, 29, 42, 47, 61, 62, 67, 68, 81, 84, 94, 100; Finalmouse 54, 86, 92 | 16 | ZOWIE: see other-brands.md 4.12; no ZOWIE id is confirmed per model (section 6), so Mousy lists none. Older Finalmouse: no open driver and no OM entry ("none known"), not in Mousy (`finalmouse.md`) |
| CompX page/command (same as WLMOUSE) | Lamzu 20, 38, 50, 56, 65, 74, 96; WLMOUSE 41, 76, 78 | 10 | Mousy WLMOUSE driver; OM `lamzu/index.ts` ("identical CompX framing", lines 140-150), `drivers/lamzu/hid.ts` |
| VAXEE (feature report 0x0E) | 33, 36, 46, 48, 57, 58, 73, 95 | 8 | OM `vaxee/index.ts`, `drivers/vaxee/hid.ts` |
| Report-8 flash (Pulsar / ATK / VXE / G-Wolves / GravaStar) | Pulsar 30, 49, 51, 53; GravaStar 55, 97; ATK 69; G-Wolves 85 | 8 | OM `pulsar/index.ts`, `drivers/pulsar/pulsar-hid.ts`, `atk/index.ts`, `gwolves/index.ts`, `drivers/gravastar/`. Mousy `Protocols/Report8`, read-only: rows 49, 69, 85 in the catalog; the others lack a per-model USB id ([report8-flash.md](report8-flash.md) section 6) |
| Redragon (Holtek) | 16, 28, 63, 66, 93 | 5 | OM `redragon/holtek.ts`, `m612.ts`, `m908.ts`, `drivers/redragon/hid.ts`. Mousy: `RedragonFamily`, read-only, M612 (16) and M908 (28) only; M602 (66) has no known codec, M810 Pro and M916 Pro (63, 93) no id (`redragon.md`) |
| Finalmouse | 27, 89 | 2 | OM `finalmouse/index.ts`, `drivers/finalmouse/hid.ts`. Mousy: `FinalmouseFamily`, read-only, ULX receiver `0100` and Starlight X `0300`/`0301`/`0310`/`0311`; ULX on its cable (`0102`) left out (`finalmouse.md`) |
| Glorious SinoWealth | 14 | 1 | OM `glorious-sinowealth/index.ts`, `drivers/glorious/sinowealth-hid.ts`; LRB `Driver=sinowealth`. Mousy: `GloriousSinowealthFamily`, read-only (`glorious-sinowealth.md`) |
| Endgame Gear OP1 | 75 | 1 | OM `endgame-gear/op1.ts`, `drivers/endgame/egg-op1-hid.ts`. Mousy: `EndgameOp1Family`, read-only (`endgame-op1.md`) |
| ASUS ROG | 44 | 1 | OM `asus/devices.ts`, `drivers/asus/hid.ts`; LRB `src/driver-asus.c`. The family is in Mousy, read-only (2 other ASUS ids proven on hardware, the rest waiting for proof in `docs/protocols/asus.md`); the Harpe Ace 2 is not: no source gives its USB PID (OM `asus/devices.ts` lists the Harpe Ace Aim Lab `1A92`/`1A94` and Mini `1B63`, and `1B65` is an Omni pair-list id) |
| Corsair | 19 | 1 | OM `corsair/bragi.ts` (no source names the Sabre V2 Pro's protocol). Not in Mousy: OM, libratbag and the OM captures have no `2B2A` entry, so Bragi vs NXP is a guess |
| Ninjutso | 79 | 1 | OM `ninjutso/index.ts`, `drivers/ninjutso/hid.ts`. Mousy: `NinjutsoFamily`, read-only, receivers `AE1C`, `AE8C`, `AE8A` only (`ninjutso.md`) |
| Attack Shark | 80 | 1 | OM `drivers/attackshark/hid.ts`. Not in Mousy: the X3's PIDs `1D57:FA60`/`FA61` are shared with the R1, X11 and X6; its config collection is usage page `0x000B` (MI_02, not vendor-defined, battery on `0x000A`); it has no read-back (OM `docs/attackshark-x3-testing.md` lines 6-7, 15-18, 35) |
| Unknown | Pulsar 39, 64, 70, 82; Finalmouse 40; SOLAKAKA 52; Aula 60; UtechSmart 77; TMKB 91 | 9 | — |
| Total | | 100 | |

Two findings differ from the brief and from other-brands.md:
- VAXEE has a configuration protocol. OM ports VAXEE Control Center v3.6 (`vaxee/index.ts:1`). It is not a "no protocol" brand.
- VAXEE uses vendor id 3057, the Kingsis id that usb.ids also lists for "ZOWIE Gaming mouse" (3057:0002). The two brands share an OEM.

## 5. Proposed order

Effort scale: XS = id rows only, S = one small new codec, M = a new transport or several generations, L = several protocols.
Coverage per effort = rows ÷ effort (XS 0.5, S 1, M 2, L 3).

| Order | Family | Rows | Effort | Rows per unit | Why |
|---|---|---|---|---|---|
| 1 | CompX page/command | 10 | XS | 20 | Mousy already speaks it. Add the Lamzu vendor ids 373E and 37B0 and their PIDs. Lamzu targets need a check (`OM lamzu/index.ts`). |
| 2 | Razer | 22 | M | 11 | Most models of any family. One codec, a 90-byte feature report, ids in two independent tables (OR, OM). |
| 3 | VAXEE | 8 | S | 8 | One feature report on one usage page. Wired PIDs still unknown. |
| 4 | Logitech HID++ 2.0 | 14 | M | 7 | Receiver slot addressing and feature discovery. Highest pro usage of any brand. Several wpids still unknown. |
| 5 | Report-8 flash | 8 (+4 Pulsar rows if confirmed) | M | 4-6 | One framing (16 bytes, sum 0x55) covers four brands. Every write is a flash write: whitelist offsets. |
| 6 | Redragon (Holtek) | 5 | S per model | 3 | Budget best-sellers. Each model has its own address map. |
| 7 | Finalmouse | 2 | S | 2 | Two current models only. |
| 8 | Endgame Gear OP1 | 1 | S | 1 | Same vendor as the KB65HE already in the catalog. |
| 9 | Glorious SinoWealth, ASUS, Ninjutso, Attack Shark, Corsair | 1 each | S-M | ≤ 1 | One top-100 model each. |
| — | None (ZOWIE, older Finalmouse) | 16 | — | — | Nothing to configure. A read-only "detected" entry needs per-model ids first. |

## 6. Unknowns

- 32 rows have no confirmed USB PID for the model: ZOWIE (13), Finalmouse Starlight-12, Ultralight 2, Starlight Pro and Air58 (4), Pulsar Xlite V3 eS, eS Xlite, Xlite V4 eS and ZywOo gen 1 (4), Superlight 2c, Harpe II Ace, SOLAKAKA SM600, Aula SC620, Redragon M810 Pro and M916 Pro, UtechSmart Venus Pro, Attack Shark X3, TMKB Falcon M1, GravaStar Mercury M2 and Mercury X Pro.
- 3 more Pulsar rows (FS-1, ZywOo Gen.2, X2N CrazyLight) have only the firmware CID/MID. Their VID 3710 is implied by the configurator the names come from, not confirmed.
- Partly known: Sabre V2 Pro wired PID; G Pro X2 Superstrike receiver; wpid of X3 Superstrike, Superlight 2 DEX and G Pro 2 Lightspeed; G305/G703/G903/G Pro Wireless receiver per model; VAXEE wired PIDs (LH shows one generic "VAXEE Wired" 3057:0004); Hati-S+ receiver.
- ZOWIE ids seen in LH and usb.ids carry no model name: 04A5:8001, 8002, 8004, 8006, 8008, 800A; 1AF3:0001; 3057:0001, 0002. They cannot be mapped to rows.
- OM's Logitech comment calls 40BD the X2 Superstrike's "receiver". Solaar lists 40BD as the mouse's wpid. This file follows Solaar.
- OMA row "Starlight-12 / ULX" puts the Starlight-12 on 361D:0100. No other source confirms it, so row 40 stays unknown.
- G-Wolves: OM names the model "HTS Plus". It does not say whether the 4K edition shares those PIDs.
- Amazon ranks move daily. ProSettings counts only tracked pros, which favors esports mice. The ranking is a snapshot, not market share.
- No id here was checked on hardware.
