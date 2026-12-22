#!/bin/bash
# prepare.sh: builds the R36S port folder from YOUR OWN GOG copy of Terraria for Linux, version 1.4.6.2.
#
#   ./prepare.sh [options] <gog_terraria_*.sh | game folder>
#
#   The input is the GOG Linux installer (.sh, read as an archive, never executed) or a folder that already holds
#   the game (the "game" folder of a GOG install, or an extracted installer with data/noarch/game/ inside).
#   The input is only read. Everything is checked before anything is written.
#
#   --check         change nothing: inspect the game, test every patch on a scratch copy, write report.txt
#   --report FILE   where --check writes its report (default ./report.txt)
#   --out DIR       output folder (default ./dist): DIR/Terraria.sh + DIR/terraria/ go to ports/ on the SD card
#   --work DIR      scratch folder (default ./work), removed at the end unless --keep-work
#   --min-free MB   free space required (default 6000)
#
# Needs ./build.sh first, podman (or docker: CONTAINER=docker) and python3.
# GOG build: not tested on real GOG files yet (see TESTING.md).
set -euo pipefail
cd "$(dirname "$0")"
ROOT=$PWD
B=$ROOT/build
WANT_VERSION=1.4.6.2
DOTNET_IMAGE=mcr.microsoft.com/dotnet/sdk:8.0

die() { echo "ERROR: $*" >&2; exit 1; }
step() { echo; echo "== $*"; }

CHECK=0; OUT=$ROOT/dist; WORK=$ROOT/work; KEEP=0; REPORT=$ROOT/report.txt; MINFREE=6000; INPUT=""
while [ $# -gt 0 ]; do
  case "$1" in
    --check) CHECK=1 ;;
    --report) REPORT=$(realpath -m "$2"); shift ;;
    --out) OUT=$(realpath -m "$2"); shift ;;
    --work) WORK=$(realpath -m "$2"); shift ;;
    --keep-work) KEEP=1 ;;
    --min-free) MINFREE=$2; shift ;;
    -h|--help) sed -n '2,19p' "$0"; exit 0 ;;
    -*) die "unknown option $1 (see --help)" ;;
    *) [ -z "$INPUT" ] || die "only one input is allowed"; INPUT=$1 ;;
  esac
  shift
done
[ -n "$INPUT" ] || die "no input given. Usage: ./prepare.sh [--check] <gog_terraria_*.sh | game folder>"
[ -e "$INPUT" ] || die "input not found: $INPUT"
INPUT=$(realpath "$INPUT")
command -v python3 >/dev/null || die "python3 is required"
RT=${CONTAINER:-}
if [ -z "$RT" ]; then RT=$(command -v podman || command -v docker || true); fi
[ -n "$RT" ] || die "podman or docker is required"
for f in fna/FNA.dll tools/HookPatch.exe tools/ProfPatch.exe tools/ExtractRes.exe tools/XnbTex.exe tools/Inspect.exe tools/Mono.Cecil.dll \
         native/libFNA3D.so.0 native/libFAudio.so.0 native/libSDL3.so.0 native/libr36ssig.so net8/app/TerrariaHost net8/System.Windows.Forms.dll; do
  [ -e "$B/$f" ] || die "build/$f is missing: run ./build.sh first"
done
ls -d "$B"/nuget/packages/microsoft.netcore.app.crossgen2.linux-x64/*/tools >/dev/null 2>&1 || die "crossgen2 missing from build/nuget: run ./build.sh first"
if [ "$CHECK" = 0 ] && [ -e "$OUT" ] && [ -n "$(ls -A "$OUT" 2>/dev/null)" ]; then die "output folder is not empty: $OUT (remove it or use --out)"; fi
[ -e "$WORK" ] && die "scratch folder already exists: $WORK (remove it or use --work)"
case "$WORK/" in "$INPUT"/*) die "the scratch folder must not be inside the input";; esac
case "$OUT/" in "$INPUT"/*) die "the output folder must not be inside the input";; esac

# free space: scratch + output (same filesystem -> both on one disk)
free_mb() { local d=$1; while [ ! -d "$d" ]; do d=$(dirname "$d"); done; df -Pm "$d" | awk 'NR==2{print $4}'; }
FW=$(free_mb "$WORK"); FO=$(free_mb "$OUT")
[ "$FW" -ge "$MINFREE" ] || die "not enough free space for the scratch folder: ${FW} MB free, ${MINFREE} MB needed ($(dirname "$WORK"))"
[ "$CHECK" = 1 ] || [ "$FO" -ge 2500 ] || die "not enough free space for the output: ${FO} MB free, 2500 MB needed"

cleanup() { if [ "$KEEP" = 0 ] && [ -d "$WORK" ]; then rm -rf "${WORK:?}"; fi; [ -d "$OUT.part" ] && rm -rf "${OUT:?}.part"; return 0; }
trap cleanup EXIT
mkdir -p "$WORK"
RUN=("$RT" run --rm --security-opt label=disable --network none -v "$B":/b:ro -v "$ROOT/src":/s:ro -v "$ROOT/scripts":/sc:ro -v "$WORK":/w)

REP=$WORK/report.txt; : > "$REP"
rep() { echo "$1" >> "$REP"; }
FAILS=0
problem() { echo "PROBLEM: $*" >&2; rep "problem=$*"; FAILS=$((FAILS+1)); [ "$CHECK" = 1 ] || exit 1; }

step "input"
rep "prepare_version=1"
rep "check_date=$(date -u +%Y-%m-%d)"
GAMEINFO=""
if [ -f "$INPUT" ]; then
  rep "input=installer"
  if ! python3 "$ROOT/scripts/gog_installer.py" info "$INPUT" | tee -a "$REP" | grep -E "gameinfo|zip_crc|game_files"; then
    BAD=$(sed -n 's/^zip_crc=BAD //p' "$REP" | head -1)
    [ -z "$BAD" ] || die "the installer is damaged (CRC error in '$BAD'). Download it again from GOG and compare its checksum"
    die "the installer cannot be read (see the message above)"
  fi
  grep -q "^zip_crc=ok" "$REP" || die "the installer is damaged (CRC check failed). Download it again from GOG"
  python3 "$ROOT/scripts/gog_installer.py" extract "$INPUT" "$WORK/extract" >/dev/null || die "extraction failed"
  GAME=$WORK/extract/game; GAMEINFO=$WORK/extract/gameinfo
elif [ -d "$INPUT" ]; then
  rep "input=folder"
  if [ -f "$INPUT/data/noarch/game/Terraria.exe" ]; then GAME=$INPUT/data/noarch/game; GAMEINFO=$INPUT/data/noarch/gameinfo
  elif [ -f "$INPUT/Terraria.exe" ]; then GAME=$INPUT; [ -f "$INPUT/../gameinfo" ] && GAMEINFO=$INPUT/../gameinfo
  elif [ -f "$INPUT/game/Terraria.exe" ]; then GAME=$INPUT/game; [ -f "$INPUT/gameinfo" ] && GAMEINFO=$INPUT/gameinfo
  else die "no Terraria.exe in $INPUT (give the GOG installer or the game folder)"; fi
else die "input is neither a file nor a folder: $INPUT"; fi
if [ -n "$GAMEINFO" ] && [ -f "$GAMEINFO" ] && [ ! -f "$INPUT" ]; then
  rep "gameinfo_name=$(sed -n 1p "$GAMEINFO" | tr -d '\r')"; rep "gameinfo_version=$(sed -n 2p "$GAMEINFO" | tr -d '\r')"
  echo "gameinfo: $(sed -n 1p "$GAMEINFO" | tr -d '\r') $(sed -n 2p "$GAMEINFO" | tr -d '\r')"
elif [ ! -f "$INPUT" ]; then rep "gameinfo=missing"; fi
GIV=$(sed -n 's/^gameinfo_version=//p' "$REP" | head -1)
if [ -n "$GIV" ] && [ "${GIV#*"$WANT_VERSION"}" = "$GIV" ]; then
  echo "NOTE: gameinfo says version '$GIV'; the version inside Terraria.exe is checked next and decides"; rep "note=gameinfo version is not $WANT_VERSION"
fi

step "structure"
# Steam-named files alone decide nothing (a GOG copy can contain them): only noted. What decides is social_client inside
# Terraria.exe (checked below). A folder inside a Steam library (/steamapps/) is refused.
STEAM=""
for f in steam_appid.txt installscript.vdf lib64/libsteam_api.so lib/libsteam_api.so; do [ -e "$GAME/$f" ] && STEAM="$STEAM $f"; done
rep "steam_named_files=${STEAM:- none}"
[ -z "$STEAM" ] || { echo "NOTE: Steam-named files found (${STEAM# }); they are not used. The check of Terraria.exe below decides"; rep "note=Steam-named files present (not used; Terraria.exe decides)"; }
case "$INPUT" in */steamapps/*) problem "the input is inside a Steam library (/steamapps/). Only the GOG version is supported; the Steam version needs the Steam client and is not supported here";; esac
MISSING=""
for f in Terraria.exe FNA.dll Content/Images Content/Fonts "Content/Wave Bank.xwb" "Content/Sound Bank.xsb" Content/TerrariaMusic.xgs \
         Content/Fonts/Combat_Crit.xnb Content/Fonts/Combat_Text.xnb Content/Fonts/Death_Text.xnb Content/Fonts/Item_Stack.xnb Content/Fonts/Mouse_Text.xnb; do
  [ -e "$GAME/$f" ] || MISSING="$MISSING '$f'"
done
NIMG=$(find "$GAME/Content/Images" -name '*.xnb' 2>/dev/null | wc -l)
rep "images_xnb=$NIMG"
[ -z "$MISSING" ] || problem "game files missing:$MISSING"
[ "$NIMG" -ge 10000 ] || problem "only $NIMG textures in Content/Images (expected about 15000): incomplete copy?"
echo "files: ok ($NIMG textures)"

step "version and code (read-only)"
"${RUN[@]}" -v "$GAME":/game:ro terraria-r36s-tools mono /b/tools/Inspect.exe /game/Terraria.exe /game/FNA.dll > "$WORK/inspect.txt" 2>&1 || true
grep -v "^embedded_dll" "$WORK/inspect.txt" || true
cat "$WORK/inspect.txt" >> "$REP"
VER=$(sed -n 's/^terraria_version=//p' "$WORK/inspect.txt")
SOC=$(sed -n 's/^social_client=//p' "$WORK/inspect.txt")
[ "$VER" = "$WANT_VERSION" ] || problem "Terraria.exe is version '${VER:-unreadable}', only $WANT_VERSION is supported"
case "$SOC" in
  None) ;;
  Steam) problem "Terraria.exe is the Steam build (it starts Steam on the client). Only the GOG build is supported" ;;
  *) problem "could not recognise how this Terraria.exe starts ($SOC); please send report.txt (prepare.sh --check)" ;;
esac

step "patches (on a scratch copy)"
mkdir -p "$WORK/dlls" "$WORK/il"
set +e
"${RUN[@]}" -v "$GAME":/game:ro terraria-r36s-tools bash -c '
  set -o pipefail; cd /w
  mono /b/tools/ExtractRes.exe /game/Terraria.exe /w/dlls || exit 11
  mono /b/tools/ProfPatch.exe /game/Terraria.exe /b/fna/FNA.dll /w/dlls /w/prof.exe || exit 12
  mono /b/tools/HookPatch.exe public /w/dlls:/game:/b/fna /w/prof.exe /w/pub.exe || exit 13
  mcs -nologo -optimize+ -target:library -out:/w/dlls/R36SHook.dll -r:/w/pub.exe -r:/b/fna/FNA.dll -r:/w/dlls/ReLogic.dll /s/hook/R36SHook.cs || exit 14
  mono /b/tools/HookPatch.exe hook /w/dlls:/game:/b/fna /w/pub.exe /w/il/Terraria.exe /w/dlls/R36SHook.dll || exit 15
' > "$WORK/patch.log" 2>&1
PRC=$?
set -e
cat "$WORK/patch.log"
grep -E "^\s+(ok|FAIL) " "$WORK/patch.log" | sed -E 's/^\s+(ok|FAIL)\s+/patch_\1=/' >> "$REP" || true
case $PRC in
  0) rep "patches=all ok" ;;
  11) problem "could not extract the libraries embedded in Terraria.exe" ;;
  12) problem "the frame timer patch (ProfPatch) does not match this Terraria.exe" ;;
  13|15) problem "one or more hook patch points do not match this Terraria.exe (see FAIL lines above)" ;;
  14) problem "R36SHook does not compile against this Terraria.exe (a member it uses is missing)" ;;
  *) problem "patch step failed (code $PRC)" ;;
esac

if [ "$CHECK" = 1 ]; then
  step "report"
  # sizes and hashes of the important files (names relative to the game folder; no file contents)
  ( cd "$GAME" && for f in Terraria.exe FNA.dll FNA.dll.config "Content/Wave Bank.xwb" "Content/Sound Bank.xsb" Content/TerrariaMusic.xgs Content/Fonts/*.xnb lib64/*; do
      [ -f "$f" ] && echo "file=$f $(stat -c %s "$f") $(sha256sum "$f" | cut -c1-64)"; done
    echo "images_manifest_sha256=$(find Content/Images -name '*.xnb' -type f -print0 | sort -z | xargs -0 sha256sum | sha256sum | cut -c1-64)"
    echo "images_bytes=$(find Content/Images -name '*.xnb' -type f -printf '%s\n' | awk '{s+=$1} END{print s}')"
    echo "top_level=$(ls -1 | tr '\n' ' ')" ) >> "$REP"
  rep "result=$([ $FAILS = 0 ] && echo 'all checks passed' || echo "$FAILS problem(s)")"
  # never leak local paths or the user name into the report
  for s in "$INPUT" "$ROOT" "$HOME"; do   # paths: anywhere
    [ -n "$s" ] && grep -qF -- "$s" "$REP" && sed -i "s#$(printf '%s' "$s" | sed 's/[]#\\&.*^$[]/\\&/g')#<removed>#g" "$REP"
  done
  for s in "${USER:-}" "$(id -un)"; do     # user name: whole words only (never inside a hash)
    [ -n "$s" ] && sed -i "s#\\<$(printf '%s' "$s" | sed 's/[]#\\&.*^$[]/\\&/g')\\>#<removed>#g" "$REP"
  done
  cp "$REP" "$REPORT"
  echo "report written: $REPORT"
  [ $FAILS = 0 ] && { echo "RESULT: all checks passed (nothing was changed)"; exit 0; }
  echo "RESULT: $FAILS problem(s) found (nothing was changed); please share report.txt"; exit 1
fi

# ---------------------------------------------------------------- full build of the port folder
P=$OUT.part
rm -rf "${P:?}"; mkdir -p "$P/terraria/net8/dlls" "$P/terraria/libs" "$P/terraria/gamedata" "$P/terraria/astc" "$P/terraria/savedata"

step "precompiling for arm64 (crossgen2, a few minutes)"
cp "$B/fna/FNA.dll" "$B/net8/System.Windows.Forms.dll" "$WORK/il/"
cp "$WORK"/dlls/*.dll "$WORK/il/"
[ -f "$GAME/OpenNAT.dll" ] && cp "$GAME/OpenNAT.dll" "$WORK/il/"
"$RT" run --rm --security-opt label=disable --network none -v "$B":/b:ro -v "$WORK/il":/il:ro -v "$P/terraria/net8/dlls":/o "$DOTNET_IMAGE" bash -c '
  CG=$(ls -d /b/nuget/packages/microsoft.netcore.app.crossgen2.linux-x64/*/tools | tail -1); rc=0
  for f in /il/*.dll /il/*.exe; do b=$(basename "$f")
    if $CG/crossgen2 "$f" -o "/o/$b" -r "/b/net8/app/*.dll" -r "/il/*.dll" -r /il/Terraria.exe --inputbubble --inputbubbleref "/b/net8/app/*.dll" \
       --inputbubbleref "/il/*.dll" --inputbubbleref /il/Terraria.exe --targetos linux --targetarch arm64 -O > "/tmp/$b.log" 2>&1
    then echo "  ok    $b"; else echo "  FAIL  $b"; tail -5 "/tmp/$b.log"; rc=1; fi
  done; exit $rc' || die "precompilation failed"

step "game data (copied, the input is not changed)"
cp -r --reflink=auto "$GAME/Content" "$P/terraria/gamedata/Content"
for f in "$GAME"/*.png "$GAME"/*.bmp; do [ -f "$f" ] && cp "$f" "$P/terraria/gamedata/"; done
"${RUN[@]}" -v "$GAME":/game:ro -v "$P":/o terraria-r36s-tools bash -ec '
  mono /b/tools/XnbTex.exe /b/fna/FNA.dll deflate /game/Content/Fonts /w/fonts-deflate
  python3 /sc/fonttrim.py /w/fonts-deflate /w/fonts
  cp /w/fonts/*.xnb /o/terraria/gamedata/Content/Fonts/
  python3 /sc/images_subdir.py /o/terraria/gamedata'

step "ASTC texture cache (astcenc, the longest step)"
"${RUN[@]}" -v "$GAME":/game:ro -v "$P":/o terraria-r36s-tools bash -ec '
  mono /b/tools/XnbTex.exe /b/fna/FNA.dll export /game/Content/Images /w/fonts /w/tex
  ENC=/usr/bin/astcenc-sse2; grep -qw sse4_1 /proc/cpuinfo && [ -x /usr/bin/astcenc-sse4.1 ] && ENC=/usr/bin/astcenc-sse4.1
  grep -qw avx2 /proc/cpuinfo && [ -x /usr/bin/astcenc-avx2 ] && ENC=/usr/bin/astcenc-avx2
  [ -x "$ENC" ] || ENC=$(ls /usr/bin/astcenc* | head -1)
  echo "encoder: $(basename $ENC)"
  python3 /sc/runtime_textures.py /w/tex/rgba
  python3 /sc/astc_encode.py /w/tex/rgba /o/terraria/astc "$ENC"
  python3 /sc/astc_finish.py /o/terraria/astc /w/tex/astcmap_raw.txt'

step "assembling"
cp "$ROOT/port/Terraria.sh" "$P/Terraria.sh"; chmod +x "$P/Terraria.sh"
cp "$ROOT/port/terraria/port.json" "$ROOT/port/terraria/gameinfo.xml" "$ROOT/port/terraria/config.default.json" "$ROOT/port/terraria/README.md" "$P/terraria/"
cp "$ROOT/port/terraria/incalzire.txt" "$P/terraria/net8/"
cp "$B"/native/libFNA3D.so.0 "$B"/native/libFAudio.so.0 "$B"/native/libSDL3.so.0 "$P/terraria/libs/"
cp "$B/native/libr36ssig.so" "$P/terraria/net8/"
cp -r "$B/net8/app" "$P/terraria/net8/app"; chmod +x "$P/terraria/net8/app/TerrariaHost"
{ echo "built by prepare.sh on $(date -u +%Y-%m-%d)"; echo "terraria_version=$VER"; grep -E "^gameinfo_" "$REP" || true
  echo "dotnet_runtime=$(ls "$B/nuget/packages/microsoft.netcore.app.runtime.linux-arm64")"
  echo "astc_files=$(find "$P/terraria/astc" -name '*.astc' | wc -l) astcmap_keys=$(wc -l < "$P/terraria/astc/astcmap.txt")"; } > "$P/terraria/prepare-info.txt"
NDLL=$(ls "$P/terraria/net8/dlls" | wc -l)
[ "$NDLL" -ge 5 ] || die "only $NDLL precompiled assemblies"
if [ -e "$OUT" ]; then rmdir "$OUT" 2>/dev/null || die "the output folder changed during the build: $OUT (empty it and run again)"; fi
mv "$P" "$OUT"
echo
echo "DONE: $OUT ($(du -sh "$OUT" | cut -f1)). Copy $OUT/Terraria.sh and $OUT/terraria/ to ports/ on the SD card."
echo "GOG build: not tested on real GOG files yet. Please report how it went (TESTING.md)."
