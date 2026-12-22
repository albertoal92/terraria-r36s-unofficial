# Mono (FNA.dll, Cecil tools), Python, astcenc (Debian trixie package), git
FROM docker.io/library/debian:trixie
RUN apt-get update && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
      mono-devel make git ca-certificates python3 astcenc curl \
 && rm -rf /var/lib/apt/lists/*
