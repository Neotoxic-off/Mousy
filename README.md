<p align="center"><img src="src/Mousy.Desktop/Assets/Square150x150Logo.scale-200.png" width="128" alt="Mousy logo"></p>

# Mousy

🐭 Mousy is an open-source Windows app that reads and configures gaming mice and keyboards from many brands (DPI, polling rate, sensor settings, button remaps, battery) from a single bento-style window, tray menu and widget, without the vendors' own software.

![Home: each device is a bento block with its battery, receiver, DPI stages and polling rate](docs/screenshots/home.png)

| Mouse page | Sensor settings |
|---|---|
| ![Mouse page: onboard profiles, polling rate and DPI stages](docs/screenshots/mouse-page.png) | ![Sensor settings: lift-off distance, motion sync, debounce and more](docs/screenshots/mouse-settings.png) |

## Features

- **One app for every brand.** Mousy detects each supported mouse, receiver and keyboard and shows it as a tile on the home page.
- **Live status.** Battery level and charging state update by themselves, and devices appear or disappear as you plug them in.
- **Mouse settings.** DPI stages, polling rate, lift-off distance, debounce, motion sync, angle snapping, ripple control, sleep timeout and more, as sliders, toggles and segmented buttons. A change is sent at once, with no Apply button.
- **Onboard profiles and button remap.** Switch or rename the active profile, and choose what each button does.
- **Tray menu and Windows widget.** See the battery and switch a DPI stage or polling rate in one click. Windows notifies you when a mouse battery falls to 20%.
- **Safe by design.** Every command goes through one allowlist per device. Firmware, bootloader and factory-reset commands are not in the code. A device not yet tested on real hardware is read-only.

## Supported devices

| Brand | Models | State |
|---|---|---|
| WLMOUSE | Beast Miao (8K receiver, wired) | Read and write, validated on real hardware |
| WLMOUSE | Other Beast models and receivers | Read-only until validated |
| Lamzu | Maya, Maya X, Inca, Thorn, Atlantis Mini, Tachi, Paro Aurora, 54H20 and LM20 models and receivers | Read-only until validated |
| CRDRAKO, Attack Shark, RAWM, Vancer | KO-ONE receiver, R5 Ultra, R6, R8, Leviathan V4 GT, Akitsu (CompX, like WLMOUSE) | Read-only until validated |
| Razer | 23 models of the top 100 (DeathAdder, Viper, Basilisk, ...) | Read-only until validated |
| Logitech | HID++ 2.0 mice (PRO, Superlight, G502, G703, G903, G203) and Lightspeed receivers | Read-only until validated |
| VAXEE | XE, AX, E1, NP-01, NP-01S and receivers | Read-only until validated |
| Pulsar, VXE, G-Wolves | X2 CrazyLight, Dragonfly R1 SE+, Hati-S Plus and receivers | Read-only until validated |
| Redragon | M612 Predator, M908 Impact | Read-only until validated |
| Finalmouse | UltralightX, Starlight X | Read-only until validated |
| SteelSeries | Aerox 3/5/9 Wireless, Prime Wireless, Prime Mini Wireless, Rival 3, Rival 3 Wireless (battery or firmware; DPI and polling are write-only) | Read-only until validated |
| Keychron | M, G, LM and BM mice on the cable (56 ids, Launcher "8k" protocol) | Read-only until validated |
| ASUS | ROG Gladius, Harpe Ace, Chakram, Keris, Spatha X, Strix Impact/Carry, Pugio, Buzzard and TUF Gaming mice (35 ids; not the Omni receiver) | Read-only until validated |
| HyperX | Pulsefire Haste 2 S, Pulsefire Haste 2 Wireless (cable and receiver) | Read-only until validated |
| Glorious | Model O Eternal | Read-only until validated |
| Ninjutso | Sora V2 receivers | Read-only until validated |
| Endgame Gear | OP1 8K v2 | Read-only until validated |
| Endgame Gear | KB65HE keyboard | Detected; protocol not decoded yet |

The full list, with a state for every feature, is on the app's **Supported devices** page. The protocol notes live in [docs/protocols](docs/protocols).

## Requirements

- Windows 10 version 2004 (build 19041) or later. The widget needs Windows 11.
- To build: the .NET SDK set in [global.json](global.json) (10.0.401 or a later feature band) and the Windows App SDK workload of Visual Studio 2022 or later.

## Build and run

```powershell
dotnet build Mousy.slnx
dotnet test --solution Mousy.slnx
cd src/Mousy.Desktop
dotnet run
```

`Mousy.Desktop` is a packaged (MSIX) WinUI 3 app; `dotnet run` registers and starts it.

## Project layout

| Folder | Content |
|---|---|
| `src/Mousy.Core` | Device catalog, protocols, command policies and pure logic. No Windows dependency. |
| `src/Mousy.Desktop` | WinUI 3 app: windows, tray menu, widget provider and HID access through hid.dll. |
| `tests/Mousy.Core.Tests` | xUnit tests of the core. |
| `docs/protocols` | One note per vendor protocol, with its sources. |

## Adding a device

A model that speaks a protocol Mousy already knows is one row in the device catalog (`src/Mousy.Core/DeviceCatalog.*.cs`). A new protocol is a new family (`IMouseFamily`) with its own driver and command policy. Every new device starts read-only. Its settings become editable only after each one has been written, read back and restored on the real device.

## Credits

Most protocol knowledge (WLMOUSE, Lamzu, VAXEE, Pulsar/VXE/G-Wolves, Redragon, Finalmouse, Glorious, Ninjutso, Endgame Gear OP1, ASUS, HyperX) comes from [OpenMouse](https://github.com/OpenMouse-Project/openmouse) (AGPL-3.0). The other protocol notes cite their sources in [docs/protocols](docs/protocols).

Mousy is not affiliated with any of the brands it supports. Product names are trademarks of their owners.

## License

[AGPL-3.0](LICENSE)
