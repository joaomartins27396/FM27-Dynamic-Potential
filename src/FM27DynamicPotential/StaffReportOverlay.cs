using System.Globalization;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FM27DynamicPotential;

internal sealed class StaffReportOverlay : MonoBehaviour
{
    public StaffReportOverlay(IntPtr ptr) : base(ptr) { }

    private const int CardsPerPage = 5;

    private bool _stylesInitialized;
    private bool _windowOpen;
    private Rect _windowRect = new(0f, 0f, 760f, 560f);
    private bool _windowRectInitialized;

    // Drag state
    private bool _isDragging;
    private Vector2 _dragOffset;

    // Toast notification state
    private int _toastNewCount;
    private float _toastExpireRealtime = -1f;

    // Filters & Pagination
    private int _categoryFilter; // 0 = All, 1 = Growth, 2 = Concerns
    private int _selectedCycleIndex; // 0 = All Cycles, >0 = specific cycle from _cycleOptions
    private int _currentPage;
    private readonly List<int> _cycleOptions = new();

    // Cached textures & styles (using only non-stripped GUI.Box / GUI.Label)
    private GUIContent? _emptyContent;
    private Texture2D? _texPanelBg;
    private Texture2D? _texHeaderBg;
    private Texture2D? _texCardBg;
    private Texture2D? _texButtonBg;
    private Texture2D? _texButtonHoverBg;
    private Texture2D? _texButtonActiveBg;
    private Texture2D? _texToastBg;
    private Texture2D? _texGreen;
    private Texture2D? _texAmber;
    private Texture2D? _texRed;
    private Texture2D? _texBorder;

    private GUIStyle? _stylePanelBg;
    private GUIStyle? _styleHeaderBg;
    private GUIStyle? _styleCardBg;
    private GUIStyle? _styleToastBg;
    private GUIStyle? _styleBorder;
    private GUIStyle? _styleAccentGreen;
    private GUIStyle? _styleAccentAmber;
    private GUIStyle? _styleAccentRed;

    private GUIStyle? _styleTitle;
    private GUIStyle? _styleSubtitle;
    private GUIStyle? _styleButton;
    private GUIStyle? _styleButtonHover;
    private GUIStyle? _styleButtonActive;
    private GUIStyle? _styleCardTitle;
    private GUIStyle? _styleCardMeta;
    private GUIStyle? _styleCardBody;
    private GUIStyle? _styleCardDebug;
    private GUIStyle? _styleBadge;
    private GUIStyle? _styleToastTitle;
    private GUIStyle? _styleToastSub;

    // Current frame rects for hit-testing in Update()
    private Rect _toastRect;
    private Rect _toastCloseRect;
    private Rect _headerDragRect;
    private Rect _closeBtnRect;
    private Rect _filterAllRect;
    private Rect _filterGrowthRect;
    private Rect _filterConcernsRect;
    private Rect _cyclePrevRect;
    private Rect _cycleNextRect;
    private Rect _markReadRect;
    private Rect _pagePrevRect;
    private Rect _pageNextRect;
    private int _totalPages = 1;

    public void NotifyNewReports(int newCount)
    {
        if (newCount <= 0) return;
        if (!Plugin.ModCfg.EnableStaffReports.Value) return;
        if (!Plugin.ModCfg.ShowInGameNotification.Value) return;

        _toastNewCount += newCount;
        int dur = Plugin.ModCfg.NotificationDurationSeconds.Value;
        _toastExpireRealtime = dur > 0 ? Time.realtimeSinceStartup + dur : -1f;
        _selectedCycleIndex = 0;
        _currentPage = 0;
    }

    public void ToggleWindow()
    {
        _windowOpen = !_windowOpen;
        _isDragging = false;
        if (_windowOpen)
        {
            _toastNewCount = 0;
            _toastExpireRealtime = -1f;
        }
    }

    public void Update()
    {
        if (!Plugin.ModCfg.EnableMod.Value || !Plugin.ModCfg.EnableStaffReports.Value)
            return;

        if (_toastNewCount > 0 && _toastExpireRealtime > 0f && Time.realtimeSinceStartup >= _toastExpireRealtime)
        {
            _toastNewCount = 0;
            _toastExpireRealtime = -1f;
        }

        try
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                var key = ParseToggleKey(Plugin.ModCfg.ReportToggleKey.Value);
                if (kb[key].wasPressedThisFrame)
                    ToggleWindow();
            }

            HandleMouseInput();
        }
        catch
        {
            // Ignore input edge cases during scene transitions
        }
    }

    public void OnGUI()
    {
        if (!Plugin.ModCfg.EnableMod.Value || !Plugin.ModCfg.EnableStaffReports.Value)
            return;

        EnsureInitialized();

        Vector2 mouseGui = GetGuiMousePosition();

        if (_toastNewCount > 0 && !_windowOpen)
            DrawToast(mouseGui);

        if (_windowOpen)
        {
            if (!_windowRectInitialized)
            {
                float w = Mathf.Min(760f, Screen.width - 40f);
                float h = Mathf.Min(560f, Screen.height - 40f);
                _windowRect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
                _windowRectInitialized = true;
            }

            DrawReportWindow(mouseGui);
        }
    }

    private void HandleMouseInput()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 mouseGui = GetGuiMousePosition();
        bool clicked = mouse.leftButton.wasPressedThisFrame;
        bool held = mouse.leftButton.isPressed;

        if (_isDragging)
        {
            if (held)
            {
                _windowRect.x = Mathf.Clamp(mouseGui.x - _dragOffset.x, 0f, Mathf.Max(0f, Screen.width - _windowRect.width));
                _windowRect.y = Mathf.Clamp(mouseGui.y - _dragOffset.y, 0f, Mathf.Max(0f, Screen.height - _windowRect.height));
            }
            else
            {
                _isDragging = false;
            }
        }

        if (_windowOpen)
        {
            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.1f && _windowRect.Contains(mouseGui) && _totalPages > 1)
            {
                if (scrollY < 0f && _currentPage < _totalPages - 1) _currentPage++;
                else if (scrollY > 0f && _currentPage > 0) _currentPage--;
            }

            if (!clicked) return;

            if (_closeBtnRect.Contains(mouseGui))
            {
                _windowOpen = false;
                _isDragging = false;
                return;
            }
            if (_headerDragRect.Contains(mouseGui))
            {
                _isDragging = true;
                _dragOffset = new Vector2(mouseGui.x - _windowRect.x, mouseGui.y - _windowRect.y);
                return;
            }
            if (_filterAllRect.Contains(mouseGui)) { _categoryFilter = 0; _currentPage = 0; return; }
            if (_filterGrowthRect.Contains(mouseGui)) { _categoryFilter = 1; _currentPage = 0; return; }
            if (_filterConcernsRect.Contains(mouseGui)) { _categoryFilter = 2; _currentPage = 0; return; }
            if (_cyclePrevRect.Contains(mouseGui) && _cycleOptions.Count > 0)
            {
                _selectedCycleIndex = (_selectedCycleIndex - 1 + (_cycleOptions.Count + 1)) % (_cycleOptions.Count + 1);
                _currentPage = 0;
                return;
            }
            if (_cycleNextRect.Contains(mouseGui) && _cycleOptions.Count > 0)
            {
                _selectedCycleIndex = (_selectedCycleIndex + 1) % (_cycleOptions.Count + 1);
                _currentPage = 0;
                return;
            }
            if (_markReadRect.Contains(mouseGui))
            {
                Plugin.ReportStore.MarkAllRead();
                return;
            }
            if (_pagePrevRect.Contains(mouseGui) && _currentPage > 0) { _currentPage--; return; }
            if (_pageNextRect.Contains(mouseGui) && _currentPage < _totalPages - 1) { _currentPage++; return; }
        }
        else if (_toastNewCount > 0 && clicked)
        {
            if (_toastCloseRect.Contains(mouseGui))
            {
                _toastNewCount = 0;
                _toastExpireRealtime = -1f;
                return;
            }
            if (_toastRect.Contains(mouseGui))
            {
                _windowOpen = true;
                _toastNewCount = 0;
                _toastExpireRealtime = -1f;
            }
        }
    }

    private void DrawToast(Vector2 mouseGui)
    {
        float w = 330f;
        float h = 62f;
        float x = Screen.width - w - 20f;
        float y = 64f;

        _toastRect = new Rect(x, y, w, h);
        _toastCloseRect = new Rect(x + w - 26f, y + 6f, 20f, 20f);

        GUI.Box(_toastRect, _emptyContent!, _styleToastBg!);
        GUI.Box(new Rect(x, y, 4f, h), _emptyContent!, _styleAccentGreen!);
        DrawBorder(_toastRect, 1f);

        string keyName = string.IsNullOrWhiteSpace(Plugin.ModCfg.ReportToggleKey.Value)
            ? "F9"
            : Plugin.ModCfg.ReportToggleKey.Value.Trim().ToUpperInvariant();

        GUI.Label(new Rect(x + 12f, y + 8f, w - 44f, 22f), new GUIContent("Staff Development Report"), _styleToastTitle!);
        GUI.Label(
            new Rect(x + 12f, y + 30f, w - 44f, 22f),
            new GUIContent($"{_toastNewCount} new club update(s) • Click or press {keyName}"),
            _styleToastSub!);

        DrawButtonBox(_toastCloseRect, "x", false, mouseGui);
    }

    private void DrawReportWindow(Vector2 mouseGui)
    {
        float x = _windowRect.x;
        float y = _windowRect.y;
        float w = _windowRect.width;
        float h = _windowRect.height;

        GUI.Box(_windowRect, _emptyContent!, _stylePanelBg!);
        GUI.Box(new Rect(x, y, w, 58f), _emptyContent!, _styleHeaderBg!);
        DrawBorder(_windowRect, 1f);

        var store = Plugin.ReportStore;
        var allEntries = store.GetSnapshot();

        // Header
        GUI.Label(new Rect(x + 16f, y + 8f, w - 70f, 24f), new GUIContent($"{store.ClubName} — Staff Development Report"), _styleTitle!);
        GUI.Label(new Rect(x + 16f, y + 32f, w - 70f, 20f), new GUIContent($"From: {store.AssistantName}"), _styleSubtitle!);

        _closeBtnRect = new Rect(x + w - 38f, y + 12f, 24f, 24f);
        _headerDragRect = new Rect(x, y, w - 45f, 58f);
        DrawButtonBox(_closeBtnRect, "X", false, mouseGui);

        // Toolbar (y + 66)
        float ty = y + 66f;
        _filterAllRect = new Rect(x + 16f, ty, 64f, 26f);
        _filterGrowthRect = new Rect(x + 86f, ty, 88f, 26f);
        _filterConcernsRect = new Rect(x + 180f, ty, 98f, 26f);

        DrawButtonBox(_filterAllRect, "All", _categoryFilter == 0, mouseGui);
        DrawButtonBox(_filterGrowthRect, "Growth (+)", _categoryFilter == 1, mouseGui);
        DrawButtonBox(_filterConcernsRect, "Concerns (-)", _categoryFilter == 2, mouseGui);

        RebuildCycleOptions(allEntries);
        string cycleLabel = _selectedCycleIndex == 0 || _selectedCycleIndex > _cycleOptions.Count
            ? "All Cycles"
            : $"Cycle #{_cycleOptions[_selectedCycleIndex - 1]}";

        float cx = x + 294f;
        _cyclePrevRect = new Rect(cx, ty, 24f, 26f);
        _cycleNextRect = new Rect(cx + 124f, ty, 24f, 26f);
        DrawButtonBox(_cyclePrevRect, "<", false, mouseGui);
        GUI.Label(new Rect(cx + 28f, ty + 3f, 92f, 22f), new GUIContent(cycleLabel), _styleBadge!);
        DrawButtonBox(_cycleNextRect, ">", false, mouseGui);

        _markReadRect = new Rect(x + w - 130f, ty, 114f, 26f);
        DrawButtonBox(_markReadRect, "Mark All Read", false, mouseGui);

        // Filter entries
        int targetCycle = (_selectedCycleIndex > 0 && _selectedCycleIndex <= _cycleOptions.Count)
            ? _cycleOptions[_selectedCycleIndex - 1]
            : -1;

        var filtered = new List<StaffReportEntry>(allEntries.Count);
        for (int i = 0; i < allEntries.Count; i++)
        {
            var e = allEntries[i];
            if (targetCycle >= 0 && e.Cycle != targetCycle) continue;
            if (_categoryFilter == 1 && e.Category != ReportCategory.Growth) continue;
            if (_categoryFilter == 2 && e.Category != ReportCategory.Concern) continue;
            filtered.Add(e);
        }

        _totalPages = Math.Max(1, (filtered.Count + CardsPerPage - 1) / CardsPerPage);
        if (_currentPage >= _totalPages) _currentPage = _totalPages - 1;
        if (_currentPage < 0) _currentPage = 0;

        float bodyY = y + 104f;
        float bodyW = w - 32f;
        bool showDebug = Plugin.ModCfg.ShowExactNumbersInReport.Value;

        if (filtered.Count == 0)
        {
            GUI.Label(
                new Rect(x + 24f, bodyY + 20f, bodyW - 16f, 60f),
                new GUIContent("No notable potential shifts reported for your club yet.\nReports are generated automatically at the end of each evaluation cycle."),
                _styleCardBody!);
        }
        else
        {
            int start = _currentPage * CardsPerPage;
            int end = Math.Min(filtered.Count, start + CardsPerPage);
            float cy = bodyY;
            float maxY = y + h - 42f;

            for (int i = start; i < end; i++)
            {
                var e = filtered[i];
                float msgH = EstimateTextHeight(e.Message, bodyW - 24f);
                float cardH = 38f + msgH + (showDebug ? 20f : 6f);
                if (cy + cardH > maxY) break;

                DrawReportCard(new Rect(x + 16f, cy, bodyW, cardH), e, msgH, showDebug);
                cy += cardH + 8f;
            }
        }

        // Footer + Pagination
        float fy = y + h - 34f;
        string keyName = string.IsNullOrWhiteSpace(Plugin.ModCfg.ReportToggleKey.Value)
            ? "F9"
            : Plugin.ModCfg.ReportToggleKey.Value.Trim().ToUpperInvariant();
        GUI.Label(
            new Rect(x + 16f, fy + 2f, w - 210f, 22f),
            new GUIContent($"Reports: {filtered.Count}/{allEntries.Count} • Unread: {store.UnreadCount} • Toggle: {keyName}"),
            _styleSubtitle!);

        _pagePrevRect = new Rect(x + w - 180f, fy, 46f, 24f);
        _pageNextRect = new Rect(x + w - 62f, fy, 46f, 24f);
        DrawButtonBox(_pagePrevRect, "Prev", false, mouseGui);
        GUI.Label(new Rect(x + w - 130f, fy + 2f, 64f, 22f), new GUIContent($"{_currentPage + 1}/{_totalPages}"), _styleBadge!);
        DrawButtonBox(_pageNextRect, "Next", false, mouseGui);
    }

    [HideFromIl2Cpp]
    private void DrawReportCard(Rect rect, StaffReportEntry e, float msgH, bool showDebug)
    {
        GUI.Box(rect, _emptyContent!, _styleCardBg!);

        GUIStyle accent = e.Category == ReportCategory.Growth
            ? _styleAccentGreen!
            : (e.ReasonKey.Contains("Catastrophic") ? _styleAccentRed! : _styleAccentAmber!);
        GUI.Box(new Rect(rect.x, rect.y, 4f, rect.height), _emptyContent!, accent);

        string tag = e.Relation switch
        {
            PlayerClubRelation.LoanedOut => "Loaned Out",
            PlayerClubRelation.LoanedIn => "Loaned In",
            _ => "Club"
        };
        string unreadDot = e.IsRead ? "" : "[NEW] ";

        GUI.Label(
            new Rect(rect.x + 12f, rect.y + 6f, rect.width - 170f, 20f),
            new GUIContent($"{unreadDot}{e.PlayerName} ({e.Age}y) — {e.Headline}"),
            _styleCardTitle!);

        GUI.Label(
            new Rect(rect.x + rect.width - 158f, rect.y + 6f, 148f, 20f),
            new GUIContent($"{tag} • {e.GameDate}"),
            _styleCardMeta!);

        GUI.Label(
            new Rect(rect.x + 12f, rect.y + 28f, rect.width - 24f, msgH + 4f),
            new GUIContent(e.Message),
            _styleCardBody!);

        if (showDebug)
        {
            int delta = e.NewPA - e.OldPA;
            string sign = delta >= 0 ? $"+{delta}" : delta.ToString(CultureInfo.InvariantCulture);
            GUI.Label(
                new Rect(rect.x + 12f, rect.y + 32f + msgH, rect.width - 24f, 18f),
                new GUIContent($"[Debug PA: {e.OldPA} -> {e.NewPA} ({sign}) | CA: {e.CA} | Facilities: {e.FacilityRating:F1}]"),
                _styleCardDebug!);
        }
    }

    private void DrawButtonBox(Rect rect, string label, bool active, Vector2 mouseGui)
    {
        GUIStyle style = active
            ? _styleButtonActive!
            : (rect.Contains(mouseGui) ? _styleButtonHover! : _styleButton!);
        GUI.Box(rect, new GUIContent(label), style);
    }

    private void DrawBorder(Rect r, float t)
    {
        GUI.Box(new Rect(r.x, r.y, r.width, t), _emptyContent!, _styleBorder!);
        GUI.Box(new Rect(r.x, r.y + r.height - t, r.width, t), _emptyContent!, _styleBorder!);
        GUI.Box(new Rect(r.x, r.y, t, r.height), _emptyContent!, _styleBorder!);
        GUI.Box(new Rect(r.x + r.width - t, r.y, t, r.height), _emptyContent!, _styleBorder!);
    }

    [HideFromIl2Cpp]
    private void RebuildCycleOptions(List<StaffReportEntry> entries)
    {
        _cycleOptions.Clear();
        for (int i = 0; i < entries.Count; i++)
        {
            int c = entries[i].Cycle;
            if (!_cycleOptions.Contains(c))
                _cycleOptions.Add(c);
        }
    }

    private static float EstimateTextHeight(string text, float width)
    {
        if (string.IsNullOrEmpty(text)) return 18f;
        int charsPerLine = Math.Max(28, (int)(width / 6.8f));
        int lines = (text.Length + charsPerLine - 1) / charsPerLine;
        return Math.Max(18f, lines * 16f + 4f);
    }

    private static Vector2 GetGuiMousePosition()
    {
        var mouse = Mouse.current;
        if (mouse == null) return new Vector2(-1000f, -1000f);
        Vector2 p = mouse.position.ReadValue();
        return new Vector2(p.x, Screen.height - p.y);
    }

    private void EnsureInitialized()
    {
        if (_stylesInitialized) return;
        _stylesInitialized = true;

        _emptyContent = new GUIContent("");

        _texPanelBg = MakeSolidTex(new Color(0.09f, 0.11f, 0.15f, 0.96f));
        _texHeaderBg = MakeSolidTex(new Color(0.13f, 0.16f, 0.22f, 0.98f));
        _texCardBg = MakeSolidTex(new Color(0.14f, 0.17f, 0.23f, 0.94f));
        _texButtonBg = MakeSolidTex(new Color(0.20f, 0.24f, 0.32f, 0.96f));
        _texButtonHoverBg = MakeSolidTex(new Color(0.27f, 0.32f, 0.42f, 0.98f));
        _texButtonActiveBg = MakeSolidTex(new Color(0.20f, 0.45f, 0.38f, 0.98f));
        _texToastBg = MakeSolidTex(new Color(0.10f, 0.13f, 0.18f, 0.96f));
        _texGreen = MakeSolidTex(new Color(0.22f, 0.78f, 0.45f, 1f));
        _texAmber = MakeSolidTex(new Color(0.92f, 0.65f, 0.18f, 1f));
        _texRed = MakeSolidTex(new Color(0.86f, 0.27f, 0.27f, 1f));
        _texBorder = MakeSolidTex(new Color(0.32f, 0.38f, 0.48f, 0.85f));

        _stylePanelBg = MakeBgStyle(_texPanelBg);
        _styleHeaderBg = MakeBgStyle(_texHeaderBg);
        _styleCardBg = MakeBgStyle(_texCardBg);
        _styleToastBg = MakeBgStyle(_texToastBg);
        _styleBorder = MakeBgStyle(_texBorder);
        _styleAccentGreen = MakeBgStyle(_texGreen);
        _styleAccentAmber = MakeBgStyle(_texAmber);
        _styleAccentRed = MakeBgStyle(_texRed);

        _styleTitle = new GUIStyle { fontSize = 15, fontStyle = FontStyle.Bold };
        _styleTitle.normal.textColor = new Color(0.94f, 0.96f, 1f);

        _styleSubtitle = new GUIStyle { fontSize = 11 };
        _styleSubtitle.normal.textColor = new Color(0.68f, 0.74f, 0.82f);

        _styleButton = new GUIStyle { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _styleButton.normal.background = _texButtonBg;
        _styleButton.normal.textColor = new Color(0.90f, 0.93f, 0.98f);

        _styleButtonHover = new GUIStyle { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _styleButtonHover.normal.background = _texButtonHoverBg;
        _styleButtonHover.normal.textColor = Color.white;

        _styleButtonActive = new GUIStyle { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _styleButtonActive.normal.background = _texButtonActiveBg;
        _styleButtonActive.normal.textColor = Color.white;

        _styleCardTitle = new GUIStyle { fontSize = 13, fontStyle = FontStyle.Bold };
        _styleCardTitle.normal.textColor = new Color(0.95f, 0.97f, 1f);

        _styleCardMeta = new GUIStyle { fontSize = 11, alignment = TextAnchor.MiddleRight };
        _styleCardMeta.normal.textColor = new Color(0.65f, 0.72f, 0.82f);

        _styleCardBody = new GUIStyle { fontSize = 12, wordWrap = true };
        _styleCardBody.normal.textColor = new Color(0.84f, 0.88f, 0.93f);

        _styleCardDebug = new GUIStyle { fontSize = 11 };
        _styleCardDebug.normal.textColor = new Color(0.55f, 0.78f, 0.95f);

        _styleBadge = new GUIStyle { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _styleBadge.normal.textColor = new Color(0.88f, 0.92f, 0.97f);

        _styleToastTitle = new GUIStyle { fontSize = 13, fontStyle = FontStyle.Bold };
        _styleToastTitle.normal.textColor = new Color(0.95f, 0.97f, 1f);

        _styleToastSub = new GUIStyle { fontSize = 11 };
        _styleToastSub.normal.textColor = new Color(0.74f, 0.82f, 0.90f);
    }

    private static GUIStyle MakeBgStyle(Texture2D tex)
    {
        var s = new GUIStyle();
        s.normal.background = tex;
        return s;
    }

    private static Texture2D MakeSolidTex(Color c)
    {
        var tex = new Texture2D(1, 1);
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.SetPixel(0, 0, c);
        tex.Apply();
        return tex;
    }

    private static Key ParseToggleKey(string? raw)
    {
        if (!string.IsNullOrWhiteSpace(raw) && Enum.TryParse<Key>(raw.Trim(), true, out var parsed) && parsed != Key.None)
            return parsed;
        return Key.F9;
    }
}
