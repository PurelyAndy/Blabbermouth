#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <wininet.h>
#include <shellapi.h>
#include <string>
#include <vector>
#include <filesystem>

#pragma comment(lib, "wininet.lib")

static std::wstring GetArg(PWSTR commandLine, const wchar_t* name) {
    std::wstring input(commandLine);
    std::wstring key = std::wstring(L"--") + name;
    size_t start = input.find(key);
    if (start == std::wstring::npos) return L"";
    start = input.find_first_not_of(L" \t", start + key.size());
    if (start == std::wstring::npos) return L"";
    if (input[start] == L'"') {
        size_t end = input.find(L'"', start + 1);
        return end == std::wstring::npos ? L"" : input.substr(start + 1, end - start - 1);
    }
    size_t end = input.find_first_of(L" \t", start);
    return input.substr(start, end == std::wstring::npos ? input.size() - start : end - start);
}

static bool Download(const std::wstring& url, const std::wstring& destination) {
    HINTERNET internet = InternetOpenW(L"Blabbermouth Updater", INTERNET_OPEN_TYPE_PRECONFIG, nullptr, nullptr, 0);
    if (!internet) return false;
    HINTERNET request = InternetOpenUrlW(internet, url.c_str(), nullptr, 0,
        INTERNET_FLAG_RELOAD | INTERNET_FLAG_SECURE | INTERNET_FLAG_NO_CACHE_WRITE, 0);
    if (!request) {
        InternetCloseHandle(internet);
        return false;
    }

    HANDLE file = CreateFileW(destination.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_TEMPORARY, nullptr);
    if (file == INVALID_HANDLE_VALUE) {
        InternetCloseHandle(request);
        InternetCloseHandle(internet);
        return false;
    }

    char buffer[64 * 1024];
    DWORD read = 0;
    bool ok = true;
    while (InternetReadFile(request, buffer, sizeof(buffer), &read) && read != 0) {
        DWORD written = 0;
        if (!WriteFile(file, buffer, read, &written, nullptr) || written != read) {
            ok = false;
            break;
        }
    }
    CloseHandle(file);
    InternetCloseHandle(request);
    InternetCloseHandle(internet);
    return ok;
}

static bool RunPowerShell(const std::wstring& script) {
    std::wstring command = L"powershell.exe -NoProfile -ExecutionPolicy Bypass -Command \"" + script + L"\"";
    STARTUPINFOW si{};
    si.cb = sizeof(si);
    PROCESS_INFORMATION pi{};
    if (!CreateProcessW(nullptr, command.data(), nullptr, nullptr, FALSE, CREATE_NO_WINDOW, nullptr, nullptr, &si, &pi))
        return false;
    WaitForSingleObject(pi.hProcess, INFINITE);
    DWORD code = 0;
    GetExitCodeProcess(pi.hProcess, &code);
    CloseHandle(pi.hThread);
    CloseHandle(pi.hProcess);
    return code == 0;
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR commandLine, int) {
    std::wstring url = GetArg(commandLine, L"package-url");
    std::wstring installRoot = GetArg(commandLine, L"install-root");
    std::wstring pidText = GetArg(commandLine, L"pid");

    if (url.empty() || installRoot.empty()) return 1;

    if (!pidText.empty()) {
        HANDLE process = OpenProcess(SYNCHRONIZE, FALSE, static_cast<DWORD>(_wtoi(pidText.c_str())));
        if (process) {
            WaitForSingleObject(process, 15000);
            CloseHandle(process);
        }
    }

    wchar_t tempPath[MAX_PATH];
    GetTempPathW(MAX_PATH, tempPath);
    std::wstring package = std::wstring(tempPath) + L"Blabbermouth-update.zip";
    if (!Download(url, package)) return 2;

    std::wstring staged = std::wstring(tempPath) + L"Blabbermouth-update";
    std::filesystem::remove_all(staged);
    std::filesystem::create_directories(staged);

    std::wstring quotedPackage = L"'" + package + L"'";
    std::wstring quotedStaged = L"'" + staged + L"'";
    if (!RunPowerShell(L"Expand-Archive -LiteralPath " + quotedPackage + L" -DestinationPath " + quotedStaged + L" -Force"))
        return 3;

    std::wstring backup = installRoot + L".backup";
    std::filesystem::remove_all(backup);
    if (std::filesystem::exists(installRoot))
        std::filesystem::rename(installRoot, backup);

    try {
        std::filesystem::rename(staged, installRoot);
    } catch (...) {
        std::filesystem::rename(backup, installRoot);
        return 4;
    }

    std::filesystem::remove_all(backup);
    DeleteFileW(package.c_str());

    std::wstring exe = installRoot + L"\\Blabbermouth.exe";
    ShellExecuteW(nullptr, L"open", exe.c_str(), nullptr, nullptr, SW_SHOWNORMAL);
    return 0;
}

