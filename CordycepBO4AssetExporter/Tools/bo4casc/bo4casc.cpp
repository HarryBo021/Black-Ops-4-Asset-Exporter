// bo4casc.dll - a thin C wrapper over Ladislav Zezula's CascLib (MIT, the same library and version tools\wolffzones.exe links)
// for tools\bo4images.dll. CascLib.NET can't open some of BO4's installed files (e.g. zone\snd\all\zm_common.all.p.sabl -
// "Exception of type 'System.Exception'"), which CascLib reads fine; bo4images falls back to this for those.
//
// Build (VS 2022 x64 prompt; casc.lib / zs.lib = the vcpkg build from tools\wolffzones\README.md):
//   cl /nologo /EHsc /MD /O2 /std:c++17 /LD /DUNICODE /D_UNICODE /DCASCLIB_NO_AUTO_LINK_LIBRARY /I<vcpkg>\include bo4casc.cpp
//      /Fe:bo4casc.dll /link <vcpkg>\lib\casc.lib <vcpkg>\lib\zs.lib advapi32.lib wininet.lib
#include <windows.h>
#include <CascLib.h>
#include <cstdint>

extern "C"
{
    // Opens the game's CASC storage (wide path). NULL on failure.
    __declspec(dllexport) void* nc_open(const wchar_t* dir)
    {
        HANDLE st = NULL;
        return CascOpenStorage(dir, CASC_LOCALE_ALL, &st) ? st : NULL;
    }

    // Opens a file by name (zone\snd\all\zm_common.all.p.sabl). NULL on failure.
    __declspec(dllexport) void* nc_file(void* storage, const char* name)
    {
        HANDLE f = NULL;
        return storage && CascOpenFile((HANDLE)storage, name, CASC_LOCALE_ALL, CASC_OPEN_BY_NAME, &f) ? f : NULL;
    }

    __declspec(dllexport) int64_t nc_size(void* file)
    {
        ULONGLONG size = 0;
        return file && CascGetFileSize64((HANDLE)file, &size) ? (int64_t)size : -1;
    }

    // Reads up to n bytes at offset; returns the bytes read (-1 on error).
    __declspec(dllexport) int nc_read(void* file, int64_t offset, void* buffer, int n)
    {
        if (!file) return -1;
        ULONGLONG pos = 0;
        if (!CascSetFilePointer64((HANDLE)file, (LONGLONG)offset, &pos, FILE_BEGIN)) return -1;
        DWORD got = 0;
        return CascReadFile((HANDLE)file, buffer, (DWORD)n, &got) ? (int)got : -1;
    }

    __declspec(dllexport) void nc_close_file(void* file) { if (file) CascCloseFile((HANDLE)file); }
    __declspec(dllexport) void nc_close(void* storage) { if (storage) CascCloseStorage((HANDLE)storage); }
}
