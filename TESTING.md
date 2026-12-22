# Testing with a real GOG copy

The port was developed with a Steam copy. Nobody has run `prepare.sh` on real GOG files yet.
If you own **Terraria on GOG, Linux, version 1.4.6.2**, these steps tell us whether it works.
Step 1 needs no console and changes nothing.

## 1. Check only (no console needed)

You need a Linux PC with `podman` (or `docker`), `python3` and `git`.

```sh
git clone https://github.com/albertoal92/terraria-r36s-unofficial && cd terraria-r36s-unofficial
./build.sh
./prepare.sh --check /path/to/terraria_*.sh      # the GOG offline installer
#   or: ./prepare.sh --check "/path/to/GOG Games/Terraria/game"
```

- The installer is read as an archive. It is **never executed**, and nothing in your game folder is changed.
- This writes `report.txt`. It contains the game version, names, sizes and SHA-256 hashes of the important
  files, and which patches matched. It contains no game files, no personal paths and no user names.
  Read it before you send it.

Please open an issue at https://github.com/albertoal92/terraria-r36s-unofficial/issues with:

- `report.txt`;
- the last ~20 lines printed by `prepare.sh`;
- where your copy came from (offline installer file name, or GOG Galaxy / Heroic / other).

## 2. Full build (optional, ~1.5 GB of free space for the result)

```sh
./prepare.sh /path/to/terraria_*.sh
```

If it ends with `DONE`, copy `dist/Terraria.sh` and `dist/terraria/` to `ports/` on the SD card.
If it stops, send the output.

## 3. On the console (optional)

1. Start **Terraria** from Ports. The menu should appear after about 20 s.
2. Make a Small world and play for 5–10 minutes.
3. Leave with the PortMaster exit combo. The world should be saved.
4. Put the card in the PC and send `ports/terraria/log-net.txt` and `ports/terraria/mem-net.txt`.
   They contain timings and memory figures, not game data.

Also tell us your firmware (ArkOS, dArkOS, ROCKNIX, ...) and your device (R36S or a clone).

## What "works" means

- `--check` reports `social_client=None` and every patch is `ok`.
- The menu appears, a world loads, there is sound, and the world saves on exit.
- The FPS lines in `log-net.txt` show roughly 35–50 FPS in a Small world.
