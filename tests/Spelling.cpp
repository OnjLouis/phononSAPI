#include "../src/Spelling.h"
#include <cassert>

int main() {
    using namespace phonon;
    assert(spellingPrompt(L"G", L"en", false) == L"jee!");
    assert(spellingPrompt(L"U", L"en", false) == L"you!");
    assert(spellingPrompt(L"Z", L"en", false) == L"zed!");
    assert(spellingPrompt(L"Z", L"en", true) == L"zee!");
    assert(spellingPrompt(L"\u0667", L"pl", false) == L"siedem!");
    assert(spellingPrompt(L"6", L"no", false) == L"seks!!");
    assert(spellingPrompt(L"\u062f", L"ar", false) == L"\u062f\u064e\u0627\u0644\u0652!");
    constexpr auto hamzaName = L"\u0647\u064e\u0645\u0652\u0632\u064e\u0629 \u0641\u064e\u0648\u0652\u0642\u064e \u0627\u0644\u0623\u064e\u0644\u0650\u0641!";
    assert(spellingPrompt(L"\u0623", L"ar", false) == hamzaName);
    assert(spellingPrompt(L"\u0627\u0654", L"ar", false) == hamzaName);
    assert(spellingPrompt(L"?", L"en", true) == L"?");
    assert(spellingPrompt(L"12", L"en", true) == L"12");
    assert(expandControl(L"Hold CTRL (or tap Ctrl).", L"en") == L"Hold Control (or tap Control).");
    assert(expandControl(L"Ctrl Ctrl", L"en") == L"Control Control");
    assert(expandControl(L"Ctrl+A Ctrl + A Dr St ctrl.exe path/ctrl", L"en") == L"Ctrl+A Ctrl + A Dr St ctrl.exe path/ctrl");
    assert(expandControl(L"Ctrl.", L"de") == L"Ctrl.");
}
