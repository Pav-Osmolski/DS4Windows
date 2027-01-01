// Packaged x64 entry point. Runs before .NET and never changes machine policy.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <bcrypt.h>
#include <cstdlib>
#include <cwchar>
#include <string>
#include <vector>
#include "Decision.h"

namespace {
using startup::Decision;
constexpr wchar_t modeVariable[] = L"DS4W_NATIVE_STARTUP";
constexpr wchar_t retryVariable[] = L"DS4W_STARTUP_IN_PROGRESS";

void report(const char* message) {
    OutputDebugStringA(message);
    HANDLE error = GetStdHandle(STD_ERROR_HANDLE);
    if (error && error != INVALID_HANDLE_VALUE) {
        DWORD written;
        WriteFile(error, message, static_cast<DWORD>(strlen(message)), &written, nullptr);
    }
}

int failure(const wchar_t* reason, DWORD code) {
    char line[128];
    sprintf_s(line, "DS4Windows native startup failed (0x%08lX).\r\n", code);
    report(line);
    USEROBJECTFLAGS flags{};
    DWORD size;
    if (GetUserObjectInformationW(GetProcessWindowStation(), UOI_FLAGS, &flags, sizeof(flags), &size) &&
        (flags.dwFlags & WSF_VISIBLE) && __argc == 1)
        MessageBoxW(nullptr, reason, L"DS4Windows", MB_OK | MB_ICONERROR);
    return code ? static_cast<int>(code) : ERROR_DLL_INIT_FAILED;
}

bool noImagePolicy(const std::wstring& image) {
    const std::wstring key = L"SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Image File Execution Options\\" +
                             image.substr(image.find_last_of(L'\\') + 1);
    HKEY handle;
    LSTATUS status = RegOpenKeyExW(HKEY_LOCAL_MACHINE, key.c_str(), 0, KEY_READ, &handle);
    if (status == ERROR_SUCCESS) RegCloseKey(handle);
    // This covers path-filtered policies too. On access denied stay conservative.
    return status == ERROR_FILE_NOT_FOUND;
}

Decision assess(const std::wstring& image, const std::wstring& target) {
    PROCESS_MITIGATION_USER_SHADOW_STACK_POLICY policy{};
    if (!GetProcessMitigationPolicy(GetCurrentProcess(), ProcessUserShadowStackPolicy,
                                    &policy, sizeof(policy)) || !policy.EnableUserShadowStack)
        return Decision::Normal;
    HMODULE kernel = GetModuleHandleW(L"kernel32.dll");
    // A failed API call or a CLR crash isn't evidence of a missing OS export.
    if (!kernel || GetProcAddress(kernel, "QueueUserAPC2") || GetLastError() != ERROR_PROC_NOT_FOUND)
        return Decision::Normal;

    SYSTEM_INFO system{};
    GetNativeSystemInfo(&system);
    OSVERSIONINFOW version{sizeof(OSVERSIONINFOW)};
    using Version = LONG(WINAPI*)(OSVERSIONINFOW*);
    auto query = reinterpret_cast<Version>(GetProcAddress(GetModuleHandleW(L"ntdll.dll"), "RtlGetVersion"));
    if (!query || query(&version) != 0) return Decision::Normal;
    DWORD bytes = 0;
    const bool unmanaged = RegGetValueW(HKEY_LOCAL_MACHINE,
        L"SYSTEM\\CurrentControlSet\\Control\\Session Manager\\kernel", L"MitigationOptions",
        RRF_RT_ANY, nullptr, nullptr, &bytes) == ERROR_FILE_NOT_FOUND &&
        noImagePolicy(image) && (image == target || noImagePolicy(target));
    return startup::decide(true, policy.Flags, system.wProcessorArchitecture == PROCESSOR_ARCHITECTURE_AMD64,
        version.dwMajorVersion, version.dwBuildNumber, true, unmanaged,
        GetEnvironmentVariableW(retryVariable, nullptr, 0) != 0);
}

#ifdef MANAGED_SETUP
#include "PayloadHash.h"
bool matchesPayload(HANDLE file) {
    if (file == INVALID_HANDLE_VALUE || GetFileType(file) != FILE_TYPE_DISK) return false;
    BCRYPT_ALG_HANDLE alg{};
    BCRYPT_HASH_HANDLE hash{};
    BYTE digest[32];
    static_assert(sizeof(digest) == sizeof(expectedDigest));
    if (BCryptOpenAlgorithmProvider(&alg, BCRYPT_SHA256_ALGORITHM, nullptr, 0) != 0) return false;
    bool ok = BCryptCreateHash(alg, &hash, nullptr, 0, nullptr, 0, 0) == 0;
    std::vector<BYTE> buffer(128 * 1024);
    while (ok) {
        DWORD read;
        ok = ReadFile(file, buffer.data(), static_cast<DWORD>(buffer.size()), &read, nullptr) != FALSE;
        if (!ok || !read) break;
        ok = BCryptHashData(hash, buffer.data(), read, 0) == 0;
    }
    ok = ok && BCryptFinishHash(hash, digest, sizeof(digest), 0) == 0 &&
         memcmp(digest, expectedDigest, sizeof(digest)) == 0;
    if (hash) BCryptDestroyHash(hash);
    BCryptCloseAlgorithmProvider(alg, 0);
    return ok;
}
#endif

#ifndef MANAGED_SETUP
// A redirected -command query writes to the caller's pipe. Inherit only
// the requested streams, never unrelated inheritable handles.
struct Streams {
    HANDLE handles[3]{};
    DWORD count = 0;

    bool copy(HANDLE original, HANDLE& result) {
        if (!original || original == INVALID_HANDLE_VALUE) {
            result = original;
            return true;
        }
        if (!DuplicateHandle(GetCurrentProcess(), original, GetCurrentProcess(),
                             &result, 0, TRUE, DUPLICATE_SAME_ACCESS)) return false;
        handles[count++] = result;
        return true;
    }
    ~Streams() {
        for (DWORD i = 0; i < count; ++i) CloseHandle(handles[i]);
    }
};
#endif

// The only possible children are this desktop image itself or a build-pinned
// installer payload beside its launcher. No path is taken from the caller.
int launch(const std::wstring& target, bool compatible) {
    STARTUPINFOEXW info{};
    info.StartupInfo.cb = sizeof(STARTUPINFOW);
    DWORD flags = 0;
    BOOL inherit = FALSE;
#ifndef MANAGED_SETUP
    Streams streams;
    STARTUPINFOW caller{};
    GetStartupInfoW(&caller);
    if (caller.dwFlags & STARTF_USESHOWWINDOW) {
        info.StartupInfo.dwFlags |= STARTF_USESHOWWINDOW;
        info.StartupInfo.wShowWindow = caller.wShowWindow;
    }
    if (caller.dwFlags & STARTF_USESTDHANDLES) {
        if (!streams.copy(caller.hStdInput, info.StartupInfo.hStdInput) ||
            !streams.copy(caller.hStdOutput, info.StartupInfo.hStdOutput) ||
            !streams.copy(caller.hStdError, info.StartupInfo.hStdError))
            return failure(L"Cannot preserve redirected input or output.", GetLastError());
        info.StartupInfo.dwFlags |= STARTF_USESTDHANDLES;
        inherit = streams.count != 0;
    }
#endif
    std::vector<BYTE> storage;
    DWORD64 mitigation[2]{0, PROCESS_CREATION_MITIGATION_POLICY2_CET_USER_SHADOW_STACKS_ALWAYS_OFF};
    if (compatible) {
        SIZE_T size = 0;
        const DWORD attributes = inherit ? 2 : 1;
        InitializeProcThreadAttributeList(nullptr, attributes, 0, &size);
        storage.resize(size);
        info.lpAttributeList = reinterpret_cast<LPPROC_THREAD_ATTRIBUTE_LIST>(storage.data());
        if (!size || !InitializeProcThreadAttributeList(info.lpAttributeList, attributes, 0, &size))
            return failure(L"Windows could not prepare the compatibility launch.", GetLastError());
#ifndef MANAGED_SETUP
        if (inherit && !UpdateProcThreadAttribute(info.lpAttributeList, 0, PROC_THREAD_ATTRIBUTE_HANDLE_LIST,
                            streams.handles, streams.count * sizeof(HANDLE), nullptr, nullptr)) {
            const DWORD error = GetLastError();
            DeleteProcThreadAttributeList(info.lpAttributeList);
            return failure(L"Windows could not preserve the command streams.", error);
        }
#endif
        if (!UpdateProcThreadAttribute(info.lpAttributeList, 0, PROC_THREAD_ATTRIBUTE_MITIGATION_POLICY,
                                      mitigation, sizeof(mitigation), nullptr, nullptr)) {
            const DWORD error = GetLastError();
            DeleteProcThreadAttributeList(info.lpAttributeList);
            return failure(L"Windows could not apply the compatibility setting.", error);
        }
        flags = EXTENDED_STARTUPINFO_PRESENT;
        info.StartupInfo.cb = sizeof(info);
    }
    std::wstring command = GetCommandLineW();
    PROCESS_INFORMATION child{};
    const BOOL started = CreateProcessW(target.c_str(), command.data(), nullptr, nullptr, inherit, flags,
                                        nullptr, nullptr, &info.StartupInfo, &child);
    const DWORD error = GetLastError();
    if (info.lpAttributeList) DeleteProcThreadAttributeList(info.lpAttributeList);
    if (!started) return failure(L"Windows could not start the application.", error);
    CloseHandle(child.hThread);
#ifndef MANAGED_SETUP
    // Do not leave a second DS4Windows process visible to Setup or the
    // updater for the lifetime of a normal interactive launch.
    if (__argc == 1 && !inherit) {
        CloseHandle(child.hProcess);
        return 0;
    }
#endif
    DWORD result = ERROR_GEN_FAILURE;
    if (WaitForSingleObject(child.hProcess, INFINITE) == WAIT_OBJECT_0)
        GetExitCodeProcess(child.hProcess, &result);
    CloseHandle(child.hProcess);
    return static_cast<int>(result);
}

#ifndef MANAGED_SETUP
int startDesktop(const std::wstring& image, const std::wstring& folder) {
    const std::wstring runtime = folder + L"Runtime";
    const std::wstring assembly = runtime + L"\\DS4Windows.dll";
    HMODULE fxr = LoadLibraryExW((runtime + L"\\hostfxr.dll").c_str(), nullptr,
                                 LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (!fxr) return failure(L"Cannot load the bundled runtime. Extract the complete DS4Windows package or repair the installation.", GetLastError());
    using Main = int(__cdecl*)(int, const wchar_t**, const wchar_t*, const wchar_t*, const wchar_t*);
    auto start = reinterpret_cast<Main>(GetProcAddress(fxr, "hostfxr_main_startupinfo"));
    if (!start) return failure(L"The bundled runtime is incomplete. Repair the installation.", GetLastError());
    std::vector<const wchar_t*> args(__wargv, __wargv + __argc);
    return start(__argc, args.data(), image.c_str(), runtime.c_str(), assembly.c_str());
}
#endif
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int) {
    wchar_t path[32768];
    DWORD length = GetModuleFileNameW(nullptr, path, _countof(path));
    if (!length || length >= _countof(path)) return failure(L"Cannot locate DS4Windows.", GetLastError());
    const std::wstring image(path, length);
    const std::wstring folder = image.substr(0, image.find_last_of(L'\\') + 1);
#ifdef BOOTSTRAPPER
    const std::wstring target = folder + L"DS4Windows.Bootstrapper.Managed.exe";
#elif defined(MANAGED_SETUP)
    const bool recovery = _wcsicmp(path + folder.size(), L"DS4Windows.ConflictRecovery.exe") == 0;
    const std::wstring target = folder + (recovery ? L"DS4Windows.ConflictRecovery.Managed.exe" :
                                                    L"DS4Windows.SetupActions.Managed.exe");
#else
    const auto& target = image;
#endif
    const auto decision = assess(image, target);
    if (decision == Decision::UpdateRequired) {
        report("DS4Windows: Windows 10 lacks the .NET shadow stack API. Preserving existing policy.\r\n");
        return failure(L"Please update Windows. This version lacks the shadow stack support required by .NET under your security policy.", ERROR_OLD_WIN_VERSION);
    }
    const bool compatible = decision == Decision::Compatible;
#ifdef MANAGED_SETUP
    // Do not allow replacement between validation and launch.
    HANDLE payload = CreateFileW(target.c_str(), GENERIC_READ, FILE_SHARE_READ, nullptr, OPEN_EXISTING,
                                 FILE_FLAG_SEQUENTIAL_SCAN | FILE_FLAG_OPEN_REPARSE_POINT, nullptr);
    if (!matchesPayload(payload)) {
        if (payload != INVALID_HANDLE_VALUE) CloseHandle(payload);
        return failure(L"Setup files are missing or do not match. Download the complete installer again.", ERROR_INVALID_DATA);
    }
    SetEnvironmentVariableW(modeVariable, compatible ? L"legacy-context" : L"default");
    if (compatible) report("DS4Windows Setup: Windows 10 shadow stack API missing. Using compatibility mode.\r\n");
    const int result = launch(target, compatible);
    CloseHandle(payload);
    return result;
#else
    if (compatible) {
        OutputDebugStringW(L"DS4Windows: Windows 10 shadow stack API missing. Using compatibility mode.\r\n");
        if (!SetEnvironmentVariableW(retryVariable, L"1"))
            return failure(L"Cannot prepare the compatibility launch.", GetLastError());
        return launch(target, true);
    }
    const bool retried = GetEnvironmentVariableW(retryVariable, nullptr, 0) != 0;
    SetEnvironmentVariableW(retryVariable, nullptr);
    SetEnvironmentVariableW(modeVariable, retried ? L"legacy-context" : L"default");
    return startDesktop(image, folder);
#endif
}
