// Bureaustijl taakbalkmodule.
// Draait binnen explorer.exe en StartMenuExperienceHost.exe (het startmenu) en past via de officiele XAML-diagnose-interface de
// achtergrond en de uitlijning van de Windows 11-taakbalk aan.
// De instellingen komen uit HKCU\Software\Bureaustijl\Taskbar. Zodra het programma
// Bureaustijl stopt, zet deze module de taakbalk terug zoals hij was.
#include <windows.h>
#undef GetCurrentTime
#include <ocidl.h>
#include <xamlom.h>
#include <atomic>
#include <cmath>
#include <list>
#include <memory>
#include <mutex>
#include <string>
#include <string_view>
#include <thread>
#include <vector>
#include <winrt/base.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.Foundation.Numerics.h>
#include <winrt/Windows.UI.h>
#include <winrt/Windows.UI.Core.h>
#include <winrt/Windows.UI.Xaml.h>
#include <winrt/Windows.UI.Xaml.Controls.h>
#include <winrt/Windows.UI.Xaml.Media.h>
#include <winrt/Windows.UI.Xaml.Shapes.h>

namespace wf = winrt::Windows::Foundation;
namespace wux = winrt::Windows::UI::Xaml;
namespace wuxc = winrt::Windows::UI::Xaml::Controls;
namespace wuxm = winrt::Windows::UI::Xaml::Media;
namespace wuxs = winrt::Windows::UI::Xaml::Shapes;

// {6B0E2B57-5E0B-4B6E-9D0C-3C1E6E1B7A42}
static constexpr CLSID CLSID_BureaustijlTap =
    {0x6b0e2b57, 0x5e0b, 0x4b6e, {0x9d, 0x0c, 0x3c, 0x1e, 0x6e, 0x1b, 0x7a, 0x42}};

static constexpr wchar_t kRegPath[] = L"Software\\Bureaustijl\\Taskbar";
static HMODULE g_module;
static bool g_inStartMenu;

enum class Mode : DWORD { Normal = 0, Color = 1, Acrylic = 2, Gradient = 3, Stripes = 4, Rainbow = 5, Vertical = 6, Center = 7 };

struct Settings {
    Mode mode = Mode::Normal;
    DWORD color = 0;   // AARRGGBB
    DWORD color2 = 0;  // AARRGGBB
    bool hideLine = false;
    bool alignRight = false;
    bool colorStart = false;
    bool operator==(Settings const&) const = default;
};

static std::mutex g_settingsLock;
static Settings g_settings;

static Settings CurrentSettings() {
    std::lock_guard lock(g_settingsLock);
    return g_settings;
}

static winrt::Windows::UI::Color ToColor(DWORD c) {
    return {BYTE(c >> 24), BYTE(c >> 16), BYTE(c >> 8), BYTE(c)};
}

static DWORD Mix(DWORD color, DWORD other, double part) {
    DWORD result = 0xFF000000;
    for (int shift = 0; shift < 24; shift += 8)
        result |= DWORD(((color >> shift) & 0xFF) * (1 - part) + ((other >> shift) & 0xFF) * part + 0.5) << shift;
    return result;
}

static constexpr DWORD kRainbow[] = {0xE5484D, 0xF08A24, 0xF2C230, 0x3FAE5A, 0x2F7FE0, 0x8A4FD3};

// Kleuren op gelijke afstand, van linksboven naar het opgegeven eindpunt.
static wuxm::Brush Blend(std::vector<DWORD> const& colors, wf::Point end) {
    wuxm::LinearGradientBrush brush;
    brush.StartPoint({0, 0});
    brush.EndPoint(end);
    for (size_t i = 0; i < colors.size(); i++) {
        wuxm::GradientStop stop;
        stop.Color(ToColor(colors[i]));
        stop.Offset(double(i) / (colors.size() - 1));
        brush.GradientStops().Append(stop);
    }
    return brush;
}

static wuxm::Brush MakeBrush(const Settings& s, float stripe = 28, double calm = 0) {
    switch (s.mode) {
    case Mode::Color:
        return wuxm::SolidColorBrush(ToColor(s.color));
    case Mode::Acrylic: {
        wuxm::AcrylicBrush brush;
        brush.BackgroundSource(wuxm::AcrylicBackgroundSource::HostBackdrop);
        brush.TintColor(ToColor(s.color | 0xFF000000));
        brush.TintOpacity((s.color >> 24) / 255.0);
        brush.FallbackColor(ToColor(s.color | 0xFF000000));
        return brush;
    }
    case Mode::Gradient:
        return Blend({s.color, s.color2}, {1, 0});
    case Mode::Vertical:
        return Blend({s.color, s.color2}, {0, 1});
    case Mode::Center:
        return Blend({s.color, s.color2, s.color}, {1, 0});
    case Mode::Rainbow: {
        std::vector<DWORD> colors;
        for (DWORD c : kRainbow) colors.push_back((s.color & 0xFF000000) | (Mix(c, 0, calm) & 0xFFFFFF));
        return Blend(colors, {1, 0});
    }
    case Mode::Stripes: {
        wuxm::LinearGradientBrush brush;
        brush.MappingMode(wuxm::BrushMappingMode::Absolute);
        brush.SpreadMethod(wuxm::GradientSpreadMethod::Repeat);
        brush.StartPoint({0, 0});
        brush.EndPoint({stripe, stripe});
        const std::pair<DWORD, double> stops[] = {
            {s.color, 0.0}, {s.color, 0.5}, {s.color2, 0.5}, {s.color2, 1.0}};
        for (auto [c, offset] : stops) {
            wuxm::GradientStop stop;
            stop.Color(ToColor(c));
            stop.Offset(offset);
            brush.GradientStops().Append(stop);
        }
        return brush;
    }
    default:
        return nullptr;
    }
}

static double Brightness(DWORD c) {
    return (0.299 * ((c >> 16) & 0xFF) + 0.587 * ((c >> 8) & 0xFF) + 0.114 * (c & 0xFF)) / 255;
}

static bool HasTwoColors(const Settings& s) {
    return s.mode == Mode::Gradient || s.mode == Mode::Stripes || s.mode == Mode::Vertical || s.mode == Mode::Center;
}

// Bij donkere kleuren krijgt het startmenu witte tekst, bij lichte kleuren zwarte.
static bool StartIsDark(const Settings& s) {
    if (s.mode == Mode::Rainbow) return true;
    return (HasTwoColors(s) ? (Brightness(s.color) + Brightness(s.color2)) / 2 : Brightness(s.color)) < 0.55;
}

// In het startmenu staat overal tekst. Daarom zijn de kleuren daar rustiger en nooit helemaal doorzichtig.
static wuxm::Brush MakeStartBrush(Settings s) {
    if (s.mode == Mode::Rainbow) {
        s.color |= 0xFF000000;
        return MakeBrush(s, 28, 0.45);
    }
    if (!HasTwoColors(s)) {
        s.mode = Mode::Acrylic;
        s.color = (s.color & 0xFFFFFF) | std::max<DWORD>(s.color >> 24, 0x8C) << 24;
        return MakeBrush(s);
    }
    const bool dark = StartIsDark(s);
    const DWORD calm = dark ? 0xFF000000 : 0xFFFFFFFF;
    s.color = Mix(s.color, calm, dark ? 0.4 : 0.6);
    s.color2 = Mix(s.color2, calm, dark ? 0.4 : 0.6);
    return MakeBrush(s, 72);
}

// Een gekleurd vlak (achtergrond of bovenrandje) van een taakbalk.
struct Surface : std::enable_shared_from_this<Surface> {
    winrt::weak_ref<wuxs::Rectangle> shape;
    winrt::Windows::UI::Core::CoreDispatcher dispatcher{nullptr};
    InstanceHandle handle = 0;
    bool isLine = false;
    bool applied = false;
    bool busy = false;
    wuxm::Brush original{nullptr};

    void Apply() {
        auto rect = shape.get();
        if (!rect) return;
        const auto s = CurrentSettings();
        busy = true;
        try {
            if (isLine) {
                const bool hide = s.hideLine && s.mode != Mode::Normal;
                if (hide) {
                    rect.Opacity(0);
                    applied = true;
                } else if (applied) {
                    rect.ClearValue(wux::UIElement::OpacityProperty());
                    applied = false;
                }
            } else if (auto brush = MakeBrush(s)) {
                if (!applied) original = rect.Fill();
                applied = true;
                rect.Fill(brush);
            } else if (applied) {
                rect.Fill(original);
                original = nullptr;
                applied = false;
            }
        } catch (...) {
        }
        busy = false;
    }

    void Watch() {
        if (isLine) return;
        auto rect = shape.get();
        if (!rect) return;
        std::weak_ptr<Surface> weak = weak_from_this();
        // Windows zet zelf een nieuwe kleur bij een themawissel: onthoud die en leg de onze er weer op.
        rect.RegisterPropertyChangedCallback(
            wuxs::Shape::FillProperty(), [weak](wux::DependencyObject const&, wux::DependencyProperty const&) {
                auto self = weak.lock();
                if (!self || self->busy || !self->applied) return;
                self->applied = false;
                self->Apply();
            });
    }
};

static wux::FrameworkElement FindDescendant(wux::DependencyObject const& root, std::wstring_view className,
                                            int depth) {
    if (depth <= 0) return nullptr;
    const int count = wuxm::VisualTreeHelper::GetChildrenCount(root);
    for (int i = 0; i < count; i++) {
        auto child = wuxm::VisualTreeHelper::GetChild(root, i);
        if (winrt::get_class_name(child) == className) return child.try_as<wux::FrameworkElement>();
        if (auto found = FindDescendant(child, className, depth - 1)) return found;
    }
    return nullptr;
}

static wux::FrameworkElement FindTaskbarFrame(wux::DependencyObject element) {
    while (element) {
        if (winrt::get_class_name(element) == L"Taskbar.TaskbarFrame") return element.try_as<wux::FrameworkElement>();
        element = wuxm::VisualTreeHelper::GetParent(element);
    }
    return nullptr;
}

// De rij met iconen van een taakbalk; schuift die desgewenst naar rechts.
struct IconRow : std::enable_shared_from_this<IconRow> {
    winrt::weak_ref<wux::FrameworkElement> repeater;
    winrt::Windows::UI::Core::CoreDispatcher dispatcher{nullptr};
    InstanceHandle handle = 0;
    double shift = 0;
    winrt::weak_ref<wux::FrameworkElement> trayCache;  // zoeken bij elke lay-outronde zou Verkenner onnodig belasten

    static void SetShift(wux::UIElement const& element, double x) {
        if (x == 0) {
            element.ClearValue(wux::UIElement::RenderTransformProperty());
            return;
        }
        auto transform = element.RenderTransform().try_as<wuxm::TranslateTransform>();
        if (!transform) {
            transform = wuxm::TranslateTransform();
            element.RenderTransform(transform);
        }
        if (transform.X() != x) transform.X(x);
    }

    void Apply() {
        try {
            auto row = repeater.get();
            if (!row) return;
            const bool wanted = CurrentSettings().alignRight;
            if (!wanted && shift == 0) return;

            auto frame = FindTaskbarFrame(row);
            const double width = frame ? frame.ActualWidth() : 0;
            const bool horizontal = frame && width > frame.ActualHeight();

            wux::UIElement widgets{nullptr};
            double widgetsLeft = 0, right = 0;
            const int count = wuxm::VisualTreeHelper::GetChildrenCount(row);
            for (int i = 0; i < count; i++) {
                auto child = wuxm::VisualTreeHelper::GetChild(row, i).try_as<wux::FrameworkElement>();
                if (!child) continue;
                const double x = child.ActualOffset().x;
                if (x < -1000 || child.ActualWidth() <= 0) continue;  // hergebruikt, niet zichtbaar
                if (winrt::get_class_name(child) == L"Taskbar.AugmentedEntryPointButton") {
                    widgets = child;
                    widgetsLeft = x;
                } else {
                    right = std::max(right, x + child.ActualWidth());
                }
            }

            double target = 0;
            if (wanted && horizontal && right > 0) {
                const double rowLeft = row.ActualOffset().x;
                double limit = width - rowLeft;
                auto tray = trayCache.get();
                if (!tray && (tray = FindDescendant(frame, L"SystemTray.SystemTrayFrame", 8))) trayCache = tray;
                if (tray) {
                    const auto origin = tray.TransformToVisual(frame).TransformPoint({0, 0});
                    if (origin.X > width / 2) limit = origin.X - rowLeft;
                    else limit -= tray.ActualWidth();
                } else {
                    limit -= TrayWidthFromWindow(width);
                }
                if (widgets && widgetsLeft > right) limit = std::min(limit, widgetsLeft);
                target = std::max(0.0, std::floor(limit - right - 4));
            }

            if (std::abs(target - shift) < 1 && target != 0) target = shift;
            SetShift(row, target);
            if (widgets) SetShift(widgets, -target);
            shift = target;
        } catch (...) {
        }
    }

    // Oudere Windows 11-versies hebben het systeemvak in een apart venster.
    static double TrayWidthFromWindow(double frameWidth) {
        HWND bar = FindWindowW(L"Shell_TrayWnd", nullptr);
        HWND tray = bar ? FindWindowExW(bar, nullptr, L"TrayNotifyWnd", nullptr) : nullptr;
        RECT b{}, t{};
        if (!tray || !GetWindowRect(bar, &b) || !GetWindowRect(tray, &t) || b.right <= b.left) return 300;
        return (t.right - t.left) * frameWidth / (b.right - b.left);
    }

    void Watch() {
        auto row = repeater.get();
        if (!row) return;
        std::weak_ptr<IconRow> weak = weak_from_this();
        row.LayoutUpdated([weak](auto&&, auto&&) {
            if (auto self = weak.lock()) self->Apply();
        });
    }
};

static wux::FrameworkElement RootOf(wux::DependencyObject element) {
    wux::FrameworkElement root{nullptr};
    while (element) {
        if (auto fe = element.try_as<wux::FrameworkElement>()) root = fe;
        element = wuxm::VisualTreeHelper::GetParent(element);
    }
    return root;
}

// Achtergrondvlak van het startmenu, of een van de lagen die Windows daar nog overheen legt.
struct StartSurface : std::enable_shared_from_this<StartSurface> {
    winrt::weak_ref<wuxc::Border> border;
    winrt::weak_ref<wux::FrameworkElement> themed;
    winrt::Windows::UI::Core::CoreDispatcher dispatcher{nullptr};
    InstanceHandle handle = 0;
    bool isOverlay = false;
    bool applied = false;
    bool busy = false;
    wuxm::Brush original{nullptr};
    wux::ElementTheme originalTheme = wux::ElementTheme::Default;

    void Apply() {
        auto element = border.get();
        if (!element) return;
        const auto s = CurrentSettings();
        busy = true;
        try {
            if (s.colorStart && s.mode != Mode::Normal) {
                if (!applied) original = element.Background();
                if (!isOverlay) {
                    auto root = themed.get();
                    if (!root && (root = RootOf(element))) {
                        themed = root;
                        originalTheme = root.RequestedTheme();
                    }
                    if (root) root.RequestedTheme(StartIsDark(s) ? wux::ElementTheme::Dark : wux::ElementTheme::Light);
                }
                applied = true;
                element.Background(isOverlay ? wuxm::SolidColorBrush(ToColor(StartIsDark(s) ? 0x30000000 : 0x40FFFFFF))
                                             : MakeStartBrush(s));
            } else if (applied) {
                if (auto root = themed.get()) {
                    root.RequestedTheme(originalTheme);
                    themed = nullptr;
                }
                element.Background(original);
                original = nullptr;
                applied = false;
            }
        } catch (...) {
        }
        busy = false;
    }

    void Watch() {
        auto element = border.get();
        if (!element) return;
        std::weak_ptr<StartSurface> weak = weak_from_this();
        element.RegisterPropertyChangedCallback(
            wuxc::Border::BackgroundProperty(), [weak](wux::DependencyObject const&, wux::DependencyProperty const&) {
                auto self = weak.lock();
                if (!self || self->busy || !self->applied) return;
                self->applied = false;
                self->Apply();
            });
    }
};

static std::mutex g_itemsLock;
static std::vector<std::shared_ptr<Surface>> g_surfaces;
static std::vector<std::shared_ptr<IconRow>> g_rows;
static std::vector<std::shared_ptr<StartSurface>> g_startSurfaces;

template <typename T>
static void ApplyOnOwnThread(std::shared_ptr<T> const& item) {
    try {
        if (item->dispatcher)
            item->dispatcher.RunAsync(winrt::Windows::UI::Core::CoreDispatcherPriority::Normal, [item] { item->Apply(); });
    } catch (...) {
    }
}

static void ApplyAll() {
    std::vector<std::shared_ptr<Surface>> surfaces;
    std::vector<std::shared_ptr<IconRow>> rows;
    std::vector<std::shared_ptr<StartSurface>> startSurfaces;
    {
        std::lock_guard lock(g_itemsLock);
        surfaces = g_surfaces;
        rows = g_rows;
        startSurfaces = g_startSurfaces;
    }
    for (auto& s : surfaces) ApplyOnOwnThread(s);
    for (auto& r : rows) ApplyOnOwnThread(r);
    for (auto& s : startSurfaces) ApplyOnOwnThread(s);
}

static DWORD ReadDword(HKEY key, const wchar_t* name) {
    DWORD value = 0, size = sizeof(value);
    if (RegGetValueW(key, nullptr, name, RRF_RT_REG_DWORD, nullptr, &value, &size) != ERROR_SUCCESS) return 0;
    return value;
}

// Volgt de instellingen in het register en het proces van Bureaustijl.
static void SettingsThread() {
    HKEY key = nullptr;
    // Het startmenu draait afgeschermd en mag alleen lezen, dus hier niets aanmaken.
    if (RegOpenKeyExW(HKEY_CURRENT_USER, kRegPath, 0, KEY_READ, &key)) return;
    HANDLE changed = CreateEventW(nullptr, FALSE, FALSE, nullptr);
    bool watching = false;
    for (;;) {
        if (!watching && RegNotifyChangeKeyValue(key, FALSE, REG_NOTIFY_CHANGE_LAST_SET, changed, TRUE) != ERROR_SUCCESS) break;
        watching = true;

        Settings s;
        bool same;
        HANDLE app = nullptr;
        const DWORD pid = ReadDword(key, L"AppPid");
        if (pid) app = OpenProcess(SYNCHRONIZE, FALSE, pid);
        // Afgeschermd mag het startmenu ons proces niet openen; "geen toegang" betekent dan wel dat het nog bestaat.
        const bool hidden = pid && !app && GetLastError() == ERROR_ACCESS_DENIED;
        const bool running = hidden || (app && WaitForSingleObject(app, 0) == WAIT_TIMEOUT);
        if (running) {
            const DWORD mode = ReadDword(key, L"Mode");
            s.mode = mode <= 7 ? Mode(mode) : Mode::Normal;
            s.color = ReadDword(key, L"Color");
            s.color2 = ReadDword(key, L"Color2");
            s.hideLine = ReadDword(key, L"HideLine") != 0;
            s.alignRight = ReadDword(key, L"AlignRight") != 0;
            s.colorStart = ReadDword(key, L"ColorStart") != 0;
        }
        {
            std::lock_guard lock(g_settingsLock);
            same = g_settings == s;
            g_settings = s;
        }
        if (!same) ApplyAll();

        HANDLE handles[] = {changed, app};
        if (WaitForMultipleObjects(app && running ? 2 : 1, handles, FALSE, hidden ? 10000 : INFINITE) == WAIT_OBJECT_0)
            watching = false;
        if (app) CloseHandle(app);
        Sleep(30);  // meerdere waarden tegelijk gewijzigd: even samen nemen
    }
    CloseHandle(changed);
    RegCloseKey(key);
}

struct TreeWatcher : winrt::implements<TreeWatcher, IVisualTreeServiceCallback2, winrt::non_agile> {
    winrt::com_ptr<IXamlDiagnostics> diagnostics;

    explicit TreeWatcher(winrt::com_ptr<IUnknown> const& site) : diagnostics(site.as<IXamlDiagnostics>()) {}

    void Start() {
        // Op een aparte thread: AdviseVisualTreeChange springt zelf naar de UI-thread.
        std::thread([self = get_strong()] {
            try {
                self->diagnostics.as<IVisualTreeService3>()->AdviseVisualTreeChange(self.get());
            } catch (...) {
            }
        }).detach();
    }

    template <typename T>
    T FromHandle(InstanceHandle handle) {
        wf::IInspectable object;
        winrt::check_hresult(
            diagnostics->GetIInspectableFromHandle(handle, reinterpret_cast<::IInspectable**>(winrt::put_abi(object))));
        return object.as<T>();
    }

    HRESULT STDMETHODCALLTYPE OnVisualTreeChange(ParentChildRelation relation, VisualElement element,
                                                 VisualMutationType mutation) noexcept override {
        const std::wstring type = Take(element.Type), name = Take(element.Name);
        Take(element.SrcInfo.FileName);
        Take(element.SrcInfo.Hash);
        try {
            if (mutation == Remove) {
                std::lock_guard lock(g_itemsLock);
                std::erase_if(g_surfaces, [&](auto& s) { return s->handle == element.Handle; });
                std::erase_if(g_rows, [&](auto& r) { return r->handle == element.Handle; });
                std::erase_if(g_startSurfaces, [&](auto& s) { return s->handle == element.Handle; });
            } else if (g_inStartMenu) {
                if (name == L"AcrylicBorder" || name == L"AcrylicOverlay") AddStartSurface(element, name == L"AcrylicOverlay");
            } else if (name == L"BackgroundFill" || name == L"BackgroundStroke") {
                AddSurface(relation, element, name == L"BackgroundStroke");
            } else if (name == L"TaskbarFrameRepeater") {
                auto row = std::make_shared<IconRow>();
                auto repeater = FromHandle<wux::FrameworkElement>(element.Handle);
                row->repeater = repeater;
                row->dispatcher = repeater.Dispatcher();
                row->handle = element.Handle;
                {
                    std::lock_guard lock(g_itemsLock);
                    g_rows.push_back(row);
                }
                row->Watch();
                ApplyOnOwnThread(row);
            }
        } catch (...) {
        }
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE OnElementStateChanged(InstanceHandle, VisualElementState, LPCWSTR) noexcept override {
        return S_OK;
    }

private:
    static std::wstring Take(BSTR value) {
        std::wstring text(value ? value : L"", value ? SysStringLen(value) : 0);
        SysFreeString(value);
        return text;
    }

    void AddStartSurface(VisualElement const& element, bool isOverlay) {
        auto border = FromHandle<wuxc::Border>(element.Handle);
        auto surface = std::make_shared<StartSurface>();
        surface->border = border;
        surface->dispatcher = border.Dispatcher();
        surface->handle = element.Handle;
        surface->isOverlay = isOverlay;
        {
            std::lock_guard lock(g_itemsLock);
            g_startSurfaces.push_back(surface);
        }
        surface->Watch();
        ApplyOnOwnThread(surface);
    }

    void AddSurface(ParentChildRelation const& relation, VisualElement const& element, bool isLine) {
        auto parent = FromHandle<wux::DependencyObject>(relation.Parent);
        if (!FindTaskbarFrame(parent)) return;
        // Het zwevende paneel boven de taakbalk gebruikt dezelfde namen; dat laten we met rust.
        for (auto p = parent; p; p = wuxm::VisualTreeHelper::GetParent(p)) {
            auto fe = p.try_as<wux::FrameworkElement>();
            if (fe && fe.Name() == L"HoverFlyoutBackgroundControl") return;
        }
        auto surface = std::make_shared<Surface>();
        auto rect = FromHandle<wuxs::Rectangle>(element.Handle);
        surface->shape = rect;
        surface->dispatcher = rect.Dispatcher();
        surface->handle = element.Handle;
        surface->isLine = isLine;
        {
            std::lock_guard lock(g_itemsLock);
            g_surfaces.push_back(surface);
        }
        surface->Watch();
        ApplyOnOwnThread(surface);
    }
};

struct TapSite : winrt::implements<TapSite, IObjectWithSite, winrt::non_agile> {
    winrt::com_ptr<IUnknown> site;

    HRESULT STDMETHODCALLTYPE SetSite(IUnknown* value) noexcept override {
        static std::atomic<bool> started = false;
        try {
            site.copy_from(value);
            if (site && !started.exchange(true)) {
                std::thread(SettingsThread).detach();
                winrt::make_self<TreeWatcher>(site)->Start();
            }
            return S_OK;
        } catch (...) {
            return winrt::to_hresult();
        }
    }

    HRESULT STDMETHODCALLTYPE GetSite(REFIID riid, void** result) noexcept override { return site.as(riid, result); }
};

struct Factory : winrt::implements<Factory, IClassFactory, winrt::non_agile> {
    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer, REFIID riid, void** result) noexcept override {
        *result = nullptr;
        if (outer) return CLASS_E_NOAGGREGATION;
        try {
            return winrt::make<TapSite>().as(riid, result);
        } catch (...) {
            return winrt::to_hresult();
        }
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL) noexcept override { return S_OK; }
};

// Meldt aan Bureaustijl of het laden gelukt is: 1 = bezig, 2 = klaar, 3 = mislukt.
// Het startmenu mag niet in het register schrijven en meldt het daarom op zijn eigen vensters.
static DWORD g_windowThread;
static void ReportState(DWORD state, HRESULT hr) {
    if (g_inStartMenu) {
        EnumThreadWindows(
            g_windowThread,
            [](HWND window, LPARAM value) -> BOOL {
                SetPropW(window, L"Bureaustijl.Status", reinterpret_cast<HANDLE>(value));
                return TRUE;
            },
            LPARAM(state));
        return;
    }
    HKEY key;
    if (RegCreateKeyExW(HKEY_CURRENT_USER, L"Software\\Bureaustijl\\Module", 0, nullptr, 0, KEY_WRITE, nullptr, &key,
                        nullptr))
        return;
    DWORD pid = GetCurrentProcessId(), code = DWORD(hr), version = 1;  // 1: kent ook regenboog, van boven naar onder en gloed
    RegSetValueExW(key, L"Version", 0, REG_DWORD, reinterpret_cast<BYTE*>(&version), sizeof(version));
    RegSetValueExW(key, L"ExplorerPid", 0, REG_DWORD, reinterpret_cast<BYTE*>(&pid), sizeof(pid));
    RegSetValueExW(key, L"Result", 0, REG_DWORD, reinterpret_cast<BYTE*>(&code), sizeof(code));
    RegSetValueExW(key, L"State", 0, REG_DWORD, reinterpret_cast<BYTE*>(&state), sizeof(state));
    RegCloseKey(key);
}

static DWORD WINAPI InstallThread(void*) {
    using Initialize = HRESULT(WINAPI*)(PCWSTR, DWORD, PCWSTR, PCWSTR, CLSID, PCWSTR);
    ReportState(1, S_OK);
    wchar_t path[MAX_PATH];
    const DWORD length = GetModuleFileNameW(g_module, path, MAX_PATH);
    HMODULE xaml = LoadLibraryExW(L"Windows.UI.Xaml.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32);
    auto initialize = xaml ? reinterpret_cast<Initialize>(
                                 reinterpret_cast<void*>(GetProcAddress(xaml, "InitializeXamlDiagnosticsEx")))
                           : nullptr;
    HRESULT hr = E_FAIL;
    if (initialize && length && length < MAX_PATH) {
        for (int i = 1; i <= 60; i++) {
            // Per thread kan dit maar een keer, dus elke poging krijgt een eigen thread.
            std::thread([&] {
                const std::wstring connection = L"VisualDiagConnection" + std::to_wstring(i);
                hr = initialize(connection.c_str(), GetCurrentProcessId(), nullptr, path, CLSID_BureaustijlTap, nullptr);
            }).join();
            if (SUCCEEDED(hr)) break;
            Sleep(500);
        }
    }
    ReportState(SUCCEEDED(hr) ? 2 : 3, hr);
    return 0;
}

extern "C" __declspec(dllexport) LRESULT CALLBACK BureaustijlHook(int code, WPARAM wParam, LPARAM lParam) {
    static std::atomic<bool> installed = false;
    if (GetModuleHandleW(L"Taskbar.dll") || GetModuleHandleW(L"Windows.UI.Xaml.dll")) {
        if (!installed.exchange(true)) {
            g_windowThread = GetCurrentThreadId();
            HMODULE pinned;
            GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_PIN | GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS,
                               reinterpret_cast<LPCWSTR>(&InstallThread), &pinned);
            if (HANDLE thread = CreateThread(nullptr, 0, InstallThread, nullptr, 0, nullptr)) CloseHandle(thread);
        }
    }
    return CallNextHookEx(nullptr, code, wParam, lParam);
}

extern "C" HRESULT WINAPI DllGetClassObject(REFCLSID clsid, REFIID riid, void** result) {
    *result = nullptr;
    if (!IsEqualCLSID(clsid, CLSID_BureaustijlTap)) return CLASS_E_CLASSNOTAVAILABLE;
    try {
        return winrt::make<Factory>().as(riid, result);
    } catch (...) {
        return winrt::to_hresult();
    }
}

extern "C" HRESULT WINAPI DllCanUnloadNow() { return S_FALSE; }

BOOL WINAPI DllMain(HINSTANCE module, DWORD reason, void*) {
    if (reason == DLL_PROCESS_ATTACH) {
        g_module = module;
        wchar_t path[MAX_PATH];
        const DWORD length = GetModuleFileNameW(nullptr, path, MAX_PATH);
        const std::wstring_view exe(path, length);
        g_inStartMenu = exe.ends_with(L"\\StartMenuExperienceHost.exe");
        DisableThreadLibraryCalls(module);
    }
    return TRUE;
}
