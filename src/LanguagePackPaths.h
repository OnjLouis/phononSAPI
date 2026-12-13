// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#include "protocol.h"
#include <array>
#include <string_view>

namespace phonon {
struct PackRecord {
    std::string_view language;
    std::wstring_view sha256;
};

inline constexpr PackRecord PublishedPacks[] = {
    {"ar", L"ffa63f9eb6c6b9aeefd621bb8b0d2e3daa4c26d27fafeae54f62c798849a2ae2"},
    {"fi", L"4e3c27dc9849b5849af4609ab0e31bc3b389d064cfac6c34b45c866ccef754d2"},
    {"hi", L"28e2d464bd29b8da21355158048a3c16186f3f40de78b5a0cc1af94f71dcc76d"},
    {"it", L"71f14e2eef76833c97525aa16ccf06afe7dd541e507aeb126d42768bbcd79336"},
    {"ja", L"df8744099cdb01569e80cb9bf37afe557b934ca4ee10ca7f5d66e6443701f7d2"},
    {"ko", L"11c3a4e13e67b3e6bb0a79849d54421eee3ebb4aa48295443b7663c34180dd0f"},
    {"nl", L"bf954884f1149aa8a9834a888be7834e9a4a5f066b350fcedf7cf920abb46fe7"},
    {"no", L"f4c4f50003ce893b8a3e6bcb2d226d9e5424bbdbd063873927fd897c74288940"},
    {"pl", L"6c9638c57c7ffd0a27f4bbf9b4882170c95eddab205ba038933aea9b5255ba83"},
    {"sv", L"e8b6f8cc672672e957573a95bffe0a0cacf673aa83dbe083c8ed5da28fdf3cd7"},
};

inline const PackRecord* publishedPack(std::string_view language) {
    for (const auto& pack : PublishedPacks) if (pack.language == language) return &pack;
    return nullptr;
}

inline bool hasPackAttributes(const std::wstring& path, bool directory) {
    const DWORD attributes = GetFileAttributesW(path.c_str());
    return attributes != INVALID_FILE_ATTRIBUTES && !(attributes & FILE_ATTRIBUTE_REPARSE_POINT)
        && static_cast<bool>(attributes & FILE_ATTRIBUTE_DIRECTORY) == directory;
}

inline std::wstring installedPackPath(std::wstring_view localRoot, const PackRecord& pack) {
    if (localRoot.empty() || publishedPack(pack.language) != &pack) return {};
    std::wstring path(localRoot);
    path += L"\\Phonon";
    if (!hasPackAttributes(path, true)) return {};
    path += L"\\language-packs";
    if (!hasPackAttributes(path, true)) return {};
    path += L"\\" + std::wstring(pack.language.begin(), pack.language.end()) + L"-" + std::wstring(pack.sha256);
    if (!hasPackAttributes(path, true) || !hasPackAttributes(path + L"\\voices", true)) return {};
    for (const auto name : {L"config.json", L"tokenizer.json", L"model.safetensors", L"default-voice.safetensors"}) {
        if (!hasPackAttributes(path + L"\\" + name, false)) return {};
    }

    const auto marker = path + L"\\.pack-sha256";
    Handle file(CreateFileW(marker.c_str(), GENERIC_READ, FILE_SHARE_READ, nullptr, OPEN_EXISTING,
                            FILE_FLAG_OPEN_REPARSE_POINT, nullptr));
    BY_HANDLE_FILE_INFORMATION info{};
    std::array<char, 64> bytes{};
    if (file.value == INVALID_HANDLE_VALUE || GetFileType(file) != FILE_TYPE_DISK ||
        !GetFileInformationByHandle(file, &info) ||
        (info.dwFileAttributes & (FILE_ATTRIBUTE_DIRECTORY | FILE_ATTRIBUTE_REPARSE_POINT)) ||
        info.nFileSizeHigh || info.nFileSizeLow != bytes.size() ||
        !readExact(file, bytes.data(), bytes.size())) return {};
    return std::string_view(bytes.data(), bytes.size()) == utf8(std::wstring(pack.sha256)) ? path : std::wstring{};
}
} // namespace phonon
