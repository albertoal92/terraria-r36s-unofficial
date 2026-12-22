#!/bin/bash
# Terraria 1.4.6.2 for R36S (PortMaster): bundled .NET 8, FNA/FNA3D/FAudio rebuilt for SDL2, ASTC texture cache.
# Unofficial, not affiliated with Re-Logic. The terraria/ folder is built by prepare.sh from your own GOG copy.

XDG_DATA_HOME=${XDG_DATA_HOME:-$HOME/.local/share}

if [ -d "/opt/system/Tools/PortMaster/" ]; then
  controlfolder="/opt/system/Tools/PortMaster"
elif [ -d "/opt/tools/PortMaster/" ]; then
  controlfolder="/opt/tools/PortMaster"
elif [ -d "$XDG_DATA_HOME/PortMaster/" ]; then
  controlfolder="$XDG_DATA_HOME/PortMaster"
else
  controlfolder="/roms/ports/PortMaster"
fi

source $controlfolder/control.txt
[ -f "${controlfolder}/mod_${CFW_NAME}.txt" ] && source "${controlfolder}/mod_${CFW_NAME}.txt"
get_controls

GAMEDIR=/$directory/ports/terraria
cd "$GAMEDIR"
> "$GAMEDIR/log-${R36S_LOGN:-net}.txt" && exec > >(tee "$GAMEDIR/log-${R36S_LOGN:-net}.txt") 2>&1

# temporary zram (compressed swap in RAM), only while the game runs
ZRAM_ON=0
if [ -e /dev/zram0 ] && ! grep -q zram0 /proc/swaps; then
  echo 1 | $ESUDO tee /sys/block/zram0/reset >/dev/null
  # lz4 decompresses fastest (shorter stalls when reading back from swap); must be chosen before disksize
  grep -qw lz4 /sys/block/zram0/comp_algorithm 2>/dev/null && echo lz4 | $ESUDO tee /sys/block/zram0/comp_algorithm >/dev/null
  echo 1536M | $ESUDO tee /sys/block/zram0/disksize >/dev/null
  $ESUDO mkswap /dev/zram0 >/dev/null && $ESUDO swapon -p 100 /dev/zram0 && ZRAM_ON=1
fi
# with zram: data goes to compressed swap, code (dlls) stays in RAM (re-reading it from the SD card stutters); restored on exit
SWAPPY_OLD=$(cat /proc/sys/vm/swappiness 2>/dev/null)
[ "$ZRAM_ON" = 1 ] && [ -n "$SWAPPY_OLD" ] && echo "${R36S_SWAPPINESS:-100}" | $ESUDO tee /proc/sys/vm/swappiness >/dev/null
echo "zram on: $ZRAM_ON, algorithm: $(cat /sys/block/zram0/comp_algorithm 2>/dev/null), swappiness $(cat /proc/sys/vm/swappiness), kernel $(uname -r)"

# libraries and FNA settings
export LD_LIBRARY_PATH="$GAMEDIR/libs:$LD_LIBRARY_PATH"
# .NET 8 (self-contained, in net8/app)
export R36S_GAME="$GAMEDIR/gamedata"
export R36S_EXE="$GAMEDIR/net8/dlls/Terraria.exe"
export R36S_DLLS="$GAMEDIR/net8/dlls"
export R36S_NATIVE="$GAMEDIR/libs"
export DOTNET_GCConserveMemory=7        # compact memory more often
export DOTNET_gcConcurrent=${R36S_GCFUNDAL:-1}   # full collections on a background thread (0 = blocking)
export DOTNET_GCHighMemPercent=$(printf 0x%x "${R36S_GCPRAG:-95}")   # GC "memory full" threshold (.NET default 90%; the console reaches ~89% when a world loads)
export DOTNET_GCgen0size=0x1000000      # 16 MB (the default depends on the CPU cache, small here)
export DOTNET_TieredPGO=0               # less work for the JIT
export DOTNET_EnableDiagnostics=0
export DOTNET_EnableWriteXorExecute=0   # faster startup, less memory
export FNA3D_FORCE_DRIVER=OpenGL
export FNA3D_OPENGL_FORCE_ES3=1
export FNA_PLATFORM_BACKEND=SDL2
if [ "${R36S_SUNET:-1}" = 1 ]; then
  # sound through ALSA (~/.asoundrc: dmix at 44100 Hz); the log shows who holds the sound card before the game
  export SDL_AUDIODRIVER=alsa SDL_AUDIO_FREQUENCY=44100 R36S_SUNET_ESANT=${R36S_SUNET_ESANT:-1024}
  for f in /proc/asound/card*/pcm*p/sub*/status; do
    st=$(tr '\n' ' ' < "$f" 2>/dev/null); o=$(echo "$st" | sed -n 's/.*owner_pid *: *\([0-9]*\).*/\1/p')
    echo "R36S sound before start: $f: ${st:0:80} $([ -n "$o" ] && cat /proc/$o/comm 2>/dev/null)"
  done
else
export SDL_AUDIODRIVER=dummy
fi
export R36S_ASTC_DIR="$GAMEDIR/astc"

# R36S optimisations (see src/hook/R36SHook.cs)
export R36S_MAXSTEPS=4          # at most 4 catch-up updates per frame
export R36S_MINRES=640x480      # real screen size (the game asks for at least 800x600)
export R36S_CACHETILES=1        # 1 = tiles kept in render targets
export R36S_PREZ=${R36S_PREZ:-1}   # present on a separate thread: 0 = no, 1 = yes, test = compare variants
export R36S_SPLIT=${R36S_SPLIT:-1}      # targets (tiles, walls, water) redrawn on different frames: no ~26 ms frame
export R36S_MARGINE=${R36S_MARGINE:-96}  # how much is drawn outside the screen (game: 192 px)
export R36S_LUMINA=${R36S_LUMINA:-14}    # how much is lit outside the screen (game: 23 tiles)
export R36S_STAGES=${R36S_STAGES:-1}   # per-stage timings in the log (0 = off)
export R36S_INCALZIRE=${R36S_INCALZIRE:-$GAMEDIR/net8/incalzire.txt}   # methods compiled ahead on a background thread (0 = no)
export R36S_PREINCARCARE=${R36S_PREINCARCARE:-$GAMEDIR/savedata/preincarcare.txt}   # learned textures, preloaded in the menu (0 = no)
export SDL_GAMECONTROLLERCONFIG="$sdl_controllerconfig"

# first start: default settings for the R36S (640x480, Retro lighting, low quality, UI scale 0.8, quick launch)
mkdir -p "$GAMEDIR/savedata"
[ -f "$GAMEDIR/savedata/config.json" ] || cp "$GAMEDIR/config.default.json" "$GAMEDIR/savedata/config.json"
bind_directories ~/.local/share/Terraria "$GAMEDIR/savedata"

# memory monitor every 5 seconds
( while true; do
  P=$(pidof TerrariaHost | awk '{print $1}')
  M=$(free -m | awk '/Mem/{printf "RAM=%s avail=%s ",$3,$7} /Swap/{printf "swap=%s ",$3}')
  R=$([ -n "$P" ] && awk '/RssAnon|RssFile|RssShmem/{printf "%s%dM ",$1,$2/1024}' /proc/$P/status)
  G=$($ESUDO cat /sys/kernel/debug/mali0/gpu_memory 2>/dev/null | head -1)
  C=$(cat /sys/devices/system/cpu/cpu0/cpufreq/scaling_cur_freq /sys/devices/system/cpu/cpu0/cpufreq/scaling_governor 2>/dev/null | tr "\n" " ")
  GF=$(cat /sys/class/devfreq/*gpu*/cur_freq 2>/dev/null | head -1)
  L=$(cut -d" " -f1 /proc/loadavg)
  V=$(awk '/^pswpin|^pswpout|^pgmajfault/{printf "%s=%s ",$1,$2}' /proc/vmstat)
  echo "$(date +%T) $M mali:[$G] cpu:[$C] gpu:$GF load:$L $R$V"
  sleep 5
done ) > "$GAMEDIR/mem-${R36S_LOGN:-net}.txt" 2>&1 &
MONPID=$!

cd "$GAMEDIR/gamedata"
$GPTOKEYB "TerrariaHost" &
[ -x "$GAMEDIR/net8/app/TerrariaHost" ] || $ESUDO chmod +x "$GAMEDIR/net8/app/TerrariaHost"
# keeps .NET's signal handlers in place (see src/native/r36ssig.c); R36S_PAZA=0 turns it off
export R36S_MAPS="$GAMEDIR/maps-${R36S_LOGN:-net}.txt"
[ "${R36S_PAZA:-1}" = 1 ] && PAZA="$GAMEDIR/net8/libr36ssig.so" || PAZA=""
LD_PRELOAD="$PAZA $R36S_PRELOAD" $TASKSET "$GAMEDIR/net8/app/TerrariaHost"
echo "TerrariaHost exited with code $?"
sync    # make sure the save reaches the SD card

kill $MONPID 2>/dev/null
if [ "$ZRAM_ON" = "1" ]; then
  $ESUDO swapoff /dev/zram0
  echo 1 | $ESUDO tee /sys/block/zram0/reset >/dev/null
fi
[ -n "$SWAPPY_OLD" ] && [ "$(cat /proc/sys/vm/swappiness)" != "$SWAPPY_OLD" ] && echo "$SWAPPY_OLD" | $ESUDO tee /proc/sys/vm/swappiness >/dev/null
pm_finish
