# Terraria for R36S (unofficial)

Terraria 1.4.6.2 on the R36S (RK3326, Mali-G31, 1 GB RAM), started from PortMaster / EmulationStation.
This folder was built by `prepare.sh` from your own GOG copy. Unofficial, not affiliated with Re-Logic.

| Folder / file | What it is |
|---|---|
| `../Terraria.sh` | the launcher |
| `gamedata/` | your game data, plus `R36SImages/` (grouped copies of the textures: exFAT is slow with 14000 files in one folder) |
| `net8/` | bundled .NET 8 (`app/`) and the game precompiled for ARM (`dlls/`) |
| `libs/` | FNA3D, FAudio and an SDL3-over-SDL2 shim, built for the console |
| `astc/` | ASTC texture cache made from your files (do not share it) |
| `savedata/` | saves (players, worlds, `config.json`); `config.default.json` is copied there on first start |
| `log-net.txt`, `mem-net.txt` | log of the last run (FPS, memory) |

## Playing

- Start **Terraria** from the ports list. The menu appears after about 20 s.
- The PortMaster exit combo saves the world and closes the game cleanly.
- The first ~30 s in a world can stutter a little (textures and code warming up). The game learns which
  textures you use and preloads them in the menu on the next start (`savedata/preincarcare.txt`).

## Options (environment variables, set them in `Terraria.sh` before the game starts)

| Variable | Default | Effect |
|---|---|---|
| `R36S_SUNET` | 1 | 0 = no sound |
| `R36S_PREZ` | 1 | present frames on a separate thread (0 = like the original) |
| `R36S_SPLIT`, `R36S_MARGINE`, `R36S_LUMINA` | 1, 96, 14 | targets redrawn over several frames, smaller off-screen margin and lighting area |
| `R36S_GRUPARE` | 1 | sprites regrouped by texture (fewer GL draw calls) |
| `R36S_RETETE` | 1 | recipe list only recomputed when something changes |
| `R36S_IMAGINI` | 1 | textures read from `gamedata/R36SImages` |
| `R36S_SUNET_LENES` | 1 | sound effects loaded on first use |
| `R36S_JUCATORI` | 1 | empty player slots share one object (memory) |
| `R36S_INCALZIRE` | `net8/incalzire.txt` | methods compiled ahead on a background thread while in the menu (0 = no) |
| `R36S_PREINCARCARE` | `savedata/preincarcare.txt` | learned textures preloaded in the menu (0 = no) |
| `R36S_GCFUNDAL` | 1 | full garbage collections on a background thread (0 = blocking) |
| `R36S_GCPRAG` | 95 | RAM percentage above which the GC compacts with the game stopped (.NET default 90) |
| `R36S_STAGES` | 1 | per-stage timings in the log (0 = off) |
| `R36S_LENT` | 120 | frames slower than this many ms are logged (`R36S CADRU LENT`), 0 = off |

## If something goes wrong

- Black screen or instant exit: last lines of `log-net.txt` and `maps-net.txt`.
- No sound: look for `R36S sunet:` in the log; `R36S_SUNET=0` runs the game muted.
- Stutter: `swap=` in `mem-net.txt` (normally under ~200 MB) and `R36S CADRU LENT` lines in the log.

No overclock, no system changes: the launcher only turns on a temporary 1.5 GB zram swap and sets
`swappiness` to 100 while the game runs; both are restored on exit.
