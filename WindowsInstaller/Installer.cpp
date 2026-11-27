#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shlobj.h>
#include <shellapi.h>
#include <objbase.h>
#include <string>
#include <filesystem>

#pragma comment(lib, "shell32.lib")
#pragma comment(lib, "ole32.lib")

static std::wstring Quote(const std::wstring& value) {
    return L"\"" + value + L"\"";
}

static std::wstring LocalAppData() {
    PWSTR value = nullptr;
    if (SUCCEEDED(SHGetKnownFolderPath(FOLDERID_LocalAppData, 0, nullptr, &value))) {
        std::wstring result(value);
        CoTaskMemFree(value);
        return result;
    }
    return L"";
}

static std::wstring TempArchive() {
    wchar_t temp[MAX_PATH];
    DWORD length = GetTempPathW(MAX_PATH, temp);
    wchar_t file[MAX_PATH];
    GetTempFileNameW(temp, L"blm", 0, file);
    return std::wstring(file) + L".zip";
}

static bool ExtractEmbeddedArchive(const std::wstring& destination) {
    HRSRC resource = FindResourceW(nullptr, MAKEINTRESOURCEW(101), RT_RCDATA);
    if (!resource) return false;
    HGLOBAL loaded = LoadResource(nullptr, resource);
    if (!loaded) return false;
    DWORD size = SizeofResource(nullptr, resource);
    const BYTE* data = static_cast<const BYTE*>(LockResource(loaded));

    std::wstring archive = TempArchive();
    HANDLE file = CreateFileW(archive.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (file == INVALID_HANDLE_VALUE) return false;
    DWORD written = 0;
    bool ok = WriteFile(file, data, size, &written, nullptr) && written == size;
    CloseHandle(file);
    if (!ok) return false;

    std::wstring command = L"powershell.exe -NoProfile -ExecutionPolicy Bypass -Command \"Expand-Archive -LiteralPath "
        + Quote(archive) + L" -DestinationPath " + Quote(destination) + L" -Force\"";
    STARTUPINFOW si{};
    si.cb = sizeof(si);
    PROCESS_INFORMATION pi{};
    ok = CreateProcessW(nullptr, command.data(), nullptr, nullptr, FALSE, CREATE_NO_WINDOW, nullptr, nullptr, &si, &pi);
    if (ok) {
        WaitForSingleObject(pi.hProcess, INFINITE);
        DWORD code = 0;
        GetExitCodeProcess(pi.hProcess, &code);
        ok = code == 0;
        CloseHandle(pi.hThread);
        CloseHandle(pi.hProcess);
    }
    DeleteFileW(archive.c_str());
    return ok;
}

static bool CreateShortcut(const std::wstring& linkPath, const std::wstring& target) {
    IShellLinkW* shellLink = nullptr;
    IPersistFile* persist = nullptr;
    if (FAILED(CoCreateInstance(CLSID_ShellLink, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&shellLink)))) return false;
    shellLink->SetPath(target.c_str());
    shellLink->SetDescription(L"Blabbermouth: Voice-activated Shocker Software");
    bool ok = SUCCEEDED(shellLink->QueryInterface(IID_PPV_ARGS(&persist)))
        && SUCCEEDED(persist->Save(linkPath.c_str(), TRUE));
    if (persist) persist->Release();
    shellLink->Release();
    return ok;
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int) {
    CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);

    std::wstring root = LocalAppData();
    if (root.empty()) return 1;
    root += L"\\Blabbermouth\\2.0.0";
    std::filesystem::create_directories(root);

    if (!ExtractEmbeddedArchive(root)) {
        MessageBoxW(nullptr, L"Could not install Blabbermouth.", L"Blabbermouth Installer", MB_ICONERROR);
        CoUninitialize();
        return 1;
    }

    std::wstring exe = root + L"\\Blabbermouth.exe";
    PWSTR startMenu = nullptr;
    PWSTR desktop = nullptr;
    SHGetKnownFolderPath(FOLDERID_StartMenu, 0, nullptr, &startMenu);
    SHGetKnownFolderPath(FOLDERID_Desktop, 0, nullptr, &desktop);
    if (startMenu) {
        std::filesystem::create_directories(std::wstring(startMenu) + L"\\Programs");
        CreateShortcut(std::wstring(startMenu) + L"\\Programs\\Blabbermouth.lnk", exe);
    }
    if (desktop) CreateShortcut(std::wstring(desktop) + L"\\Blabbermouth.lnk", exe);
    if (startMenu) CoTaskMemFree(startMenu);
    if (desktop) CoTaskMemFree(desktop);

    HKEY key = nullptr;
    if (RegCreateKeyExW(HKEY_CURRENT_USER, L"Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Blabbermouth",
                        0, nullptr, 0, KEY_WRITE, nullptr, &key, nullptr) == ERROR_SUCCESS) {
        std::wstring name = L"Blabbermouth";
        std::wstring version = L"2.0.0";
        std::wstring uninstall = std::wstring(L"\"") + LocalAppData() + L"\\Blabbermouth\\BlabbermouthInstaller.exe\" --uninstall";
        RegSetValueExW(key, L"DisplayName", 0, REG_SZ, reinterpret_cast<const BYTE*>(name.c_str()), DWORD((name.size() + 1) * sizeof(wchar_t)));
        RegSetValueExW(key, L"DisplayVersion", 0, REG_SZ, reinterpret_cast<const BYTE*>(version.c_str()), DWORD((version.size() + 1) * sizeof(wchar_t)));
        RegSetValueExW(key, L"InstallLocation", 0, REG_SZ, reinterpret_cast<const BYTE*>(root.c_str()), DWORD((root.size() + 1) * sizeof(wchar_t)));
        RegSetValueExW(key, L"UninstallString", 0, REG_SZ, reinterpret_cast<const BYTE*>(uninstall.c_str()), DWORD((uninstall.size() + 1) * sizeof(wchar_t)));
        RegCloseKey(key);
    }

    ShellExecuteW(nullptr, L"open", exe.c_str(), nullptr, nullptr, SW_SHOWNORMAL);
    CoUninitialize();
    return 0;
}

