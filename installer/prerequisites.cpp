// SPDX-License-Identifier: GPL-3.0-or-later
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <msi.h>
#include <msiquery.h>
#include <RestartManager.h>
#include <algorithm>
#include <array>
#include <string>
#include <vector>

namespace {
constexpr DWORD Avx2Feature = 40;
constexpr DWORD Net48Release = 528040;
constexpr UINT MaxResourceUsers = 1024;
constexpr DWORD SettingsExitTimeoutMs = 3000;
constexpr wchar_t ClassKey[] = L"SOFTWARE\\Classes\\CLSID\\{5261CA16-3C40-4AD8-8EC6-4D4650485341}\\InprocServer32";
std::wstring property(MSIHANDLE install, const wchar_t* name) {
    DWORD size = 0;
    wchar_t empty = L'\0';
    MsiGetPropertyW(install, name, &empty, &size);
    std::wstring value(size + 1, L'\0');
    ++size;
    if (MsiGetPropertyW(install, name, value.data(), &size) != ERROR_SUCCESS) return {};
    value.resize(size); return value;
}
int message(MSIHANDLE install, INSTALLMESSAGE type, const std::wstring& text) {
    MSIHANDLE record = MsiCreateRecord(1);
    MsiRecordSetStringW(record, 0, L"[1]");
    MsiRecordSetStringW(record, 1, text.c_str());
    int result=MsiProcessMessage(install,type,record);
    MsiCloseHandle(record);
    return result;
}
UINT fail(MSIHANDLE install, const std::wstring& text) {
    message(install,INSTALLMESSAGE_ERROR,text);
    return ERROR_INSTALL_FAILURE;
}
bool ownedRegistration(MSIHANDLE install, const std::wstring& folder) {
    HKEY root = property(install,L"PhononRegistryRoot") == L"HKCU" ? HKEY_CURRENT_USER : HKEY_LOCAL_MACHINE;
    for (bool x64 : {true,false}) {
        std::wstring key = property(install,x64?L"PhononRegistryPrefix64":L"PhononRegistryPrefix32") + ClassKey;
        wchar_t existing[32768]{}; DWORD bytes = sizeof(existing);
        LSTATUS result = RegGetValueW(root,key.c_str(),nullptr,
            RRF_RT_REG_SZ | (x64?RRF_SUBKEY_WOW6464KEY:RRF_SUBKEY_WOW6432KEY),nullptr,existing,&bytes);
        if (result == ERROR_FILE_NOT_FOUND || result == ERROR_PATH_NOT_FOUND) continue;
        std::wstring expected = folder + (x64?L"PhononSAPI64.dll":L"PhononSAPI32.dll");
        if (result != ERROR_SUCCESS || _wcsicmp(existing,expected.c_str())) return false;
    }
    return true;
}
bool resourceUsers(DWORD session, std::vector<RM_PROCESS_INFO>& users) {
    for (int attempt=0; attempt<4; ++attempt) {
        UINT needed=0,count=static_cast<UINT>(users.size()); DWORD reasons=0;
        DWORD result=RmGetList(session,&needed,&count,users.empty()?nullptr:users.data(),&reasons);
        if (result==ERROR_SUCCESS) { users.resize(count); return true; }
        if (result!=ERROR_MORE_DATA || needed<=count || needed>MaxResourceUsers) return false;
        users.resize(needed);
    }
    return false;
}
bool scanUsage(std::vector<LPCWSTR>& paths, std::vector<RM_PROCESS_INFO>& users) {
    DWORD session=0;
    wchar_t key[CCH_RM_SESSION_KEY + 1]{};
    if (RmStartSession(&session,0,key)!=ERROR_SUCCESS) return false;
    struct EndSession {DWORD id;~EndSession(){RmEndSession(id);}} end{session};
    users.clear();
    return RmRegisterResources(session,static_cast<UINT>(paths.size()),paths.data(),0,nullptr,0,nullptr)==ERROR_SUCCESS &&
        resourceUsers(session,users);
}
void waitForSettingsExit(const RM_UNIQUE_PROCESS& user, const std::wstring& settingsPath) {
    HANDLE process=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION|SYNCHRONIZE,FALSE,user.dwProcessId);
    if (!process) return;
    struct CloseProcess {HANDLE handle;~CloseProcess(){CloseHandle(handle);}} close{process};
    FILETIME started,exited,kernel,cpu;
    std::wstring path(32768,L'\0'); DWORD size=static_cast<DWORD>(path.size());
    if (GetProcessTimes(process,&started,&exited,&kernel,&cpu) && !CompareFileTime(&started,&user.ProcessStartTime) &&
        QueryFullProcessImageNameW(process,0,path.data(),&size) && !_wcsicmp(path.c_str(),settingsPath.c_str()))
        WaitForSingleObject(process,SettingsExitTimeoutMs);
}
std::wstring blockersMessage(const std::vector<RM_PROCESS_INFO>& users) {
    std::wstring text=L"These applications are using Phonon:\n\n";
    std::vector<std::wstring> names;
    for (const auto& user:users) {
        const wchar_t* name=user.strAppName[0]?user.strAppName:user.strServiceShortName;
        if (!name[0]) name=L"An app Windows could not identify";
        if (std::none_of(names.begin(),names.end(),[name](const std::wstring& existing){return !_wcsicmp(name,existing.c_str());}))
            names.emplace_back(name);
    }
    constexpr size_t MaxShownNames=12;
    size_t shown=(std::min)(names.size(),MaxShownNames);
    for (size_t i=0;i<shown;++i) text+=names[i]+L"\n";
    if (shown<names.size()) text+=L"And "+std::to_wstring(names.size()-shown)+L" more.\n";
    return text+L"\nIf your screen reader is listed, switch it to another voice and keep it running. Save your work and close the other listed applications. No apps were closed and no changes were made.";
}
}
extern "C" __declspec(dllexport) UINT __stdcall CheckPhononUsage(MSIHANDLE install) {
    try {
#ifdef PHONON_ARM_CPU_ONLY
        using MachineQuery = BOOL (WINAPI*)(HANDLE, USHORT*, USHORT*);
        auto query = reinterpret_cast<MachineQuery>(GetProcAddress(GetModuleHandleW(L"kernel32.dll"),"IsWow64Process2"));
        USHORT process = 0, machine = 0;
        if (!query || !query(GetCurrentProcess(), &process, &machine) || machine != IMAGE_FILE_MACHINE_ARM64)
            return fail(install,L"This Phonon SAPI installer is for Windows on ARM64.");
#else
        if (!IsProcessorFeaturePresent(Avx2Feature)) return fail(install,L"Phonon SAPI requires an AVX2-capable processor.");
#endif
        DWORD release = 0, bytes = sizeof(release);
        if (RegGetValueW(HKEY_LOCAL_MACHINE,L"SOFTWARE\\Microsoft\\NET Framework Setup\\NDP\\v4\\Full",L"Release",
            RRF_RT_REG_DWORD | RRF_SUBKEY_WOW6464KEY,nullptr,&release,&bytes) != ERROR_SUCCESS || release < Net48Release)
            return fail(install,L"Install Microsoft .NET Framework 4.8 before installing Phonon SAPI.");
        std::wstring folder = property(install,L"INSTALLFOLDER");
        if (folder.empty()) return fail(install,L"The installation folder could not be resolved.");
        if (folder.back()!=L'\\') folder+=L'\\';
        if (!ownedRegistration(install,folder)) return fail(install,L"Another installation owns the Phonon speech identifiers. No changes were made.");
        std::vector<std::wstring> paths;
        for (auto name : {L"PhononSAPI.exe",L"PhononHost.exe",L"PhononSAPI32.dll",L"PhononSAPI64.dll",
                          L"PhononSapiNative.dll",L"PhononSapiX64.dll",L"runtime\\ptts_ffi.dll",L"runtime\\libunwind.dll"})
            if (GetFileAttributesW((folder+name).c_str())!=INVALID_FILE_ATTRIBUTES) paths.push_back(folder+name);
        std::vector<LPCWSTR> names; for (const auto& path:paths) names.push_back(path.c_str());
        if (names.empty()) return ERROR_SUCCESS;
        std::vector<RM_PROCESS_INFO> users;
        if (!scanUsage(names,users)) return fail(install,L"Windows could not determine whether Phonon is in use. No changes were made.");
        if (users.size()==1) {
            // The settings app exits as soon as its elevated installer starts.
            waitForSettingsExit(users[0].Process,folder+L"PhononSAPI.exe");
            if (!scanUsage(names,users)) return fail(install,L"Windows could not recheck applications using Phonon. No changes were made.");
        }
        const auto ui=property(install,L"UILevel");
        const bool interactive=ui==L"3" || ui==L"4" || ui==L"5";
        while (!users.empty()) {
            auto text=blockersMessage(users);
            if (!interactive) return fail(install,text);
            const auto retry=static_cast<INSTALLMESSAGE>(INSTALLMESSAGE_USER | MB_RETRYCANCEL | MB_ICONWARNING | MB_DEFBUTTON2);
            int decision=message(install,retry,text+L"\n\nChoose Retry to continue this installation, or Cancel to exit.");
            if (decision!=IDRETRY) return ERROR_INSTALL_USEREXIT;
            // A fresh Restart Manager session must see locks released since the prompt.
            if (!scanUsage(names,users)) return fail(install,L"Windows could not recheck applications using Phonon. No changes were made.");
        }
        return ERROR_SUCCESS;
    } catch (...) {return fail(install,L"The installation safety check failed. No changes were made.");}
}
#ifdef PHONON_INSTALLER_TEST
extern "C" __declspec(dllexport) UINT __stdcall FailIsolatedUpgrade(MSIHANDLE) {return ERROR_INSTALL_FAILURE;}
#endif
extern "C" __declspec(dllexport) UINT __stdcall CleanDownloadedInstaller(MSIHANDLE install) {
    try {
#ifdef PHONON_INSTALLER_TEST
        std::wstring root=property(install,L"PhononTestCacheRoot");
#else
        std::wstring root=property(install,L"LocalAppDataFolder")+L"PhononSAPI\\updates";
#endif
        if(root.empty())return ERROR_SUCCESS;
        if(root.back()!=L'\\')root+=L'\\';
        std::wstring source=property(install,L"OriginalDatabase");
        if(source.size()<=root.size() || _wcsnicmp(source.c_str(),root.c_str(),root.size()))return ERROR_SUCCESS;
        std::wstring relative=source.substr(root.size());
        size_t split=relative.find(L'\\');
        if(split!=32 || relative.substr(split+1)!=L"Phonon-SAPI-"+property(install,L"ProductVersion")+L".msi")return ERROR_SUCCESS;
        for(size_t i=0;i<32;i++)if(!((relative[i]>=L'0' && relative[i]<=L'9') || (relative[i]>=L'a' && relative[i]<=L'f')))return ERROR_SUCCESS;
        // Never follow a redirected cache path or delete anything outside this download.
        for(size_t i=3;i<source.size();i++)if(source[i]==L'\\') {
            DWORD attributes=GetFileAttributesW(source.substr(0,i).c_str());
            if(attributes==INVALID_FILE_ATTRIBUTES || (attributes&FILE_ATTRIBUTE_REPARSE_POINT))return ERROR_SUCCESS;
        }
        DWORD attributes=GetFileAttributesW(source.c_str());
        if(attributes==INVALID_FILE_ATTRIBUTES || (attributes&FILE_ATTRIBUTE_REPARSE_POINT))return ERROR_SUCCESS;
        if(DeleteFileW(source.c_str()))RemoveDirectoryW((root+relative.substr(0,32)).c_str());
    }catch(...){}
    return ERROR_SUCCESS;
}
