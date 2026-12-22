# Third-party components

This repository contains only original code (MIT, see `../LICENSE`) and patches. The patches in `../patches/`
modify FNA (Ms-PL), FNA3D and FAudio (zlib); the patched files stay under those licenses.

What ends up in the port folder that `prepare.sh` builds, and under which license:

| Component | Where | License | File |
|---|---|---|---|
| FNA 26.03 (with patches) | `terraria/net8/dlls/FNA.dll` | Ms-PL (+ LZX decoder, MonoXNA notices) | `FNA.txt`, `FNA-lzxdecoder.txt`, `FNA-monoxna.txt` |
| SDL2-CS, SDL3-CS, Theorafile, dav1dfile C# bindings | compiled into `FNA.dll` | zlib | `SDL2-CS.txt`, `SDL3-CS.txt`, `Theorafile.txt`, `dav1dfile.txt` |
| FNA3D (with patches), MojoShader | `terraria/libs/libFNA3D.so.0` | zlib | `FNA3D.txt`, `MojoShader.txt` |
| FAudio (with patches) | `terraria/libs/libFAudio.so.0` | zlib | `FAudio.txt` |
| .NET 8 runtime | `terraria/net8/app` | MIT + third-party notices | `dotnet-runtime.txt`, `dotnet-runtime-third-party-notices.txt` |
| Newtonsoft.Json | `terraria/net8/app` | MIT | `Newtonsoft.Json.txt` |

Used only while building on the PC (not shipped): Mono.Cecil (MIT, `Mono.Cecil.txt`), Mono (Debian package),
astcenc (Apache-2.0, Debian package `astcenc`), the .NET SDK and crossgen2 (MIT), Debian toolchains.
SDL2 is not shipped: the console firmware provides it.

Terraria and all of its data are (c) Re-Logic. Nothing from the game is included in this repository; `prepare.sh`
works only on the files of a copy you own.
