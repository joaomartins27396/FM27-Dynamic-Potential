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
    private Rect _windowRect = new(0f, 0f, 840f, 590f);
    private bool _windowRectInitialized;

    // Drag & click-outside swallow state
    private bool _isDragging;
    private Vector2 _dragOffset;
    private bool _swallowUntilRelease;

    // Toast notification state
    private int _toastNewCount;
    private float _toastExpireRealtime = -1f;

    // Top-level view: 0 = Reports, 1 = Growth, 2 = At Risk, 3 = Training
    private int _activeTab;
    private readonly int[] _tabPages = new int[4];

    // Reports Filters
    private int _categoryFilter; // 0 = All, 1 = Growth, 2 = Concerns
    private int _selectedCycleIndex; // 0 = All Cycles, >0 = specific cycle from _cycleOptions
    private readonly List<int> _cycleOptions = new();

    // Dynamic Sub-Team Filters (for Growth, At Risk, Training)
    private sealed class TeamFilterChip
    {
        public string Key = "";
        public string Label = "";
        public Rect Rect;
    }

    private string _selectedTeamKey = "__ALL__";
    private readonly List<TeamFilterChip> _teamChips = new();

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
    private Texture2D? _texTeal;
    private Texture2D? _texAmber;
    private Texture2D? _texRed;
    private Texture2D? _texBorder;

    private GUIStyle? _stylePanelBg;
    private GUIStyle? _styleHeaderBg;
    private GUIStyle? _styleCardBg;
    private GUIStyle? _styleToastBg;
    private GUIStyle? _styleBorder;
    private GUIStyle? _styleAccentGreen;
    private GUIStyle? _styleAccentTeal;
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
    private Rect _tabReportsRect;
    private Rect _tabGrowthRect;
    private Rect _tabRiskRect;
    private Rect _tabTrainingRect;

    private Rect _filterAllRect;
    private Rect _filterGrowthRect;
    private Rect _filterConcernsRect;
    private Rect _cyclePrevRect;
    private Rect _cycleNextRect;
    private Rect _markReadRect;
    private Rect _backfillBtnRect;

    private Rect _radarRefreshRect;
    private Rect _radarRescanRect;

    private Rect _pagePrevRect;
    private Rect _pageNextRect;
    private int _totalPages = 1;
    private readonly List<(Rect Rect, int UniqueId)> _cardHitTargets = new();

    public void NotifyNewReports(int newCount)
    {
        if (newCount <= 0) return;
        if (!Plugin.ModCfg.EnableStaffReports.Value) return;
        if (!Plugin.ModCfg.ShowInGameNotification.Value) return;

        _toastNewCount += newCount;
        int dur = Plugin.ModCfg.NotificationDurationSeconds.Value;
        _toastExpireRealtime = dur > 0 ? Time.realtimeSinceStartup + dur : -1f;
        _selectedCycleIndex = 0;
        _tabPages[0] = 0;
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

    public bool IsPointerOverOverlay()
    {
        if (!Plugin.ModCfg.EnableMod.Value || !Plugin.ModCfg.EnableStaffReports.Value)
            return false;

        try
        {
            if (_isDragging || _swallowUntilRelease) return true;
            if (_windowOpen) return true;
            Vector2 mouseGui = GetGuiMousePosition();
            if (_toastNewCount > 0 && _toastRect.width > 0f && _toastRect.Contains(mouseGui))
                return true;
        }
        catch { }

        return false;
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
                float w = Mathf.Min(780f, Screen.width - 40f);
                float h = Mathf.Min(580f, Screen.height - 40f);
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

        if (_swallowUntilRelease && !held)
            _swallowUntilRelease = false;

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
                int page = _tabPages[_activeTab];
                if (scrollY < 0f && page < _totalPages - 1) _tabPages[_activeTab] = page + 1;
                else if (scrollY > 0f && page > 0) _tabPages[_activeTab] = page - 1;
            }

            if (!clicked) return;

            if (!_windowRect.Contains(mouseGui))
            {
                _windowOpen = false;
                _isDragging = false;
                _swallowUntilRelease = true;
                return;
            }

            if (_closeBtnRect.Contains(mouseGui))
            {
                _windowOpen = false;
                _isDragging = false;
                return;
            }
            if (_tabReportsRect.Contains(mouseGui)) { _activeTab = 0; return; }
            if (_tabGrowthRect.Contains(mouseGui)) { _activeTab = 1; return; }
            if (_tabRiskRect.Contains(mouseGui)) { _activeTab = 2; return; }
            if (_tabTrainingRect.Contains(mouseGui)) { _activeTab = 3; return; }

            if (_headerDragRect.Contains(mouseGui))
            {
                _isDragging = true;
                _dragOffset = new Vector2(mouseGui.x - _windowRect.x, mouseGui.y - _windowRect.y);
                return;
            }

            if (_activeTab == 0)
            {
                if (_filterAllRect.Contains(mouseGui)) { _categoryFilter = 0; _tabPages[0] = 0; return; }
                if (_filterGrowthRect.Contains(mouseGui)) { _categoryFilter = 1; _tabPages[0] = 0; return; }
                if (_filterConcernsRect.Contains(mouseGui)) { _categoryFilter = 2; _tabPages[0] = 0; return; }
                if (_cyclePrevRect.Contains(mouseGui) && _cycleOptions.Count > 0)
                {
                    _selectedCycleIndex = (_selectedCycleIndex - 1 + (_cycleOptions.Count + 1)) % (_cycleOptions.Count + 1);
                    _tabPages[0] = 0;
                    return;
                }
                if (_cycleNextRect.Contains(mouseGui) && _cycleOptions.Count > 0)
                {
                    _selectedCycleIndex = (_selectedCycleIndex + 1) % (_cycleOptions.Count + 1);
                    _tabPages[0] = 0;
                    return;
                }
                if (_markReadRect.Contains(mouseGui))
                {
                    Plugin.ReportStore.MarkAllRead();
                    return;
                }
                if (_backfillBtnRect.width > 0f && _backfillBtnRect.Contains(mouseGui))
                {
                    if (Plugin.Bridge.HasPendingBackfill && !Plugin.Bridge.IsBackfillRunning)
                        Plugin.Bridge.RequestBackfill();
                    return;
                }
            }
            else
            {
                for (int i = 0; i < _teamChips.Count; i++)
                {
                    if (_teamChips[i].Rect.Contains(mouseGui))
                    {
                        _selectedTeamKey = _teamChips[i].Key;
                        _tabPages[_activeTab] = 0;
                        return;
                    }
                }
                if (_radarRefreshRect.Contains(mouseGui))
                {
                    Plugin.Bridge.RequestRadarRefresh(forceFullDiscovery: false);
                    return;
                }
                if (_radarRescanRect.Contains(mouseGui))
                {
                    Plugin.Bridge.RequestRadarRefresh(forceFullDiscovery: true);
                    return;
                }
            }

            int curPage = _tabPages[_activeTab];
            if (_pagePrevRect.Contains(mouseGui) && curPage > 0) { _tabPages[_activeTab] = curPage - 1; return; }
            if (_pageNextRect.Contains(mouseGui) && curPage < _totalPages - 1) { _tabPages[_activeTab] = curPage + 1; return; }

            for (int i = 0; i < _cardHitTargets.Count; i++)
            {
                var target = _cardHitTargets[i];
                if (target.Rect.Contains(mouseGui))
                {
                    if (Plugin.Bridge.TryOpenPlayerProfile(target.UniqueId))
                    {
                        _windowOpen = false;
                        _isDragging = false;
                        _swallowUntilRelease = true;
                    }
                    return;
                }
            }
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
                _activeTab = 0;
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

        string keyName = GetToggleKeyLabel();

        GUI.Label(new Rect(x + 12f, y + 8f, w - 44f, 22f), new GUIContent("Player Development Report"), _styleToastTitle!);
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
        _cardHitTargets.Clear();

        var store = Plugin.ReportStore;

        // Header + 4 Top View Tabs
        GUI.Label(new Rect(x + 16f, y + 8f, w - 455f, 24f), new GUIContent($"{store.ClubName} — Player Development"), _styleTitle!);
        GUI.Label(new Rect(x + 16f, y + 32f, w - 455f, 20f), new GUIContent($"From: {store.AssistantName}"), _styleSubtitle!);

        var radarAll = store.GetRadarSnapshot();
        int growthCount = 0;
        int riskCount = 0;
        for (int i = 0; i < radarAll.Count; i++)
        {
            if (radarAll[i].IsPositive) growthCount++;
            else riskCount++;
        }

        _tabReportsRect = new Rect(x + w - 436f, y + 14f, 82f, 28f);
        _tabGrowthRect = new Rect(x + w - 348f, y + 14f, 96f, 28f);
        _tabRiskRect = new Rect(x + w - 246f, y + 14f, 96f, 28f);
        _tabTrainingRect = new Rect(x + w - 144f, y + 14f, 98f, 28f);
        _closeBtnRect = new Rect(x + w - 40f, y + 14f, 26f, 28f);
        _headerDragRect = new Rect(x, y, w - 444f, 58f);

        DrawButtonBox(_tabReportsRect, "Reports", _activeTab == 0, mouseGui);
        DrawButtonBox(_tabGrowthRect, $"Growth ({growthCount})", _activeTab == 1, mouseGui);
        DrawButtonBox(_tabRiskRect, $"At Risk ({riskCount})", _activeTab == 2, mouseGui);
        DrawButtonBox(_tabTrainingRect, $"Prospects ({store.TrainingCount})", _activeTab == 3, mouseGui);
        DrawButtonBox(_closeBtnRect, "X", false, mouseGui);

        if (_activeTab == 0)
            DrawReportsTab(x, y, w, h, store, mouseGui);
        else if (_activeTab == 1 || _activeTab == 2)
            DrawGrowthOrRiskTab(x, y, w, h, store, radarAll, _activeTab == 1, mouseGui);
        else
            DrawTrainingTab(x, y, w, h, store, mouseGui);
    }

    [HideFromIl2Cpp]
    private void DrawReportsTab(float x, float y, float w, float h, StaffReportStore store, Vector2 mouseGui)
    {
        var allEntries = store.GetSnapshot();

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

        if (Plugin.Bridge.HasPendingBackfill || Plugin.Bridge.IsBackfillRunning)
        {
            _backfillBtnRect = new Rect(x + w - 284f, ty, 146f, 26f);
            DrawButtonBox(_backfillBtnRect, Plugin.Bridge.BackfillProgressLabel, Plugin.Bridge.IsBackfillRunning, mouseGui);
        }
        else
        {
            _backfillBtnRect = Rect.zero;
        }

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
        if (_tabPages[0] >= _totalPages) _tabPages[0] = _totalPages - 1;
        if (_tabPages[0] < 0) _tabPages[0] = 0;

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
            int start = _tabPages[0] * CardsPerPage;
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

        DrawFooterPagination(
            x, y, w, h,
            $"Reports: {filtered.Count}/{allEntries.Count} • Unread: {store.UnreadCount} • Toggle: {GetToggleKeyLabel()}",
            _tabPages[0], _totalPages, mouseGui);
    }

    [HideFromIl2Cpp]
    private void DrawGrowthOrRiskTab(float x, float y, float w, float h, StaffReportStore store, List<ClubRadarEntry> allRadar, bool positiveOnly, Vector2 mouseGui)
    {
        var tabItems = new List<ClubRadarEntry>(allRadar.Count);
        for (int i = 0; i < allRadar.Count; i++)
        {
            if (allRadar[i].IsPositive == positiveOnly)
                tabItems.Add(allRadar[i]);
        }

        BuildDynamicTeamChips(
            x, y + 66f, w, store.ClubName, mouseGui,
            tabItems.Count,
            i => (tabItems[i].Relation, tabItems[i].TeamName));

        var filtered = new List<ClubRadarEntry>(tabItems.Count);
        for (int i = 0; i < tabItems.Count; i++)
        {
            var e = tabItems[i];
            if (MatchesSelectedTeam(e.Relation, e.TeamName, store.ClubName))
                filtered.Add(e);
        }

        int tabIdx = positiveOnly ? 1 : 2;
        _totalPages = Math.Max(1, (filtered.Count + CardsPerPage - 1) / CardsPerPage);
        if (_tabPages[tabIdx] >= _totalPages) _tabPages[tabIdx] = _totalPages - 1;
        if (_tabPages[tabIdx] < 0) _tabPages[tabIdx] = 0;

        float bodyY = y + 104f;
        float bodyW = w - 32f;
        bool showDebug = Plugin.ModCfg.ShowExactNumbersInReport.Value;

        if (filtered.Count == 0)
        {
            string emptyMsg = positiveOnly
                ? "No players currently projected for a potential boost in this filter.\nPlayers appear here once they accumulate strong match ratings and minutes."
                : "No players currently flagged at risk of potential loss in this filter.";
            GUI.Label(new Rect(x + 24f, bodyY + 20f, bodyW - 16f, 60f), new GUIContent(emptyMsg), _styleCardBody!);
        }
        else
        {
            int start = _tabPages[tabIdx] * CardsPerPage;
            int end = Math.Min(filtered.Count, start + CardsPerPage);
            float cy = bodyY;
            float maxY = y + h - 42f;

            for (int i = start; i < end; i++)
            {
                var e = filtered[i];
                string displaySummary = BuildRadarDisplaySummary(e, showDebug);
                float msgH = EstimateTextHeight(displaySummary, bodyW - 24f);
                float cardH = 38f + msgH + (showDebug ? 20f : 6f);
                if (cy + cardH > maxY) break;

                DrawRadarCard(new Rect(x + 16f, cy, bodyW, cardH), e, displaySummary, msgH, showDebug);
                cy += cardH + 8f;
            }
        }

        string dateLabel = string.IsNullOrWhiteSpace(store.RadarUpdatedDate) ? "Pending cycle" : store.RadarUpdatedDate;
        string tabTitle = positiveOnly ? "Growth" : "At Risk";
        DrawFooterPagination(
            x, y, w, h,
            $"{tabTitle} as of {dateLabel} • Showing {filtered.Count}/{tabItems.Count} • Toggle: {GetToggleKeyLabel()}",
            _tabPages[tabIdx], _totalPages, mouseGui);
    }

    [HideFromIl2Cpp]
    private void DrawTrainingTab(float x, float y, float w, float h, StaffReportStore store, Vector2 mouseGui)
    {
        var allTraining = store.GetTrainingSnapshot();

        BuildDynamicTeamChips(
            x, y + 66f, w, store.ClubName, mouseGui,
            allTraining.Count,
            i => (allTraining[i].Relation, allTraining[i].TeamName));

        var filtered = new List<ClubTrainingEntry>(allTraining.Count);
        for (int i = 0; i < allTraining.Count; i++)
        {
            var e = allTraining[i];
            if (MatchesSelectedTeam(e.Relation, e.TeamName, store.ClubName))
                filtered.Add(e);
        }

        _totalPages = Math.Max(1, (filtered.Count + CardsPerPage - 1) / CardsPerPage);
        if (_tabPages[3] >= _totalPages) _tabPages[3] = _totalPages - 1;
        if (_tabPages[3] < 0) _tabPages[3] = 0;

        float bodyY = y + 104f;
        float bodyW = w - 32f;
        bool showDebug = Plugin.ModCfg.ShowExactNumbersInReport.Value;

        if (filtered.Count == 0)
        {
            GUI.Label(
                new Rect(x + 24f, bodyY + 20f, bodyW - 16f, 60f),
                new GUIContent("No training development profiles available yet.\nClick Refresh to scan your squad, B-team, youth teams and loaned players."),
                _styleCardBody!);
        }
        else
        {
            int start = _tabPages[3] * CardsPerPage;
            int end = Math.Min(filtered.Count, start + CardsPerPage);
            float cy = bodyY;
            float maxY = y + h - 42f;

            for (int i = start; i < end; i++)
            {
                var e = filtered[i];
                float msgH = EstimateTextHeight(e.Summary, bodyW - 24f);
                float cardH = 38f + msgH + (showDebug ? 20f : 6f);
                if (cy + cardH > maxY) break;

                DrawTrainingCard(new Rect(x + 16f, cy, bodyW, cardH), e, msgH, showDebug);
                cy += cardH + 8f;
            }
        }

        DrawFooterPagination(
            x, y, w, h,
            $"PP: Potential • GP: Growth • EG: Ease • LC: League Cap (0-20) • {filtered.Count}/{allTraining.Count}",
            _tabPages[3], _totalPages, mouseGui);
    }

    [HideFromIl2Cpp]
    private void BuildDynamicTeamChips(
        float x,
        float ty,
        float w,
        string clubName,
        Vector2 mouseGui,
        int itemCount,
        Func<int, (PlayerClubRelation Relation, string TeamName)> selector)
    {
        var teamCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int loanCount = 0;

        for (int i = 0; i < itemCount; i++)
        {
            var (rel, rawTeam) = selector(i);
            if (rel == PlayerClubRelation.LoanedOut)
            {
                loanCount++;
                continue;
            }

            string team = string.IsNullOrWhiteSpace(rawTeam) ? clubName : rawTeam;
            teamCounts[team] = teamCounts.TryGetValue(team, out int c) ? c + 1 : 1;
        }

        var orderedTeams = new List<string>(teamCounts.Keys);
        orderedTeams.Sort((a, b) =>
        {
            int ra = GetTeamSortRank(a, clubName);
            int rb = GetTeamSortRank(b, clubName);
            if (ra != rb) return ra.CompareTo(rb);
            return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        });

        _teamChips.Clear();
        _teamChips.Add(new TeamFilterChip { Key = "__ALL__", Label = $"All ({itemCount})" });
        for (int i = 0; i < orderedTeams.Count; i++)
        {
            string t = orderedTeams[i];
            _teamChips.Add(new TeamFilterChip { Key = t, Label = $"{t} ({teamCounts[t]})" });
        }
        if (loanCount > 0)
            _teamChips.Add(new TeamFilterChip { Key = "__LOANS__", Label = $"Loans ({loanCount})" });

        bool selectedExists = false;
        for (int i = 0; i < _teamChips.Count; i++)
        {
            if (string.Equals(_teamChips[i].Key, _selectedTeamKey, StringComparison.OrdinalIgnoreCase))
            {
                selectedExists = true;
                break;
            }
        }
        if (!selectedExists) _selectedTeamKey = "__ALL__";

        bool scanning = Plugin.Bridge.IsScanInProgress;
        _radarRescanRect = new Rect(x + w - 88f, ty, 72f, 26f);
        _radarRefreshRect = new Rect(_radarRescanRect.x - 78f, ty, 72f, 26f);
        DrawButtonBox(_radarRefreshRect, scanning ? "..." : "Refresh", scanning, mouseGui);
        DrawButtonBox(_radarRescanRect, scanning ? "Scanning" : "Rescan", scanning, mouseGui);

        float cx = x + 16f;
        float maxRight = _radarRefreshRect.x - 8f;
        for (int i = 0; i < _teamChips.Count; i++)
        {
            var chip = _teamChips[i];
            float chipW = Math.Clamp(chip.Label.Length * 7.2f + 16f, 54f, 165f);
            if (cx + chipW > maxRight) break;
            chip.Rect = new Rect(cx, ty, chipW, 26f);
            DrawButtonBox(chip.Rect, chip.Label, string.Equals(_selectedTeamKey, chip.Key, StringComparison.OrdinalIgnoreCase), mouseGui);
            cx += chipW + 6f;
        }
    }

    private static int GetTeamSortRank(string teamName, string clubName)
    {
        if (string.Equals(teamName, clubName, StringComparison.OrdinalIgnoreCase)) return 0;
        if (teamName.EndsWith(" B", StringComparison.OrdinalIgnoreCase) || teamName.Contains(" B ", StringComparison.OrdinalIgnoreCase)) return 1;
        if (teamName.Contains("23", StringComparison.Ordinal)) return 2;
        if (teamName.Contains("21", StringComparison.Ordinal)) return 3;
        if (teamName.Contains("19", StringComparison.Ordinal)) return 4;
        return 5;
    }

    private bool MatchesSelectedTeam(PlayerClubRelation rel, string rawTeam, string clubName)
    {
        if (_selectedTeamKey == "__ALL__") return true;
        if (_selectedTeamKey == "__LOANS__") return rel == PlayerClubRelation.LoanedOut;
        if (rel == PlayerClubRelation.LoanedOut) return false;
        string team = string.IsNullOrWhiteSpace(rawTeam) ? clubName : rawTeam;
        return string.Equals(team, _selectedTeamKey, StringComparison.OrdinalIgnoreCase);
    }

    private void DrawFooterPagination(float x, float y, float w, float h, string leftText, int page, int totalPages, Vector2 mouseGui)
    {
        float fy = y + h - 34f;
        GUI.Label(new Rect(x + 16f, fy + 2f, w - 210f, 22f), new GUIContent(leftText), _styleSubtitle!);

        _pagePrevRect = new Rect(x + w - 180f, fy, 46f, 24f);
        _pageNextRect = new Rect(x + w - 62f, fy, 46f, 24f);
        DrawButtonBox(_pagePrevRect, "Prev", false, mouseGui);
        GUI.Label(new Rect(x + w - 130f, fy + 2f, 64f, 22f), new GUIContent($"{page + 1}/{totalPages}"), _styleBadge!);
        DrawButtonBox(_pageNextRect, "Next", false, mouseGui);
    }

    [HideFromIl2Cpp]
    private void DrawReportCard(Rect rect, StaffReportEntry e, float msgH, bool showDebug)
    {
        _cardHitTargets.Add((rect, e.UniqueId));
        GUI.Box(rect, _emptyContent!, _styleCardBg!);

        GUIStyle accent = e.Category == ReportCategory.Growth
            ? _styleAccentGreen!
            : (e.ReasonKey.Contains("Catastrophic") ? _styleAccentRed! : _styleAccentAmber!);
        GUI.Box(new Rect(rect.x, rect.y, 4f, rect.height), _emptyContent!, accent);

        string tag = FormatTeamBadge(e.Relation, e.TeamName);
        string unreadDot = e.IsRead ? "" : "[NEW] ";
        string posBadge = string.IsNullOrWhiteSpace(e.Position) ? "" : $" [{e.Position}]";

        GUI.Label(
            new Rect(rect.x + 12f, rect.y + 6f, rect.width - 230f, 20f),
            new GUIContent($"{unreadDot}{e.PlayerName} ({e.Age}y){posBadge} — {e.Headline}"),
            _styleCardTitle!);

        GUI.Label(
            new Rect(rect.x + rect.width - 218f, rect.y + 6f, 208f, 20f),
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

    private static string BuildRadarDisplaySummary(ClubRadarEntry e, bool showDebug)
    {
        if (e.Status != RadarStatus.TrendingUp || e.GrowthRemainder < 0.01f)
            return e.Summary;

        string momentumLabel = e.GrowthRemainder >= 0.65f
            ? "High (Close to Boost)"
            : (e.GrowthRemainder >= 0.30f ? "Building Well" : "Early Stage");
        string debugPct = showDebug ? $" • Acc: {Math.Round(e.GrowthRemainder * 100f):0}%" : "";
        return $"{e.Summary}\nMomentum: {momentumLabel}{debugPct}";
    }

    [HideFromIl2Cpp]
    private void DrawRadarCard(Rect rect, ClubRadarEntry e, string displaySummary, float msgH, bool showDebug)
    {
        _cardHitTargets.Add((rect, e.UniqueId));
        GUI.Box(rect, _emptyContent!, _styleCardBg!);

        GUIStyle accent = e.Status switch
        {
            RadarStatus.TrendingUp => _styleAccentGreen!,
            RadarStatus.NeedsMinutes => _styleAccentTeal!,
            RadarStatus.InjuryRisk => _styleAccentRed!,
            _ => _styleAccentAmber!
        };
        GUI.Box(new Rect(rect.x, rect.y, 4f, rect.height), _emptyContent!, accent);

        string rel = FormatTeamBadge(e.Relation, e.TeamName);
        string posBadge = string.IsNullOrWhiteSpace(e.Position) ? "" : $" [{e.Position}]";
        int lc20 = StaffReportStore.NormalizeLeagueCap20(e.LeagueReputation, e.Age);
        string lcPart = lc20 > 0 ? $" • LC {lc20}" : "";

        GUI.Label(
            new Rect(rect.x + 12f, rect.y + 6f, rect.width - 315f, 20f),
            new GUIContent($"{e.PlayerName} ({e.Age}y){posBadge} — [{e.Tag}]"),
            _styleCardTitle!);

        GUI.Label(
            new Rect(rect.x + rect.width - 303f, rect.y + 6f, 293f, 20f),
            new GUIContent($"{rel} • Avg {e.AvgRating:F2} • {e.SeasonMinutes}m{lcPart}"),
            _styleCardMeta!);

        GUI.Label(
            new Rect(rect.x + 12f, rect.y + 28f, rect.width - 24f, msgH + 4f),
            new GUIContent(displaySummary),
            _styleCardBody!);

        if (showDebug)
        {
            int gap = e.PA - e.CA;
            int lCap = DynamicPotentialEvaluator.GetLeagueNormalPACap(e.LeagueReputation, e.Age);
            string capInfo = lCap > 0 ? $" | LeagueCap: {lCap} (Rep {e.LeagueReputation})" : "";
            GUI.Label(
                new Rect(rect.x + 12f, rect.y + 32f + msgH, rect.width - 24f, 18f),
                new GUIContent($"[Debug CA: {e.CA} | PA: {e.PA} | Gap: {gap} | CycleDelta: +{e.DeltaMinutes}m{capInfo}]"),
                _styleCardDebug!);
        }
    }

    [HideFromIl2Cpp]
    private void DrawTrainingCard(Rect rect, ClubTrainingEntry e, float msgH, bool showDebug)
    {
        _cardHitTargets.Add((rect, e.UniqueId));
        GUI.Box(rect, _emptyContent!, _styleCardBg!);

        GUIStyle accent = e.Status switch
        {
            TrainingAdviceStatus.PushIntensity => _styleAccentGreen!,
            TrainingAdviceStatus.OnSchedule => _styleAccentTeal!,
            TrainingAdviceStatus.ManageLoad => _styleAccentRed!,
            _ => _styleAccentAmber!
        };
        GUI.Box(new Rect(rect.x, rect.y, 4f, rect.height), _emptyContent!, accent);

        string rel = FormatTeamBadge(e.Relation, e.TeamName);
        string posBadge = string.IsNullOrWhiteSpace(e.Position) ? "" : $" [{e.Position}]";
        int pp20 = StaffReportStore.NormalizePotential20(e.PA);
        int gp20 = StaffReportStore.NormalizeGrowingPotential20(e.CA, e.PA, e.Age);
        int eg20 = StaffReportStore.ComputeEaseOfGrowth20(e.Age, e.Professionalism, e.Ambition, e.Determination, e.DaysMissed);
        int lc20 = StaffReportStore.NormalizeLeagueCap20(e.LeagueReputation, e.Age);
        string lcPart = lc20 > 0 ? $" • LC {lc20}" : "";

        GUI.Label(
            new Rect(rect.x + 12f, rect.y + 6f, rect.width - 390f, 20f),
            new GUIContent($"{e.PlayerName} ({e.Age}y){posBadge} — [{e.Tag}]"),
            _styleCardTitle!);

        GUI.Label(
            new Rect(rect.x + rect.width - 378f, rect.y + 6f, 368f, 20f),
            new GUIContent($"{rel} • PP {pp20} • GP {gp20} • EG {eg20}{lcPart}"),
            _styleCardMeta!);

        GUI.Label(
            new Rect(rect.x + 12f, rect.y + 28f, rect.width - 24f, msgH + 4f),
            new GUIContent(e.Summary),
            _styleCardBody!);

        if (showDebug)
        {
            int lCap = DynamicPotentialEvaluator.GetLeagueNormalPACap(e.LeagueReputation, e.Age);
            string capInfo = lCap > 0 ? $" | LeagueCap: {lCap} (Rep {e.LeagueReputation})" : "";
            GUI.Label(
                new Rect(rect.x + 12f, rect.y + 32f + msgH, rect.width - 24f, 18f),
                new GUIContent($"[Debug CA: {e.CA} | PA: {e.PA} | Prof/Amb/Det: {e.Professionalism}/{e.Ambition}/{e.Determination}{capInfo}]"),
                _styleCardDebug!);
        }
    }

    private static string FormatTeamBadge(PlayerClubRelation rel, string teamName)
    {
        if (rel == PlayerClubRelation.LoanedOut)
            return string.IsNullOrWhiteSpace(teamName) ? "Loaned Out" : $"Loaned Out ({teamName})";
        if (rel == PlayerClubRelation.LoanedIn)
            return string.IsNullOrWhiteSpace(teamName) ? "Loaned In" : $"Loaned In • {teamName}";
        return string.IsNullOrWhiteSpace(teamName) ? "Club" : teamName;
    }

    private string GetToggleKeyLabel() =>
        string.IsNullOrWhiteSpace(Plugin.ModCfg.ReportToggleKey.Value)
            ? "F9"
            : Plugin.ModCfg.ReportToggleKey.Value.Trim().ToUpperInvariant();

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
        _texTeal = MakeSolidTex(new Color(0.22f, 0.68f, 0.85f, 1f));
        _texAmber = MakeSolidTex(new Color(0.92f, 0.65f, 0.18f, 1f));
        _texRed = MakeSolidTex(new Color(0.86f, 0.27f, 0.27f, 1f));
        _texBorder = MakeSolidTex(new Color(0.32f, 0.38f, 0.48f, 0.85f));

        _stylePanelBg = MakeBgStyle(_texPanelBg);
        _styleHeaderBg = MakeBgStyle(_texHeaderBg);
        _styleCardBg = MakeBgStyle(_texCardBg);
        _styleToastBg = MakeBgStyle(_texToastBg);
        _styleBorder = MakeBgStyle(_texBorder);
        _styleAccentGreen = MakeBgStyle(_texGreen);
        _styleAccentTeal = MakeBgStyle(_texTeal);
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
