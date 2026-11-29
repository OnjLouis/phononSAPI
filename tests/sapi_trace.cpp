// SPDX-License-Identifier: GPL-3.0-or-later
#include "../src/SapiTrace.h"
#include <cassert>

int main() {
    SPVTEXTFRAG speak{}, bookmark{};
    speak.State.eAction = SPVA_Speak;
    speak.pTextStart = L"Private text not recorded";
    speak.ulTextLen = 25;
    speak.pNext = &bookmark;
    bookmark.State.eAction = SPVA_Bookmark;
    bookmark.pTextStart = L"Private tag";
    bookmark.ulTextLen = 11;
    assert(phonon::traceFragments(&speak) == "Speak " + std::to_string(SPVA_Speak) + ":25 " +
        std::to_string(SPVA_Bookmark) + ":11\r\n");
    bookmark.pNext = &speak;
    assert(phonon::traceFragments(&speak).size() < 512);
    assert(phonon::traceFragments(&speak).find("...") != std::string::npos);
    assert(phonon::traceActive(phonon::TraceDuration + 1, 1));
    assert(!phonon::traceActive(phonon::TraceDuration + 2, 1));
    assert(!phonon::traceActive(1, 1));
}
