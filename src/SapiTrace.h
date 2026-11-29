// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#include "graphics.h"
#include <sapiddk.h>
#include <shlobj.h>

namespace phonon {
constexpr wchar_t TraceUntilValue[] = L"SapiTraceUntil";
constexpr size_t TraceFileLimit = 64 * 1024;
constexpr size_t TraceFragmentLimit = 32;
constexpr ULONGLONG TraceDuration = 120 * 10000000ULL;

inline bool traceActive(ULONGLONG until, ULONGLONG now) {
    return until > now && until - now <= TraceDuration;
}

inline std::string traceFragments(const SPVTEXTFRAG* fragment) {
    std::string line = "Speak";
    size_t count = 0;
    for (; fragment && count < TraceFragmentLimit; fragment = fragment->pNext, ++count) {
        // Only metadata is read. Never dereference the text or phoneme pointers.
        line += " " + std::to_string(fragment->State.eAction) + ":" + std::to_string(fragment->ulTextLen);
    }
    if (fragment) line += " ...";
    return line + "\r\n";
}

inline void traceSpeak(const SPVTEXTFRAG* fragment) noexcept {
    ULONGLONG until = 0;
    DWORD size = sizeof(until);
    if (RegGetValueW(HKEY_CURRENT_USER, SettingsKey, TraceUntilValue, RRF_RT_REG_QWORD,
            nullptr, &until, &size) != ERROR_SUCCESS) return;
    FILETIME now{};
    GetSystemTimeAsFileTime(&now);
    ULARGE_INTEGER ticks{};
    ticks.LowPart = now.dwLowDateTime;
    ticks.HighPart = now.dwHighDateTime;
    if (!traceActive(until, ticks.QuadPart)) return;
    PWSTR folder = nullptr;
    if (FAILED(SHGetKnownFolderPath(FOLDERID_LocalAppData, KF_FLAG_DONT_VERIFY, nullptr, &folder))) return;
    try {
        std::wstring root = std::wstring(folder) + L"\\PhononSAPI";
        auto rootAttributes = GetFileAttributesW(root.c_str());
        if (rootAttributes != INVALID_FILE_ATTRIBUTES && !(rootAttributes & FILE_ATTRIBUTE_REPARSE_POINT)) {
            auto path = root + L"\\sapi-trace.log";
            // A writer never waits for another writer. Diagnostics cannot stall speech.
            Handle file(CreateFileW(path.c_str(), GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_DELETE,
                nullptr, OPEN_EXISTING, FILE_FLAG_OPEN_REPARSE_POINT, nullptr));
            BY_HANDLE_FILE_INFORMATION info{};
            if (file.value != INVALID_HANDLE_VALUE && GetFileType(file) == FILE_TYPE_DISK &&
                GetFileInformationByHandle(file, &info) && !info.nFileSizeHigh &&
                !(info.dwFileAttributes & (FILE_ATTRIBUTE_REPARSE_POINT | FILE_ATTRIBUTE_DIRECTORY))) {
                auto line = traceFragments(fragment);
                LARGE_INTEGER end{};
                if (info.nFileSizeLow + line.size() <= TraceFileLimit &&
                    SetFilePointerEx(file, end, nullptr, FILE_END))
                    writeExact(file, line.data(), line.size());
            }
        }
    } catch (...) { }
    CoTaskMemFree(folder);
}
}
