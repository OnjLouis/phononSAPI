// SPDX-License-Identifier: GPL-3.0-or-later
#include "../src/protocol.h"
#include <algorithm>
#include <vector>
#include "../src/LanguagePackPaths.h"
#include "../src/SapiImportEnumerator.h"
#include <cassert>
#include <filesystem>
#include <fstream>

int wmain(int argc, wchar_t** argv) {
    using namespace phonon;
    assert(argc == 2 && SUCCEEDED(CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED)));
    const std::filesystem::path root(argv[1]);
    assert(std::filesystem::is_directory(root) && std::filesystem::is_empty(root));
    assert(SetEnvironmentVariableW(L"LOCALAPPDATA", root.c_str()));
    std::atomic<long> objects{0};
    const auto countTokens = [&](unsigned count, bool expectDutch, bool expectImported) {
        IEnumSpObjectTokens* raw = nullptr;
        assert(SUCCEEDED(createImportEnumerator(objects, __uuidof(IEnumSpObjectTokens), reinterpret_cast<void**>(&raw))));
        std::unique_ptr<IEnumSpObjectTokens, ImportComRelease<IEnumSpObjectTokens>> list(raw);
        ULONG size = 0;
        assert(SUCCEEDED(list->GetCount(&size)) && size == count);
        bool found = false, imported = false;
        bool importedDutch = false;
        for (ULONG index = 0; index < size; ++index) {
            ISpObjectToken* entry = nullptr;
            assert(SUCCEEDED(list->Item(index, &entry)));
            std::unique_ptr<ISpObjectToken, ImportComRelease<ISpObjectToken>> token(entry);
            LPWSTR voice = nullptr, locale = nullptr;
            assert(SUCCEEDED(token->GetStringValue(L"VoiceName", &voice)));
            if (std::wstring_view(voice) == L"Ingrid") {
                assert(SUCCEEDED(token->GetStringValue(L"PhononLanguage", &locale)));
                assert(std::wstring_view(locale) == L"nl");
                CoTaskMemFree(locale);
                LPWSTR language = nullptr;
                ISpDataKey* rawAttributes = nullptr;
                assert(SUCCEEDED(token->OpenKey(L"Attributes", &rawAttributes)));
                std::unique_ptr<ISpDataKey, ImportComRelease<ISpDataKey>> attributes(rawAttributes);
                assert(SUCCEEDED(attributes->GetStringValue(L"Language", &language)) && std::wstring_view(language) == L"413");
                CoTaskMemFree(language);
                LPWSTR name = nullptr, description = nullptr, id = nullptr;
                assert(SUCCEEDED(attributes->GetStringValue(L"Name", &name)));
                assert(std::wstring_view(name) == L"Ingrid - Phonon (Dutch)");
                assert(SUCCEEDED(token->GetStringValue(nullptr, &description)) && std::wstring_view(description) == name);
                assert(SUCCEEDED(token->GetId(&id)));
                assert(std::wstring_view(id) == std::wstring(SPCAT_VOICES) + ImportEnumeratorPath + L"pack-nl-Ingrid");
                CoTaskMemFree(name);
                CoTaskMemFree(description);
                CoTaskMemFree(id);
                found = true;
            }
            if (std::wstring_view(voice) == L"imported-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa") {
                LPWSTR description = nullptr;
                assert(SUCCEEDED(token->GetStringValue(nullptr, &description)));
                assert(std::wstring_view(description) == L"Imported fixture");
                CoTaskMemFree(description);
                imported = true;
            }
            if (std::wstring_view(voice) == L"imported-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb") {
                assert(SUCCEEDED(token->GetStringValue(L"PhononLanguage", &locale)) && std::wstring_view(locale) == L"nl");
                CoTaskMemFree(locale);
                importedDutch = true;
            }
            CoTaskMemFree(voice);
        }
        assert(found == expectDutch && imported == expectImported && importedDutch == expectDutch);
    };
    const auto* pack = publishedPack("nl");
    const auto folder = root / L"Phonon" / L"language-packs" / (L"nl-" + std::wstring(pack->sha256));
    countTokens(0, false, false);
    const auto imports = root / L"PhononSAPI" / L"ImportedVoices";
    std::filesystem::create_directories(imports);
    std::ofstream(imports / L"imported-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.safetensors") << 'x';
    std::ofstream(imports / L"imported-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.voice", std::ios::binary) << "PhononImport/1\nImported fixture\nen-GB";
    std::ofstream(imports / L"imported-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.safetensors") << 'x';
    std::ofstream(imports / L"imported-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.voice", std::ios::binary) << "PhononImport/1\nDutch fixture\nnl-NL";
    countTokens(1, false, true);
    std::filesystem::create_directories(folder / L"voices");
    for (const auto* file : {L"config.json", L"tokenizer.json", L"model.safetensors", L"default-voice.safetensors"}) {
        std::ofstream(folder / file) << 'x';
    }
    for (const auto* name : {L"Ingrid", L"Eva", L"Annemiek", L"Thijs", L"Rutger", L"Maarten", L"Unknown"}) {
        std::ofstream(folder / L"voices" / (std::wstring(name) + L".safetensors")) << 'x';
    }
    std::ofstream(folder / L".pack-sha256") << utf8(std::wstring(pack->sha256));
    countTokens(8, true, true);
    std::ofstream(folder / L".pack-sha256", std::ios::app) << 'x';
    countTokens(1, false, true);
    std::filesystem::rename(folder, folder.parent_path() / L"removed");
    countTokens(1, false, true);
    assert(std::filesystem::exists(imports / L"imported-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.safetensors"));
    std::filesystem::rename(folder.parent_path() / L"removed", folder);
    std::ofstream(folder / L".pack-sha256") << utf8(std::wstring(pack->sha256));
    countTokens(8, true, true);
    assert(objects == 0);
    CoUninitialize();
}
