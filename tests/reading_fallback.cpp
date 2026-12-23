// SPDX-License-Identifier: GPL-3.0-or-later
#include "../src/ReadingFallback.h"
#include <cassert>

int wmain() {
    using phonon::readingRuns;
    auto mixed = readingRuns(L"Before \u0645\u0631\u062d\u0628\u0627 after", L"en", L"ar", 0x809);
    assert(mixed.size() == 3 && mixed[0].text == L"Before " && !mixed[0].fallback);
    assert(mixed[1].text == L"\u0645\u0631\u062d\u0628\u0627 " && mixed[1].fallback);
    assert(mixed[2].text == L"after" && !mixed[2].fallback);
    assert(!readingRuns(L"Goedemorgen", L"en", L"nl", 0x809)[0].fallback);
    assert(readingRuns(L"105", L"en", L"nl", 0x413)[0].fallback);
    assert(!readingRuns(L"Salut", L"en", L"nl", 0x40c)[0].fallback);
    assert(readingRuns(L"\u0939\u093f\u0928\u094d\u0926\u0940", L"en", L"hi", 0)[0].fallback);
    assert(readingRuns(L"\U00020000", L"sv", L"ja", 0)[0].fallback);
    assert(readingRuns(L"\ud55c\uae00", L"en", L"ko", 0)[0].fallback);
    assert(readingRuns(L"\u0645 English", L"ar", L"en-gb", 0x401)[1].fallback);
    assert(!readingRuns(L"105", L"en", L"en-gb", 0x809)[0].fallback);
    std::wstring many;
    for (int i=0; i<40; ++i) many += L"a \u0645 ";
    const auto capped = readingRuns(many, L"en", L"ar", 0);
    assert(capped.size() == 1 && !capped[0].fallback && capped[0].text == many);
}
