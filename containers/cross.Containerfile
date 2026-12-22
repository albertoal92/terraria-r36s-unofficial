# aarch64 cross compiler + SDL2 for arm64 (FNA3D, FAudio, small native helpers). Same Debian release as the R36S firmware (trixie).
FROM docker.io/library/debian:trixie
RUN dpkg --add-architecture arm64 && apt-get update && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
      gcc-aarch64-linux-gnu libc6-dev-arm64-cross binutils-aarch64-linux-gnu cmake make pkg-config file ca-certificates libsdl2-dev:arm64 \
 && rm -rf /var/lib/apt/lists/*
