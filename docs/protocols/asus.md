# ASUS ROG / TUF mice — HID configuration protocol (read-only in Mousy)

Desk study, 2026-12-20. No ASUS device was contacted. Mousy reads only; every write is refused (`AsusCommandPolicy`, `AsusDriver`).

## 1. Sources

| Short name | Reference | Version | License |
|---|---|---|---|
| OM | OpenMouse `mouse-protocol`, https://github.com/OpenMouse-Project/mouse-protocol: `src/asus/index.ts`, `src/asus/devices.ts`, `src/asus/omni.ts`, `src/drivers/asus/hid.ts` | commit `69cc6b9d` (2026-12-16) | AGPL-3.0 (ported with attribution); its libratbag parts MIT, Copyright (C) 2021 Kyoken (`index.ts` lines 1-26) |
| LRB | libratbag `src/asus.c`, `src/asus.h`, `src/driver-asus.c`, `data/devices/asus-*.device` | commit `f77322f9` | MIT |

OM verified the Gladius II (`0x1845`) and the Harpe Ace Mini (`0x1B63`) on hardware (`devices.ts` lines 176-192, 247-256); every other OM row is transcribed from G-Helper and libratbag data. LRB rows are libratbag's own data. No capture exists; Mousy's test vectors are built from the decoders' byte offsets.

## 2. Transport

- Vendor id `0x0B05`. Collection: usage page `0xFF01`, usage `0x01`, report id 0 with 64-byte input and output reports (OM `index.ts` lines 33-39, `hid.ts` lines 176-182). Vendor-defined, so `IHidOpener.OpenReports` opens it. Windows adds the report id byte: Mousy requires 65-byte input and output report lengths and sends `[00, payload…]`.
- Request: the command bytes, zero padded (OM `index.ts` lines 332-336; LRB `asus.h` lines 39-50).
- Reply: an input report on the same report id echoing the first 3 bytes (2 for `12 07`) of the request (OM `hid.ts` lines 266-284). `FF AA` means asleep, out of range or refused (OM `hid.ts` lines 127-128, 272-275; LRB `asus.h` line 24): Mousy reads it as no reply.
- Timeout 1 s per request (OM `hid.ts` line 77). OM retries once after `FF AA` (lines 249-253); Mousy does not, its next poll retries.

## 3. Commands read

Offsets are in the 64-byte payload (after Windows' report id byte). `n` = DPI stage count (2 or 4).

| Request | Fields | Mousy | Source |
|---|---|---|---|
| `12 04 00` settings | u16 LE DPI per stage at 4 + 2i, value v = (v + 1) × unit; then 16-bit fields: rate at 4 + 2n (low 3 bits index 125-8000 Hz), debounce at 6 + 2n (n → 4n + 4 ms), angle snapping at 8 + 2n | DpiStages (X = Y), PollingRateHz, Debounce, AngleSnapping | OM `index.ts` lines 285-305, 348-375; LRB `asus.c` lines 80-81, 333-416 |
| `12 04 02` X/Y DPI (models with separate X/Y) | u16 LE X at 4 + 4i, Y at 6 + 4i, same unit | DpiStages | OM `index.ts` lines 377-382; LRB `asus.c` lines 364-385 |
| `12 00 00` profile | byte 10 profile, byte 11 active stage + 1; Harpe Ace Mini: bytes 14-16 firmware as BCD patch, minor, major | ActiveDpiStage, Firmware | OM `index.ts` lines 393-426; LRB `asus.c` lines 236-268 |
| `12 07 00` power (battery models) | byte 4 percent (0 = asleep, read as unknown), byte 9 charging; Harpe Ace Mini: byte 5 sleep code (0-4 = 1, 2, 3, 5, 10 min, `FF` never) | Battery, SleepTimeout | OM `index.ts` lines 79-85, 450-483; `hid.ts` lines 394-400, 888-890 |

DPI unit: OM's per-model step; for LRB-only rows, 50, or 100 under the `DOUBLE_DPI` quirk (LRB `asus.c` lines 351-404). An unknown polling code or a stage outside 1-n throws `InvalidDataException`. Polling choices shown: 125-1000 Hz (`shortcut:` in `DeviceCatalog.Asus.cs`): 2000-8000 Hz need the polling booster, which Mousy does not read (OM `hid.ts` lines 216-218, 330-332).

Not read: lift-off `12 06` (Low/High, no millimetre value for `LiftOffDistance`), DPI colours `12 04 03`, lighting `12 03`, buttons `12 05`, the booster read, the Omni receiver.

## 4. Never sent

Mousy sends only `12 04 00`, `12 04 02`, `12 00 00` and `12 07 00`, payload-free. **Never sent and never built:** `51 31` settings writes (DPI, active stage, rate, snapping, angle tuning, debounce), `51 35` lift-off and surface calibration, `51 36` preset surface restore, `51 28` lighting, `51 42` lighting sync, `51 37` power config, `51 21` button remap, `50 02` profile switch, `50 03` save to flash, `50 04` factory reset (OM `index.ts` lines 526-684; LRB `asus.c` lines 35-43), and every Omni receiver command, including `B0 00 "reset"` (OM `omni.ts` line 82).

## 5. Ids

In the catalog (2 ids), only the OM rows with `verified: true` (user decision, 2026-12-20: no hardware proof, not in the catalog):

| Ids | Model | Stages, unit | Proof |
|---|---|---|---|
| `1845` | ROG Gladius II | 2, 100 | OM `devices.ts` lines 176-191 (`verified: true`), OM `docs/asus-gladius-ii-testing.md`; LRB decodes it at unit 50 (no `DOUBLE_DPI`), OM wins |
| `1B63` | ROG Harpe Ace Mini (cable) | 4, 50, X/Y, battery, sleep, firmware | OM `devices.ts` lines 249-255 (`verified: true`, "every read and setter round trip passed") |

Battery is read only where OM confirms `12 07` on that model.

### 5.1 Waiting for proof

No capture or hardware test record exists for these ids: OM marks its rows `verified: false` (data transcribed from G-Helper, libratbag and OpenRGB, `devices.ts` lines 9-25), and a libratbag `.device` file alone is not proof. OpenMouse's app lists the OM ones as "driver" or "pending", not as tested. Each enters the catalog once a capture or a hardware report confirms it speaks report 0 on `0xFF01`.

| Ids | Model | Stages, unit | Id source |
|---|---|---|---|
| `18DD` | ROG Gladius II Core | 2, 100 | OM `devices.ts` line 193 (layout borrowed from the TUF M5, lines 23-25) |
| `1898` | TUF Gaming M5 | 2, 100 | OM `devices.ts` lines 158-173, 194 |
| `1910` | TUF Gaming M3 | 4, 100 | OM `devices.ts` lines 195-209 |
| `1A88` | ROG Strix Impact III | 4, 50, no debounce | OM `devices.ts` lines 211-225; LRB |
| `1A92`, `1A94` | ROG Harpe Ace Aim Lab Edition (cable, receiver) | 4, 50, X/Y, battery | OM `devices.ts` lines 120-135, 227-228; LRB names `1A92` "Harpe Wireless" |
| `1A70`, `1A72` | ROG Gladius III Wireless AimPoint (cable, receiver) | 4, 50, X/Y, battery | OM `devices.ts` lines 229-246 |
| `1816`, `1846`, `1847`, `18B4` | GX860 Buzzard, Pugio, Strix Impact, Strix Carry (receiver) | 2, 50 | LRB `data/devices/asus-*.device` only |
| `1877`, `18CD` | Gladius II Origin, Origin PNK LTD | 2, 100 | LRB only |
| `18E1`, `1947`, `1949`, `1A03`, `1A9B` | Strix Impact II, Impact II Wireless, TUF M4 Air, TUF M3 Gen II | 4, 50 | LRB only |
| `1958`, `18E3`, `18E5`, `195C`, `195E`, `1960` | Chakram Core, Chakram, Keris, Keris Wireless | 4, 100 | LRB only |
| `1A18`, `1A1A`, `1A66`, `1A68`, `1977`, `1979` | Chakram X, Keris Wireless AimPoint, Spatha X | 4, 50 | LRB only |
| `1C56`, `1C57` | TUF Gaming Mini Wireless Miku | 4, 50, X/Y | LRB only |

LRB lists both ids of its wireless models without saying which is the cable.

Left out:
- ROG Omni receiver `0x1ACE` (usage page `0xFF02`, report 1, 63 bytes, pair list then the mouse on report 3: OM `omni.ts` lines 22-28; LRB `OMNI_RECEIVER` quirk) and Strix Impact III Wireless `0x1AD7` (LRB, behind the Omni receiver). Not cheap: a second framing and a pair-list read.
- `0x1B65`: OM's Harpe Ace Mini id inside the Omni pair list, not a USB id (`devices.ts` line 248).
- ROG Harpe Ace 2 (top-100 row 44) and any other model: no USB id in any source.
- Keyboards (Aura lighting): out of scope.

## 6. Unknowns

- Every LRB-only row waiting for proof: the DPI unit comes from libratbag's quirks, which contradict OM's verified Gladius II; a model may show half or double its DPI.
- Which id of each LRB wireless pair is the cable.
- Whether the rate, debounce and snapping fields hold on firmware OM did not test, and whether models other than the Harpe Ace Mini carry a firmware version in `12 00`.
- Whether Gear Link running at the same time takes the replies.
