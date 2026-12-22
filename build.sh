#!/bin/bash
# build.sh: builds everything that does NOT come from the game, from public sources, inside containers.
#   build/fna/FNA.dll          FNA 26.03 + our patches (patches/fna.patch), InternalsVisibleTo for Terraria/ReLogic/R36SHook
#   build/native/*.so          aarch64: libFNA3D.so.0, libFAudio.so.0 (patched, SDL2), libSDL3.so.0 (shim), libr36ssig.so
#   build/tools/*.exe          Mono.Cecil tools used by prepare.sh (HookPatch, ProfPatch, ExtractRes, XnbTex, Inspect, Ivt)
#   build/net8/app             TerrariaHost: self-contained .NET 8 for linux-arm64
#   build/net8/System.Windows.Forms.dll   empty stand-ins for the few Windows.Forms types Terraria references
#   build/nuget                NuGet cache (crossgen2, used later by prepare.sh)
# No game file is needed or read here. Needs podman (or docker: CONTAINER=docker) and network access.
# Usage: ./build.sh            (CLEAN=1 ./build.sh removes build/ first; NO_CACHE=1 rebuilds the container images)
set -euo pipefail
cd "$(dirname "$0")"
ROOT=$PWD
B=$ROOT/build

FNA_REPO=https://github.com/FNA-XNA/FNA
FNA_COMMIT=644c66d66db2cdc15337f83793d7f42d13665580      # tag 26.03
FNA3D_COMMIT=e843dcd8e2ee31200aa65b57ddfc2150cb786f0b    # submodule of FNA 26.03
FAUDIO_COMMIT=dc034fc671b07bbd14e8410d5dd6be6da38fdf6d   # submodule of FNA 26.03
CECIL_VERSION=0.11.6
CECIL_SHA256=d2a23832aaa948ba9a01acc42b5726e34c5f995958f1b30d45c0e7c70b3a72d5
DOTNET_IMAGE=mcr.microsoft.com/dotnet/sdk:8.0

die() { echo "ERROR: $*" >&2; exit 1; }
step() { echo; echo "== $*"; }

RT=${CONTAINER:-}
if [ -z "$RT" ]; then RT=$(command -v podman || command -v docker || true); fi
[ -n "$RT" ] || die "podman or docker is required"
RUN=("$RT" run --rm --security-opt label=disable)

[ "${CLEAN:-0}" = 1 ] && rm -rf "${B:?}"
mkdir -p "$B"/{src,fna,native,tools,net8,nuget,obj}

step "container images"
NC=(); [ "${NO_CACHE:-0}" = 1 ] && NC=(--no-cache)
"$RT" build "${NC[@]}" -q -t terraria-r36s-tools -f containers/tools.Containerfile containers >/dev/null || die "could not build the tools image"
"$RT" build "${NC[@]}" -q -t terraria-r36s-cross -f containers/cross.Containerfile containers >/dev/null || die "could not build the cross image"
echo "ok"

step "sources: FNA 26.03 with submodules, Mono.Cecil $CECIL_VERSION"
"${RUN[@]}" -v "$B":/b -e FNA_REPO="$FNA_REPO" -e FNA_COMMIT="$FNA_COMMIT" -e FNA3D_COMMIT="$FNA3D_COMMIT" -e FAUDIO_COMMIT="$FAUDIO_COMMIT" \
  -e CECIL_VERSION="$CECIL_VERSION" -e CECIL_SHA256="$CECIL_SHA256" terraria-r36s-tools bash -ec '
  cd /b/src
  if [ ! -d FNA/.git ]; then git clone -q "$FNA_REPO" FNA; fi
  cd FNA
  git -c advice.detachedHead=false checkout -q --force "$FNA_COMMIT"
  git clean -qfdx
  git submodule -q update --init --recursive --force
  git submodule -q foreach --recursive "git reset -q --hard && git clean -qfdx"
  [ "$(git -C lib/FNA3D rev-parse HEAD)" = "$FNA3D_COMMIT" ] || { echo "ERROR: FNA3D submodule is not $FNA3D_COMMIT" >&2; exit 1; }
  [ "$(git -C lib/FAudio rev-parse HEAD)" = "$FAUDIO_COMMIT" ] || { echo "ERROR: FAudio submodule is not $FAUDIO_COMMIT" >&2; exit 1; }
  cd /b/src
  if [ ! -f cecil.nupkg ] || ! echo "$CECIL_SHA256  cecil.nupkg" | sha256sum -c --status; then
    curl -fsSL -o cecil.nupkg "https://www.nuget.org/api/v2/package/Mono.Cecil/$CECIL_VERSION"
  fi
  echo "$CECIL_SHA256  cecil.nupkg" | sha256sum -c --status || { echo "ERROR: Mono.Cecil package checksum mismatch" >&2; exit 1; }
  python3 -c "import zipfile; zipfile.ZipFile(\"cecil.nupkg\").extract(\"lib/net40/Mono.Cecil.dll\", \"cecil\")"
  echo ok'

step "patches (FNA, FNA3D, FAudio)"
"${RUN[@]}" -v "$B":/b -v "$ROOT/patches":/p:ro terraria-r36s-tools bash -ec '
  cd /b/src/FNA
  git apply --check /p/fna.patch && git apply /p/fna.patch
  git -C lib/FNA3D apply --check /p/fna3d.patch && git -C lib/FNA3D apply /p/fna3d.patch
  git -C lib/FAudio apply --check /p/faudio.patch && git -C lib/FAudio apply /p/faudio.patch
  echo ok' || die "a patch does not apply to the pinned sources"

step "FNA.dll (Mono, make release) + tools"
"${RUN[@]}" -v "$B":/b -v "$ROOT/src":/s:ro terraria-r36s-tools bash -ec '
  cd /b/src/FNA && make -s release >/b/obj/fna-make.log 2>&1 || { tail -20 /b/obj/fna-make.log; exit 1; }
  C=/b/src/cecil/lib/net40/Mono.Cecil.dll; T=/b/tools; cp $C $T/
  mcs -nologo -out:$T/Ivt.exe -r:$C /s/tools/Ivt.cs
  mcs -nologo -out:$T/HookPatch.exe -r:$C -r:System.Core.dll /s/tools/HookPatch.cs
  mcs -nologo -out:$T/ProfPatch.exe -r:$C /s/tools/ProfPatch.cs
  mcs -nologo -out:$T/ExtractRes.exe -r:$C /s/tools/ExtractRes.cs
  mcs -nologo -out:$T/Inspect.exe -r:$C /s/tools/Inspect.cs
  mcs -nologo -optimize+ -out:$T/XnbTex.exe /s/tools/XnbTex.cs
  mono $T/Ivt.exe bin/Release/FNA.dll /b/fna/FNA.dll Terraria ReLogic R36SHook >/dev/null
  echo ok'

step "native libraries for aarch64 (cross-compiled)"
"${RUN[@]}" -v "$B":/b -v "$ROOT/src":/s:ro -v "$ROOT/containers/aarch64.cmake":/tc.cmake:ro terraria-r36s-cross bash -ec '
  export PKG_CONFIG_LIBDIR=/usr/lib/aarch64-linux-gnu/pkgconfig
  for p in FNA3D FAudio; do
    F=""; [ $p = FNA3D ] && F="-DR36S_ASTC"
    cmake -S /b/src/FNA/lib/$p -B /b/obj/$p -DCMAKE_TOOLCHAIN_FILE=/tc.cmake -DCMAKE_BUILD_TYPE=Release -DBUILD_SDL3=OFF -DBUILD_SHARED_LIBS=ON -DCMAKE_C_FLAGS="$F" >/b/obj/$p-cmake.log 2>&1 || { tail -20 /b/obj/$p-cmake.log; exit 1; }
    cmake --build /b/obj/$p -j"$(nproc)" >/b/obj/$p-build.log 2>&1 || { tail -30 /b/obj/$p-build.log; exit 1; }
  done
  aarch64-linux-gnu-strip -o /b/native/libFNA3D.so.0 "$(readlink -f /b/obj/FNA3D/libFNA3D.so.0)"
  aarch64-linux-gnu-strip -o /b/native/libFAudio.so.0 "$(readlink -f /b/obj/FAudio/libFAudio.so.0)"
  aarch64-linux-gnu-gcc -O2 -shared -fPIC -Wl,-soname,libSDL3.so.0 -o /b/native/libSDL3.so.0 /s/native/sdl3shim.c -ldl
  aarch64-linux-gnu-gcc -O2 -shared -fPIC -o /b/native/libr36ssig.so /s/native/r36ssig.c -ldl
  aarch64-linux-gnu-strip /b/native/libSDL3.so.0 /b/native/libr36ssig.so
  file /b/native/*.so* | sed "s#/b/native/##" | cut -c1-90'

step ".NET 8 host (linux-arm64, self-contained) + Windows.Forms stand-ins"
"${RUN[@]}" -v "$B":/b -v "$ROOT/src":/s:ro -v "$B/nuget":/root/.nuget -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e DOTNET_NOLOGO=1 "$DOTNET_IMAGE" bash -ec '
  rm -rf /b/obj/host /b/obj/swf /b/net8/app; cp -r /s/host /b/obj/host; cp -r /s/swf /b/obj/swf
  cd /b/obj/host && dotnet publish -c Release -r linux-arm64 --self-contained true -p:PublishReadyToRun=true -o /b/net8/app >/b/obj/host.log 2>&1 || { tail -20 /b/obj/host.log; exit 1; }
  cd /b/obj/swf && dotnet build -c Release -o /b/obj/swf/out >/b/obj/swf.log 2>&1 || { tail -20 /b/obj/swf.log; exit 1; }
  cp /b/obj/swf/out/System.Windows.Forms.dll /b/net8/
  ls /b/nuget/packages | grep -q crossgen2 || { echo "ERROR: crossgen2 package was not restored" >&2; exit 1; }
  echo "ok: $(ls /b/net8/app | wc -l) files, runtime $(ls /b/nuget/packages/microsoft.netcore.app.runtime.linux-arm64)"'

step "done"
( cd "$B" && sha256sum fna/FNA.dll native/* net8/System.Windows.Forms.dll tools/*.exe ) > "$B/manifest.txt"
echo "build/ is ready ($(du -sh "$B" | cut -f1)); next: ./prepare.sh <GOG installer or game folder>"
