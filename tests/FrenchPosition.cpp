// SPDX-License-Identifier: GPL-3.0-or-later
#include <cassert>
#include <string>
#include "../src/FrenchPosition.h"

int main() {
    using phonon::frenchPosition;
    assert(frenchPosition("11 sur 33") == "onze sur trente-trois");
    assert(frenchPosition("101 sur 111") == "cent un, sur cent onze");
    assert(frenchPosition("999 sur 1000") == "neuf cent quatre-vingt-dix-neuf, sur mille");
    assert(frenchPosition("21\u00a0sur\u202f21.") == "vingt et un sur vingt et un.");
    assert(frenchPosition("71 SUR 77") == "soixante et onze sur soixante-dix-sept");
    assert(frenchPosition("80 sur 80000") == "quatre-vingts sur quatre-vingt mille");
    for (const char* text : {"01 sur 33", "11/33", "11 sur 33.txt", "chapitre 11 sur 33",
                             "34 sur 33", "3,5 sur 10", "11 sur\n33", "11 sur 1000000"})
        assert(frenchPosition(text) == text);
}
