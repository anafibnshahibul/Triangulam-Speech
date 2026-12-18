#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shobjidl.h>
#include <shlwapi.h>
#include <strsafe.h>
#include <atomic>
#include <new>

// {C6A4E7B2-5D3E-4A9F-B2E1-8C9A1D7E4F30}
static const GUID CLSID_TriangulumExplorerCommand =
    { 0xc6a4e7b2, 0x5d3e, 0x4a9f, { 0xb2, 0xe1, 0x8c, 0x9a, 0x1d, 0x7e, 0x4f, 0x30 } };

static HMODULE g_module = nullptr;
static std::atomic<long> g_objectCount{ 0 };

static HRESULT ResolveSiblingExecutable(wchar_t* buffer, DWORD bufferChars)
{
    if (!buffer || bufferChars == 0) return E_INVALIDARG;
    DWORD len = GetModuleFileNameW(g_module, buffer, bufferChars);
    if (len == 0 || len >= bufferChars) return HRESULT_FROM_WIN32(GetLastError());
    if (!PathRemoveFileSpecW(buffer)) return E_FAIL;
    return StringCchCatW(buffer, bufferChars, L"\\TriangulumSpeech.exe");
}

class TriangulumExplorerCommand final : public IExplorerCommand, public IObjectWithSite
{
public:
    TriangulumExplorerCommand()
    {
        g_objectCount.fetch_add(1, std::memory_order_relaxed);
    }

    ~TriangulumExplorerCommand()
    {
        if (m_site)
        {
            m_site->Release();
            m_site = nullptr;
        }
        g_objectCount.fetch_sub(1, std::memory_order_relaxed);
    }

    // IUnknown
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER;
        *ppv = nullptr;
        if (IsEqualIID(riid, IID_IUnknown) || IsEqualIID(riid, __uuidof(IExplorerCommand)))
        {
            *ppv = static_cast<IExplorerCommand*>(this);
        }
        else if (IsEqualIID(riid, __uuidof(IObjectWithSite)))
        {
            *ppv = static_cast<IObjectWithSite*>(this);
        }
        else
        {
            return E_NOINTERFACE;
        }
        AddRef();
        return S_OK;
    }

    IFACEMETHODIMP_(ULONG) AddRef() override
    {
        return static_cast<ULONG>(m_refCount.fetch_add(1, std::memory_order_relaxed) + 1);
    }

    IFACEMETHODIMP_(ULONG) Release() override
    {
        long count = m_refCount.fetch_sub(1, std::memory_order_acq_rel) - 1;
        if (count == 0) delete this;
        return static_cast<ULONG>(count);
    }

    // IObjectWithSite
    IFACEMETHODIMP SetSite(IUnknown* pUnkSite) override
    {
        if (m_site)
        {
            m_site->Release();
            m_site = nullptr;
        }
        if (pUnkSite)
        {
            m_site = pUnkSite;
            m_site->AddRef();
        }
        return S_OK;
    }

    IFACEMETHODIMP GetSite(REFIID riid, void** ppvSite) override
    {
        if (!ppvSite) return E_POINTER;
        *ppvSite = nullptr;
        if (!m_site) return E_FAIL;
        return m_site->QueryInterface(riid, ppvSite);
    }

    // IExplorerCommand
    IFACEMETHODIMP GetTitle(IShellItemArray*, LPWSTR* ppszName) override
    {
        return SHStrDupW(L"Convert to Speech (Offline)", ppszName);
    }

    IFACEMETHODIMP GetIcon(IShellItemArray*, LPWSTR* ppszIcon) override
    {
        if (!ppszIcon) return E_POINTER;
        *ppszIcon = nullptr;
        wchar_t iconSpec[MAX_PATH + 16]{};
        HRESULT hr = ResolveSiblingExecutable(iconSpec, MAX_PATH);
        if (FAILED(hr)) return hr;
        hr = StringCchCatW(iconSpec, ARRAYSIZE(iconSpec), L",0");
        if (FAILED(hr)) return hr;
        return SHStrDupW(iconSpec, ppszIcon);
    }

    IFACEMETHODIMP GetToolTip(IShellItemArray*, LPWSTR* ppszInfotip) override
    {
        return SHStrDupW(L"Extract text and create offline speech audio with Triangulum Speech", ppszInfotip);
    }

    IFACEMETHODIMP GetCanonicalName(GUID* pguidCommandName) override
    {
        if (!pguidCommandName) return E_POINTER;
        *pguidCommandName = CLSID_TriangulumExplorerCommand;
        return S_OK;
    }

    IFACEMETHODIMP GetState(IShellItemArray* psiItemArray, BOOL, EXPCMDSTATE* pCmdState) override
    {
        if (!pCmdState) return E_POINTER;
        *pCmdState = ECS_HIDDEN;
        if (!psiItemArray) return S_OK;

        DWORD count = 0;
        if (FAILED(psiItemArray->GetCount(&count)) || count != 1)
        {
            return S_OK;
        }

        IShellItem* item = nullptr;
        if (SUCCEEDED(psiItemArray->GetItemAt(0, &item)) && item)
        {
            SFGAOF attrs = 0;
            if (SUCCEEDED(item->GetAttributes(SFGAO_FILESYSTEM | SFGAO_FOLDER, &attrs)))
            {
                if ((attrs & SFGAO_FILESYSTEM) && !(attrs & SFGAO_FOLDER))
                {
                    *pCmdState = ECS_ENABLED;
                }
            }
            item->Release();
        }
        return S_OK;
    }

    IFACEMETHODIMP Invoke(IShellItemArray* psiItemArray, IBindCtx*) override
    {
        if (!psiItemArray) return E_INVALIDARG;

        DWORD count = 0;
        HRESULT hr = psiItemArray->GetCount(&count);
        if (FAILED(hr) || count == 0) return E_INVALIDARG;

        IShellItem* item = nullptr;
        hr = psiItemArray->GetItemAt(0, &item);
        if (FAILED(hr) || !item) return FAILED(hr) ? hr : E_FAIL;

        PWSTR selectedPath = nullptr;
        hr = item->GetDisplayName(SIGDN_FILESYSPATH, &selectedPath);
        item->Release();
        if (FAILED(hr) || !selectedPath) return FAILED(hr) ? hr : E_FAIL;

        wchar_t exePath[MAX_PATH]{};
        hr = ResolveSiblingExecutable(exePath, ARRAYSIZE(exePath));
        if (FAILED(hr))
        {
            CoTaskMemFree(selectedPath);
            return hr;
        }

        wchar_t exeDir[MAX_PATH]{};
        StringCchCopyW(exeDir, ARRAYSIZE(exeDir), exePath);
        PathRemoveFileSpecW(exeDir);

        size_t cmdLen = wcslen(exePath) + wcslen(selectedPath) + 16;
        wchar_t* cmdLine = new (std::nothrow) wchar_t[cmdLen];
        if (!cmdLine)
        {
            CoTaskMemFree(selectedPath);
            return E_OUTOFMEMORY;
        }

        hr = StringCchPrintfW(cmdLine, cmdLen, L"\"%s\" \"%s\"", exePath, selectedPath);
        CoTaskMemFree(selectedPath);
        if (FAILED(hr))
        {
            delete[] cmdLine;
            return hr;
        }

        AllowSetForegroundWindow(ASFW_ANY);

        STARTUPINFOW si{};
        si.cb = sizeof(si);
        si.dwFlags = STARTF_USESHOWWINDOW;
        si.wShowWindow = SW_SHOWNORMAL;
        PROCESS_INFORMATION pi{};

        BOOL started = CreateProcessW(
            exePath,
            cmdLine,
            nullptr,
            nullptr,
            FALSE,
            CREATE_NEW_PROCESS_GROUP,
            nullptr,
            exeDir,
            &si,
            &pi);

        DWORD lastErr = started ? ERROR_SUCCESS : GetLastError();
        delete[] cmdLine;

        if (!started)
        {
            return HRESULT_FROM_WIN32(lastErr);
        }

        CloseHandle(pi.hThread);
        CloseHandle(pi.hProcess);
        return S_OK;
    }

    IFACEMETHODIMP GetFlags(EXPCMDFLAGS* pFlags) override
    {
        if (!pFlags) return E_POINTER;
        *pFlags = ECF_DEFAULT;
        return S_OK;
    }

    IFACEMETHODIMP EnumSubCommands(IEnumExplorerCommand** ppEnum) override
    {
        if (!ppEnum) return E_POINTER;
        *ppEnum = nullptr;
        return E_NOTIMPL;
    }

private:
    std::atomic<long> m_refCount{ 1 };
    IUnknown* m_site = nullptr;
};

class TriangulumClassFactory final : public IClassFactory
{
public:
    TriangulumClassFactory()
    {
        g_objectCount.fetch_add(1, std::memory_order_relaxed);
    }

    ~TriangulumClassFactory()
    {
        g_objectCount.fetch_sub(1, std::memory_order_relaxed);
    }

    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER;
        *ppv = nullptr;
        if (IsEqualIID(riid, IID_IUnknown) || IsEqualIID(riid, IID_IClassFactory))
        {
            *ppv = static_cast<IClassFactory*>(this);
            AddRef();
            return S_OK;
        }
        return E_NOINTERFACE;
    }

    IFACEMETHODIMP_(ULONG) AddRef() override
    {
        return static_cast<ULONG>(m_refCount.fetch_add(1, std::memory_order_relaxed) + 1);
    }

    IFACEMETHODIMP_(ULONG) Release() override
    {
        long count = m_refCount.fetch_sub(1, std::memory_order_acq_rel) - 1;
        if (count == 0) delete this;
        return static_cast<ULONG>(count);
    }

    IFACEMETHODIMP CreateInstance(IUnknown* pUnkOuter, REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER;
        *ppv = nullptr;
        if (pUnkOuter) return CLASS_E_NOAGGREGATION;

        auto* cmd = new (std::nothrow) TriangulumExplorerCommand();
        if (!cmd) return E_OUTOFMEMORY;

        HRESULT hr = cmd->QueryInterface(riid, ppv);
        cmd->Release();
        return hr;
    }

    IFACEMETHODIMP LockServer(BOOL fLock) override
    {
        if (fLock) g_objectCount.fetch_add(1, std::memory_order_relaxed);
        else g_objectCount.fetch_sub(1, std::memory_order_relaxed);
        return S_OK;
    }

private:
    std::atomic<long> m_refCount{ 1 };
};

BOOL APIENTRY DllMain(HMODULE hModule, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        g_module = hModule;
        DisableThreadLibraryCalls(hModule);
    }
    return TRUE;
}

STDAPI DllGetClassObject(REFCLSID rclsid, REFIID riid, void** ppv)
{
    if (!ppv) return E_POINTER;
    *ppv = nullptr;
    if (!IsEqualCLSID(rclsid, CLSID_TriangulumExplorerCommand))
    {
        return CLASS_E_CLASSNOTAVAILABLE;
    }

    auto* factory = new (std::nothrow) TriangulumClassFactory();
    if (!factory) return E_OUTOFMEMORY;

    HRESULT hr = factory->QueryInterface(riid, ppv);
    factory->Release();
    return hr;
}

STDAPI DllCanUnloadNow()
{
    return g_objectCount.load(std::memory_order_acquire) == 0 ? S_OK : S_FALSE;
}
