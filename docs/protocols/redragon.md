# Redragon (Holtek RDCfg) — HID configuration protocol (read-only in Mousy)

Desk study, 2026-12-19. No Redragon device was contacted. Mousy reads only; every write is refused (`RedragonCommandPolicy`, `RedragonDriver`).

## 1. Sources

| Short name | Reference | Version | License |
|---|---|---|---|
| OM | OpenMouse `mouse-protocol`, https://github.com/OpenMouse-Project/mouse-protocol: `src/redragon/holtek.ts`, `m612.ts`, `m724.ts`, `m908.ts`, `index.ts`, `src/drivers/redragon/hid.ts`, `docs/redragon-m612-testing.md`, `docs/redragon-m908-testing.md`, `captures/redragon-m612/`, `captures/redragon-m908/memory-dump.hex` | commit `69cc6b9d` (2026-12-16) | AGPL-3.0 (ported with attribution) |
| UID | usb.ids 2026.11.25, http://www.linux-usb.org/usb.ids | — | data |
| LRB | libratbag `data/devices/` | commit `f77322f9` | MIT; no Redragon entry (only the unrelated Mars Gaming MM4 on `04D9`) |

OM decoded the protocol from RDCfg.exe and tested each model it lists on one unit (`index.ts` lines 20-66, `verified: true`). Mousy's test vectors come from OM's M908 memory dump and OM's M612 hardware test (`tests/Mousy.Core.Tests/RedragonTests.cs`).

## 2. Transport

- Vendor id `0x04D9` is Holtek's, shared by many brands: Mousy claims only the product ids with a model row (`RedragonProtocol.Models`).
- Collection: usage page `0xFFA0`, usage `0x01` (USB interface 2), feature report 2, 16 bytes with the report id (`holtek.ts` lines 1-23). Vendor-defined, so `IHidOpener.OpenFeature` opens it. The M612 and M908 test reports show the same pair `0x000C:0x0001`, `0xFFA0:0x0001`.
- Read: `SET_FEATURE [02 F2 addrLo addrHi len 00…]` (len 1-8), then `GET_FEATURE` report 2 → `[02 08 addrLo base+addrHi len 00 FA FA data…]` (`holtek.ts` lines 92-132). `base` is `0x32` on the M612 and `0x60` on the M908 (`m908.ts` lines 37-38). No checksum, no delay; malformed frames stall.
- Mousy drops a reply whose address, length, base or `FA FA` fill does not match; the first read without a valid reply means the mouse is silent (status null).

## 3. Memory read

Shared map (`holtek.ts` lines 153-175, `drivers/redragon/hid.ts` lines 458-492):

| Address | Length | Meaning | Mousy |
|---|---|---|---|
| `0x002C` | 1 | Active profile 0-4 | which profile block to read; another value throws |
| `0x0042`, `0x0102`, `0x01B2`, `0x0262`, `0x0312` | 1 | Active DPI stage 0-4 of profile p (block base) | ActiveDpiStage |
| base + 2 + 6n | 5 | Stage n: `[enabled, x, xRange, y, yRange]` | DpiStages (X, Y), 5 stages |
| `0x0032` + 2p | 1 | Polling code `1000 / Hz`: `01` 1000, `02` 500, `04` 250, `08` 125 | PollingRateHz |

Per-model rows (`RedragonProtocol.Models`):

| Model | Id | Reply base | DPI codec | Limits |
|---|---|---|---|---|
| M612 Predator | `04D9:FC61` (OM `m612.ts` line 26) | `0x32` | RDCfg slider labels: position = code − 14 (range 0, positions 0-92) or code + 39 (range 1, 93-145); other codes 4000 DPI per 106 counts (`m612.ts` lines 50-106) | 500-8000, step 10 |
| M908 Impact | `04D9:FC4D` (OM `m908.ts` line 36; UID) | `0x60` | RDCfg model `0xCFF` table, `100 × (i + 2)` DPI, range 1 doubles; other codes 400 DPI per 9 counts (`m724.ts` lines 13-48) | 200-12400, step 100 |

Polling choices 125, 250, 500 and 1000 Hz. Not read: firmware (none in the protocol), battery (wired), lift-off (neither model has `liftOffAddress` in OM), buttons and lighting.

## 4. Never sent

Mousy sends only `F2` reads of 1-8 bytes inside `0x0000`-`0x04FF`, the range OM dumped read-only on the M908. **Never sent:** `F3` memory writes, `F1 02 <code>` commits (reload profile, DPI, lighting, polling), the `F5 00` / `F5 01` session bracket (a session left open hangs the interface until replug, `holtek.ts` lines 13-14), report 3 (RDCfg's 64-byte lighting push, `captures/redragon-m612/README.md`), and any macro or button write. Macros stay Blocked.

## 5. Top-100 models left out

| Row | Model | Reason |
|---|---|---|
| 66 | M602 (`04D9:FC38`, UID "M602-RGB") | No OM model row: its reply base and DPI codec are unknown, so a read would show wrong values. |
| 63 | M810 Pro (Taipan Pro) | No USB id in any source (OMA lists a driver name only). |
| 93 | M916 Pro | No USB id in any source (OMA lists a driver name only). |

## 6. Unknowns

- Both models are wired; OM tested one unit each. Other firmware revisions may answer with another reply base.
- The `enabled` byte of a stage slot is ignored, like OM: a disabled stage still shows its DPI.
- Whether RDCfg running at the same time interferes with Mousy's reads.
