// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#include <string>
#include <regex>

namespace phonon {
inline std::string frenchCount(unsigned n, bool beforeMille = false) {
    static const std::string small[] = {
        "zéro","un","deux","trois","quatre","cinq","six","sept","huit","neuf",
        "dix","onze","douze","treize","quatorze","quinze","seize"
    };
    static const std::string tens[] = {"","","vingt","trente","quarante","cinquante","soixante"};
    if (n < 17) return small[n];
    if (n < 20) return "dix-" + small[n-10];
    if (n < 80) {
        unsigned base = n < 70 ? n/10 : 6, rest = n - 10*base;
        if (!rest) return tens[base];
        return tens[base] + (rest == 1 || rest == 11 ? " et " : "-") + frenchCount(rest);
    }
    if (n == 80) return beforeMille ? "quatre-vingt" : "quatre-vingts";
    if (n < 100) return "quatre-vingt-" + frenchCount(n-80);
    if (n < 1000) {
        auto head = (n < 200 ? "" : small[n/100] + " ") + "cent";
        if (n%100) return head + " " + frenchCount(n%100, beforeMille);
        return head + (n >= 200 && !beforeMille ? "s" : "");
    }
    auto head = (n < 2000 ? "" : frenchCount(n/1000, true) + " ") + "mille";
    return n%1000 ? head + " " + frenchCount(n%1000) : head;
}

inline std::string frenchPosition(const std::string& text) {
    if (text.size() < 7 || text.size() > 96) return text;
    static const std::regex position(
        "[ \\t]*(0|[1-9][0-9]{0,5})[ \\t]+sur[ \\t]+([1-9][0-9]{0,5})(\\.?)[ \\t]*",
        std::regex::icase);
    std::string value = text;
    for (const std::string space : {"\u00a0", "\u202f"}) {
        for (auto i = value.find(space); i != value.npos; i = value.find(space, i + 1))
            value.replace(i, space.size(), " ");
    }
    std::smatch match;
    if (!std::regex_match(value, match, position)) return text;
    unsigned index = std::stoul(match[1]), total = std::stoul(match[2]);
    if (index > total) return text;
    return frenchCount(index) + (index >= 100 ? ", sur " : " sur ") + frenchCount(total) + match[3].str();
}
}
