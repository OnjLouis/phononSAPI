// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#include "graphics.h"
#include <string_view>
#include <vector>

namespace phonon {
struct ReadingRun { std::wstring_view text; bool fallback; };
inline constexpr wchar_t ReadingFallbackSetting[] = L"ReadingFallback";
inline constexpr std::wstring_view ReadingFallbackHostFlag = L"--reading-fallback";

inline std::wstring_view readingLanguage(std::wstring_view locale) {
    auto code = locale.substr(0, locale.find_first_of(L"-_"));
    return code == L"nb" ? L"no" : code;
}

struct ReadingVoice {
    std::wstring locale, name;
    bool operator==(const ReadingVoice& other) const { return locale == other.locale && name == other.name; }
};

inline ReadingVoice configuredReadingVoice() {
    constexpr size_t maxVoiceLength = 256;
    wchar_t value[maxVoiceLength]{};
    DWORD bytes = sizeof(value);
    if (RegGetValueW(HKEY_CURRENT_USER, SettingsKey, ReadingFallbackSetting, RRF_RT_REG_SZ,
                     nullptr, value, &bytes) != ERROR_SUCCESS) return {};
    std::wstring_view entry(value);
    auto split = entry.find(L'\n');
    if (split == entry.npos || split + 1 == entry.size()) return {};
    auto locale = entry.substr(0, split), name = entry.substr(split + 1);
    if (locale.size() > 8 || locale.find_first_not_of(L"abcdefghijklmnopqrstuvwxyz-") != locale.npos ||
        name.find_first_of(L"\r\n/\\") != name.npos) return {};
    return {std::wstring(locale), std::wstring(name)};
}

enum class ReadingScript { Unknown, Latin, Arabic, Devanagari, Japanese, Hangul };

inline ReadingScript readingScript(std::wstring_view language) {
    if (language == L"ar") return ReadingScript::Arabic;
    if (language == L"hi") return ReadingScript::Devanagari;
    if (language == L"ja") return ReadingScript::Japanese;
    if (language == L"ko") return ReadingScript::Hangul;
    return ReadingScript::Latin;
}

inline bool inReadingRange(uint32_t c, uint32_t first, uint32_t last) {
    return c >= first && c <= last;
}

inline ReadingScript readingLetter(std::wstring_view units, uint32_t code) {
    const auto in = [code](uint32_t first, uint32_t last) { return inReadingRange(code, first, last); };
    if (in(0x20000, 0x2FA1F) || in(0x30000, 0x323AF)) return ReadingScript::Japanese;
    if (units.size() != 1) return ReadingScript::Unknown;
    WORD type = 0;
    if (!GetStringTypeW(CT_CTYPE1, units.data(), 1, &type) || !(type & C1_ALPHA))
        return ReadingScript::Unknown;
    if (in(0x0600, 0x06FF) || in(0x0750, 0x077F) || in(0x0870, 0x08FF) ||
        in(0xFB50, 0xFDFF) || in(0xFE70, 0xFEFF)) return ReadingScript::Arabic;
    if (in(0x0900, 0x097F) || in(0xA8E0, 0xA8FF)) return ReadingScript::Devanagari;
    if (in(0x3040, 0x30FF) || in(0x3400, 0x9FFF) || in(0xF900, 0xFAFF) ||
        in(0xFF66, 0xFF9F)) return ReadingScript::Japanese;
    if (in(0x1100, 0x11FF) || in(0x3130, 0x318F) || in(0xA960, 0xA97F) ||
        in(0xAC00, 0xD7FF)) return ReadingScript::Hangul;
    if (in(0x0041, 0x007A) || in(0x00C0, 0x02AF) || in(0x1D00, 0x1EFF) ||
        in(0x2C60, 0x2C7F) || in(0xA720, 0xA7FF) || in(0xAB30, 0xAB6F) ||
        in(0xFF21, 0xFF5A)) return ReadingScript::Latin;
    return ReadingScript::Unknown;
}

inline std::vector<ReadingRun> readingRuns(std::wstring_view text, std::wstring_view primary,
                                         std::wstring_view alternate, LANGID tag) {
    constexpr size_t maxRuns = 32;
    primary = readingLanguage(primary);
    alternate = readingLanguage(alternate);
    if (text.empty() || alternate.empty() || primary == alternate) return {{text, false}};
    wchar_t taggedLocale[LOCALE_NAME_MAX_LENGTH]{};
    if (tag) LCIDToLocaleName(MAKELCID(tag, SORT_DEFAULT), taggedLocale, LOCALE_NAME_MAX_LENGTH, 0);
    const bool taggedAlternate = readingLanguage(taggedLocale) == alternate;
    const auto target = readingScript(alternate);
    if (readingScript(primary) == target) return {{text, taggedAlternate}};

    // A fragment's LANGID can be inherited from the client. Use it for neutral
    // text or shared scripts, but not to override a visibly different script.
    std::vector<ReadingRun> runs;
    bool seen = false, route = false;
    size_t start = 0;
    for (size_t offset = 0; offset < text.size();) {
        uint32_t code = text[offset];
        size_t units = 1;
        if (inReadingRange(code, 0xD800, 0xDBFF) && offset + 1 < text.size() &&
            inReadingRange(text[offset + 1], 0xDC00, 0xDFFF)) {
            code = 0x10000 + ((code - 0xD800) << 10) + (text[offset + 1] - 0xDC00);
            units = 2;
        }
        const auto script = readingLetter(text.substr(offset, units), code);
        if (script != ReadingScript::Unknown) {
            const bool next = script == target;
            if (seen && next != route) {
                if (runs.size() == maxRuns - 1) return {{text, false}};
                runs.push_back({text.substr(start, offset - start), route});
                start = offset;
            }
            seen = true;
            route = next;
        }
        offset += units;
    }
    runs.push_back({text.substr(start), seen ? route : taggedAlternate});
    return runs;
}
}
