# wolffzones

Helper program the exporter runs (Settings > Load assets with Wolff) to turn BO4 fast files into zone images it reads directly,
so assets can be exported without Cordycep or the game running.

## Licence

This program is **GPL-3.0**, because it links **Wolff** (https://github.com/Kenshin9977/wolff). The licence text is `wolff\LICENSE`.
It is a separate program from the exporter on purpose: the exporter only runs it and reads the files it writes.

This folder is its complete source:

| Where | What |
|---|---|
| `wolffzones.cpp`, `CMakeLists.txt`, `vcpkg.json`, `overlay\casclib` | the program and its build files |
| `wolff\` | Wolff, unmodified (downloaded 2026-11-06), with its `LICENSE` |
| `deps_source\` | the exact source archives of the libraries linked into the exe |
| `licenses\` | those libraries' licences |

Linked libraries: CascLib, libdeflate, lz4, miniz, nlohmann-json, xxHash, zlib, Zycore, Zydis. Oodle is not included: Wolff loads
`oo2core_6_win64.dll` from the user's own Black Ops 4 folder.

## Build

Needs Visual Studio 2022 (C++), and a vcpkg clone (VS's bundled vcpkg is too old for these ports). The shipped exe was built with
vcpkg commit `661e42cd1600603016ced1d76a15359e7dade9f5`.

```
git clone https://github.com/microsoft/vcpkg %LOCALAPPDATA%\wzv
git -C %LOCALAPPDATA%\wzv checkout 661e42cd1600603016ced1d76a15359e7dade9f5
%LOCALAPPDATA%\wzv\bootstrap-vcpkg.bat
cmake -S . -B %LOCALAPPDATA%\wzb -G "Visual Studio 17 2022" -A x64 -DCMAKE_TOOLCHAIN_FILE=%LOCALAPPDATA%\wzv\scripts\buildsystems\vcpkg.cmake -DVCPKG_TARGET_TRIPLET=x64-windows-static-md -DVCPKG_OVERLAY_PORTS=<this folder>\overlay
cmake --build %LOCALAPPDATA%\wzb --config Release --target wolffzones
```

Replacing the exe: put `Release\wolffzones.exe` in the exporter's `tools\` folder, next to `wolff_profiles\bo4` (a copy of
`wolff\profiles\bo4`). In the exporter's own project it goes in `bin\wolffzones.exe` here, and the exporter's build copies it to `tools\`.
A new exe makes the exporter convert its fast files again.
