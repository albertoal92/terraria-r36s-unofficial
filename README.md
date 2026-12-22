# terraria-r36s

Unofficial port of **Terraria 1.4.6.2 (GOG, Linux)** to the **R36S** handheld (RK3326, Mali-G31, 1 GB RAM), launched through PortMaster.
This port is not published, reviewed or supported by PortMaster.

> **GOG build: not tested on real GOG files yet. Testers wanted.**
> Everything here was developed and measured with a Steam copy of the game, which cannot be published
> (it needs the Steam client). The GOG path has only been tested with a *simulated* installer.
> If you own Terraria on GOG, please follow [TESTING.md](TESTING.md) and report back.

- Unofficial. Not affiliated with, endorsed by or connected to Re-Logic or GOG. Terraria is © Re-Logic.
- **No game files are included.** You need your own copy of Terraria for Linux from GOG, version 1.4.6.2.
- Made with the help of AI (Claude, by Anthropic): code, patches and documentation were written in a long
  human + AI session and tested on a real R36S.

## Results on a real R36S

Measured on the developer's R36S (dArkOSRE) with a port folder made by `prepare.sh` from a **package that
simulates the GOG installer** (built from the developer's own Steam copy; real GOG files have not been tested),
Small world, sound on, second start:

| | Result |
|---|---|
| FPS in the world | median ~46, 10th percentile ~40, minimum 24 |
| Menu after start | ~19 s |
| Entering a world | ~40 s |
| Exit with the PortMaster combo | world saved, clean exit |

An earlier build of the same port ran a 33-minute session with no crash and the world saved on exit.

How: the game runs on a bundled .NET 8 (precompiled for ARM) instead of Mono, textures are converted
to ASTC once on your PC, FNA/FNA3D/FAudio are rebuilt for SDL2 and patched for the Mali GPU, and a
small set of patches to `Terraria.exe` reduces CPU work on the console. Details in `src/hook/R36SHook.cs`
and `src/tools/HookPatch.cs`.

## How it works

1. **`./build.sh`** builds everything that does *not* come from the game, from public sources, inside containers:
   FNA 26.03 + our patches, FNA3D/FAudio for aarch64, an SDL3-over-SDL2 shim, the .NET 8 host,
   and the Mono.Cecil tools. No game file is read.
2. **`./prepare.sh <gog_terraria_*.sh | game folder>`** reads *your* game (the installer is opened as an archive,
   never executed), checks the version and every patch point, and builds the port folder in `./dist`:
   patched and precompiled game code, your game data, and an ASTC texture cache made from your files.
3. Copy `dist/Terraria.sh` and `dist/terraria/` to `ports/` on the SD card.

`prepare.sh` refuses to run on anything else than Terraria 1.4.6.2 for GOG:
the Steam version, other versions, missing files and damaged installers all stop with a message,
before anything is written. Every patch looks for an exact code pattern and stops if it is not found.
The Steam version is recognised by how `Terraria.exe` itself starts (its social client: Steam is refused,
anything other than None is refused), and a folder inside a Steam library (`steamapps`) is refused.
Steam-named files such as `steam_appid.txt` are only noted in the report: a GOG copy may contain them too.

## Requirements

- A Linux PC (x86_64) with `podman` (or `docker`: `CONTAINER=docker`), `python3`, `git`,
  network access for `build.sh` (sources, container images, NuGet), ~10 GB free disk.
- Terraria for Linux from GOG, **1.4.6.2**: the offline installer (`terraria_*.sh`) or an installed copy.
- An R36S (or clone with RK3326) with PortMaster. Tested on dArkOSRE; other firmwares untested.

## Usage

```sh
git clone https://github.com/albertoal92/terraria-r36s-unofficial && cd terraria-r36s-unofficial
./build.sh                                   # needs network; downloads sources and container images
./prepare.sh --check ~/Downloads/terraria_*.sh   # optional: changes nothing, writes report.txt
./prepare.sh ~/Downloads/terraria_*.sh       # builds ./dist (~1.4 GB)
```

Then copy `dist/Terraria.sh` and the folder `dist/terraria/` into `ports/` on the card
(the `EASYROMS` partition) and start **Terraria** from the Ports list.
Saves live in `ports/terraria/savedata/`. Options and troubleshooting: `port/terraria/README.md`
(also copied into the port folder).

## Repository layout

| Path | Content |
|---|---|
| `build.sh`, `prepare.sh` | the two entry points |
| `patches/` | our changes to FNA, FNA3D and FAudio (applied to pinned upstream commits) |
| `src/hook/` | `R36SHook.cs`: code added to the game (performance, memory, console fixes) |
| `src/tools/` | Mono.Cecil tools: patch `Terraria.exe`, extract its embedded libraries, convert textures |
| `src/host/`, `src/swf/` | .NET 8 host and empty Windows.Forms stand-ins |
| `src/native/` | SDL3 shim and the signal guard (`libr36ssig.so`) |
| `scripts/` | GOG installer reader, font trimming, texture folders, ASTC encoding |
| `port/` | launcher, PortMaster metadata, default config |
| `containers/` | build images (Debian trixie) |
| `licenses/` | licenses of third-party components |

## Legal

- Our code is MIT licensed ([LICENSE](LICENSE)). Third-party components keep their own licenses
  ([licenses/](licenses/README.md)): FNA (Ms-PL), FNA3D/FAudio/MojoShader/SDL2-CS (zlib), .NET runtime (MIT), Mono.Cecil (MIT), ...
- No Terraria file, texture, sound or code is in this repository, and none is downloaded by it.
  The ASTC cache and the patched game made by `prepare.sh` come from *your* files: keep them for yourself.
- There is no patch or option to bypass Steam: the Steam build of `Terraria.exe` is detected and refused, and no patch changes its social client.
- Please buy Terraria. GOG sells it DRM-free.

## Support

Donations are optional and only say thanks for the work on the code. They do not buy anything:
not the game, not access, not support. Everything here stays free.

- PayPal: https://paypal.me/albertoal22
