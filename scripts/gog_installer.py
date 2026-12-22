#!/usr/bin/env python3
"""Reads a GOG Linux installer (.sh) WITHOUT executing it.

GOG Linux installers are a makeself shell script (MojoSetup) followed by a ZIP archive that holds the
game under data/noarch/game/ and a small data/noarch/gameinfo text file (name, version, ...).
Python's zipfile reads such a ZIP even with the script in front of it.

  gog_installer.py info    <installer.sh>          print facts as key=value lines (no game data)
  gog_installer.py extract <installer.sh> <dest>   extract data/noarch/game/ to <dest>/game and gameinfo to <dest>/gameinfo
Exit code 0 = ok, 1 = not a usable installer (the message says why).
"""
import os, stat, sys, zipfile, hashlib, shutil

GAME = "data/noarch/game/"
INFO = "data/noarch/gameinfo"


def fail(msg):
    print("ERROR: " + msg, file=sys.stderr)
    sys.exit(1)


def open_installer(path):
    if not os.path.isfile(path):
        fail("not a file: " + path)
    with open(path, "rb") as f:
        head = f.read(64 * 1024)
    if not head.startswith(b"#!/bin/sh") and not head.startswith(b"#!/bin/bash"):
        fail("not a GOG Linux installer: it does not start with a shell script header")
    if b"offset=" not in head or b"filesizes=" not in head:
        fail("not a GOG Linux installer: no makeself header (offset=/filesizes=)")
    try:
        z = zipfile.ZipFile(path)
    except zipfile.BadZipFile as e:
        fail("installer is damaged or incomplete: no readable ZIP archive at the end (" + str(e) + ")")
    names = z.namelist()
    if GAME + "Terraria.exe" not in names:
        fail("the installer does not contain " + GAME + "Terraria.exe (is this the Terraria installer?)")
    return z


def safe_members(z):
    """Only regular files and folders under data/noarch/game/ or the gameinfo file; no absolute paths, '..' or symlinks."""
    out = []
    for i in z.infolist():
        n = i.filename
        if not (n.startswith(GAME) or n == INFO):
            continue
        parts = n.split("/")
        if n.startswith("/") or ".." in parts or "\\" in n:
            fail("unsafe path inside the installer: " + n)
        mode = (i.external_attr >> 16) & 0xFFFF
        if stat.S_ISLNK(mode):
            fail("symbolic link inside the installer (not supported): " + n)
        out.append(i)
    return out


def gameinfo(z):
    try:
        lines = z.read(INFO).decode("utf-8", "replace").splitlines()
    except KeyError:
        return []
    return [l.strip() for l in lines]


def cmd_info(path):
    z = open_installer(path)
    members = safe_members(z)
    files = [m for m in members if not m.is_dir() and m.filename.startswith(GAME)]
    gi = gameinfo(z)
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    print("installer_size=%d" % os.path.getsize(path))
    print("installer_sha256=" + h.hexdigest())
    print("gameinfo_name=" + (gi[0] if len(gi) > 0 else "(missing)"))
    print("gameinfo_version=" + (gi[1] if len(gi) > 1 else "(missing)"))
    print("game_files=%d" % len(files))
    print("game_bytes=%d" % sum(m.file_size for m in files))
    bad = z.testzip()
    print("zip_crc=" + ("ok" if bad is None else "BAD " + bad))
    return 0 if bad is None else 1


def cmd_extract(path, dest):
    z = open_installer(path)
    members = safe_members(z)
    bad = z.testzip()
    if bad is not None:
        fail("installer is damaged: CRC error in " + bad)
    need = sum(m.file_size for m in members)
    free = shutil.disk_usage(os.path.dirname(os.path.abspath(dest)) or ".").free
    if free < need + (256 << 20):
        fail("not enough free space to extract: need %d MB, have %d MB" % (need >> 20, free >> 20))
    if os.path.exists(dest):
        fail("destination already exists: " + dest)
    tmp = dest + ".part"
    if os.path.exists(tmp):
        shutil.rmtree(tmp)
    os.makedirs(tmp)
    try:
        for m in members:
            rel = "gameinfo" if m.filename == INFO else "game/" + m.filename[len(GAME):]
            target = os.path.join(tmp, rel)
            if m.is_dir():
                os.makedirs(target, exist_ok=True)
                continue
            os.makedirs(os.path.dirname(target), exist_ok=True)
            with z.open(m) as src, open(target, "wb") as dst:
                shutil.copyfileobj(src, dst, 1 << 20)
            mode = (m.external_attr >> 16) & 0o777
            if mode:
                os.chmod(target, mode | 0o600)
        os.rename(tmp, dest)
    except BaseException:
        shutil.rmtree(tmp, ignore_errors=True)
        raise
    print("extracted %d entries to %s" % (len(members), dest))
    return 0


if __name__ == "__main__":
    if len(sys.argv) == 3 and sys.argv[1] == "info":
        sys.exit(cmd_info(sys.argv[2]))
    if len(sys.argv) == 4 and sys.argv[1] == "extract":
        sys.exit(cmd_extract(sys.argv[2], sys.argv[3]))
    print(__doc__, file=sys.stderr)
    sys.exit(2)
