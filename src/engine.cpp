// SPDX-License-Identifier: GPL-3.0-or-later
#include "protocol.h"
#include <sapiddk.h>
#include <sperror.h>
#include <algorithm>
#include <atomic>
#include <cmath>
#include <mutex>
#include <memory>
#include <optional>
#include <string_view>
#include <vector>
#include "BookmarkTail.h"
#include "backend.h"
#include "SapiImportEnumerator.h"
#include "graphics.h"
#include "SapiTrace.h"
#include "Spelling.h"
#include "ReadingFallback.h"

using namespace phonon;
static const CLSID EngineId = {0x5261ca16,0x3c40,0x4ad8,{0x8e,0xc6,0x4d,0x46,0x50,0x48,0x53,0x41}};
static const IID TtsInterface = {0xa74d7c8e,0x4cc5,0x4f2f,{0xa6,0xeb,0x80,0x4d,0xee,0x18,0x50,0x0e}};
static const GUID PcmFormat = {0xc31adbae,0x527f,0x4ff5,{0xa2,0x30,0xf6,0x2b,0xb6,0x1f,0xf7,0x0c}};
static HMODULE module;
static std::atomic<long> objects{0};
static bool detaching = false;

static bool shortWord(std::wstring_view text) {
    constexpr std::wstring_view whitespace=L" \t\r\n";
    const size_t start=text.find_first_not_of(whitespace);
    if (start==text.npos) return false;
    text=text.substr(start,text.find_last_not_of(whitespace)-start+1);
    constexpr std::wstring_view punctuation=L".?!,;:\u2026\u3002\uff01\uff1f\uff0c\u061f\u060c";
    return text.size()<=32 && text.find_first_of(whitespace)==text.npos && text.find_first_of(punctuation)==text.npos;
}

static bool followedByBookmarkedWord(const SPVTEXTFRAG* fragment,std::wstring_view text) {
    auto next=fragment->pNext;
    if (fragment->State.eAction!=SPVA_Speak || !fragment->State.Volume || !shortWord(text) ||
        !next || next->State.eAction!=SPVA_Bookmark) return false;
    do { next=next->pNext; } while (next && next->State.eAction==SPVA_Bookmark);
    return next && next->State.eAction==SPVA_Speak && next->pTextStart && next->ulTextLen<=32 &&
        shortWord({next->pTextStart,next->ulTextLen});
}

class Child {
    Handle input, output, process, job;
public:
    Handle cancel;
    bool aborted = false;
    bool gpu = true;
    DWORD gpuRetryGeneration = 0;
    std::wstring adapter;
    ~Child() { stop(); }
    bool running() const { return process.value && WaitForSingleObject(process, 0) == WAIT_TIMEOUT; }
    bool uses(Backend backend) const { return hasBackend(process, backend); }
    void stop() {
        if (cancel.value) SetEvent(cancel);
        input.reset();
        if (!detaching && process.value && WaitForSingleObject(process, 1500) == WAIT_TIMEOUT) {
            TerminateJobObject(job, 1);
            WaitForSingleObject(process, 1500);
        }
        output.reset(); cancel.reset(); process.reset(); job.reset();
    }
    bool start(const std::wstring& root, bool readingFallback = false) {
        stop();
        SECURITY_ATTRIBUTES security{sizeof(security),nullptr,TRUE};
        HANDLE childRead = nullptr, parentWrite = nullptr, parentRead = nullptr, childWrite = nullptr;
        if (!CreatePipe(&childRead, &parentWrite, &security, 65536)) return false;
        Handle read(childRead); input.reset(parentWrite);
        SetHandleInformation(input, HANDLE_FLAG_INHERIT, 0);
        if (!CreatePipe(&parentRead, &childWrite, &security, 65536)) return false;
        Handle write(childWrite); output.reset(parentRead);
        SetHandleInformation(output, HANDLE_FLAG_INHERIT, 0);
        cancel.reset(CreateEventW(&security, TRUE, FALSE, nullptr));
        Handle null(CreateFileW(L"NUL", GENERIC_WRITE, FILE_SHARE_WRITE | FILE_SHARE_READ,
            &security, OPEN_EXISTING, 0, nullptr));
        if (!cancel.value || null.value == INVALID_HANDLE_VALUE) return false;
        HANDLE allowed[] = {read, write, cancel, null};
        SIZE_T bytes = 0;
        InitializeProcThreadAttributeList(nullptr, 1, 0, &bytes);
        std::vector<char> storage(bytes);
        auto attrs = reinterpret_cast<LPPROC_THREAD_ATTRIBUTE_LIST>(storage.data());
        if (!InitializeProcThreadAttributeList(attrs, 1, 0, &bytes)) return false;
        bool updated = UpdateProcThreadAttribute(attrs, 0, PROC_THREAD_ATTRIBUTE_HANDLE_LIST,
            allowed, sizeof(allowed), nullptr, nullptr);
        STARTUPINFOEXW startup{};
        startup.StartupInfo.cb = sizeof(startup);
        startup.StartupInfo.dwFlags = STARTF_USESTDHANDLES;
        startup.StartupInfo.hStdInput = read; startup.StartupInfo.hStdOutput = write;
        startup.StartupInfo.hStdError = null; startup.lpAttributeList = attrs;
        PROCESS_INFORMATION info{};
        std::wstring exe = root + L"\\PhononHost.exe";
        std::wstring command = L"\"" + exe + L"\" " + std::to_wstring(reinterpret_cast<uintptr_t>(cancel.value));
        if (readingFallback) { command += L" "; command += ReadingFallbackHostFlag; }
        bool created = updated && CreateProcessW(exe.c_str(), command.data(), nullptr, nullptr, TRUE,
            CREATE_NO_WINDOW | CREATE_SUSPENDED | EXTENDED_STARTUPINFO_PRESENT, nullptr, root.c_str(),
            &startup.StartupInfo, &info);
        DeleteProcThreadAttributeList(attrs);
        if (!created) return false;
        process.reset(info.hProcess); Handle thread(info.hThread);
        job.reset(CreateJobObjectW(nullptr,nullptr));
        JOBOBJECT_EXTENDED_LIMIT_INFORMATION limits{};
        limits.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
        if (!job.value || !SetInformationJobObject(job, JobObjectExtendedLimitInformation, &limits, sizeof(limits)) ||
            !AssignProcessToJobObject(job, process)) {
            TerminateProcess(process,1); WaitForSingleObject(process,1000); stop(); return false;
        }
        if (ResumeThread(thread) == static_cast<DWORD>(-1)) { stop(); return false; }
        return true;
    }
    bool read(void* buffer, size_t bytes, ISpTTSEngineSite* site, ULONGLONG deadline = 0) {
        auto dest = static_cast<char*>(buffer);
        auto progress = GetTickCount64();
        ULONGLONG cancelledAt = 0;
        while (bytes) {
            if (deadline && GetTickCount64() >= deadline) return false;
            DWORD actions = site->GetActions();
            if (actions & SPVES_SKIP) site->CompleteSkip(0);
            if (actions & SPVES_ABORT) {
                if (!aborted) { aborted = true; cancelledAt = GetTickCount64(); SetEvent(cancel); }
                else if (!cancelledAt) cancelledAt = GetTickCount64();
            }
            if ((cancelledAt && GetTickCount64() - cancelledAt > 2000) ||
                GetTickCount64() - progress > 60000) { stop(); return false; }
            DWORD available = 0;
            if (!PeekNamedPipe(output,nullptr,0,nullptr,&available,nullptr)) return false;
            if (!available) {
                if (!running()) return false;
                Sleep(5); continue;
            }
            DWORD count = 0;
            if (!ReadFile(output,dest,static_cast<DWORD>(std::min<size_t>(bytes,available)),&count,nullptr) || !count)
                return false;
            dest += count; bytes -= count; progress = GetTickCount64();
        }
        return true;
    }
    bool receive(Response& frame, std::vector<char>& data, ISpTTSEngineSite* site, ULONGLONG deadline = 0) {
        if (!read(&frame,sizeof(frame),site,deadline) || frame.magic != Magic || frame.bytes > MaxFrame)
            return false;
        data.resize(frame.bytes);
        return data.empty() || read(data.data(),data.size(),site,deadline);
    }
    bool send(const Request& r, const std::string& text, const std::string& voice, const std::string& language) {
        aborted = false; ResetEvent(cancel);
        return writeExact(input,&r,sizeof(r)) && writeExact(input,text.data(),text.size()) &&
            writeExact(input,voice.data(),voice.size()) && writeExact(input,language.data(),language.size());
    }
};

// Only idle engines are reused. Active SAPI clients never share a synthesis pipe.
static std::mutex idleMutex;
static std::unique_ptr<Child> idleChild;
static std::unique_ptr<Child> acquireChild() {
    std::lock_guard<std::mutex> lock(idleMutex);
    if (idleChild) return std::move(idleChild);
    return std::make_unique<Child>();
}
static void releaseChild(std::unique_ptr<Child> child) {
    if (!child || !child->running()) return;
    std::lock_guard<std::mutex> lock(idleMutex);
    if (!idleChild) idleChild = std::move(child);
}

class Engine final : public ISpTTSEngine, public ISpObjectWithToken {
    std::atomic<ULONG> refs{1};
    ISpObjectToken* token = nullptr;
    std::unique_ptr<Child> child;
    std::unique_ptr<Child> readingChild;
    ReadingVoice readingVoice;
    std::mutex mutex;
    std::wstring voice = L"Maeve", language = L"en";
    bool americanEnglish = false, britishEnglish = false;
    DWORD gpuRetryGeneration = 0;
    HRESULT write(ISpTTSEngineSite* site, const void* data, ULONG bytes, ULONGLONG& offset, Child* active = nullptr) {
        USHORT volume = 100; site->GetVolume(&volume);
        std::vector<short> scaled(bytes / sizeof(short));
        const auto samples = static_cast<const short*>(data);
        for (size_t i = 0; i < scaled.size(); ++i)
            scaled[i] = static_cast<short>(samples[i] * std::min<USHORT>(volume,100) / 100);
        auto pcm = reinterpret_cast<const char*>(scaled.data());
        while (bytes) {
            if (site->GetActions() & SPVES_ABORT) { if (active) SetEvent(active->cancel); return S_FALSE; }
            ULONG sent = 0;
            HRESULT hr = site->Write(pcm, bytes, &sent);
            if (FAILED(hr)) return hr;
            if (!sent || sent > bytes) return E_FAIL;
            pcm += sent; bytes -= sent; offset += sent;
        }
        return S_OK;
    }
    HRESULT request(const std::wstring& text, const SPVSTATE& state, ISpTTSEngineSite* site, ULONGLONG& offset,
        bool compactBookmarkTail=false, bool alternate=false) {
        // Emoji names may be longer than the original fragment. Bound each translated
        // request by the UTF-8 wire limit and keep the trailing bookmark on the last part.
        constexpr size_t koreanLimit = MaxText / 3;
        if (text.size() > koreanLimit && readingLanguage(alternate ? readingVoice.locale : language) == L"ko") {
            size_t start = 0;
            while (start < text.size()) {
                size_t end = std::min(start + koreanLimit, text.size());
                if (end < text.size()) {
                    const auto split = text.find_last_of(L" \n\t", end - 1);
                    if (split != text.npos && split > start) end = split + 1;
                    if (text[end-1] >= 0xd800 && text[end-1] <= 0xdbff) --end;
                }
                if (site->GetActions() & SPVES_ABORT) return S_FALSE;
                HRESULT hr = request(text.substr(start, end - start), state, site, offset,
                                     compactBookmarkTail && end == text.size(), alternate);
                if (hr != S_OK) return hr;
                start = end;
            }
            return S_OK;
        }
        auto& active = alternate ? readingChild : child;
        const bool gpu = setting(L"UseGpu", 1) != 0;
        const auto adapter = gpu ? selectedAdapter() : std::wstring{};
        if (!active) active = alternate ? std::make_unique<Child>() : acquireChild();
        if (active->running() && (active->gpu != gpu || active->adapter != adapter)) active->stop();
        active->gpu = gpu;
        active->adapter = adapter;
        ULONGLONG firstFrameDeadline = 0;
        if (!active->running()) {
            active->gpuRetryGeneration = gpuRetryGeneration;
            if (!active->start(directory(module), alternate)) return HRESULT_FROM_WIN32(ERROR_PROCESS_ABORTED);
            constexpr ULONGLONG alternateStartupTimeoutMs = 8000;
            if (alternate) firstFrameDeadline = GetTickCount64() + alternateStartupTimeoutMs;
        }
        Request request;
        auto input = utf8(text), speaker = utf8(alternate ? readingVoice.name : voice),
            locale = utf8(alternate ? readingVoice.locale : language);
        if (!alternate && britishEnglish && locale == "en" && (!state.LangID || PRIMARYLANGID(state.LangID) == LANG_ENGLISH))
            locale = "en-gb";
        long rate = 0;
        site->GetRate(&rate);
        request.textBytes = static_cast<uint32_t>(input.size());
        request.voiceBytes = static_cast<uint32_t>(speaker.size());
        request.languageBytes = static_cast<uint32_t>(locale.size());
        const float steps = static_cast<float>(rate) + state.RateAdj;
        constexpr float doubleSpeedStep = 5.f;
        // Preserve the existing curve through double speed and widen the upper half.
        request.speed = steps <= doubleSpeedStep
            ? std::max(.25f, std::exp2(steps / doubleSpeedStep))
            : 2.f * std::pow(MaxSpeed / 2.f, std::min(1.f, (steps - doubleSpeedStep) / doubleSpeedStep));
        request.pitch = std::clamp(std::pow(2.f, state.PitchAdj.MiddleAdj / 12.f), .5f, 2.f);
        request.volume = std::clamp(state.Volume / 100.f,0.f,1.f);
        request.gpu = gpu;
        if (!valid(request)) { active->stop(); return E_FAIL; }
        Response frame{};
        std::vector<char> data;
        bool firstFrameReady = false;
        if (gpu && active->gpuRetryGeneration != gpuRetryGeneration) {
            active->gpuRetryGeneration = gpuRetryGeneration;
            if (active->uses(Backend::CpuFallback)) {
                // Keep the working CPU helper until the replacement proves it can speak.
                constexpr ULONGLONG gpuRetryTimeoutMs = 5000;
                auto replacement = std::make_unique<Child>();
                replacement->adapter = adapter;
                replacement->gpuRetryGeneration = gpuRetryGeneration;
                const auto deadline = GetTickCount64() + gpuRetryTimeoutMs;
                if (replacement->start(directory(module), alternate) && replacement->send(request,input,speaker,locale) &&
                    replacement->receive(frame,data,site,deadline) && !replacement->aborted &&
                    ((frame.type == Frame::Audio && frame.bytes && frame.bytes % 2 == 0) ||
                     (frame.type == Frame::Done && frame.bytes == 0)) &&
                    replacement->uses(Backend::Vulkan)) {
                    firstFrameReady = true;
                    active.swap(replacement);
                } else if (replacement->aborted || (site->GetActions() & SPVES_ABORT)) {
                    return S_FALSE;
                }
            }
        }
        if (!firstFrameReady && !active->send(request,input,speaker,locale)) { active->stop(); return E_FAIL; }
        std::optional<BookmarkTail> tail;
        if (compactBookmarkTail) tail.emplace(state.Volume);
        auto emit=[&](const short* audio,size_t count) {
            return write(site,audio,static_cast<ULONG>(count*sizeof(short)),offset,active.get());
        };
        bool failed = false;
        while (true) {
            if (!firstFrameReady && !active->receive(frame,data,site,firstFrameDeadline)) {
                const bool cancelled = active->aborted;
                active->stop(); return cancelled ? S_FALSE : E_FAIL;
            }
            firstFrameDeadline = 0;
            firstFrameReady = false;
            if (frame.type == Frame::Done) {
                if (frame.bytes) { active->stop(); return E_FAIL; }
                if (failed) { active->stop(); return E_FAIL; }
                if (active->aborted) return S_FALSE;
                return tail ? tail->finish(emit) : S_OK;
            }
            if (frame.type == Frame::Error) { failed = true; continue; }
            if (frame.type != Frame::Audio || frame.bytes % 2) { active->stop(); return E_FAIL; }
            if (!active->aborted && !failed) {
                HRESULT hr = tail ? tail->push(reinterpret_cast<const short*>(data.data()),frame.bytes/sizeof(short),emit) :
                    write(site,data.data(),frame.bytes,offset,active.get());
                if (FAILED(hr)) { active->stop(); return hr; }
            }
        }
    }
public:
    Engine() { ++objects; }
    ~Engine() { releaseChild(std::move(child)); if (token) token->Release(); --objects; }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void** out) override {
        if (!out) return E_POINTER;
        *out = nullptr;
        if (id == IID_IUnknown || id == TtsInterface) *out = static_cast<ISpTTSEngine*>(this);
        else if (id == __uuidof(ISpObjectWithToken)) *out = static_cast<ISpObjectWithToken*>(this);
        else return E_NOINTERFACE;
        AddRef(); return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++refs; }
    ULONG STDMETHODCALLTYPE Release() override { auto n = --refs; if (!n) delete this; return n; }
    HRESULT STDMETHODCALLTYPE SetObjectToken(ISpObjectToken* value) override {
        if (!value) return E_POINTER;
        std::lock_guard<std::mutex> lock(mutex);
        if (token) return HRESULT_FROM_WIN32(ERROR_ALREADY_INITIALIZED);
        wchar_t* name = nullptr; wchar_t* code = nullptr;
        HRESULT hr = value->GetStringValue(L"VoiceName",&name);
        if (FAILED(hr)) return hr;
        hr = value->GetStringValue(L"PhononLanguage",&code);
        if (FAILED(hr)) { CoTaskMemFree(name); return hr; }
        voice = name; language = code; CoTaskMemFree(name); CoTaskMemFree(code);
        ISpDataKey* attributes = nullptr;
        if (language == L"en" && SUCCEEDED(value->OpenKey(L"Attributes", &attributes))) {
            wchar_t* voiceLcid = nullptr;
            if (SUCCEEDED(attributes->GetStringValue(L"Language", &voiceLcid))) {
                americanEnglish = std::wstring_view(voiceLcid) == L"409";
                britishEnglish = std::wstring_view(voiceLcid) == L"809";
                CoTaskMemFree(voiceLcid);
            }
            attributes->Release();
        }
        token = value; token->AddRef(); return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetObjectToken(ISpObjectToken** out) override {
        if (!out) return E_POINTER;
        *out = token; if (token) token->AddRef(); return token ? S_OK : CO_E_NOTINITIALIZED;
    }
    HRESULT STDMETHODCALLTYPE GetOutputFormat(const GUID*, const WAVEFORMATEX*, GUID* id, WAVEFORMATEX** out) override {
        if (!id || !out) return E_POINTER;
        *out = static_cast<WAVEFORMATEX*>(CoTaskMemAlloc(sizeof(WAVEFORMATEX)));
        if (!*out) return E_OUTOFMEMORY;
        **out = {WAVE_FORMAT_PCM,1,SampleRate,SampleRate*2,2,16,0};
        *id = PcmFormat; return S_OK;
    }
    HRESULT STDMETHODCALLTYPE Speak(DWORD, REFGUID format, const WAVEFORMATEX* wave,
        const SPVTEXTFRAG* fragment, ISpTTSEngineSite* site) override {
        if (!wave || !site) return E_POINTER;
        if (format != PcmFormat || wave->nSamplesPerSec != SampleRate ||
            wave->nChannels != 1 || wave->wBitsPerSample != 16 || wave->wFormatTag != WAVE_FORMAT_PCM)
            return E_INVALIDARG;
        std::lock_guard<std::mutex> lock(mutex);
        traceSpeak(fragment);
        gpuRetryGeneration = setting(GpuRetrySetting);
        const bool smoothSayAll=setting(L"SmoothSayAll")==1;
        ULONGLONG offset = 0;
        try {
            auto selected = configuredReadingVoice();
            if (!(selected == readingVoice)) { readingChild.reset(); readingVoice = std::move(selected); }
            bool alternateAvailable = !readingVoice.locale.empty() && readingLanguage(readingVoice.locale) != readingLanguage(language);
            if (alternateAvailable) {
                if (const auto* pack = publishedPack(utf8(readingVoice.locale)))
                    alternateAvailable = !installedPackPath(localAppData(), *pack).empty();
                if (alternateAvailable && importedVoiceId(utf8(readingVoice.name))) {
                    const auto imported = readImportMetadata(voiceStorage(), readingVoice.name + L".voice");
                    alternateAvailable = imported && imported->locale.native == readingLanguage(readingVoice.locale) &&
                        (readingLanguage(readingVoice.locale) != L"en" ||
                         (imported->locale.code == "en-GB") == (readingVoice.locale == L"en-gb"));
                }
            }
            if (!alternateAvailable) readingChild.reset();
            const bool singleFragment = fragment && !fragment->pNext;
            for (; fragment; fragment = fragment->pNext) {
                if (site->GetActions() & SPVES_ABORT) return S_OK;
                if (site->GetActions() & SPVES_SKIP) site->CompleteSkip(0);
                if (fragment->State.eAction == SPVA_Bookmark) {
                    if (!fragment->pTextStart || fragment->ulTextLen > MaxText) return E_INVALIDARG;
                    std::wstring bookmark(fragment->pTextStart,fragment->ulTextLen);
                    SPEVENT event{}; event.eEventId = SPEI_TTS_BOOKMARK;
                    event.elParamType = SPET_LPARAM_IS_STRING; event.ullAudioStreamOffset = offset;
                    event.lParam = reinterpret_cast<LPARAM>(bookmark.c_str());
                    event.wParam = wcstoul(bookmark.c_str(),nullptr,10);
                    HRESULT hr = site->AddEvents(&event,1); if (FAILED(hr)) return hr;
                    continue;
                }
                if (fragment->State.eAction == SPVA_Silence) {
                    uint64_t bytes = static_cast<uint64_t>(fragment->State.SilenceMSecs) * SampleRate / 1000 * 2;
                    short silence[2400]{};
                    while (bytes) {
                        ULONG count = static_cast<ULONG>(std::min<uint64_t>(bytes,sizeof(silence)));
                        HRESULT hr = write(site,silence,count,offset); if (hr != S_OK) return FAILED(hr) ? hr : S_OK;
                        bytes -= count;
                    }
                    continue;
                }
                if (!fragment->pTextStart || !fragment->ulTextLen || fragment->State.eAction == SPVA_ParseUnknownTag) continue;
                std::wstring_view text(fragment->pTextStart,fragment->ulTextLen);
                const auto runs = readingRuns(text, language, alternateAvailable ? readingVoice.locale : L"", fragment->State.LangID);
                for (const auto& run : runs) {
                    const auto render = [&](std::wstring_view input, bool spell, bool compactTail) {
                        auto prompt = [&](bool alternate) -> std::wstring {
                            const auto& speechLanguage = alternate ? readingVoice.locale : language;
                            const auto base = readingLanguage(speechLanguage);
                            if (spell) return spellingPrompt(input, base, alternate ? speechLanguage == L"en" : americanEnglish);
                            if (singleFragment && input.size() == text.size()) {
                                if (auto name = isolatedArabicPrompt(input, base); !name.empty()) return std::wstring(name);
                            }
                            if (emojiNames(base)) return koreanEmoji(input, base);
                            return expandControl(std::wstring(input), base);
                        };
                        if (run.fallback && alternateAvailable) {
                            const auto before = offset;
                            const auto hr = request(prompt(true), fragment->State, site, offset, compactTail, true);
                            if (!FAILED(hr)) return hr;
                            alternateAvailable = false;
                            if (site->GetActions() & SPVES_ABORT) return S_FALSE;
                            if (offset != before) return S_OK; // Do not repeat partially delivered text.
                        }
                        return request(prompt(false), fragment->State, site, offset, compactTail);
                    };
                    const auto segment = run.text;
                    if (fragment->State.eAction == SPVA_SpellOut) {
                        for (size_t position = 0; position < segment.size();) {
                            size_t length = 1;
                            if (position + 1 < segment.size() && ((segment[position] >= 0xd800 && segment[position] <= 0xdbff) ||
                                isHamzaAboveAlif(segment.substr(position,2),run.fallback ? readingVoice.locale : language))) length = 2;
                            const auto base = readingLanguage(run.fallback ? readingVoice.locale : language);
                            if (base == L"ar") {
                                while (position + length < segment.size() && arabicMark(segment[position + length])) ++length;
                            }
                            if (emojiNames(base)) {
                                std::wstring_view name;
                                if (auto count = koreanEmojiLength(segment.substr(position), name, base)) length = count;
                            }
                            HRESULT hr = render(segment.substr(position,length),true,false);
                            if (hr != S_OK) return FAILED(hr) ? hr : S_OK;
                            position += length;
                        }
                        continue;
                    }
                    for (size_t start = 0; start < segment.size();) {
                        size_t end = std::min(start + 3000,segment.size());
                        if (end < segment.size()) {
                            size_t split = segment.find_last_of(L".!?;\n ",end - 1);
                            if (split != segment.npos && split > start) end = split + 1;
                            if (end && segment[end-1] >= 0xd800 && segment[end-1] <= 0xdbff) --end;
                        }
                        const bool compactTail=smoothSayAll && runs.size()==1 && start==0 && end==segment.size() &&
                            followedByBookmarkedWord(fragment,text);
                        HRESULT hr = render(segment.substr(start,end-start),false,compactTail);
                        if (hr != S_OK) return FAILED(hr) ? hr : S_OK;
                        start = end;
                    }
                }
            }
            return S_OK;
        } catch (...) { if (child) child->stop(); readingChild.reset(); return E_FAIL; }
    }
};

class Factory final : public IClassFactory {
    std::atomic<ULONG> refs{1};
    const bool enumerator;
public:
    explicit Factory(bool enumerate) : enumerator(enumerate) { ++objects; }
    ~Factory() { --objects; }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void** out) override {
        if (!out) return E_POINTER;
        *out = nullptr;
        if (id != IID_IUnknown && id != IID_IClassFactory) return E_NOINTERFACE;
        *out = this; AddRef(); return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++refs; }
    ULONG STDMETHODCALLTYPE Release() override { auto n = --refs; if (!n) delete this; return n; }
    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer, REFIID id, void** out) override {
        if (!out) return E_POINTER;
        *out = nullptr;
        if (outer) return CLASS_E_NOAGGREGATION;
        if (enumerator) return createImportEnumerator(objects,id,out);
        try { auto engine = new Engine; HRESULT hr = engine->QueryInterface(id,out); engine->Release(); return hr; }
        catch (...) { return E_OUTOFMEMORY; }
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL lock) override { if (lock) ++objects; else --objects; return S_OK; }
};
extern "C" HRESULT __stdcall DllGetClassObject(REFCLSID clsid, REFIID id, void** out) {
    if (!out) return E_POINTER;
    *out = nullptr;
    if (clsid != EngineId && clsid != ImportEnumeratorId) return CLASS_E_CLASSNOTAVAILABLE;
    auto factory = new (std::nothrow) Factory(clsid == ImportEnumeratorId);
    if (!factory) return E_OUTOFMEMORY;
    HRESULT hr = factory->QueryInterface(id,out); factory->Release(); return hr;
}
extern "C" HRESULT __stdcall DllCanUnloadNow() {
    if (objects != 0) return S_FALSE;
    std::unique_ptr<Child> idle;
    {
        std::lock_guard<std::mutex> lock(idleMutex);
        idle = std::move(idleChild);
    }
    idle.reset();
    return objects == 0 ? S_OK : S_FALSE;
}
BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) { module = instance; DisableThreadLibraryCalls(instance); }
    if (reason == DLL_PROCESS_DETACH) detaching = true;
    return TRUE;
}
