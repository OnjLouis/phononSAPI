#include "../src/Spelling.h"
#include <cassert>

int main() {
    using namespace phonon;
    assert(koreanEmoji(L"😀", L"ar") == L"وجه بابتسامة عريضة");
    assert(koreanEmoji(L"😀", L"fi") == L"leveä hymy");
    assert(koreanEmoji(L"😀", L"hi") == L"दाँत दिखाता चेहरा");
    assert(koreanEmoji(L"😀", L"it") == L"faccina con un gran sorriso");
    assert(koreanEmoji(L"😀", L"ja") == L"にっこり笑う");
    assert(koreanEmoji(L"😀", L"ko") == L"활짝 웃는 얼굴");
    assert(koreanEmoji(L"😀", L"nl") == L"grijnzend gezicht");
    assert(koreanEmoji(L"😀", L"no") == L"glisefjes");
    assert(koreanEmoji(L"😀", L"pl") == L"szeroko uśmiechnięta twarz");
    assert(koreanEmoji(L"😀", L"sv") == L"ansikte med stort leende");
    assert(koreanEmoji(L"안녕😀오늘") == L"안녕 활짝 웃는 얼굴 오늘");
    assert(koreanEmoji(L"👩🏽‍💻 🇰🇷") == L"여자 기술 전문가: 갈색 피부 깃발: 대한민국");
    assert(koreanEmoji(L"한글 © 1 * #") == L"한글 © 1 * #");
    assert(koreanEmoji(L"😀👍🏽") == L"활짝 웃는 얼굴 올린 엄지: 갈색 피부");
    assert(spellingPrompt(L"بَ", L"ar", false) == L"بَاء فَتْحَة!");
    assert(spellingPrompt(L"بِ", L"ar", false) == L"بَاء كَسْرَة!");
    assert(spellingPrompt(L"بُ", L"ar", false) == L"بَاء ضَمَّة!");
    assert(spellingPrompt(L"بّ", L"ar", false) == L"بَاء شَدَّة!");
    assert(spellingPrompt(L"بٌ", L"ar", false) == L"بَاء تَنْوِين الضَّمّ!");
    assert(spellingPrompt(L"بْ", L"ar", false) == L"بَاء سُكُون!");
    assert(spellingPrompt(L"بًّ", L"ar", false) == L"بَاء شَدَّة تَنْوِين الفَتْح!");
    assert(spellingPrompt(L"بِّ", L"ar", false) == L"بَاء شَدَّة كَسْرَة!");
    assert(spellingPrompt(L"ٍ", L"ar", false) == L"تَنْوِين الكَسْر!");
    assert(spellingPrompt(L"ر", L"ar", false) == L"رَاء!");
    assert(isolatedArabicPrompt(L"كَتَبَ", L"ar").empty());
    assert(isolatedArabicPrompt(L"ر", L"ar") == L"رَاء!");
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
    constexpr auto lineHamza = L"\u0621";
    constexpr auto lineHamzaName = L"\u0647\u064e\u0645\u0652\u0632\u064e\u0629 \u0639\u064e\u0644\u064e\u0649 \u0627\u0644\u0633\u0651\u064e\u0637\u0652\u0631!";
    assert(spellingPrompt(lineHamza, L"ar", false) == lineHamzaName);
    assert(isolatedArabicPrompt(lineHamza, L"ar") == lineHamzaName);
    assert(isolatedArabicPrompt(lineHamza, L"en").empty());
    assert(isolatedArabicPrompt(L"\u0634\u064a\u0621", L"ar").empty());
    assert(spellingPrompt(L"\u0629", L"ar", false) ==
        L"\u062a\u064e\u0627\u0621\u0652 \u0645\u064e\u0631\u0652\u0628\u064f\u0648\u0637\u064e\u0629!");
    assert(spellingPrompt(L"\u0649", L"ar", false) ==
        L"\u0623\u064e\u0644\u0650\u0641\u0652 \u0645\u064e\u0642\u0652\u0635\u064f\u0648\u0631\u064e\u0629!");
    assert(spellingPrompt(L"\u0629", L"en", false) == L"\u0629");
    assert(spellingPrompt(L"\u0645\u0639\u0649", L"ar", false) == L"\u0645\u0639\u0649");
    assert(isolatedArabicPrompt(L"\u0629", L"ar") == spellingPrompt(L"\u0629", L"ar", false));
    assert(isolatedArabicPrompt(L"\u0649", L"ar") == spellingPrompt(L"\u0649", L"ar", false));
    assert(isolatedArabicPrompt(L"\u0645\u062f\u0631\u0633\u0629 \u062d\u062a\u0649", L"ar").empty());
    assert(isolatedArabicPrompt(L"\u0649", L"en").empty());
    assert(spellingPrompt(L"?", L"en", true) == L"?");
    assert(spellingPrompt(L"12", L"en", true) == L"12");
    assert(expandControl(L"Hold CTRL (or tap Ctrl).", L"en") == L"Hold Control (or tap Control).");
    assert(expandControl(L"Ctrl Ctrl", L"en") == L"Control Control");
    assert(expandControl(L"Ctrl+A Ctrl + A Dr St ctrl.exe path/ctrl", L"en") == L"Ctrl+A Ctrl + A Dr St ctrl.exe path/ctrl");
    assert(expandControl(L"Ctrl.", L"de") == L"Ctrl.");
}
