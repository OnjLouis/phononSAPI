// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#include "LanguagePackPaths.h"

namespace phonon {
struct PackVoiceList {
    std::string_view language;
    const wchar_t* native;
    const wchar_t* lcid;
    const wchar_t* displayLanguage;
    std::array<const wchar_t*, 6> names;
};

inline constexpr PackVoiceList PublishedPackVoices[] = {
    {"ar", L"ar", L"401", L"Arabic", {L"Asma", L"Zainab", L"Tala", L"Ammar", L"Bilal", L"Suhaib"}},
    {"fi", L"fi", L"40b", L"Finnish", {L"Emmi", L"Aino", L"Sami", L"Petri", L"Juha"}},
    {"hi", L"hi", L"439", L"Hindi", {L"Neha", L"Priya", L"Shreya", L"Siddharth", L"Aditya", L"Rahul"}},
    {"it", L"it", L"410", L"Italian", {L"Giulia", L"Martina", L"Francesca", L"Luca", L"Matteo", L"Corrado"}},
    {"ja", L"ja", L"411", L"Japanese", {L"Yui", L"Rina", L"Haruka", L"Kenji", L"Takumi", L"Haruto"}},
    {"ko", L"ko", L"412", L"Korean", {L"Yerin", L"Mijin", L"Hyesun", L"Hyunwoo", L"Jinwoo", L"Kyungmin"}},
    {"nl", L"nl", L"413", L"Dutch", {L"Ingrid", L"Eva", L"Annemiek", L"Thijs", L"Rutger", L"Maarten"}},
    {"no", L"no", L"414", L"Norwegian", {L"Hanne", L"Marte", L"Eirik", L"Morten", L"Kjetil"}},
    {"pl", L"pl", L"415", L"Polish", {L"Karolina", L"Marta", L"Natalia", L"Pawe\u0142", L"\u0141ukasz", L"Micha\u0142"}},
    {"sv", L"sv", L"41d", L"Swedish", {L"Mattias", L"Gustav", L"Fredrik", L"Lovisa", L"Maja", L"Saga"}},
};
} // namespace phonon
