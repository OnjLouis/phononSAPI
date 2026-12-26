// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#include <algorithm>
#include <cwctype>
#include <string>
#include <string_view>
#include <unordered_map>

namespace phonon {
using EmojiNames = std::unordered_map<std::wstring_view, std::wstring_view>;
inline const EmojiNames* emojiNames(std::wstring_view language) {
    if (language == L"ar") {
        static const EmojiNames names = {
#include "Emoji_ar.inc"
        };
        return &names;
    }
    if (language == L"fi") {
        static const EmojiNames names = {
#include "Emoji_fi.inc"
        };
        return &names;
    }
    if (language == L"hi") {
        static const EmojiNames names = {
#include "Emoji_hi.inc"
        };
        return &names;
    }
    if (language == L"it") {
        static const EmojiNames names = {
#include "Emoji_it.inc"
        };
        return &names;
    }
    if (language == L"ja") {
        static const EmojiNames names = {
#include "Emoji_ja.inc"
        };
        return &names;
    }
    if (language == L"ko") {
        static const EmojiNames names = {
#include "KoreanEmoji.inc"
        };
        return &names;
    }
    if (language == L"nl") {
        static const EmojiNames names = {
#include "Emoji_nl.inc"
        };
        return &names;
    }
    if (language == L"no" || language == L"nb") {
        static const EmojiNames names = {
#include "Emoji_no.inc"
        };
        return &names;
    }
    if (language == L"pl") {
        static const EmojiNames names = {
#include "Emoji_pl.inc"
        };
        return &names;
    }
    if (language == L"sv") {
        static const EmojiNames names = {
#include "Emoji_sv.inc"
        };
        return &names;
    }
    return nullptr;
}

inline size_t koreanEmojiLength(std::wstring_view input, std::wstring_view& name, std::wstring_view language = L"ko") {
    const auto* names = emojiNames(language);
    if (!names) return 0;
    constexpr size_t maxSequenceUnits = 16;
    for (size_t size = std::min(input.size(), maxSequenceUnits); size; --size) {
        const auto found = names->find(input.substr(0, size));
        if (found == names->end()) continue;
        if (input.size() > size && input[size] == 0xfe0e) return 0;
        name = found->second;
        return size;
    }
    return 0;
}

inline std::wstring koreanEmoji(std::wstring_view input, std::wstring_view language = L"ko") {
    std::wstring result;
    for (size_t start = 0; start < input.size();) {
        const wchar_t ch = input[start];
        std::wstring_view name;
        const bool decorated = start+1 < input.size() && (input[start+1] == 0xfe0f || input[start+1] == 0x20e3);
        const size_t count = (ch < 0x2000 && !decorated) || (ch >= 0xac00 && ch <= 0xd7a3)
            ? 0 : koreanEmojiLength(input.substr(start), name, language);
        if (!count) { result += ch; ++start; continue; }
        if (!result.empty() && !std::iswspace(result.back())) result += L' ';
        result += name;
        start += count;
        if (start < input.size() && !std::iswspace(input[start])) result += L' ';
    }
    return result;
}
}
