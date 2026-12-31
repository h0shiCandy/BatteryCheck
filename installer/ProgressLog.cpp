// Windows Installer owns the wizard, progress bar, cancellation and rollback.
// The embedded UI only observes action messages and appends to the history box.
#include <windows.h>
#include <msi.h>
#include <msiquery.h>
#include <strsafe.h>

namespace {
HWND history;
DWORD clientPid = GetCurrentProcessId();
WCHAR action[128];
WCHAR description[1024];
bool hasItems;

// Windows Installer can host this DLL outside the client process. Only use
// system-marshalled window messages, bounded so a busy dialog can't stall setup.
LRESULT Send(HWND window, UINT message, WPARAM param = 0, LPARAM data = 0)
{
    if (clientPid == GetCurrentProcessId()) return SendMessageW(window, message, param, data);
    DWORD_PTR result = 0;
    SendMessageTimeoutW(window, message, param, data, SMTO_ABORTIFHUNG | SMTO_ERRORONEXIT, 500, &result);
    return static_cast<LRESULT>(result);
}

BOOL CALLBACK FindHistory(HWND child, LPARAM)
{
    WCHAR name[64], text[64]{};
    GetClassNameW(child, name, ARRAYSIZE(name));
    if (_wcsnicmp(name, L"RichEdit", 8) != 0) return TRUE;
    Send(child, WM_GETTEXT, ARRAYSIZE(text), reinterpret_cast<LPARAM>(text));
    if (wcscmp(text, L"Battery Check") != 0) return TRUE;
    history = child;
    Send(child, WM_SETTEXT, 0, reinterpret_cast<LPARAM>(L""));
    Send(child, EM_SETLIMITTEXT, 1024 * 1024);
    Send(child, EM_SETMARGINS, EC_LEFTMARGIN | EC_RIGHTMARGIN, MAKELPARAM(5, 5));
    return FALSE;
}

BOOL CALLBACK FindDialog(HWND window, LPARAM)
{
    DWORD process = 0;
    GetWindowThreadProcessId(window, &process);
    WCHAR name[64];
    if (process == clientPid && GetClassNameW(window, name, ARRAYSIZE(name)) &&
        !wcscmp(name, L"MsiDialogCloseClass")) EnumChildWindows(window, FindHistory, 0);
    return !history;
}

bool HasHistory()
{
    DWORD process = 0;
    return history && GetWindowThreadProcessId(history, &process) && process == clientPid;
}

void Append(PCWSTR label, PCWSTR value)
{
    if (!*value) return;
    WCHAR line[2048];
    if (FAILED(StringCchPrintfW(line, ARRAYSIZE(line), L"%s%s%s",
        Send(history, WM_GETTEXTLENGTH) ? L"\r\n" : L"", label, value))) return;

    // Keep the user's position when they scroll up to inspect older entries.
    SCROLLINFO scroll{sizeof(SCROLLINFO), SIF_ALL};
    bool follow = !GetScrollInfo(history, SB_VERT, &scroll) ||
        scroll.nPos + static_cast<int>(scroll.nPage) >= scroll.nMax;
    LRESULT first = Send(history, EM_GETFIRSTVISIBLELINE);
    Send(history, EM_SETSEL, INT_MAX, INT_MAX);
    Send(history, EM_REPLACESEL, FALSE, reinterpret_cast<LPARAM>(line));
    if (follow) Send(history, WM_VSCROLL, SB_BOTTOM);
    else Send(history, EM_LINESCROLL, 0, first - Send(history, EM_GETFIRSTVISIBLELINE));
}
}

extern "C" __declspec(dllexport) UINT WINAPI InitializeEmbeddedUI(MSIHANDLE install, LPCWSTR, LPDWORD)
{
    WCHAR pid[16]{};
    DWORD count = ARRAYSIZE(pid);
    MsiGetPropertyW(install, L"CLIENTPROCESSID", pid, &count);
    clientPid = wcstoul(pid, nullptr, 10);
    if (!clientPid) clientPid = GetCurrentProcessId();
    history = nullptr;
    action[0] = 0;
    return ERROR_SUCCESS; // Leave the requested internal UI level unchanged.
}

extern "C" __declspec(dllexport) int WINAPI EmbeddedUIHandler(UINT message, MSIHANDLE record)
{
    const UINT type = message & 0xff000000;
    if (type != INSTALLMESSAGE_ACTIONSTART && type != INSTALLMESSAGE_ACTIONDATA) return 0;
    if (type == INSTALLMESSAGE_ACTIONSTART) {
        hasItems = false;
        DWORD count = ARRAYSIZE(action);
        if (MsiRecordGetStringW(record, 1, action, &count) != ERROR_SUCCESS) action[0] = 0;
        count = ARRAYSIZE(description);
        if (MsiRecordGetStringW(record, 2, description, &count) != ERROR_SUCCESS) description[0] = 0;
        if (!HasHistory()) {
            history = nullptr;
            EnumWindows(FindDialog, 0);
        }
        // MSI also announces unneeded operations while planning the install.
        // For file and shortcut actions wait for the first actual item instead.
        if (HasHistory() && (!wcscmp(action, L"AppSearch") || !wcscmp(action, L"CostFinalize") ||
            !wcscmp(action, L"InstallValidate") || !wcscmp(action, L"RollbackCleanup"))) {
            Append(L"▶ ", description);
        }
        return 0;
    }
    if (!HasHistory()) return 0;

    // Only show localized action descriptions and known item names. In particular,
    // don't echo property values, registry contents or command lines.
    PCWSTR label;
    if (!wcscmp(action, L"InstallFiles")) label = L"  복사  ";
    else if (!wcscmp(action, L"RemoveFiles")) label = L"  삭제  ";
    else if (!wcscmp(action, L"CreateShortcuts")) label = L"  바로가기 생성  ";
    else if (!wcscmp(action, L"RemoveShortcuts")) label = L"  바로가기 제거  ";
    else return 0;
    WCHAR value[1024];
    DWORD count = ARRAYSIZE(value);
    if (MsiRecordGetStringW(record, 1, value, &count) == ERROR_SUCCESS && wcscmp(value, description)) {
        // Long MSI filenames can be preceded by their generated 8.3 alias.
        PCWSTR separator = wcschr(value, L'|');
        PCWSTR name = separator ? separator + 1 : value;
        if (*name) {
            if (!hasItems) Append(L"▶ ", description);
            hasItems = true;
            // MSI also reports the icon resource during shortcut creation.
            if (!wcscmp(action, L"CreateShortcuts") && !wcscmp(name, L"AppIcon.ico"))
                label = L"  아이콘 등록  ";
            Append(label, name);
        }
    }
    return 0; // Continue normal processing of every message.
}

extern "C" __declspec(dllexport) DWORD WINAPI ShutdownEmbeddedUI()
{
    history = nullptr;
    return ERROR_SUCCESS;
}
