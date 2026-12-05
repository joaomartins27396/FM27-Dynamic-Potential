using System.Globalization;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FM27DynamicPotential;

internal sealed class StaffReportOverlay : MonoBehaviour
{
    public StaffReportOverlay(IntPtr ptr) : base(ptr) { }

    private const int WindowId = 27042027;

    private GUI.WindowFunction? _windowFunc;
    private bool _stylesInitialized;

    private bool _windowOpen;
    private Rect _windowRect = new(0f, 0f, 740f, 540f);
    private bool _windowRectInitialized;
    private Vector2 _scrollPos = Vector2.zero;

    // Toast notification state
    private int _toastNewCount;
    private float _toastExpireRealtime = -1f;

    // Filters
    private int _categoryFilter; // 0 = All, 1 = Growth, 2 = Concerns
    private int _selectedCycleIndex; // 0 = All Cycles, >0 = specific cycle from _cycleOptions
    private readonly List<int> _cycleOptions = new();

    // Cached textures & styles
    private Texture2D? _texPanelBg;
    private Texture2D? _texHeaderBg;
    private Texture2D? _texCardBg;
    private Texture2D? _texButtonBg;
    private Texture2D? _texButtonActiveBg;
    private Texture2D? _texToastBg;
    private Texture2D? _texGreen;
    private Texture2D? _texAmber;
    private Texture2D? _texRed;
    private Texture2D? _texBorder;

    private GUIStyle? _styleWindow;
    private GUIStyle? _styleTitle;
    private GUIStyle? _styleSubtitle;
    private GUIStyle? _styleButton;
    private GUIStyle? _styleButtonActive;
    private GUIStyle? _styleCardTitle;
    private GUIStyle? _styleCardMeta;
    private GUIStyle? _styleCardBody;
    private GUIStyle? _styleCardDebug;
    private GUIStyle? _styleBadge;
    private GUIStyle? _styleToastTitle;
    private GUIStyle? _styleToastSub;

    public void NotifyNewReports(int newCount)
    {
        if (newCount <= 0) return;
        if (!Plugin.ModCfg.EnableStaffReports.Value) return;
        if (!Plugin.ModCfg.ShowInGameNotification.Value) return;

        _toastNewCount += newCount;
        int dur = Plugin.ModCfg.NotificationDurationSeconds.Value;
        _toastExpireRealtime = dur > 0 ? Time.realtimeSinceStartup + dur : -1f;
        _selectedCycleIndex = 0;
        _scrollPos = Vector2.zero;
    }

    public void ToggleWindow()
    {
        _windowOpen = !_windowOpen;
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

        if (_toastNewCount > 0 && !_windowOpen)
            DrawToast();

        if (_windowOpen)
        {
            if (!_windowRectInitialized)
            {
                float w = Mathf.Min(760f, Screen.width - 40f);
                float h = Mathf.Min(560f, Screen.height - 40f);
                _windowRect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
                _windowRectInitialized = true;
            }

            _windowRect = GUI.Window(WindowId, _windowRect, _windowFunc!, "", _styleWindow!);
        }
    }

    private void DrawToast()
    {
        float w = 320f;
        float h = 62f;
        float x = Screen.width - w - 20f;
        float y = 64f;

        var toastRect = new Rect(x, y, w, h);
        GUI.DrawTexture(toastRect, _texToastBg!);
        GUI.DrawTexture(new Rect(x, y, 4f, h), _texGreen!);
        DrawBorder(toastRect, 1f);

        string keyName = string.IsNullOrWhiteSpace(Plugin.ModCfg.ReportToggleKey.Value)
            ? "F9"
            : Plugin.ModCfg.ReportToggleKey.Value.Trim().ToUpperInvariant();

        GUI.Label(new Rect(x + 12f, y + 8f, w - 42f, 22f), "Staff Development Report", _styleToastTitle!);
        GUI.Label(
            new Rect(x + 12f, y + 30f, w - 42f, 22f),
            $"{_toastNewCount} new club update(s) • Click or press {keyName}",
            _styleToastSub!);

        if (GUI.Button(new Rect(x + w - 26f, y + 6f, 20f, 20f), "x", _styleButton!))
        {
            _toastNewCount = 0;
            _toastExpireRealtime = -1f;
            return;
        }

        if (GUI.Button(new Rect(x + 4f, y, w - 34f, h), GUIContent.none, GUIStyle.none))
        {
            _windowOpen = true;
            _toastNewCount = 0;
            _toastExpireRealtime = -1f;
        }
    }

    private void DrawReportWindow(int id)
    {
        float w = _windowRect.width;
        float h = _windowRect.height;

        // Background & border
        GUI.DrawTexture(new Rect(0f, 0f, w, h), _texPanelBg!);
        GUI.DrawTexture(new Rect(0f, 0f, w, 58f), _texHeaderBg!);
        DrawBorder(new Rect(0f, 0f, w, h), 1f);

        var store = Plugin.ReportStore;
        var allEntries = store.GetSnapshot();

        // Header
        GUI.Label(new Rect(16f, 8f, w - 70f, 24f), $"{store.ClubName} — Staff Development Report", _styleTitle!);
        GUI.Label(new Rect(16f, 32f, w - 70f, 20f), $"From: {store.AssistantName}", _styleSubtitle!);

        if (GUI.Button(new Rect(w - 38f, 12f, 24f, 24f), "X", _styleButton!))
            _windowOpen = false;

        // Drag handle across header
        GUI.DragWindow(new Rect(0f, 0f, w - 45f, 58f));

        // Toolbar (y = 66..96)
        float ty = 66f;
        if (GUI.Button(new Rect(16f, ty, 64f, 26f), "All", _categoryFilter == 0 ? _styleButtonActive! : _styleButton!))
        {
            _categoryFilter = 0;
            _scrollPos = Vector2.zero;
        }
        if (GUI.Button(new Rect(86f, ty, 88f, 26f), "Growth (+)", _categoryFilter == 1 ? _styleButtonActive! : _styleButton!))
        {
            _categoryFilter = 1;
            _scrollPos = Vector2.zero;
        }
        if (GUI.Button(new Rect(180f, ty, 98f, 26f), "Concerns (-)", _categoryFilter == 2 ? _styleButtonActive! : _styleButton!))
        {
            _categoryFilter = 2;
            _scrollPos = Vector2.zero;
        }

        // Cycle stepper
        RebuildCycleOptions(allEntries);
        string cycleLabel = _selectedCycleIndex == 0 || _selectedCycleIndex > _cycleOptions.Count
            ? "All Cycles"
            : $"Cycle #{_cycleOptions[_selectedCycleIndex - 1]}";

        float cx = 294f;
        if (GUI.Button(new Rect(cx, ty, 24f, 26f), "<", _styleButton!))
        {
            if (_cycleOptions.Count > 0)
            {
                _selectedCycleIndex = (_selectedCycleIndex - 1 + (_cycleOptions.Count + 1)) % (_cycleOptions.Count + 1);
                _scrollPos = Vector2.zero;
            }
        }
        GUI.Label(new Rect(cx + 28f, ty + 3f, 92f, 22f), cycleLabel, _styleBadge!);
        if (GUI.Button(new Rect(cx + 124f, ty, 24f, 26f), ">", _styleButton!))
        {
            if (_cycleOptions.Count > 0)
            {
                _selectedCycleIndex = (_selectedCycleIndex + 1) % (_cycleOptions.Count + 1);
                _scrollPos = Vector2.zero;
            }
        }

        if (GUI.Button(new Rect(w - 130f, ty, 114f, 26f), "Mark All Read", _styleButton!))
            store.MarkAllRead();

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

        // Scrollable Body
        var viewArea = new Rect(16f, 102f, w - 32f, h - 140f);
        float cardWidth = viewArea.width - 20f;
        bool showDebug = Plugin.ModCfg.ShowExactNumbersInReport.Value;

        var cardHeights = new float[filtered.Count];
        float totalContentHeight = 8f;
        for (int i = 0; i < filtered.Count; i++)
        {
            var e = filtered[i];
            float msgH = _styleCardBody!.CalcHeight(new GUIContent(e.Message), cardWidth - 28f);
            float cardH = 44f + msgH + (showDebug ? 20f : 6f);
            cardHeights[i] = cardH;
            totalContentHeight += cardH + 8f;
        }

        if (filtered.Count == 0)
            totalContentHeight = Mathf.Max(120f, viewArea.height - 4f);

        _scrollPos = GUI.BeginScrollView(viewArea, _scrollPos, new Rect(0f, 0f, cardWidth, totalContentHeight));

        if (filtered.Count == 0)
        {
            GUI.Label(
                new Rect(16f, 24f, cardWidth - 32f, 60f),
                "No notable potential shifts reported for your club yet.\nReports are generated automatically at the end of each evaluation cycle.",
                _styleCardBody!);
        }
        else
        {
            float cy = 4f;
            for (int i = 0; i < filtered.Count; i++)
            {
                var e = filtered[i];
                float ch = cardHeights[i];
                DrawReportCard(new Rect(2f, cy, cardWidth - 4f, ch), e, showDebug);
                cy += ch + 8f;
            }
        }

        GUI.EndScrollView();

        // Footer
        string keyName = string.IsNullOrWhiteSpace(Plugin.ModCfg.ReportToggleKey.Value)
            ? "F9"
            : Plugin.ModCfg.ReportToggleKey.Value.Trim().ToUpperInvariant();
        GUI.Label(
            new Rect(16f, h - 30f, w - 32f, 22f),
            $"Showing {filtered.Count} of {allEntries.Count} reports • Unread: {store.UnreadCount} • Press {keyName} to toggle",
            _styleSubtitle!);
    }

    [HideFromIl2Cpp]
    private void DrawReportCard(Rect rect, StaffReportEntry e, bool showDebug)
    {
        GUI.DrawTexture(rect, _texCardBg!);

        Texture2D accent = e.Category == ReportCategory.Growth
            ? _texGreen!
            : (e.ReasonKey.Contains("Catastrophic") ? _texRed! : _texAmber!);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 4f, rect.height), accent);

        string tag = e.Relation switch
        {
            PlayerClubRelation.LoanedOut => "Loaned Out",
            PlayerClubRelation.LoanedIn => "Loaned In",
            _ => "Club"
        };
        string unreadDot = e.IsRead ? "" : "[NEW] ";

        GUI.Label(
            new Rect(rect.x + 12f, rect.y + 6f, rect.width - 170f, 20f),
            $"{unreadDot}{e.PlayerName} ({e.Age}y) — {e.Headline}",
            _styleCardTitle!);

        GUI.Label(
            new Rect(rect.x + rect.width - 158f, rect.y + 6f, 148f, 20f),
            $"{tag} • {e.GameDate}",
            _styleCardMeta!);

        float msgH = _styleCardBody!.CalcHeight(new GUIContent(e.Message), rect.width - 24f);
        GUI.Label(
            new Rect(rect.x + 12f, rect.y + 28f, rect.width - 24f, msgH + 4f),
            e.Message,
            _styleCardBody!);

        if (showDebug)
        {
            int delta = e.NewPA - e.OldPA;
            string sign = delta >= 0 ? $"+{delta}" : delta.ToString(CultureInfo.InvariantCulture);
            GUI.Label(
                new Rect(rect.x + 12f, rect.y + 32f + msgH, rect.width - 24f, 18f),
                $"[Debug PA: {e.OldPA} -> {e.NewPA} ({sign}) | CA: {e.CA} | Facilities: {e.FacilityRating:F1}]",
                _styleCardDebug!);
        }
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

    private void DrawBorder(Rect r, float t)
    {
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), _texBorder!);
        GUI.DrawTexture(new Rect(r.x, r.y + r.height - t, r.width, t), _texBorder!);
        GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), _texBorder!);
        GUI.DrawTexture(new Rect(r.x + r.width - t, r.y, t, r.height), _texBorder!);
    }

    private void EnsureInitialized()
    {
        if (_stylesInitialized) return;
        _stylesInitialized = true;

        _windowFunc = DelegateSupport.ConvertDelegate<GUI.WindowFunction>(new Action<int>(DrawReportWindow));

        _texPanelBg = MakeSolidTex(new Color(0.09f, 0.11f, 0.15f, 0.96f));
        _texHeaderBg = MakeSolidTex(new Color(0.13f, 0.16f, 0.22f, 0.98f));
        _texCardBg = MakeSolidTex(new Color(0.14f, 0.17f, 0.23f, 0.92f));
        _texButtonBg = MakeSolidTex(new Color(0.20f, 0.24f, 0.32f, 0.95f));
        _texButtonActiveBg = MakeSolidTex(new Color(0.20f, 0.45f, 0.38f, 0.98f));
        _texToastBg = MakeSolidTex(new Color(0.10f, 0.13f, 0.18f, 0.95f));
        _texGreen = MakeSolidTex(new Color(0.22f, 0.78f, 0.45f, 1f));
        _texAmber = MakeSolidTex(new Color(0.92f, 0.65f, 0.18f, 1f));
        _texRed = MakeSolidTex(new Color(0.86f, 0.27f, 0.27f, 1f));
        _texBorder = MakeSolidTex(new Color(0.32f, 0.38f, 0.48f, 0.85f));

        _styleWindow = new GUIStyle();

        _styleTitle = new GUIStyle()
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold
        };
        _styleTitle.normal.textColor = new Color(0.94f, 0.96f, 1f);

        _styleSubtitle = new GUIStyle()
        {
            fontSize = 11
        };
        _styleSubtitle.normal.textColor = new Color(0.68f, 0.74f, 0.82f);

        _styleButton = new GUIStyle()
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        _styleButton.normal.background = _texButtonBg;
        _styleButton.hover.background = _texHeaderBg;
        _styleButton.normal.textColor = new Color(0.90f, 0.93f, 0.98f);

        _styleButtonActive = new GUIStyle()
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        _styleButtonActive.normal.background = _texButtonActiveBg;
        _styleButtonActive.normal.textColor = Color.white;

        _styleCardTitle = new GUIStyle()
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold
        };
        _styleCardTitle.normal.textColor = new Color(0.95f, 0.97f, 1f);

        _styleCardMeta = new GUIStyle()
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleRight
        };
        _styleCardMeta.normal.textColor = new Color(0.65f, 0.72f, 0.82f);

        _styleCardBody = new GUIStyle()
        {
            fontSize = 12,
            wordWrap = true
        };
        _styleCardBody.normal.textColor = new Color(0.84f, 0.88f, 0.93f);

        _styleCardDebug = new GUIStyle()
        {
            fontSize = 11
        };
        _styleCardDebug.normal.textColor = new Color(0.55f, 0.78f, 0.95f);

        _styleBadge = new GUIStyle()
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        _styleBadge.normal.textColor = new Color(0.88f, 0.92f, 0.97f);

        _styleToastTitle = new GUIStyle()
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold
        };
        _styleToastTitle.normal.textColor = new Color(0.95f, 0.97f, 1f);

        _styleToastSub = new GUIStyle()
        {
            fontSize = 11
        };
        _styleToastSub.normal.textColor = new Color(0.74f, 0.82f, 0.90f);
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
