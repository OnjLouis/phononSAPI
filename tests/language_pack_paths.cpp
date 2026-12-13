// SPDX-License-Identifier: GPL-3.0-or-later
#include "../src/LanguagePackPaths.h"
#include <cassert>
#include <filesystem>
#include <fstream>

int wmain(int argc, wchar_t** argv) {
    assert(argc == 2 || argc == 3);
    const std::filesystem::path root(argv[1]);
    const auto* entry = phonon::publishedPack("nl");
    assert(entry && !phonon::publishedPack("en") && !phonon::publishedPack("../nl"));
    const auto local = root / L"Phonon" / L"language-packs";
    const auto pack = local / (L"nl-" + std::wstring(entry->sha256));
    if (argc == 3) {
        assert(std::wstring_view(argv[2]) == L"--downloaded-nl");
        assert(phonon::installedPackPath(root.wstring(), *entry) == pack.wstring());
        return 0;
    }
    assert(std::filesystem::is_directory(root) && std::filesystem::is_empty(root));
    assert(phonon::installedPackPath(root.wstring(), *entry).empty());
    std::filesystem::create_directories(pack / L"voices");
    for (const auto name : {L"config.json", L"tokenizer.json", L"model.safetensors", L"default-voice.safetensors"}) {
        std::ofstream(pack / name) << 'x';
    }
    std::ofstream(pack / L".pack-sha256") << "wrong";
    assert(phonon::installedPackPath(root.wstring(), *entry).empty());
    std::ofstream(pack / L".pack-sha256") << phonon::utf8(std::wstring(entry->sha256));
    assert(phonon::installedPackPath(root.wstring(), *entry) == pack.wstring());
    std::ofstream(pack / L".pack-sha256", std::ios::app) << 'x';
    assert(phonon::installedPackPath(root.wstring(), *entry).empty());
}
