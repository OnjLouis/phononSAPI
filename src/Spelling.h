// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#include "SpellingData.h"
#include <regex>
#include <string>

namespace phonon {
inline constexpr std::wstring_view hamzaAboveAlifName =
    L"\u0647\u064e\u0645\u0652\u0632\u064e\u0629 \u0641\u064e\u0648\u0652\u0642\u064e \u0627\u0644\u0623\u064e\u0644\u0650\u0641!";

inline bool isHamzaAboveAlif(std::wstring_view text, std::wstring_view language) {
    return language == L"ar" && (text == L"\u0623" || text == L"\u0627\u0654");
}

inline std::wstring_view isolatedArabicPrompt(std::wstring_view text, std::wstring_view language) {
    if (language != L"ar") return {};
    if (isHamzaAboveAlif(text, language)) return hamzaAboveAlifName;
    if (text == L"\u0621") return L"\u0647\u064e\u0645\u0652\u0632\u064e\u0629 \u0639\u064e\u0644\u064e\u0649 \u0627\u0644\u0633\u0651\u064e\u0637\u0652\u0631!";
    if (text == L"\u0629") return L"\u062a\u064e\u0627\u0621\u0652 \u0645\u064e\u0631\u0652\u0628\u064f\u0648\u0637\u064e\u0629!";
    if (text == L"\u0649") return L"\u0623\u064e\u0644\u0650\u0641\u0652 \u0645\u064e\u0642\u0652\u0635\u064f\u0648\u0631\u064e\u0629!";
    return {};
}

inline std::wstring spellingPrompt(std::wstring_view text, std::wstring_view language, bool americanEnglish) {
    if (auto name = isolatedArabicPrompt(text, language); !name.empty()) return std::wstring(name);
    if (text.size() != 1) return std::wstring(text);
    wchar_t glyph = text.front();
    for (auto zero : decimalStarts) {
        if (glyph >= zero && glyph <= zero + 9) { glyph = L'0' + (glyph - zero); break; }
    }
    if ((glyph >= 0xff21 && glyph <= 0xff3a) || (glyph >= 0xff41 && glyph <= 0xff5a)) glyph -= 0xfee0;
    if (americanEnglish && language == L"en" && (glyph == L'z' || glyph == L'Z')) return L"zee!";
    struct Table { std::wstring_view language; const SpellingRow* begin; const SpellingRow* end; };
    constexpr Table tables[] = {
#define PHONON_TABLE(code) {L"" #code, std::begin(spelling_##code), std::end(spelling_##code)}
        PHONON_TABLE(ar), PHONON_TABLE(de), PHONON_TABLE(en), PHONON_TABLE(es), PHONON_TABLE(fi),
        PHONON_TABLE(fr), PHONON_TABLE(hi), PHONON_TABLE(it), PHONON_TABLE(ja), PHONON_TABLE(ko),
        PHONON_TABLE(nl), PHONON_TABLE(no), PHONON_TABLE(pl), PHONON_TABLE(pt), PHONON_TABLE(sv),
#undef PHONON_TABLE
    };
    for (const auto& table : tables) {
        if (table.language != language) continue;
        for (auto row = table.begin; row != table.end; ++row) {
            if (row->glyphs.find(glyph) != std::wstring_view::npos) return std::wstring(row->prompt);
        }
        break;
    }
    return std::wstring(text);
}

inline std::wstring expandControl(const std::wstring& text, std::wstring_view language) {
    if (language != L"en" || text.find_first_of(L"cC") == text.npos) return text;
    static const std::wregex abbreviation(LR"((^|\s)([\[(]?)ctrl([\])]?[.,;:!?]?)(?!\S|\s*\+))", std::regex::icase);
    return std::regex_replace(text, abbreviation, L"$1$2Control$3");
}
}
