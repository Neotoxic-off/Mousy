# TODO

State on 2026-12-19: build, format and tests pass (162/162). No code change is half done. Decisions live in `.chef.md`; protocol notes in `docs/protocols/`.

## Done on 2026-12-19
- Live battery and hot-plug: `Devices/DeviceMonitor.cs` (DeviceWatcher on HID interfaces, 500 ms settle, 2 min battery poll); `DeviceService` keeps the last mouse status while it sleeps and sends `DevicesChangedMessage` only on a change; an open device page whose device changed only in battery is updated in place; Home "Refresh" button removed.
- WLMOUSE settings, one table in `WlMouseProtocol.Settings` (read, write, choices, codec), allowlisted from it: lift-off presets, debounce, motion sync, angle snapping, ripple control, hyper, turbo, angle tuning, sleep timeout, button combinations; receiver screen state, default screen, double-tap. Unsupported settings are left out of the status.
- Beast Miao wired (`0xA867`) supported: every mouse setting above plus DPI, polling and active stage written, read back and restored on hardware (`docs/protocols/wlmouse.md`, Unknowns).
- Receiver as its own tile and page (firmware, paired mouse, link state, screen settings). The Miao 8K receiver has no screen: its screen settings stay read-only, unanswered.
- Sleeping mouse is a null `MouseStatus`, not an exception; one catch left around HID I/O.
- Review fixes: the allowlist now passes only the writes of features validated on that USB id; an "unsupported" reply to a required read is an `InvalidDataException` (it escaped before, likely the `0xC000027B` crash at the first launch); receiver firmware read optional; writes go through the latest snapshot; no second refresh at startup.
- Profiles (switch, rename) and button remap validated on the Beast Miao through the 8K receiver and enabled; factory profile names are UTF-16LE, decoded and kept as such.
- Every Beast Miao setting validated through the 8K receiver too (write, read back, restore, final state equal): `BeastMiaoValidated` now serves A866 and A867.
- New look (user's picks from the design boards): app icon at every manifest size (now "Mouse keycap"); home page as a bento per readable mouse (`HomeTileViewModel`, `DevicesViewModel.HomeTiles`), quick DPI stage and polling chips on the home page; keyboards and others as wide cards. Not seen on screen by Claude: check the layout at narrow window widths.
- Mouse plugged by cable while its receiver is also plugged: the receiver tile says "Connected by cable" and no second mouse tile appears. Miao picture split into mouse (`WLMOUSE-Beast-Miao.png`) and receiver (`WLMOUSE-Beast-Miao-Receiver.png`).
- KB65HE: IDA pass on `DaemonApi.dll`, `DeviceDaemon.exe`, `DevicePlus.dll`. Current firmware runs class 4 (`_v2`, bcdDevice > 0x0226) with other payloads than the earlier doc; API-to-wire map, block layouts, RestoreFactory types in `docs/protocols/endgame-kb65he.md`. Nothing checked on hardware.
- Hardware probe used for the validation: a local console tool (outside the repo; reuses the app's HID code and the driver with its allowlist). Usage: `dotnet run -- <pid hex> [feature | Dpi | Polling | Stage | Turbo ...]`.

## Next, in the order the user chose
1. **Mouse settings through the 8K receiver** (`0xA866`): same tests with the cable unplugged and the mouse awake, then mark them Editable on `0xA866` in `DeviceCatalog`.
2. **Tray flyout and widget card** in the new look: battery gauge and a quick DPI stage switch (same chips, `SetActiveDpiStageAsync`). The flyout now lists the receiver as its own row.
3. **WLMOUSE button remap** (page 3, `docs/protocols/wlmouse.md` 4.10): protocol known, no UI yet.
4. **KB65HE**: USBPcap capture of the vendor app (low latency toggle, one key's RT, SOCD toggle) to confirm the framing, then read-only reads, then writes gated on bcdDevice > 0x0226.
5. **Other brands, read-only drivers** (detect, firmware, battery, DPI, polling; no write until validated on a real device):
   - Razer and Logitech research was stopped before writing: redo `docs/protocols/razer.md` (openrazer is GPL-2.0: facts only) and `docs/protocols/logitech-hidpp.md` (HID++ 2.0; Logitech `cpg-docs`, libratbag MIT, OpenMouse AGPL can be ported). Check first whether each needed HID collection is vendor-defined (>= 0xFF00) and whether G HUB / Synapse hold the device.
   - Then, from `other-brands.md`: VIA/QMK keyboards (`0xFF60`), Lamzu (same CompX format as WLMOUSE: mostly a PID table), SteelSeries (blacklist factory reset `0x91`).

## Deferred
- Desktop logic (snapshot read/write/asleep, page reuse, editor filtering, stepper) has no tests: no Desktop test project.
- Chips use `TileRadius` (14 px), `.chef.md` says 8 px.
- Narrow window widths not checked.
- Typing a DPI in a chip then Enter was not tested by hand (UI Automation cannot type without taking focus).

## Top 100 mice (2026-12-19)
- Done, read-only until validated on hardware: Razer (23 models, 31 ids, zero-access feature exchange + Synapse mutex), Logitech HID++ 2.0 (cable PIDs + receivers C539/C543/C547/C54D, new input/output report transport), CompX Lamzu (24 ids), VAXEE (13 ids). Specs: docs/protocols/razer.md, logitech-hidpp.md, vaxee.md, top-100-mice.md.
- Not verified on any real device: Razer MI_00 FeatureReportByteLength (91 expected) and the Synapse mutex as non-admin; Logitech overlapped FileStream on HID handles; Lamzu answers like WLMOUSE.
- Next families: report-8 flash (Pulsar, GravaStar, ATK, G-Wolves; reuses the report transport), Redragon, then Finalmouse, Endgame Gear OP1, Glorious, ASUS, Corsair, Ninjutso, Attack Shark; ZOWIE needs ids only. Left out for lack of a checked id: Viper V4 Pro, Viper Ultimate, DeathAdder Essential/Elite, Naga V3 Pro, G305 receiver, Superlight 2c, PRO X3 Superstrike (page 0xFF43).
- Done (CompX wave 3): WLMOUSE 1K receiver A882 offers and accepts only 125-1000 Hz (its row in DeviceCatalog.Compx.cs).
- KB65HE (IDA, 2026-12-19): config interface MI_02 page 0xFF01, writes persist in SPI flash, 0x3E = system reset (blacklisted). Next: a read-only keyboard driver, then a USBPcap capture before any write.

## Top 100 mice, second wave (2026-12-19)
- Done, read-only: report-8 flash (Pulsar X2 CrazyLight, VXE Dragonfly R1 SE+, G-Wolves Hati-S Plus; 7 ids), Redragon M612/M908, Finalmouse UltralightX/Starlight X, Endgame Gear OP1 8K v2, Glorious Model O Eternal, Ninjutso Sora V2 receivers. Specs: docs/protocols/report8-flash.md, redragon.md, finalmouse.md, endgame-op1.md, glorious-sinowealth.md, ninjutso.md.
- Left out (no confirmed id or not on a vendor-defined page): GravaStar 55/97, Pulsar 30/39/51/53/64/70/82, ASUS Harpe Ace 2, Attack Shark X3 (page 0x000B), Corsair Sabre V2 Pro, Ninjutso Sora V2 cable (page 0x00FF), ZOWIE (no protocol, no per-model ids).
- Unverified on hardware: Pulsar may need the 0x01/0x03 session before reads; Finalmouse sends one wake request per field (shortcut); short feature commands padded to 520-1041 bytes on OP1/Glorious/Ninjutso.

## CompX wave 3 (2026-12-20)
- Done, read-only: polling limits per model (WLMOUSE 1K receiver A882: 125-1000 Hz, out-of-range writes rejected); 30 more Lamzu ids (Tachi, Paro Aurora, Tachi Lite, Atlantis OG Champion, 54H20 and LM20 lines) and 13 other-brand ids on the shared ODM id 0x373E (CRDRAKO KO-ONE receiver, Attack Shark R5 Ultra/R6/R8, RAWM Leviathan V4 GT, Vancer Akitsu). BrandOf(KnownDevice) names the brand of a shared-id row. Spec: docs/protocols/wlmouse.md section 7.
- Left out: CRDRAKO KO-ONE wired and LunaFury wired (mouse on target 0x00), LunaFury LUNA33/TYPE33 (own DPI, stage and sleep codecs), Scyrox/Zaopin (0x3554 report-8), Attack Shark X3 (page 0x000B), GravaStar (no per-model id).
- Not verified: no model of this wave was tested on hardware; WLMOUSE wired links keep the 8000 Hz default (OpenMouse caps only A882).

## Keychron mice (2026-12-20)
- Done, read-only: Keychron mice on the cable, Launcher "8k" protocol on page 0xFFC1 (M6 D060 only: the other 55 Launcher ids have no proof they expose 0xFFC1, listed in the doc; reads status 0x06 and firmware 0x04 only). Spec: docs/protocols/keychron-mice.md.
- Left out: Link receivers (Link-KM shared with keyboards), 1K protocol (page 0x8C, not vendor-defined), 4K and 8K Nordic (page 0xFF0A, other protocols), Nape Pro (VIA page 0xFF60), JamesDonkey RSR7 (other brand).
- Not verified: no Keychron mouse tested; firmware with separate X/Y DPI or per-link polling sets and Bluetooth links may show stale values (shortcut in KeychronProtocol.DecodeStatus).

## SteelSeries (2026-12-20)
- Done, read-only: 22 ids from rivalcfg on the vendor-defined collection of interface 3: Aerox 3/5/9 Wireless, Prime Wireless and Prime Mini Wireless (battery `92`, `D2` through the receiver), Rival 3 (firmware `10 00`), Rival 3 Wireless (battery `AA 01`, firmware `90 00`), Rival 3 Wireless Gen 2 (battery). DPI and polling are write-only, so the status has no DPI stage and the app shows them as not readable. Spec: docs/protocols/steelseries.md.
- Left out: models with no read (Aerox 3/5 wired, Prime, Prime+, Prime Mini, Rival 3 Gen 2, Rival 5), Aerox 3 Wireless Gen 2 (one vendor-spec source only), interface-0 models (Rival 100-700, Sensei).
- Not verified: no SteelSeries mouse tested; the usage page of interface 3 is confirmed only on the Aerox 3 Wireless (0xFFC0).

## ASUS and HyperX (2026-12-20)
- Done, read-only: 35 ASUS ROG/TUF ids (OpenMouse table, then libratbag .device files) on page 0xFF01 report 0: DPI stages, polling, debounce, angle snapping, active stage, battery and sleep where OpenMouse confirms them, firmware on the Harpe Ace Mini. 4 HyperX ids (Pulsefire Haste 2 S and Haste 2 Wireless, NGENUITY 3.x numbered reports): DPI stages, polling, battery, mouse firmware. Specs: docs/protocols/asus.md, docs/protocols/hyperx.md.
- Left out: ASUS Omni receiver 0x1ACE and Strix Impact III Wireless 0x1AD7 (report 3 behind the receiver), Harpe Ace 2 (no id); HyperX first Pulsefire Haste (no polling read) and every other HyperX model (no id).
- Not verified: no ASUS or HyperX mouse tested; libratbag-only ASUS rows take their DPI unit from libratbag quirks, which disagree with OpenMouse on the Gladius II; ASUS rates above 1000 Hz (polling booster) not read.

## Proof audit: SteelSeries, ASUS, HyperX (2026-12-20)
- Done: catalog keeps only models with a hardware record in OpenMouse mouse-protocol (`verified: true`). SteelSeries 2 ids (Aerox 3 Wireless 183A/1838), ASUS 2 ids (Gladius II 1845, Harpe Ace Mini 1B63), HyperX 4 ids (all kept). Moved to "waiting for proof" in docs/protocols/steelseries.md (20 ids) and asus.md (33 ids).
- Not proof: rivalcfg device profiles (its tests check bytes, not mice), OpenMouse app "supported" (never defined as a hardware test), libratbag .device files.

## Proof audit: Razer, Logitech, VAXEE, Endgame Gear OP1, Glorious, Ninjutso, Redragon, Finalmouse (2026-12-20)
- Done: catalog keeps only ids with a hardware record (OpenMouse `verified: true`, a capture, an OpenMouse hardware test, a Solaar dump). Razer 10 of 31, Logitech 10 of 19, VAXEE 2 of 13 (E1 1010, receiver 2001), Redragon 2 of 2. Endgame Gear OP1, Glorious, Ninjutso and Finalmouse are now empty (drivers and codec tests kept). Moved ids: "Waiting for proof" in razer.md 7.1, logitech-hidpp.md 7.1, vaxee.md 5.1, endgame-op1.md 2.1, glorious-sinowealth.md 2.1, ninjutso.md 5.1, finalmouse.md 5.1.
- Not proof: openrazer's README device list (no per-model test record), OpenMouse app "supported", libratbag .device files.

## Proof audit: CompX and Report-8 (2026-12-20)
- Done: WLMOUSE 2 of 26 (Beast Miao A866/A867, user-validated), Lamzu 3 of 54 (Inca 0009/0010, Aurora 8K receiver 0001), Attack Shark 2 of 6 (R5 Ultra), Vancer 2 of 4 (Akitsu Medium 3950), VXE 2 of 2 (R1 SE+ F58F/F58E), G-Wolves 1 of 3 (8K receiver 3854). CRDRAKO, RAWM and Pulsar are now empty (codecs, limits code and tests kept). Moved ids: "Waiting for proof" in wlmouse.md 8.2 and report8-flash.md 6.1.
- Not proof: WLMOUSE Hub and Lamzu Aurora model tables, OpenMouse app "supported", linux-hardware.org product strings.
