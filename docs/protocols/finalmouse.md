# Finalmouse — HID configuration protocol (read-only in Mousy)

Desk study, 2026-12-19. No Finalmouse device was contacted. Mousy reads only; every write is refused (`FinalmouseCommandPolicy`, `FinalmouseDriver`).

## 1. Sources

| Short name | Reference | Version | License |
|---|---|---|---|
| OM | OpenMouse `mouse-protocol`, https://github.com/OpenMouse-Project/mouse-protocol: `src/finalmouse/index.ts`, `src/drivers/finalmouse/hid.ts`, `src/drivers/finalmouse/protocol.test.ts`, `docs/finalmouse-testing.md` | commit `69cc6b9d` (2026-12-16) | AGPL-3.0 (ported with attribution) |
| LH | linux-hardware.org, `361d:0100`, read 2026-12-19 | — | data |
| LRB | libratbag `data/devices/` | commit `f77322f9` | MIT; no Finalmouse entry |

OM ports xpanel's report framing, which FinalmousePollingRateSwitcher (https://github.com/xBambooz/FinalmousePollingRateSwitcher) verified on an Ultralight X (`docs/finalmouse-testing.md` lines 3-5). The Starlight X paths were read from xpanel 2.6.2's JavaScript with no hardware: **unverified** (`docs/finalmouse-testing.md` lines 17-22). No capture exists; Mousy's test vectors are OM's unit-test reports (`protocol.test.ts` lines 26-44, 163-164, 201).

## 2. Transport

- Vendor id `0x361D`. Collection: usage page `0xFF00` (usage `0x01` on the Ultralight X receiver; the Starlight X usage is not pinned down), `hid.ts` lines 65-79. Vendor-defined, so `IHidOpener.OpenReports` opens it; Mousy also requires 64-byte output reports.
- Output report, report id included: `[id, 02, 80 | command, 00, 0…]` for a request with no payload, 64 bytes (`index.ts` lines 503-512). Ultralight X: output `0x04`, input `0x05`. Starlight X: output `0x01`, input `0x02` (inferred by OM from xpanel, `index.ts` lines 6-12).
- Input report: `[id, innerLength, command, payloadLength, payload…]` (`index.ts` lines 515-524).
- Command 96 "wake/all" makes the mouse send its status as a burst of input reports (`hid.ts` lines 147-170). Mousy's report transport returns one reply per request, so Mousy sends one wake/all per field and keeps the report it needs (`shortcut:` comment in `FinalmouseDriver`). Timeout 1 s per request; no DPI reply means the mouse is asleep (status null).

## 3. Commands read

| Request | Reply cmd | Payload | Mousy | Source |
|---|---|---|---|---|
| 96 wake/all | 3 (ULX), 16 (SLX) | DPI u16 LE | DpiStages (one stage, X = Y) | `index.ts` lines 532-538 |
| 96 | 4 (ULX), 17 (SLX) | polling Hz u16 LE | PollingRateHz | `index.ts` lines 539-543 |
| 96 | 38, else 5 | 38: state of charge %; 5: battery mV, xpanel's curve | Battery.Percent | `index.ts` lines 544-550, 586-592, 657-673; `hid.ts` line 202 |
| 96 | 37 | `01` charging | Battery.IsCharging | `index.ts` line 585 |
| 96 | 12 | ASCII, NUL terminated | Firmware (mouse) | `index.ts` line 552 |
| 96 (ULX only) | 18 | `01` on | MotionSync | `index.ts` line 555 |
| 21 lift-off (ULX only) | 21 | `01` 1 mm, `02` 2 mm | LiftOffDistance 10 / 20 | `index.ts` line 557; `hid.ts` lines 281-285 |

Limits: DPI 50-26000 step 1 (`hid.ts` lines 37-38). Ultralight X polling 500-8000 Hz (`hid.ts` line 36); Starlight X none (PerfectPolling is fixed, and Motion Sync is not a user setting there: `docs/finalmouse-testing.md` lines 32-38).

## 4. Never sent

Mousy sends only `(04, 96)`, `(04, 21)` and `(01, 96)` with no payload. **Never sent:** every setter (16 DPI, 17 polling, 18 Motion Sync, 20 dongle LED, 21 with a payload, 23-26, 31 click mode, 53-55 TMR, 57-63 profiles and LEDs), 1 nRF reset and 8 LPC reboot, 27/28/60 TMR calibration, 29/30 TMR live stream, 40-42 pairing, 48/49 firmware update (FOTA) and 50 OTP (`docs/finalmouse-testing.md` lines 55-56), and every dongle report `0x02` (including the read 10 dongle info, which Mousy has no use for).

## 5. Ids

- In the catalog: none (section 5.1). `FinalmouseProtocol.Models` keeps the codec of each id below; with no catalog row, `MouseDrivers` never builds a driver.
- Left out: Ultralight X on its cable `0x0102` (OM `index.ts` line 62): OM's driver does not claim it (`hid.ts` lines 65-70), so its collection is unknown.
- Not in the catalog (no id in any source): Starlight-12 (row 40; OMA puts it on `0100`, unconfirmed), Ultralight 2, Starlight Pro and Air58 Ninja (rows 54, 86, 92), which have no open driver.

### 5.1 Waiting for proof

User rule (2026-12-20): an id enters Mousy's catalog only with a hardware test record or a capture for that id. OM records none for Finalmouse: `docs/finalmouse-testing.md` is a test checklist for the Ultralight X (its framing is credited to another project) and marks every Starlight X path "unverified on hardware" (lines 17-23); OM has no Finalmouse capture.

| PID | Name | Id source |
|---|---|---|
| `0x0100` | Ultralight X receiver (8K) | OM `index.ts` line 61; LH `361d:0100` |
| `0x0300` | Starlight X receiver | OM `index.ts` lines 57-58 |
| `0x0301` | Starlight X receiver | OM `index.ts` lines 57-58 |
| `0x0310` | Starlight X on its cable | OM `index.ts` lines 59-60 |
| `0x0311` | Starlight X on its cable | OM `index.ts` lines 59-60 |

## 6. Unknowns

- Every Starlight X detail: report ids, whether wake/all alone (without OM's profile request 57) starts the burst, which battery reply it sends.
- Whether the Ultralight X receiver keeps both reports `0x02` and `0x04` on one collection with 64-byte output reports, as Mousy assumes.
- Whether xpanel running at the same time takes the replies.
