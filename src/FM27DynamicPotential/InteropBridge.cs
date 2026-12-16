using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using FM.GamePlugin;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Bindable.Reference.Core;
using SI.Core;
using SI.Interop;

namespace FM27DynamicPotential;

internal static class KnownProperties
{
    // GameReference
    public static readonly PropertyID GameName = new(825309216);
    public static readonly PropertyID DateCreated = new(825309472);
    public static readonly PropertyID CurrentGameDate = new(1380084529);
    public static readonly PropertyID EstimatedPlayerCount = new(825308704);

    // PersonReference (0 ContextID)
    public static readonly PropertyID IsPlayer = new(862938733);
    public static readonly PropertyID IsRetired = new(1329022573);
    public static readonly PropertyID Age = new(825565216);
    public static readonly PropertyID UniqueId = new(1970170212);
    public static readonly PropertyID Name = new(1851878757);
    public static readonly PropertyID Club = new(825630752);
    public static readonly PropertyID LoanClub = new(1902993968);
    public static readonly PropertyID Division = new(926162976);
    public static readonly PropertyID AbilityGoalkeeper = new(1634428004);
    public static readonly PropertyID AbilityCentreBack = new(1280459857);
    public static readonly PropertyID AbilityDefensiveMidfielder = new(1263881581);
    public static readonly PropertyID AbilityCentreMidfielder = new(1232098127);
    public static readonly PropertyID AbilityLeftBack = new(1950495027);
    public static readonly PropertyID AbilityRightBack = new(1348023409);
    public static readonly PropertyID AbilityLeftWingBack = new(1668891720);
    public static readonly PropertyID AbilityRightWingBack = new(1953986165);
    public static readonly PropertyID AbilityAttackingMidfielder = new(1094940977);
    public static readonly PropertyID AbilityLeftMidfielder = new(1328638278);
    public static readonly PropertyID AbilityRightMidfielder = new(1867932009);
    public static readonly PropertyID AbilityLeftWinger = new(1277188682);
    public static readonly PropertyID AbilityRightWinger = new(860581705);
    public static readonly PropertyID AbilityForward = new(1131242041);
    public static readonly PropertyID PositionCombinedString = new(1349481289);

    public static readonly PropertyID PlayerCurrentAbility = new(1346584898);
    public static readonly PropertyID PlayerPotentialAbility = new(1347436866);
    public static readonly PropertyID Editor = new(1701079412);
    public static readonly PropertyID FindField = new(1496470138);
    public static readonly PropertyID PropertyValue = new(1886680684);
    public static readonly ContextID IdContext = new(0x69642020);

    public static readonly PropertyID Minutes = new(1900760429);
    public static readonly PropertyID SeasonStats = new(961034585);
    public static readonly PropertyID SeasonStatsCombinedRow = new(1248282672);
    public static readonly PropertyID StartingAppearances = new(1380995946);
    public static readonly PropertyID SubAppearances = new(1465088049);
    public static readonly PropertyID ClubAppearancesThisSeason = new(1414297932);
    public static readonly PropertyID ClubAverageRatingThisSeason = new(947483209);
    public static readonly PropertyID LoanAppearances = new(1500394548);
    public static readonly PropertyID LoanAverageRating = new(1836540726);
    public static readonly PropertyID InternationalAppearancesThisSeason = new(1400076659);
    public static readonly PropertyID InternationalAverageRatingThisSeason = new(1296915018);

    public static readonly PropertyID Determination = new(825832992);
    public static readonly PropertyID AttributeAmbition = new(1348562274);
    public static readonly PropertyID AttributeProfessionalism = new(1349546607);
    public static readonly PropertyID InjuryProneness = new(1349087346);

    public static readonly PropertyID IsInjured = new(1349085550);
    public static readonly PropertyID TimeMissedThisSeason = new(2053797197);

    // ClubReference -> FacilityRatingReference -> Rating
    public static readonly PropertyID TrainingFacilityRating = new(1970811472);
    public static readonly PropertyID YouthFacilityRating = new(1246377830);
    public static readonly PropertyID FacilityRating = new(842342432);
}

internal sealed class InteropBridge
{
    private const int PreFilterSlotCount = 256;
    private const int ClubSlotCount = 32;
    private const int CompSlotCount = 16;
    private const int TeamSlotCount = 16;
    private const int DetailSlotCount = 32;
    private const int PaWriteSlotCount = 8;
    private const int BackfillSlotConcurrency = 4;

    private const int PreFilterTimeoutTicks = 5;
    private const int ClubTimeoutTicks = 8;
    private const int DetailTimeoutTicks = 10;
    private const int PaWriteTimeoutTicks = 90;

    private sealed class PreFilterSlot
    {
        public Bindings.Key PersonKey;
        public Bindings.Key IsPlayerKey;
        public Bindings.Key AgeKey;
        public Bindings.Key UniqueIdKey;
        public Bindings.Key ClubKey;
        public Bindings.Key LoanClubKey;
        public Bindings.Key TeamKey;
        public Bindings.Key DivisionKey;
        public Bindings.Key ClubAppsKey;
        public Bindings.Key ClubRatingKey;
        public Bindings.Key LoanAppsKey;
        public Bindings.Key LoanRatingKey;
        public Bindings.Key TimeMissedKey;

        public bool Busy;
        public int DbIndex;
        public int TicksWaiting;
        public bool AnchorArrived;
        public int SettleTicks;
        public bool IsNullRecord;
        public bool IsPlayerVal;
    }

    private sealed class ClubSlot
    {
        public Bindings.Key ClubKey;
        public Bindings.Key TrainingRefKey;
        public Bindings.Key TrainingRatingKey;
        public Bindings.Key YouthRefKey;
        public Bindings.Key YouthRatingKey;

        public bool Busy;
        public int ClubIndex;
        public int TicksWaiting;
        public bool GotTraining;
        public bool GotYouth;
        public int SettleTicks;
        public int TrainingVal;
        public int YouthVal;
    }

    private sealed class TeamSlot
    {
        public Bindings.Key TeamKey;
        public Bindings.Key NameKey;
        public Bindings.Key ShortNameKey;

        public bool Busy;
        public int TeamIndex;
        public int TicksWaiting;
        public bool GotName;
        public int SettleTicks;
    }

    private sealed class CompSlot
    {
        public Bindings.Key CompKey;
        public Bindings.Key ReputationKey;
        public Bindings.Key ReputationStarsKey;

        public bool Busy;
        public int DivisionIndex;
        public int TicksWaiting;
        public bool GotRep;
        public int SettleTicks;
    }

    private sealed class DetailSlot
    {
        public Bindings.Key PersonKey;
        public Bindings.Key TeamNameKey;
        public Bindings.Key TeamShortNameKey;
        public Bindings.Key AmbitionValKey;
        public Bindings.Key ProfessionalismValKey;
        public Bindings.Key DeterminationValKey;
        public Bindings.Key InjuryPronenessValKey;
        public Bindings.Key StartingAppsKey;
        public Bindings.Key SubAppsKey;
        public readonly Dictionary<string, Bindings.Key> PropKeys = new();

        public bool Busy;
        public Stage1Candidate? Candidate;
        public int TicksWaiting;
        public bool AnchorArrived;
        public int SettleTicks;
    }

    private sealed class PaWriteSlot
    {
        public Bindings.Key PersonKey;
        public Bindings.Key PersonPaKey;
        public Bindings.Key EditorKey;
        public Bindings.Key EditorPaSecListKey;
        public Bindings.Key EditorAllSecListKey;
        public Bindings.Key EditorWalkNodeKey;
        public Bindings.Key EditorWalkSectionsKey;
        public Bindings.Key EditorWalkFieldsKey;
        public Bindings.Key EditorWalkSegSectionsKey;
        public Bindings.Key EditorPaFieldKey;
        public Bindings.Key EditorPaValueKey;

        public bool Busy;
        public bool WaitingWriteFlush;
        public PaWriteJob? Job;
        public int TicksWaiting;
        public int PreviousEditorGuid;
        public int CurrentEditorGuid;
        public int EditorWalkDepth;
        public bool EditorPaReady;
        public bool EditorPaArrived;
        public int SettleTicks;
    }

    private sealed class PaWriteJob
    {
        public int DbIndex;
        public int UniqueId;
        public string DisplayName = "";
        public int OldPa;
        public int NewPa;
        public bool IsHumanClub;
        public int Retries;
    }

    private sealed class Stage1Record
    {
        public int DbIndex;
        public int UniqueId;
        public int Age;
        public int ClubIndex;
        public int LoanClubIndex;
        public int TrainingClubIndex;
        public int TeamIndex;
        public int DivisionIndex;
        public string ClubKey = "";
        public string DivisionKey = "";
        public int ClubApps;
        public float ClubRating;
        public int LoanApps;
        public float LoanRating;
        public int DaysMissed;
    }

    private sealed class Stage1Candidate
    {
        public Stage1Record Record = null!;
        public bool IsActiveLeague;
        public bool IsOnActiveLoan;
        public float EffectiveRating;
        public bool IsHumanClubRadarOnly;
    }

    private Bindings? _bindings;
    private Bindings.ValueChangedCallback? _keepAliveCallback;
    private bool _slotsInitialized;

    // Game-level bindings
    private Bindings.Key _gameNodeKey;
    private Bindings.Key _gameNameKey;
    private Bindings.Key _dateCreatedKey;
    private Bindings.Key _estimatedPlayersKey;
    private Bindings.Key _currentGameDateKey;
    private Bindings.Key _humanClubTeamKey;
    private Bindings.Key _humanClubKey;
    private Bindings.Key _humanClubNameKey;
    private Bindings.Key _humanAssistantKey;
    private Bindings.Key _humanAssistantNameKey;
    private Bindings.Key _humanManagerFallbackKey;
    private Bindings.Key _humanManagerClubFallbackKey;

    private int _humanClubDbIndex = -1;
    private string _humanClubName = "Your Club";
    private string _assistantManagerName = "Coaching Staff";
    private readonly List<StaffReportEntry> _cycleReportBuffer = new();
    private readonly List<ClubRadarEntry> _cycleRadarBuffer = new();
    private readonly List<ClubTrainingEntry> _cycleTrainingBuffer = new();
    private readonly List<Stage1Candidate> _lastHumanClubCandidates = new();
    private readonly List<int> _radarTargetDbIndices = new();
    private int _radarTargetCursor;
    private bool _isRadarOnlyRefresh;

    private readonly record struct BackfillEntry(int UniqueId, int NetDelta, int ExpectedOldPa, string Name);
    private bool _isBackfillPass;
    private string _activeBackfillPath = "";
    private readonly Dictionary<int, BackfillEntry> _pendingBackfill = new();
    private readonly HashSet<int> _backfillMatchedUids = new();
    private int _backfillInitialTotal;
    private int _backfillVerifiedOk;
    private int _backfillVerifiedFail;
    private int _backfillSkipped;
    private int _backfillLoggedGlobal;
    private int _autoBackfillAttemptsRemaining;

    private readonly PreFilterSlot[] _preSlots = new PreFilterSlot[PreFilterSlotCount];
    private readonly ClubSlot[] _clubSlots = new ClubSlot[ClubSlotCount];
    private readonly CompSlot[] _compSlots = new CompSlot[CompSlotCount];
    private readonly TeamSlot[] _teamSlots = new TeamSlot[TeamSlotCount];
    private readonly DetailSlot[] _detailSlots = new DetailSlot[DetailSlotCount];
    private readonly PaWriteSlot[] _paWriteSlots = new PaWriteSlot[PaWriteSlotCount];
    private readonly Queue<PaWriteJob> _pendingPaWrites = new();
    private readonly List<PaWriteJob> _failedNormalCycleWrites = new();
    private int _paWritesConfirmedThisCycle;
    private int _paWritesFailedThisCycle;
    private int _paWriteTimeoutsLogged;
    private readonly Dictionary<ulong, Action<TypedValue?>> _keyListeners = new();
    private readonly List<string> _activeDetailPropNames = new();

    // Pending actions when events arrive before DataHandler/Bindings is ready
    private bool _pendingSaveLoad;
    private bool _pendingDateChange;
    private int _saveLoadWaitTicks;
    private int _dateChangeWaitTicks;

    // Game clock & save state
    private string _currentSaveName = "career";
    private string _currentDateStr = "";
    private int _currentTotalDays = -1;
    private int _estimatedPlayerCount = 30000;

    // Player DB index cache (per session/save)
    private readonly List<int> _cachedPlayerDbIndices = new();
    private readonly Dictionary<int, float> _cachedPosOffsets = new();
    private int _highWaterDbIndex;
    private int _lastFullRescanCycle;
    private bool _hasPlayerCache;
    private int _cacheCursor;

    // Evaluation state machine
    private enum ScanPhase { Idle, Stage1PreFilter, Stage2aFetchClubFacilities, Stage2aFetchDivisionReputations, Stage2aFetchTeamNames, Stage2bEvaluatePlayers, Stage2cApplyPaWrites }
    private ScanPhase _phase = ScanPhase.Idle;
    private int _nextScanDbIndex;
    private int _consecutiveNullPersons;
    private readonly Stopwatch _cycleStopwatch = new();
    private readonly Stopwatch _stageStopwatch = new();

    private readonly List<Stage1Record> _stage1Records = new();
    private readonly Queue<int> _pendingClubIndices = new();
    private readonly Dictionary<int, (int Training, int Youth)> _clubFacilitiesCache = new();
    private readonly Queue<int> _pendingDivisionIndices = new();
    private readonly Dictionary<int, int> _divisionRepCache = new();
    private readonly Queue<int> _pendingTeamIndices = new();
    private readonly Dictionary<int, string> _teamNameCache = new();
    private readonly Dictionary<int, int> _uidToDbIndex = new();
    private readonly Queue<Stage1Candidate> _candidateQueue = new();

    // Summary counters
    private int _scannedPersons;
    private int _evaluatedPlayers;
    private int _grownPlayers;
    private int _decayedPlayers;
    private int _consolePlayerLogsThisCycle;
    private int _verifiedWritesLoggedThisCycle;
    private int _activeDivisionsCount;
    private int _inactiveDivisionsCount;
    private int _clubsFetchedCount;
    private int _clubsValidCount;
    private long _clubsTrainingSum;
    private long _clubsYouthSum;

    private readonly ModConfig _cfg;
    private readonly SaveStateTracker _state;
    private readonly string _auditCsvPath;
    private readonly Random _rng = new();

    public InteropBridge(ModConfig cfg, SaveStateTracker state, string bepInExRootPath)
    {
        _cfg = cfg;
        _state = state;
        _auditCsvPath = Path.Combine(bepInExRootPath, "FM27DynamicPotential_Audit.csv");
    }

    private bool EnsureBindingsInitialized()
    {
        if (_slotsInitialized && _bindings != null)
            return true;

        if (Plugin.DataHandler == null)
            return false;

        try
        {
            var bindings = Plugin.DataHandler.BindingTree.m_bindings;
            if (bindings == null)
                return false;

            _bindings = bindings;
            _keepAliveCallback = DelegateSupport.ConvertDelegate<Bindings.ValueChangedCallback>(
                new Action<Bindings.Key, TypedValue>(OnValueChangedCallback));

            var owner = (Il2CppSystem.Object)Plugin.DataHandler;
            var rootKey = Bindings.RootKey;

            // 1. Bindings globais de GameReference
            var gameRefTv = TypedValue.Create(GameReference.GetInstance());
            _gameNodeKey = SetChildNode(ref rootKey, "FM27DP_Game", gameRefTv);
            _gameNameKey = BindChildProperty(ref _gameNodeKey, "GameName", owner);
            _dateCreatedKey = BindChildProperty(ref _gameNodeKey, "DateCreated", owner);
            _estimatedPlayersKey = BindChildProperty(ref _gameNodeKey, "EstimatedPlayerCount", owner);
            _currentGameDateKey = BindChildProperty(ref _gameNodeKey, "CurrentGameDate", owner);

            _keyListeners[_currentGameDateKey.m_key] = OnCurrentGameDateChanged;
            _keyListeners[_estimatedPlayersKey.m_key] = tv =>
            {
                int est = ReadInt(tv);
                if (est > 0) _estimatedPlayerCount = est;
            };

            _humanClubTeamKey = BindChildProperty(ref _gameNodeKey, "GameCurrentManagerClubTeam", owner);
            _humanClubKey = BindChildProperty(ref _humanClubTeamKey, "Club", owner);
            _humanClubNameKey = BindChildProperty(ref _humanClubTeamKey, "Name", owner);
            _humanAssistantKey = BindChildProperty(ref _humanClubTeamKey, "AssistantManagerOrBestCoach", owner);
            _humanAssistantNameKey = BindChildProperty(ref _humanAssistantKey, "Name", owner);
            _humanManagerFallbackKey = BindChildProperty(ref _gameNodeKey, "GameCurrentManager", owner);
            _humanManagerClubFallbackKey = BindChildProperty(ref _humanManagerFallbackKey, "Club", owner);

            _keyListeners[_humanClubKey.m_key] = tv =>
            {
                int idx = ReadDbRecordIndex(tv);
                if (idx >= 0) _humanClubDbIndex = idx;
            };
            _keyListeners[_humanManagerClubFallbackKey.m_key] = tv =>
            {
                if (_humanClubDbIndex < 0)
                {
                    int idx = ReadDbRecordIndex(tv);
                    if (idx >= 0) _humanClubDbIndex = idx;
                }
            };
            _keyListeners[_humanClubNameKey.m_key] = tv =>
            {
                string n = CleanPersonName(ReadString(tv), 0);
                if (!string.IsNullOrEmpty(n) && !n.StartsWith("Player#", StringComparison.Ordinal))
                {
                    _humanClubName = n;
                    Plugin.ReportStore.ClubName = n;
                }
            };
            _keyListeners[_humanAssistantNameKey.m_key] = tv =>
            {
                string n = CleanPersonName(ReadString(tv), 0);
                if (!string.IsNullOrEmpty(n) && !n.StartsWith("Player#", StringComparison.Ordinal))
                {
                    _assistantManagerName = n;
                    Plugin.ReportStore.AssistantName = n;
                }
            };

            // 2. Validar propriedades detalhadas de PersonReference sem ContextID externo
            var detailCandidates = new (string Name, PropertyID Id)[]
            {
                ("IsRetired", KnownProperties.IsRetired),
                ("IsInjured", KnownProperties.IsInjured),
                ("Name", KnownProperties.Name),
                ("PlayerCurrentAbility", KnownProperties.PlayerCurrentAbility),
                ("PlayerPotentialAbility", KnownProperties.PlayerPotentialAbility),
                ("Minutes", KnownProperties.Minutes),
                ("AbilityGoalkeeper", KnownProperties.AbilityGoalkeeper),
                ("AbilityCentreBack", KnownProperties.AbilityCentreBack),
                ("AbilityDefensiveMidfielder", KnownProperties.AbilityDefensiveMidfielder),
                ("AbilityCentreMidfielder", KnownProperties.AbilityCentreMidfielder),
                ("AbilityLeftBack", KnownProperties.AbilityLeftBack),
                ("AbilityRightBack", KnownProperties.AbilityRightBack),
                ("AbilityLeftWingBack", KnownProperties.AbilityLeftWingBack),
                ("AbilityRightWingBack", KnownProperties.AbilityRightWingBack),
                ("AbilityAttackingMidfielder", KnownProperties.AbilityAttackingMidfielder),
                ("AbilityLeftMidfielder", KnownProperties.AbilityLeftMidfielder),
                ("AbilityRightMidfielder", KnownProperties.AbilityRightMidfielder),
                ("AbilityLeftWinger", KnownProperties.AbilityLeftWinger),
                ("AbilityRightWinger", KnownProperties.AbilityRightWinger),
                ("AbilityForward", KnownProperties.AbilityForward),
                ("PositionCombinedString", KnownProperties.PositionCombinedString),
                ("Determination", KnownProperties.Determination),
                ("AttributeAmbition", KnownProperties.AttributeAmbition),
                ("AttributeProfessionalism", KnownProperties.AttributeProfessionalism),
                ("InjuryProneness", KnownProperties.InjuryProneness),
                ("InternationalAppearancesThisSeason", KnownProperties.InternationalAppearancesThisSeason),
                ("InternationalAverageRatingThisSeason", KnownProperties.InternationalAverageRatingThisSeason),
            };

            _activeDetailPropNames.Clear();
            var ctxList = new Il2CppSystem.Collections.Generic.List<ContextID>();
            foreach (var (pName, pId) in detailCandidates)
            {
                ctxList.Clear();
                PersonReference.GetContextsInternal(pId.ID, ctxList);
                if (ctxList.Count == 0)
                {
                    _activeDetailPropNames.Add(pName);
                }
                else if (_cfg.EnableDebugLog.Value)
                {
                    Plugin.Log.LogInfo($"[DynamicPotential] Property '{pName}' skipped (requires {ctxList.Count} ContextID).");
                }
            }

            // 3. Criar 256 slots reutilizáveis para Fase 1 (11 propriedades leves)
            var dummyPersonTv = TypedValue.Create(new PersonReference(0));
            for (int i = 0; i < PreFilterSlotCount; i++)
            {
                var slot = new PreFilterSlot
                {
                    PersonKey = SetChildNode(ref rootKey, $"FM27DP_P{i}", dummyPersonTv)
                };
                slot.IsPlayerKey = BindChildProperty(ref slot.PersonKey, "IsPlayer", owner);
                slot.AgeKey = BindChildProperty(ref slot.PersonKey, "Age", owner);
                slot.UniqueIdKey = BindChildProperty(ref slot.PersonKey, "UniqueId", owner);
                slot.ClubKey = BindChildProperty(ref slot.PersonKey, "Club", owner);
                slot.LoanClubKey = BindChildProperty(ref slot.PersonKey, "LoanClub", owner);
                slot.TeamKey = BindChildProperty(ref slot.PersonKey, "Team", owner);
                slot.DivisionKey = BindChildProperty(ref slot.PersonKey, "Division", owner);
                slot.ClubAppsKey = BindChildProperty(ref slot.PersonKey, "ClubAppearancesThisSeason", owner);
                slot.ClubRatingKey = BindChildProperty(ref slot.PersonKey, "ClubAverageRatingThisSeason", owner);
                slot.LoanAppsKey = BindChildProperty(ref slot.PersonKey, "LoanAppearances", owner);
                slot.LoanRatingKey = BindChildProperty(ref slot.PersonKey, "LoanAverageRating", owner);
                slot.TimeMissedKey = BindChildProperty(ref slot.PersonKey, "TimeMissedThisSeason", owner);

                int captured = i;
                _keyListeners[slot.UniqueIdKey.m_key] = tv => OnPreSlotUniqueId(captured, tv);
                _preSlots[i] = slot;
            }

            // 4. Criar 32 slots reutilizáveis para Passo 2.5 (ClubReference -> FacilityRatingReference -> Rating)
            var dummyClubTv = TypedValue.Create(new ClubReference(0));
            for (int i = 0; i < ClubSlotCount; i++)
            {
                var cSlot = new ClubSlot
                {
                    ClubKey = SetChildNode(ref rootKey, $"FM27DP_C{i}", dummyClubTv)
                };
                cSlot.TrainingRefKey = BindChildProperty(ref cSlot.ClubKey, "TrainingFacilityRating", owner);
                cSlot.TrainingRatingKey = BindChildProperty(ref cSlot.TrainingRefKey, "Rating", owner);
                cSlot.YouthRefKey = BindChildProperty(ref cSlot.ClubKey, "YouthFacilityRating", owner);
                cSlot.YouthRatingKey = BindChildProperty(ref cSlot.YouthRefKey, "Rating", owner);

                int captured = i;
                _keyListeners[cSlot.TrainingRatingKey.m_key] = tv => OnClubSlotTrainingRating(captured, tv);
                _keyListeners[cSlot.YouthRatingKey.m_key] = tv => OnClubSlotYouthRating(captured, tv);
                _clubSlots[i] = cSlot;
            }

            // 4a. Criar 16 slots reutilizáveis para CompReference -> Reputation / ReputationStars
            var dummyCompTv = TypedValue.Create(new CompReference(0));
            for (int i = 0; i < CompSlotCount; i++)
            {
                var compSlot = new CompSlot
                {
                    CompKey = SetChildNode(ref rootKey, $"FM27DP_DComp{i}", dummyCompTv)
                };
                compSlot.ReputationKey = BindChildProperty(ref compSlot.CompKey, "Reputation", owner);
                compSlot.ReputationStarsKey = BindChildProperty(ref compSlot.CompKey, "ReputationStars", owner);

                int captured = i;
                _keyListeners[compSlot.ReputationKey.m_key] = _ => OnCompSlotReputationReceived(captured);
                _compSlots[i] = compSlot;
            }

            // 4b. Criar 16 slots reutilizáveis para TeamReference -> Name / ShortDisplayName
            var dummyTeamTv = TypedValue.Create(new TeamReference(0));
            for (int i = 0; i < TeamSlotCount; i++)
            {
                var tSlot = new TeamSlot
                {
                    TeamKey = SetChildNode(ref rootKey, $"FM27DP_T{i}", dummyTeamTv)
                };
                tSlot.NameKey = BindChildProperty(ref tSlot.TeamKey, "Name", owner);
                tSlot.ShortNameKey = BindChildProperty(ref tSlot.TeamKey, "ShortDisplayName", owner);

                int captured = i;
                _keyListeners[tSlot.NameKey.m_key] = _ => OnTeamSlotNameReceived(captured);
                _teamSlots[i] = tSlot;
            }

            // 5. Criar 32 slots reutilizáveis para Fase 2b (Avaliação detalhada + escrita de PA via EditorFieldReference direto)
            var dummyEditorFieldTv = TypedValue.Create(new EditorFieldReference());
            int activeLimit = _isBackfillPass ? BackfillSlotConcurrency : DetailSlotCount;
        for (int i = 0; i < DetailSlotCount; i++)
            {
                var dSlot = new DetailSlot
                {
                    PersonKey = SetChildNode(ref rootKey, $"FM27DP_D{i}", dummyPersonTv)
                };
                int captured = i;
                foreach (string propName in _activeDetailPropNames)
                {
                    var pk = BindChildProperty(ref dSlot.PersonKey, propName, owner);
                    dSlot.PropKeys[propName] = pk;
                    if (propName == "PlayerPotentialAbility")
                    {
                        _keyListeners[pk.m_key] = _ => OnDetailSlotAnchorReceived(captured);
                    }
                    else if (propName == "AttributeAmbition")
                    {
                        dSlot.AmbitionValKey = BindChildProperty(ref pk, "PropertyValue", owner);
                    }
                    else if (propName == "AttributeProfessionalism")
                    {
                        dSlot.ProfessionalismValKey = BindChildProperty(ref pk, "PropertyValue", owner);
                    }
                    else if (propName == "InjuryProneness")
                    {
                        dSlot.InjuryPronenessValKey = BindChildProperty(ref pk, "PropertyValue", owner);
                    }
                }
                var detAttrKey = BindChildProperty(ref dSlot.PersonKey, "AttributeDetermination", owner);
                dSlot.DeterminationValKey = BindChildProperty(ref detAttrKey, "PropertyValue", owner);
                var seasonStatsKey = BindChildProperty(ref dSlot.PersonKey, "SeasonStats", owner);
                var combinedRowKey = BindChildProperty(ref seasonStatsKey, "SeasonStatsCombinedRow", owner);
                dSlot.StartingAppsKey = BindChildProperty(ref combinedRowKey, "StartingAppearances", owner);
                dSlot.SubAppsKey = BindChildProperty(ref combinedRowKey, "SubAppearances", owner);
                var teamKey = BindChildProperty(ref dSlot.PersonKey, "Team", owner);
                dSlot.TeamNameKey = BindChildProperty(ref teamKey, "Name", owner);
                dSlot.TeamShortNameKey = BindChildProperty(ref teamKey, "ShortDisplayName", owner);
                _detailSlots[i] = dSlot;
            }

            // 6. Criar 8 slots dedicados apenas para escrita nativa de PA (Stage 2c / Backfill)
            for (int i = 0; i < PaWriteSlotCount; i++)
            {
                var wSlot = new PaWriteSlot
                {
                    PersonKey = SetChildNode(ref rootKey, $"FM27DP_W{i}", dummyPersonTv)
                };
                int captured = i;
                wSlot.PersonPaKey = BindChildProperty(ref wSlot.PersonKey, "PlayerPotentialAbility", owner);
                wSlot.EditorKey = BindChildProperty(ref wSlot.PersonKey, "Editor", owner);
                wSlot.EditorPaSecListKey = BindChildProperty(ref wSlot.EditorKey, "PlayerAttributeSections", owner);
                wSlot.EditorAllSecListKey = BindChildProperty(ref wSlot.EditorKey, "Sections", owner);

                wSlot.EditorWalkNodeKey = SetChildNode(ref rootKey, $"FM27DP_EW_{i}", dummyEditorFieldTv);
                wSlot.EditorWalkSectionsKey = BindChildProperty(ref wSlot.EditorWalkNodeKey, "Sections", owner);
                wSlot.EditorWalkFieldsKey = BindChildProperty(ref wSlot.EditorWalkNodeKey, "Fields", owner);
                wSlot.EditorWalkSegSectionsKey = BindChildProperty(ref wSlot.EditorWalkNodeKey, "SegmentedSections", owner);

                wSlot.EditorPaFieldKey = SetChildNode(ref rootKey, $"FM27DP_EF{i}", dummyEditorFieldTv);
                wSlot.EditorPaValueKey = BindChildProperty(ref wSlot.EditorPaFieldKey, "PropertyValue", owner);
                _keyListeners[wSlot.EditorPaValueKey.m_key] = _ => OnPaWriteSlotEditorPaReceived(captured);
                _paWriteSlots[i] = wSlot;
            }

            _slotsInitialized = true;
            Plugin.Log.LogInfo($"[DynamicPotential] SI.Bindable tree initialized ({PreFilterSlotCount} pre-slots, {ClubSlotCount} club-slots, {DetailSlotCount} detail-slots, {PaWriteSlotCount} pa-write-slots, {_activeDetailPropNames.Count} detail props).");
            return true;
        }
        catch (Exception ex)
        {
            Plugin.Log.LogError($"[DynamicPotential] Failed to initialize SI.Bindable: {ex}");
            return false;
        }
    }

    private Bindings.Key SetChildNode(ref Bindings.Key parentKey, string name, TypedValue value)
    {
        Il2CppSystem.ReadOnlySpan<char> span = BindingPath.Create(name);
        return _bindings!.Set(ref parentKey, ref span, value, Bindings.NodeFlags.Temporary, Bindings.SetFlags.Default);
    }

    private Bindings.Key BindChildProperty(ref Bindings.Key parentKey, string propName, Il2CppSystem.Object owner)
    {
        Il2CppSystem.ReadOnlySpan<char> span = BindingPath.Create(propName);
        return _bindings!.Bind(ref parentKey, ref span, owner, _keepAliveCallback!);
    }

    private static void OnValueChangedCallback(Bindings.Key key, TypedValue value)
    {
        // Subscrição ativa em SI.Bindable; entrega tratada em OnBindingsSetInternalPostfix.
    }

    public void OnBindingsSetInternalPostfix(ulong keyId, TypedValue? value, Bindings.SetFlags flags)
    {
        if ((flags & Bindings.SetFlags.UpdateHandler) != 0)
            return;

        if (_keyListeners.TryGetValue(keyId, out var listener))
        {
            try { listener(value); }
            catch (Exception ex) { Plugin.Log.LogWarning($"[DynamicPotential] Listener error: {ex.Message}"); }
        }
    }

    public void ResetOnSaveLoad()
    {
        if (_cfg.EnableDebugLog.Value)
            Plugin.Log.LogInfo("[DynamicPotential] Save load/creation event detected.");

        _phase = ScanPhase.Idle;
        _stage1Records.Clear();
        _pendingClubIndices.Clear();
        _clubFacilitiesCache.Clear();
        _pendingDivisionIndices.Clear();
        _divisionRepCache.Clear();
        _pendingTeamIndices.Clear();
        _candidateQueue.Clear();
        _cycleReportBuffer.Clear();
        _cycleRadarBuffer.Clear();
        _cycleTrainingBuffer.Clear();
        _lastHumanClubCandidates.Clear();
        _isRadarOnlyRefresh = false;
        RefreshHumanClubInfo();
        _cachedPlayerDbIndices.Clear();
        _cachedPosOffsets.Clear();
        _highWaterDbIndex = 0;
        _lastFullRescanCycle = 0;
        _hasPlayerCache = false;
        _cacheCursor = 0;

        for (int i = 0; i < PreFilterSlotCount; i++)
            if (_preSlots[i] != null) _preSlots[i].Busy = false;
        for (int i = 0; i < ClubSlotCount; i++)
            if (_clubSlots[i] != null) _clubSlots[i].Busy = false;
        for (int i = 0; i < DetailSlotCount; i++)
            if (_detailSlots[i] != null) _detailSlots[i].Busy = false;
        for (int i = 0; i < PaWriteSlotCount; i++)
            if (_paWriteSlots[i] != null) { _paWriteSlots[i].Busy = false; _paWriteSlots[i].WaitingWriteFlush = false; }

        _pendingSaveLoad = true;
        _saveLoadWaitTicks = 12;
    }

    public void OnDateChangedEvent()
    {
        if (_cfg.EnableDebugLog.Value)
            Plugin.Log.LogInfo("[DynamicPotential] EventFmxDateChange detected.");

        _pendingDateChange = true;
        _dateChangeWaitTicks = 6;
    }

    private void OnCurrentGameDateChanged(TypedValue? dateTv)
    {
        if (TryDecodeGameDate(dateTv, out var dt))
            _currentDateStr = dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public void OnSubsystemTick()
    {
        if (!EnsureBindingsInitialized() || _bindings == null)
            return;

        if (_pendingSaveLoad)
        {
            if (_saveLoadWaitTicks > 0)
            {
                _saveLoadWaitTicks--;
                if (_saveLoadWaitTicks == 10)
                    _bindings.Set(ref _gameNodeKey, TypedValue.Create(GameReference.GetInstance()), Bindings.SetFlags.ForceUpdateValue);
            }
            else
            {
                _pendingSaveLoad = false;
                CompleteSaveLoadInit();
            }
        }

        if (_pendingDateChange && !_pendingSaveLoad)
        {
            if (_dateChangeWaitTicks > 0)
            {
                _dateChangeWaitTicks--;
                if (_dateChangeWaitTicks == 5)
                    _bindings.Set(ref _gameNodeKey, TypedValue.Create(GameReference.GetInstance()), Bindings.SetFlags.ForceUpdateValue);
            }
            else
            {
                _pendingDateChange = false;
                EvaluateDateAdvance();
            }
        }

        switch (_phase)
        {
            case ScanPhase.Stage1PreFilter:
                TickStage1PreFilter();
                break;
            case ScanPhase.Stage2aFetchClubFacilities:
                TickStage2aClubFacilities();
                break;
            case ScanPhase.Stage2aFetchDivisionReputations:
                TickStage2aDivisionReputations();
                break;
            case ScanPhase.Stage2aFetchTeamNames:
                TickStage2aTeamNames();
                break;
            case ScanPhase.Stage2bEvaluatePlayers:
                TickStage2bDetailedEvaluation();
                break;
            case ScanPhase.Stage2cApplyPaWrites:
                TickStage2cApplyPaWrites();
                break;
        }
    }

    private void CompleteSaveLoadInit()
    {
        string rawSaveName = ReadString(_bindings!.Get(ref _gameNameKey));
        var createdTv = _bindings.Get(ref _dateCreatedKey);
        string createdRaw = ReadString(createdTv);
        int est = ReadInt(_bindings.Get(ref _estimatedPlayersKey));
        if (est > 0) _estimatedPlayerCount = est;

        string cleanBase = Regex.Replace(rawSaveName ?? "", @"\s*\([^)]*\d+[^)]*\)\s*$", "").Trim();
        cleanBase = cleanBase.Trim('_', ' ');

        string createdSuffix = ExtractPackedDateOrHash(createdRaw);
        if (!string.IsNullOrWhiteSpace(cleanBase))
            _currentSaveName = string.IsNullOrEmpty(createdSuffix) ? cleanBase : $"{cleanBase}_{createdSuffix}";
        else
            _currentSaveName = !string.IsNullOrEmpty(createdSuffix) ? $"save_{createdSuffix}" : "career";

        _state.LoadForSave(_currentSaveName);
        if (_state.LoadPlayerCache(_cachedPlayerDbIndices, _cachedPosOffsets, out _highWaterDbIndex, out _lastFullRescanCycle))
        {
            _hasPlayerCache = true;
            if (_lastFullRescanCycle == 0)
                _lastFullRescanCycle = _state.EvaluationCycleCount;
        }
        RefreshHumanClubInfo();
        Plugin.ReportStore.LoadForSave(_state.SaveKey);

        var dateTv = _bindings.Get(ref _currentGameDateKey);
        if (TryDecodeGameDate(dateTv, out var gameDate))
        {
            _currentDateStr = gameDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            _currentTotalDays = (int)(gameDate.Date - new System.DateTime(1900, 1, 1)).TotalDays;
            if (_state.LastEvaluationTotalDays < 0)
            {
                _state.LastEvaluationTotalDays = _currentTotalDays;
                _state.Save();
            _state.SavePlayerCache(_cachedPlayerDbIndices, _cachedPosOffsets, _highWaterDbIndex, _lastFullRescanCycle);
            }
        }

        Plugin.Log.LogInfo($"[DynamicPotential] Save '{_state.SaveKey}' initialized | Date={_currentDateStr} | EstimatedPlayers={_estimatedPlayerCount} | LastEvalDay={_state.LastEvaluationTotalDays} | Cycles={_state.EvaluationCycleCount} | HumanClub='{_humanClubName}' (DbIdx={_humanClubDbIndex}) | Staff='{_assistantManagerName}'");
        string bfPath = _state.GetBackfillFilePath();
        _autoBackfillAttemptsRemaining = File.Exists(bfPath) ? 3 : 0;
        if (_autoBackfillAttemptsRemaining > 0)
        {
            Plugin.Log.LogInfo($"[DynamicPotential:Backfill] Pending backfill file detected ('{Path.GetFileName(bfPath)}'). Will auto-apply on the next in-game day (or click 'Apply Backfill' in F9 -> Reports).");
        }
    }

    public bool HasPendingBackfill => _slotsInitialized && _currentTotalDays >= 0 && !_isBackfillPass && File.Exists(_state.GetBackfillFilePath());
    public bool IsBackfillRunning => _isBackfillPass;
    public string BackfillProgressLabel => _isBackfillPass
        ? (_phase == ScanPhase.Stage1PreFilter ? "Backfill: Scanning..." : $"Backfill: {_backfillVerifiedOk}/{Math.Max(1, _backfillInitialTotal)}")
        : "Apply Backfill";

    public bool RequestBackfill()
    {
        if (!_slotsInitialized || _currentTotalDays < 0 || _phase != ScanPhase.Idle)
            return false;
        TryStartBackfillIfPresent();
        return _isBackfillPass;
    }

    private void TryStartBackfillIfPresent()
    {
        if (_phase != ScanPhase.Idle)
            return;

        string path = _state.GetBackfillFilePath();
        if (!File.Exists(path))
            return;

        _pendingBackfill.Clear();
        _backfillMatchedUids.Clear();

        try
        {
            foreach (var rawLine in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                    continue;
                var parts = line.Split('\t');
                if (parts.Length < 2)
                    continue;
                if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int uid) || uid == 0)
                    continue;
                if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int netDelta) || netDelta == 0)
                    continue;
                int oldPa = parts.Length >= 3 && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) ? p : 0;
                string name = parts.Length >= 4 ? parts[3].Trim() : "";
                _pendingBackfill[uid] = new BackfillEntry(uid, netDelta, oldPa, name);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"[DynamicPotential:Backfill] Failed to read '{path}': {ex.Message}");
            return;
        }

        if (_pendingBackfill.Count == 0)
            return;

        _isBackfillPass = true;
        _isRadarOnlyRefresh = false;
        _activeBackfillPath = path;
        _backfillInitialTotal = _pendingBackfill.Count;
        _backfillVerifiedOk = 0;
        _backfillVerifiedFail = 0;
        _backfillSkipped = 0;
        _backfillLoggedGlobal = 0;
        _paWriteTimeoutsLogged = 0;
        _scannedPersons = 0;
        _cacheCursor = 0;
        _nextScanDbIndex = _hasPlayerCache ? _highWaterDbIndex + 1 : 0;
        _consecutiveNullPersons = 0;
        _stage1Records.Clear();
        _candidateQueue.Clear();
        _pendingPaWrites.Clear();
        for (int i = 0; i < PreFilterSlotCount; i++)
            _preSlots[i].Busy = false;
        for (int i = 0; i < PaWriteSlotCount; i++)
            _paWriteSlots[i].Busy = false;

        _cycleStopwatch.Restart();
        _stageStopwatch.Restart();
        _phase = ScanPhase.Stage1PreFilter;
        Plugin.Log.LogInfo($"[DynamicPotential:Backfill] Found '{Path.GetFileName(path)}' with {_pendingBackfill.Count} player(s). Starting one-shot verified PA backfill...");
    }

    private void RefreshHumanClubInfo()
    {
        if (_bindings == null) return;

        int clubIdx = ReadDbRecordIndex(_bindings.Get(ref _humanClubKey));
        if (clubIdx < 0)
            clubIdx = ReadDbRecordIndex(_bindings.Get(ref _humanManagerClubFallbackKey));
        if (clubIdx >= 0)
            _humanClubDbIndex = clubIdx;

        string clubName = CleanPersonName(ReadString(_bindings.Get(ref _humanClubNameKey)), 0);
        if (!string.IsNullOrEmpty(clubName) && !clubName.StartsWith("Player#", StringComparison.Ordinal))
            _humanClubName = clubName;

        string staffName = CleanPersonName(ReadString(_bindings.Get(ref _humanAssistantNameKey)), 0);
        if (!string.IsNullOrEmpty(staffName) && !staffName.StartsWith("Player#", StringComparison.Ordinal))
            _assistantManagerName = staffName;

        Plugin.ReportStore.ClubName = _humanClubName;
        Plugin.ReportStore.AssistantName = _assistantManagerName;
    }

    private void EvaluateDateAdvance()
    {
        var dateTv = _bindings!.Get(ref _currentGameDateKey);
        if (!TryDecodeGameDate(dateTv, out var gameDate))
        {
            Plugin.Log.LogWarning($"[DynamicPotential] Unable to decode CurrentGameDate ('{ReadString(dateTv)}').");
            return;
        }

        _currentDateStr = gameDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        int totalDays = (int)(gameDate.Date - new System.DateTime(1900, 1, 1)).TotalDays;
        _currentTotalDays = totalDays;

        if (_state.LastEvaluationTotalDays < 0)
        {
            _state.LastEvaluationTotalDays = totalDays;
            _state.Save();
            _state.SavePlayerCache(_cachedPlayerDbIndices, _cachedPosOffsets, _highWaterDbIndex, _lastFullRescanCycle);
        }

        int elapsed = totalDays - _state.LastEvaluationTotalDays;
        bool forceNow = _cfg.ForceEvaluateOnNextDay.Value;

        if (_cfg.EnableDebugLog.Value)
            Plugin.Log.LogInfo($"[DynamicPotential] Current date: {_currentDateStr} | Days since last evaluation: {elapsed}/{_cfg.EvaluationPeriodDays.Value} | ForceNext={forceNow}");

        if (forceNow || elapsed >= Math.Max(1, _cfg.EvaluationPeriodDays.Value))
        {
            if (forceNow)
            {
                _cfg.ForceEvaluateOnNextDay.Value = false;
                Plugin.Instance.Config.Save();
            }

            _state.LastEvaluationTotalDays = totalDays;
            _state.EvaluationCycleCount++;
            StartEvaluationCycle();
        }
        else if (_phase == ScanPhase.Idle && _autoBackfillAttemptsRemaining > 0 && HasPendingBackfill)
        {
            _autoBackfillAttemptsRemaining--;
            Plugin.Log.LogInfo($"[DynamicPotential:Backfill] Auto-starting pending backfill on {_currentDateStr} (remaining auto-attempts: {_autoBackfillAttemptsRemaining})...");
            TryStartBackfillIfPresent();
        }
        else if (_cfg.EnableStaffReports.Value &&
                 _cfg.RadarRefreshPeriodDays.Value > 0 &&
                 _phase == ScanPhase.Idle)
        {
            int lastRadar = Plugin.ReportStore.LastRadarRefreshTotalDays;
            if (lastRadar < 0 || (totalDays - lastRadar) >= _cfg.RadarRefreshPeriodDays.Value)
            {
                RequestRadarRefresh();
            }
        }
    }

    private void StartEvaluationCycle()
    {
        if (_phase != ScanPhase.Idle)
            return;

        _cycleStopwatch.Restart();
        _stageStopwatch.Restart();

        _phase = ScanPhase.Stage1PreFilter;
        _cacheCursor = 0;
        if (_hasPlayerCache && (_state.EvaluationCycleCount - _lastFullRescanCycle) >= 6)
        {
            _hasPlayerCache = false;
            _cachedPlayerDbIndices.Clear();
            _highWaterDbIndex = 0;
            _lastFullRescanCycle = _state.EvaluationCycleCount;
        }
        else if (!_hasPlayerCache && _lastFullRescanCycle == 0)
        {
            _lastFullRescanCycle = _state.EvaluationCycleCount;
        }
        _nextScanDbIndex = _hasPlayerCache ? _highWaterDbIndex + 1 : 0;
        _consecutiveNullPersons = 0;

        _stage1Records.Clear();
        _pendingClubIndices.Clear();
        _clubFacilitiesCache.Clear();
        _pendingDivisionIndices.Clear();
        _divisionRepCache.Clear();
        _pendingTeamIndices.Clear();
        _candidateQueue.Clear();
        _cycleReportBuffer.Clear();
        _cycleRadarBuffer.Clear();
        _cycleTrainingBuffer.Clear();
        _lastHumanClubCandidates.Clear();
        _isRadarOnlyRefresh = false;
        RefreshHumanClubInfo();

        _scannedPersons = 0;
        _evaluatedPlayers = 0;
        _grownPlayers = 0;
        _decayedPlayers = 0;
        _consolePlayerLogsThisCycle = 0;
        _verifiedWritesLoggedThisCycle = 0;
        _paWritesConfirmedThisCycle = 0;
        _paWritesFailedThisCycle = 0;
        _paWriteTimeoutsLogged = 0;
        _pendingPaWrites.Clear();
        _failedNormalCycleWrites.Clear();
        for (int i = 0; i < PaWriteSlotCount; i++)
            _paWriteSlots[i].Busy = false;
        _activeDivisionsCount = 0;
        _inactiveDivisionsCount = 0;
        _clubsFetchedCount = 0;
        _clubsValidCount = 0;
        _clubsTrainingSum = 0;
        _clubsYouthSum = 0;

        for (int i = 0; i < PreFilterSlotCount; i++)
            _preSlots[i].Busy = false;
        for (int i = 0; i < ClubSlotCount; i++)
            _clubSlots[i].Busy = false;
        for (int i = 0; i < CompSlotCount; i++)
            _compSlots[i].Busy = false;
        for (int i = 0; i < TeamSlotCount; i++)
            _teamSlots[i].Busy = false;
        int activeLimit = _isBackfillPass ? BackfillSlotConcurrency : DetailSlotCount;
        for (int i = 0; i < DetailSlotCount; i++)
            _detailSlots[i].Busy = false;

        string mode = _hasPlayerCache ? $"cache={_cachedPlayerDbIndices.Count} + new>={_nextScanDbIndex}" : "full scan";
        Plugin.Log.LogInfo($"[DynamicPotential] >>> Starting Cycle #{_state.EvaluationCycleCount} ({_currentDateStr}, {mode})...");
    }

    // =========================================================================
    // PASSO 1: FASE 1 LEVE (256 SLOTS, ANCORA EM IsPlayer + 1 SETTLE TICK)
    // =========================================================================

    private void OnPreSlotUniqueId(int slotIdx, TypedValue? tv)
    {
        var slot = _preSlots[slotIdx];
        if (!slot.Busy) return;
        slot.AnchorArrived = true;
        slot.IsNullRecord = tv == null || tv.IsNull;
    }

    private void TickStage1PreFilter()
    {
        int minIndexBeforeStop = Math.Max(_estimatedPlayerCount, 10000);
        const int maxHardIndex = 500_000;
        int busyCount = 0;

        for (int i = 0; i < PreFilterSlotCount; i++)
        {
            var slot = _preSlots[i];
            if (slot.Busy)
            {
                slot.TicksWaiting++;

                bool ready;
                if (slot.AnchorArrived)
                {
                    if (slot.IsNullRecord)
                    {
                        ready = true;
                    }
                    else
                    {
                        slot.SettleTicks++;
                        ready = slot.SettleTicks >= 2;
                    }
                }
                else
                {
                    ready = slot.TicksWaiting >= PreFilterTimeoutTicks;
                }

                if (!ready)
                {
                    busyCount++;
                    continue;
                }

                ProcessCompletedPreSlot(slot);
                slot.Busy = false;
            }

            if (TryDequeueNextStage1DbIndex(minIndexBeforeStop, maxHardIndex, out int dbIdx))
            {
                _scannedPersons++;
                slot.DbIndex = dbIdx;
                slot.Busy = true;
                slot.TicksWaiting = 0;
                slot.AnchorArrived = false;
                slot.SettleTicks = 0;
                slot.IsNullRecord = false;
                slot.IsPlayerVal = false;

                _bindings!.Set(ref slot.PersonKey, TypedValue.Create(new PersonReference(dbIdx)), Bindings.SetFlags.ForceUpdateValue);
                busyCount++;
            }
        }

        if (busyCount == 0)
        {
            if (_isBackfillPass)
            {
                _candidateQueue.Clear();
                foreach (var r in _stage1Records)
                {
                    _candidateQueue.Enqueue(new Stage1Candidate
                    {
                        Record = r,
                        IsActiveLeague = true
                    });
                }
                int activeLimit = _isBackfillPass ? BackfillSlotConcurrency : DetailSlotCount;
                for (int i = 0; i < DetailSlotCount; i++)
                    _detailSlots[i].Busy = false;
                Plugin.Log.LogInfo($"[DynamicPotential:Backfill] Stage 1 matched {_stage1Records.Count}/{_pendingBackfill.Count} players in {_stageStopwatch.Elapsed.TotalSeconds:F2}s. Applying verified PA updates...");
                _phase = ScanPhase.Stage2bEvaluatePlayers;
                return;
            }

            if (_isRadarOnlyRefresh)
            {
                _candidateQueue.Clear();
                bool saveDiscoveredIndices = _radarTargetDbIndices.Count == 0;
                if (saveDiscoveredIndices)
                    _lastHumanClubCandidates.Clear();
                var seenDivs = new HashSet<int>();
                var seenTeams = new HashSet<int>();
                _pendingDivisionIndices.Clear();
                _pendingTeamIndices.Clear();
                foreach (var r in _stage1Records)
                {
                    if (!TryMatchHumanClubRelation(r, out _)) continue;
                    if (saveDiscoveredIndices)
                        _radarTargetDbIndices.Add(r.DbIndex);
                    if (_cfg.EnableLeagueReputationModifier.Value && r.DivisionIndex >= 0 && !_divisionRepCache.ContainsKey(r.DivisionIndex) && seenDivs.Add(r.DivisionIndex))
                        _pendingDivisionIndices.Enqueue(r.DivisionIndex);
                    if (r.TeamIndex >= 0 && !_teamNameCache.ContainsKey(r.TeamIndex) && seenTeams.Add(r.TeamIndex))
                        _pendingTeamIndices.Enqueue(r.TeamIndex);
                    bool isOnActiveLoan = r.LoanApps >= 2;
                    float effRtg = ComputeEffectiveRating(r.ClubApps, r.ClubRating, r.LoanApps, r.LoanRating);
                    var cand = new Stage1Candidate
                    {
                        Record = r,
                        IsActiveLeague = true,
                        IsOnActiveLoan = isOnActiveLoan,
                        EffectiveRating = effRtg,
                        IsHumanClubRadarOnly = true
                    };
                    if (saveDiscoveredIndices)
                        _lastHumanClubCandidates.Add(cand);
                    _candidateQueue.Enqueue(cand);
                }

                if (saveDiscoveredIndices && !_hasPlayerCache && _cachedPlayerDbIndices.Count > 0)
                    _hasPlayerCache = true;

                for (int i = 0; i < CompSlotCount; i++)
                    _compSlots[i].Busy = false;
                for (int i = 0; i < TeamSlotCount; i++)
                    _teamSlots[i].Busy = false;
                int activeLimit = _isBackfillPass ? BackfillSlotConcurrency : DetailSlotCount;
                for (int i = 0; i < DetailSlotCount; i++)
                    _detailSlots[i].Busy = false;

                if (_pendingDivisionIndices.Count > 0)
                    _phase = ScanPhase.Stage2aFetchDivisionReputations;
                else if (_pendingTeamIndices.Count > 0)
                    _phase = ScanPhase.Stage2aFetchTeamNames;
                else
                    _phase = ScanPhase.Stage2bEvaluatePlayers;
                return;
            }

            if (!_hasPlayerCache)
                _hasPlayerCache = true;

            double s1Secs = _stageStopwatch.Elapsed.TotalSeconds;
            Plugin.Log.LogInfo($"[DynamicPotential] Stage 1 completed in {s1Secs:F2}s: {_scannedPersons} records inspected, {_stage1Records.Count} players (16-29yo), cache={_cachedPlayerDbIndices.Count}.");

            RunStep2LeagueClassificationAndFilter();
        }
    }

    private bool TryDequeueNextStage1DbIndex(int minIndexBeforeStop, int maxHardIndex, out int dbIdx)
    {
        if (_isBackfillPass && _backfillMatchedUids.Count >= _pendingBackfill.Count)
        {
            dbIdx = -1;
            return false;
        }

        if (_isRadarOnlyRefresh && _radarTargetDbIndices.Count > 0)
        {
            if (_radarTargetCursor < _radarTargetDbIndices.Count)
            {
                dbIdx = _radarTargetDbIndices[_radarTargetCursor++];
                return true;
            }
            dbIdx = -1;
            return false;
        }

        if (_hasPlayerCache && _cacheCursor < _cachedPlayerDbIndices.Count)
        {
            dbIdx = _cachedPlayerDbIndices[_cacheCursor++];
            return true;
        }

        int stopNullThreshold = _hasPlayerCache ? 400 : 800;
        bool stopScanning = _nextScanDbIndex >= maxHardIndex ||
                            (_nextScanDbIndex > minIndexBeforeStop && _consecutiveNullPersons >= stopNullThreshold);
        if (stopScanning)
        {
            dbIdx = -1;
            return false;
        }

        dbIdx = _nextScanDbIndex++;
        return true;
    }

    private void ProcessCompletedPreSlot(PreFilterSlot slot)
    {
        if (slot.IsNullRecord)
        {
            _consecutiveNullPersons++;
            return;
        }

        int uid = ReadInt(_bindings!.Get(ref slot.UniqueIdKey));
        bool isPlayer = ReadBool(_bindings.Get(ref slot.IsPlayerKey));
        if (!slot.AnchorArrived && uid == 0 && !isPlayer)
        {
            _consecutiveNullPersons++;
            return;
        }

        _consecutiveNullPersons = 0;
        if (!isPlayer)
            return;

        if (_isBackfillPass)
        {
            if (uid != 0 && _pendingBackfill.ContainsKey(uid) && _backfillMatchedUids.Add(uid))
            {
                _uidToDbIndex[uid] = slot.DbIndex;
                _stage1Records.Add(new Stage1Record
                {
                    DbIndex = slot.DbIndex,
                    UniqueId = uid,
                    ClubIndex = ReadDbRecordIndex(_bindings.Get(ref slot.ClubKey)),
                    LoanClubIndex = ReadDbRecordIndex(_bindings.Get(ref slot.LoanClubKey))
                });
            }
            return;
        }

        int age = ReadInt(_bindings.Get(ref slot.AgeKey));
        if (slot.DbIndex > _highWaterDbIndex)
            _highWaterDbIndex = slot.DbIndex;

        // Mantém em cache apenas quem está até aos 30 anos (inclui futuros 16-29 e margem para GR)
        bool isFullScan = !_isRadarOnlyRefresh || _radarTargetDbIndices.Count == 0;
        if (isFullScan)
        {
            if (!_hasPlayerCache && age <= 30)
                _cachedPlayerDbIndices.Add(slot.DbIndex);
            else if (_hasPlayerCache && slot.DbIndex >= _highWaterDbIndex && age <= 30 && !_cachedPlayerDbIndices.Contains(slot.DbIndex))
                _cachedPlayerDbIndices.Add(slot.DbIndex);
        }

        if (age < 16 || age > 29)
            return;

        if (uid != 0) _uidToDbIndex[uid] = slot.DbIndex;
        var clubTv = _bindings.Get(ref slot.ClubKey);
        var loanClubTv = _bindings.Get(ref slot.LoanClubKey);
        var divTv = _bindings.Get(ref slot.DivisionKey);

        int clubIdx = ReadDbRecordIndex(clubTv);
        int loanClubIdx = ReadDbRecordIndex(loanClubTv);
        int teamIdx = ReadDbRecordIndex(_bindings.Get(ref slot.TeamKey));
        int divIdx = ReadDbRecordIndex(divTv);

        string clubKey = clubIdx >= 0 ? $"C:{clubIdx}" : ReadString(clubTv).Trim();
        string divKey = divIdx >= 0 ? $"D:{divIdx}" : ReadString(divTv).Trim();

        int clubApps = Math.Max(0, ReadInt(_bindings.Get(ref slot.ClubAppsKey)));
        float clubRtg = NormalizeRating(ReadFloat(_bindings.Get(ref slot.ClubRatingKey)));
        int loanApps = Math.Max(0, ReadInt(_bindings.Get(ref slot.LoanAppsKey)));
        float loanRtg = NormalizeRating(ReadFloat(_bindings.Get(ref slot.LoanRatingKey)));
        int daysMissed = ParseDurationDays(_bindings.Get(ref slot.TimeMissedKey));

        _stage1Records.Add(new Stage1Record
        {
            DbIndex = slot.DbIndex,
            UniqueId = uid != 0 ? uid : (1_000_000_000 + slot.DbIndex),
            Age = age,
            ClubIndex = clubIdx,
            LoanClubIndex = loanClubIdx,
            TrainingClubIndex = loanClubIdx >= 0 ? loanClubIdx : clubIdx,
            TeamIndex = teamIdx,
            DivisionIndex = divIdx,
            ClubKey = clubKey,
            DivisionKey = divKey,
            ClubApps = clubApps,
            ClubRating = clubRtg,
            LoanApps = loanApps,
            LoanRating = loanRtg,
            DaysMissed = daysMissed
        });
    }

    // =========================================================================
    // PASSO 2: DETEÇÃO DE LIGAS ATIVAS & PRÉ-FILTRO EM MEMÓRIA (< 5 ms)
    // =========================================================================

    private void RunStep2LeagueClassificationAndFilter()
    {
        // 1. Agrupar clubes por divisão e verificar quais têm jogos reais
        var divClubs = new Dictionary<string, Dictionary<string, (int AppsGe2, int AppsGe4)>>();
        foreach (var r in _stage1Records)
        {
            if (string.IsNullOrEmpty(r.DivisionKey) || string.IsNullOrEmpty(r.ClubKey))
                continue;

            if (!divClubs.TryGetValue(r.DivisionKey, out var clubsMap))
            {
                clubsMap = new Dictionary<string, (int, int)>();
                divClubs[r.DivisionKey] = clubsMap;
            }

            clubsMap.TryGetValue(r.ClubKey, out var counts);
            if (r.ClubApps >= 2) counts.AppsGe2++;
            if (r.ClubApps >= 4) counts.AppsGe4++;
            clubsMap[r.ClubKey] = counts;
        }

        var activeDivisions = new HashSet<string>();
        foreach (var (divKey, clubsMap) in divClubs)
        {
            int totalClubs = clubsMap.Count;
            int activeClubs = 0;
            foreach (var counts in clubsMap.Values)
            {
                if (counts.AppsGe2 >= 5 || counts.AppsGe4 >= 1)
                    activeClubs++;
            }

            float ratio = (float)activeClubs / Math.Max(1, totalClubs);
            if (activeClubs >= 4 && ratio >= 0.40f)
            {
                activeDivisions.Add(divKey);
                _state.ActiveDivisionKeys.Add(divKey);
            }
        }

        // Preserve divisions already confirmed active in this save across end-of-season ClubApps resets.
        foreach (var persistedDiv in _state.ActiveDivisionKeys)
        {
            if (divClubs.ContainsKey(persistedDiv))
                activeDivisions.Add(persistedDiv);
        }

        _activeDivisionsCount = activeDivisions.Count;
        _inactiveDivisionsCount = Math.Max(0, divClubs.Count - activeDivisions.Count);

        // 2. Filtrar candidatos e atualizar minutos em RAM para jogadores de ligas ativas não enviados à Fase 2
        int cyclesPer6Months = Math.Max(1, (int)Math.Round(180.0 / Math.Max(1, _cfg.EvaluationPeriodDays.Value)));
        bool isInactivityWindow = (_state.EvaluationCycleCount % cyclesPer6Months) == 0;
        var uniqueClubSet = new HashSet<int>();
        var seenDivs = new HashSet<int>();
        var seenTeams = new HashSet<int>();
        _pendingDivisionIndices.Clear();
        _pendingTeamIndices.Clear();

        float minStep2Rtg = _cfg.EnablePositionRatingOffsets.Value
            ? Math.Min(_cfg.RawMinRatingFloor.Value, _cfg.IronmanMinRating.Value)
            : (_cfg.EnableWorkloadBonus.Value ? Math.Min(7.05f, _cfg.IronmanMinRating.Value) : 7.05f);
        float minStep2AdjRtg = _cfg.EnableWorkloadBonus.Value
            ? Math.Min(_cfg.MinRatingNearCeiling.Value, _cfg.IronmanMinRating.Value)
            : _cfg.MinRatingNearCeiling.Value;

        foreach (var r in _stage1Records)
        {
            bool isActiveLeague = !string.IsNullOrEmpty(r.DivisionKey) && activeDivisions.Contains(r.DivisionKey);
            bool isOnActiveLoan = r.LoanApps >= 2;
            float effRtg = ComputeEffectiveRating(r.ClubApps, r.ClubRating, r.LoanApps, r.LoanRating);
            bool enqueued = false;

            if (!isActiveLeague && !isOnActiveLoan)
            {
                if (_cfg.AllowMinimalUnloadedInternationalBuff.Value && effRtg >= 7.35f)
                {
                    EnqueueCandidate(r, false, false, effRtg, uniqueClubSet);
                    enqueued = true;
                }
            }
            else
            {
                int effectiveApps = r.LoanClubIndex >= 0 ? Math.Max(r.ClubApps, r.LoanApps) : (r.ClubApps + r.LoanApps);
                int estMinutes = effectiveApps * 75;
                bool passesPosRtgFilter = effRtg >= minStep2Rtg;
                if (passesPosRtgFilter && _cfg.EnablePositionRatingOffsets.Value && _cachedPosOffsets.TryGetValue(r.DbIndex, out float cachedOff))
                {
                    passesPosRtgFilter = effRtg >= _cfg.RawMinRatingFloor.Value && (effRtg + cachedOff) >= minStep2AdjRtg;
                }
                bool growthCandidate = estMinutes >= 225 && passesPosRtgFilter;
                bool injuryCandidate = r.DaysMissed >= _cfg.SevereInjuryDays.Value;
                bool semiAnnualCandidate = isInactivityWindow &&
                                           r.Age >= _cfg.MinAgeForInactivityDecay.Value &&
                                           r.Age <= _cfg.MaxAgeForInactivityDecay.Value &&
                                           ((estMinutes < 300 && effRtg < _cfg.ProtectedSubMinRating.Value) ||
                                            (_cfg.EnableFlopDecay.Value && estMinutes >= 450 && effRtg > 0.1f && effRtg < _cfg.FlopMaxRating.Value + 0.05f));

                if (growthCandidate || injuryCandidate || semiAnnualCandidate)
                {
                    EnqueueCandidate(r, isActiveLeague, isOnActiveLoan, effRtg, uniqueClubSet);
                    if (_cfg.EnableLeagueReputationModifier.Value && r.DivisionIndex >= 0 && !_divisionRepCache.ContainsKey(r.DivisionIndex) && seenDivs.Add(r.DivisionIndex))
                        _pendingDivisionIndices.Enqueue(r.DivisionIndex);
                    enqueued = true;
                }
                else
                {
                    _state.RecordCycleMinutesOnly(r.UniqueId, estMinutes, cyclesPer6Months);
                }
            }

            if (_cfg.EnableStaffReports.Value && TryMatchHumanClubRelation(r, out _))
            {
                var radarSnapshot = new Stage1Candidate
                {
                    Record = r,
                    IsActiveLeague = isActiveLeague,
                    IsOnActiveLoan = isOnActiveLoan,
                    EffectiveRating = effRtg,
                    IsHumanClubRadarOnly = true
                };
                _lastHumanClubCandidates.Add(radarSnapshot);
                if (r.TeamIndex >= 0 && !_teamNameCache.ContainsKey(r.TeamIndex) && seenTeams.Add(r.TeamIndex))
                    _pendingTeamIndices.Enqueue(r.TeamIndex);

                if (!enqueued)
                {
                    _candidateQueue.Enqueue(radarSnapshot);
                }
            }
        }

        foreach (int cIdx in uniqueClubSet)
            _pendingClubIndices.Enqueue(cIdx);

        Plugin.Log.LogInfo($"[DynamicPotential] Step 2 completed: active divisions={_activeDivisionsCount}, inactive={_inactiveDivisionsCount} | Stage 2 candidates={_candidateQueue.Count} (unique clubs={_pendingClubIndices.Count}).");

        _stageStopwatch.Restart();
        if (_cfg.EnableFacilitiesModifier.Value && _pendingClubIndices.Count > 0)
            _phase = ScanPhase.Stage2aFetchClubFacilities;
        else if (_cfg.EnableLeagueReputationModifier.Value && _pendingDivisionIndices.Count > 0)
            _phase = ScanPhase.Stage2aFetchDivisionReputations;
        else if (_pendingTeamIndices.Count > 0)
            _phase = ScanPhase.Stage2aFetchTeamNames;
        else
            _phase = ScanPhase.Stage2bEvaluatePlayers;
    }

    private void EnqueueCandidate(
        Stage1Record r,
        bool isActiveLeague,
        bool isOnActiveLoan,
        float effRtg,
        HashSet<int> uniqueClubSet)
    {
        _candidateQueue.Enqueue(new Stage1Candidate
        {
            Record = r,
            IsActiveLeague = isActiveLeague,
            IsOnActiveLoan = isOnActiveLoan,
            EffectiveRating = effRtg
        });

        if (r.TrainingClubIndex >= 0)
            uniqueClubSet.Add(r.TrainingClubIndex);
    }

    // =========================================================================
    // PASSO 2.5: CACHE DE INSTALAÇÕES POR CLUBE ATIVO (32 CLUB-SLOTS)
    // =========================================================================

    private void OnClubSlotTrainingRating(int slotIdx, TypedValue? tv)
    {
        var cSlot = _clubSlots[slotIdx];
        if (!cSlot.Busy) return;
        cSlot.GotTraining = true;
        cSlot.TrainingVal = ReadInt(tv);
    }

    private void OnClubSlotYouthRating(int slotIdx, TypedValue? tv)
    {
        var cSlot = _clubSlots[slotIdx];
        if (!cSlot.Busy) return;
        cSlot.GotYouth = true;
        cSlot.YouthVal = ReadInt(tv);
    }

    private void TickStage2aClubFacilities()
    {
        int busyCount = 0;

        for (int i = 0; i < ClubSlotCount; i++)
        {
            var cSlot = _clubSlots[i];
            if (cSlot.Busy)
            {
                cSlot.TicksWaiting++;
                bool ready;
                if (cSlot.GotTraining && cSlot.GotYouth)
                {
                    cSlot.SettleTicks++;
                    ready = cSlot.SettleTicks >= 1;
                }
                else
                {
                    ready = cSlot.TicksWaiting >= ClubTimeoutTicks;
                }

                if (!ready)
                {
                    busyCount++;
                    continue;
                }

                int tVal = cSlot.GotTraining ? cSlot.TrainingVal : ReadInt(_bindings!.Get(ref cSlot.TrainingRatingKey));
                int yVal = cSlot.GotYouth ? cSlot.YouthVal : ReadInt(_bindings!.Get(ref cSlot.YouthRatingKey));
                if (tVal is < 1 or > 20) tVal = 0;
                if (yVal is < 1 or > 20) yVal = 0;

                _clubFacilitiesCache[cSlot.ClubIndex] = (tVal, yVal);
                _clubsFetchedCount++;
                if (tVal > 0 || yVal > 0)
                {
                    _clubsValidCount++;
                    _clubsTrainingSum += tVal > 0 ? tVal : 10;
                    _clubsYouthSum += yVal > 0 ? yVal : 10;
                }

                cSlot.Busy = false;
            }

            if (_pendingClubIndices.Count > 0)
            {
                int clubIdx = _pendingClubIndices.Dequeue();
                cSlot.ClubIndex = clubIdx;
                cSlot.Busy = true;
                cSlot.TicksWaiting = 0;
                cSlot.GotTraining = false;
                cSlot.GotYouth = false;
                cSlot.SettleTicks = 0;
                cSlot.TrainingVal = 0;
                cSlot.YouthVal = 0;

                _bindings!.Set(ref cSlot.ClubKey, TypedValue.Create(new ClubReference(clubIdx)), Bindings.SetFlags.ForceUpdateValue);
                busyCount++;
            }
        }

        if (busyCount == 0 && _pendingClubIndices.Count == 0)
        {
            double secs = _stageStopwatch.Elapsed.TotalSeconds;
            float avgT = _clubsValidCount > 0 ? (float)_clubsTrainingSum / _clubsValidCount : 0f;
            float avgY = _clubsValidCount > 0 ? (float)_clubsYouthSum / _clubsValidCount : 0f;
            Plugin.Log.LogInfo($"[DynamicPotential] Stage 2a (Clubs) completed in {secs:F2}s: {_clubsFetchedCount} clubs read (valid={_clubsValidCount}, avg Training={avgT:F1}, Youth={avgY:F1}).");

            _stageStopwatch.Restart();
            if (_cfg.EnableLeagueReputationModifier.Value && _pendingDivisionIndices.Count > 0)
                _phase = ScanPhase.Stage2aFetchDivisionReputations;
            else if (_pendingTeamIndices.Count > 0)
                _phase = ScanPhase.Stage2aFetchTeamNames;
            else
                _phase = ScanPhase.Stage2bEvaluatePlayers;
        }
    }

    private void OnCompSlotReputationReceived(int slotIdx)
    {
        var compSlot = _compSlots[slotIdx];
        if (!compSlot.Busy) return;
        compSlot.GotRep = true;
    }

    private void TickStage2aDivisionReputations()
    {
        int busyCount = 0;

        for (int i = 0; i < CompSlotCount; i++)
        {
            var compSlot = _compSlots[i];
            if (compSlot.Busy)
            {
                compSlot.TicksWaiting++;
                bool ready;
                if (compSlot.GotRep)
                {
                    compSlot.SettleTicks++;
                    ready = compSlot.SettleTicks >= 1;
                }
                else
                {
                    ready = compSlot.TicksWaiting >= ClubTimeoutTicks;
                }

                if (!ready)
                {
                    busyCount++;
                    continue;
                }

                int rawRep = ReadInt(_bindings!.Get(ref compSlot.ReputationKey));
                int rep200 = NormalizeReputation200(rawRep);
                if (rep200 <= 0)
                {
                    float stars = ReadFloat(_bindings.Get(ref compSlot.ReputationStarsKey));
                    if (stars > 0.1f)
                        rep200 = Math.Clamp((int)Math.Round(stars <= 5.0f ? stars * 40f : stars * 20f), 1, 200);
                }

                _divisionRepCache[compSlot.DivisionIndex] = rep200;
                compSlot.Busy = false;
            }

            if (_pendingDivisionIndices.Count > 0)
            {
                int divIdx = _pendingDivisionIndices.Dequeue();
                compSlot.DivisionIndex = divIdx;
                compSlot.Busy = true;
                compSlot.TicksWaiting = 0;
                compSlot.GotRep = false;
                compSlot.SettleTicks = 0;

                _bindings!.Set(ref compSlot.CompKey, TypedValue.Create(new CompReference(divIdx)), Bindings.SetFlags.ForceUpdateValue);
                busyCount++;
            }
        }

        if (busyCount == 0 && _pendingDivisionIndices.Count == 0)
        {
            double secs = _stageStopwatch.Elapsed.TotalSeconds;
            int valid = 0;
            long sum = 0;
            foreach (int rep in _divisionRepCache.Values)
            {
                if (rep > 0) { valid++; sum += rep; }
            }
            float avgRep = valid > 0 ? (float)sum / valid : 0f;
            Plugin.Log.LogInfo($"[DynamicPotential] Stage 2a (Divisions) completed in {secs:F2}s: {_divisionRepCache.Count} divisions cached (valid={valid}, avg Rep={avgRep:F1}/200).");

            _stageStopwatch.Restart();
            _phase = _pendingTeamIndices.Count > 0 ? ScanPhase.Stage2aFetchTeamNames : ScanPhase.Stage2bEvaluatePlayers;
        }
    }

    private static int NormalizeReputation200(int rawRep)
    {
        if (rawRep <= 0) return 0;
        return rawRep > 200 ? Math.Clamp((int)Math.Round(rawRep / 50.0), 1, 200) : Math.Clamp(rawRep, 1, 200);
    }

    private void OnTeamSlotNameReceived(int slotIdx)
    {
        var tSlot = _teamSlots[slotIdx];
        if (!tSlot.Busy) return;
        tSlot.GotName = true;
    }

    private void TickStage2aTeamNames()
    {
        int busyCount = 0;

        for (int i = 0; i < TeamSlotCount; i++)
        {
            var tSlot = _teamSlots[i];
            if (tSlot.Busy)
            {
                tSlot.TicksWaiting++;
                bool ready;
                if (tSlot.GotName)
                {
                    tSlot.SettleTicks++;
                    ready = tSlot.SettleTicks >= 1;
                }
                else
                {
                    ready = tSlot.TicksWaiting >= ClubTimeoutTicks;
                }

                if (!ready)
                {
                    busyCount++;
                    continue;
                }

                string name = CleanPersonName(ReadString(_bindings!.Get(ref tSlot.NameKey)), 0);
                if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Player#", StringComparison.Ordinal))
                    name = CleanPersonName(ReadString(_bindings.Get(ref tSlot.ShortNameKey)), 0);
                if (!string.IsNullOrWhiteSpace(name) && !name.StartsWith("Player#", StringComparison.Ordinal))
                    _teamNameCache[tSlot.TeamIndex] = name;

                tSlot.Busy = false;
            }

            if (_pendingTeamIndices.Count > 0)
            {
                int teamIdx = _pendingTeamIndices.Dequeue();
                tSlot.TeamIndex = teamIdx;
                tSlot.Busy = true;
                tSlot.TicksWaiting = 0;
                tSlot.GotName = false;
                tSlot.SettleTicks = 0;

                _bindings!.Set(ref tSlot.TeamKey, TypedValue.Create(new TeamReference(teamIdx)), Bindings.SetFlags.ForceUpdateValue);
                busyCount++;
            }
        }

        if (busyCount == 0 && _pendingTeamIndices.Count == 0)
        {
            _stageStopwatch.Restart();
            _phase = ScanPhase.Stage2bEvaluatePlayers;
        }
    }

    // =========================================================================
    // PASSO 3: FASE 2b DETALHADA (32 SLOTS, ÂNCORA EM PA + 1 SETTLE TICK)
    // =========================================================================

    private void OnDetailSlotAnchorReceived(int slotIdx)
    {
        var dSlot = _detailSlots[slotIdx];
        if (!dSlot.Busy) return;
        dSlot.AnchorArrived = true;
    }

    private static readonly int[] TargetPpabPath = { 1, 0, 0, 2, 0 };
    private const uint EditorGuidPairId = 0x47756964u; // 'Guid'

    private void OnPaWriteSlotEditorPaReceived(int slotIdx)
    {
        var wSlot = _paWriteSlots[slotIdx];
        if (!wSlot.Busy || wSlot.WaitingWriteFlush || !wSlot.EditorPaReady) return;
        wSlot.EditorPaArrived = true;
    }

    private void StepEditorPaWalker(PaWriteSlot wSlot)
    {
        if (wSlot.EditorPaReady || _bindings == null)
            return;

        if (wSlot.CurrentEditorGuid == 0)
        {
            var edTv = _bindings.Get(ref wSlot.EditorKey);
            if (edTv == null || edTv.IsNull) return;
            if (!edTv.TryGet<EditorReference>(out var edRef) || edRef?.m_id == null) return;
            int guid = GetPairValue(edRef.m_id, EditorGuidPairId);
            if (guid == 0) return;
            if (guid == wSlot.PreviousEditorGuid && wSlot.TicksWaiting < 3) return;
            wSlot.CurrentEditorGuid = guid;
        }

        TypedValue? bestTv = null;
        int bestDepth = wSlot.EditorWalkDepth;

        if (wSlot.EditorWalkDepth == 0)
        {
            ScanListForPpabPrefix(_bindings.Get(ref wSlot.EditorPaSecListKey), wSlot.CurrentEditorGuid, ref bestDepth, ref bestTv);
            if (bestTv == null)
                ScanListForPpabPrefix(_bindings.Get(ref wSlot.EditorAllSecListKey), wSlot.CurrentEditorGuid, ref bestDepth, ref bestTv);
        }
        else
        {
            ScanListForPpabPrefix(_bindings.Get(ref wSlot.EditorWalkSectionsKey), wSlot.CurrentEditorGuid, ref bestDepth, ref bestTv);
            ScanListForPpabPrefix(_bindings.Get(ref wSlot.EditorWalkFieldsKey), wSlot.CurrentEditorGuid, ref bestDepth, ref bestTv);
            ScanListForPpabPrefix(_bindings.Get(ref wSlot.EditorWalkSegSectionsKey), wSlot.CurrentEditorGuid, ref bestDepth, ref bestTv);
        }

        if (bestTv == null || bestDepth <= wSlot.EditorWalkDepth)
            return;

        wSlot.EditorWalkDepth = bestDepth;
        if (bestDepth >= TargetPpabPath.Length)
        {
            wSlot.EditorPaReady = true;
            wSlot.EditorPaArrived = false;
            _bindings.Set(ref wSlot.EditorPaFieldKey, bestTv, Bindings.SetFlags.ForceUpdateValue);
        }
        else
        {
            _bindings.Set(ref wSlot.EditorWalkNodeKey, bestTv, Bindings.SetFlags.ForceUpdateValue);
        }
    }

    private static void ScanListForPpabPrefix(TypedValue? listTv, int expectedGuid, ref int bestDepth, ref TypedValue? bestTv)
    {
        if (listTv == null || listTv.IsNull) return;
        if (!listTv.TryGet<Il2CppSystem.Collections.Generic.List<TypedValue>>(out var list) || list == null) return;
        for (int i = 0; i < list.Count; i++)
        {
            var elem = list[i];
            if (elem == null || elem.IsNull) continue;
            if (!elem.TryGet<EditorFieldReference>(out var efr) || efr?.m_id == null) continue;
            if (GetPairValue(efr.m_id, EditorGuidPairId) != expectedGuid) continue;
            int depth = MatchPpabPrefixDepth(efr.m_id);
            if (depth > bestDepth)
            {
                bestDepth = depth;
                bestTv = elem;
            }
        }
    }

    private static int MatchPpabPrefixDepth(Il2CppSystem.Collections.Generic.List<InteropReference.Pair> pairs)
    {
        // Check contiguous integer keys 0, 1, 2, ... against TargetPpabPath = [1, 0, 0, 2, 0]
        int matched = 0;
        for (int k = 0; k < TargetPpabPath.Length; k++)
        {
            int val = -999999;
            bool found = false;
            for (int i = 0; i < pairs.Count; i++)
            {
                if (pairs[i].m_id == (uint)k)
                {
                    val = pairs[i].m_value;
                    found = true;
                    break;
                }
            }
            if (!found) break;
            if (val != TargetPpabPath[k]) return -1;
            matched = k + 1;
        }
        return matched;
    }

    private static int GetPairValue(Il2CppSystem.Collections.Generic.List<InteropReference.Pair> pairs, uint keyId)
    {
        for (int i = 0; i < pairs.Count; i++)
        {
            if (pairs[i].m_id == keyId)
                return pairs[i].m_value;
        }
        return 0;
    }

    private static string DescribeListPaths(TypedValue? listTv)
    {
        if (listTv == null || listTv.IsNull) return "null";
        if (!listTv.TryGet<Il2CppSystem.Collections.Generic.List<TypedValue>>(out var list) || list == null) return "?";
        var sb = new StringBuilder();
        sb.Append(list.Count).Append(':');
        int limit = Math.Min(list.Count, 8);
        for (int i = 0; i < limit; i++)
        {
            if (i > 0) sb.Append(';');
            var el = list[i];
            if (el != null && !el.IsNull && el.TryGet<EditorFieldReference>(out var efr) && efr?.m_id != null)
            {
                sb.Append('[');
                bool first = true;
                for (uint k = 0; k < 6; k++)
                {
                    bool found = false;
                    int v = 0;
                    for (int j = 0; j < efr.m_id.Count; j++)
                    {
                        if (efr.m_id[j].m_id == k) { v = efr.m_id[j].m_value; found = true; break; }
                    }
                    if (!found) break;
                    if (!first) sb.Append(',');
                    sb.Append(v);
                    first = false;
                }
                sb.Append(']');
            }
            else sb.Append('?');
        }
        return sb.ToString();
    }

    private void TickStage2bDetailedEvaluation()
    {
        int busyCount = 0;

        for (int i = 0; i < DetailSlotCount; i++)
        {
            var dSlot = _detailSlots[i];
            if (dSlot.Busy)
            {
                dSlot.TicksWaiting++;
                bool ready;
                if (dSlot.AnchorArrived)
                {
                    dSlot.SettleTicks++;
                    ready = dSlot.SettleTicks >= 1;
                }
                else
                {
                    ready = dSlot.TicksWaiting >= DetailTimeoutTicks;
                }

                if (!ready)
                {
                    busyCount++;
                    continue;
                }

                if (_isBackfillPass)
                    QueueBackfillWriteFromDetailSlot(dSlot);
                else
                    EvaluateAndQueueDetailSlot(dSlot);

                dSlot.Busy = false;
            }

            if (_candidateQueue.Count > 0)
            {
                var cand = _candidateQueue.Dequeue();
                dSlot.Candidate = cand;
                dSlot.Busy = true;
                dSlot.TicksWaiting = 0;
                dSlot.AnchorArrived = false;
                dSlot.SettleTicks = 0;

                _bindings!.Set(ref dSlot.PersonKey, TypedValue.Create(new PersonReference(cand.Record.DbIndex)), Bindings.SetFlags.ForceUpdateValue);
                busyCount++;
            }
        }

        if (busyCount == 0 && _candidateQueue.Count == 0)
        {
            if (_pendingPaWrites.Count > 0)
            {
                _stageStopwatch.Restart();
                _phase = ScanPhase.Stage2cApplyPaWrites;
                if (!_isBackfillPass)
                    Plugin.Log.LogInfo($"[DynamicPotential] Stage 2b evaluated {_evaluatedPlayers} players in {_cycleStopwatch.Elapsed.TotalSeconds:F2}s. Applying {_pendingPaWrites.Count} verified PA write(s)...");
                return;
            }

            FinishCycleOrBackfill();
        }
    }

    private void TickStage2cApplyPaWrites()
    {
        int busyCount = 0;
        int activeLimit = _isBackfillPass ? BackfillSlotConcurrency : PaWriteSlotCount;

        for (int i = 0; i < PaWriteSlotCount; i++)
        {
            var wSlot = _paWriteSlots[i];
            if (wSlot.Busy)
            {
                if (wSlot.WaitingWriteFlush)
                {
                    wSlot.TicksWaiting++;
                    int personPa = ReadInt(_bindings!.Get(ref wSlot.PersonPaKey));
                    var job = wSlot.Job!;
                    bool confirmed = personPa == job.NewPa;
                    if (!confirmed && wSlot.TicksWaiting < 15)
                    {
                        busyCount++;
                        continue;
                    }

                    int editorPa = confirmed ? job.NewPa : ReadInt(_bindings.Get(ref wSlot.EditorPaValueKey));
                    if (!confirmed && editorPa == job.NewPa)
                        confirmed = true;

                    if (_isBackfillPass)
                    {
                        if (confirmed)
                        {
                            _backfillVerifiedOk++;
                            _pendingBackfill.Remove(job.UniqueId);
                            if (job.IsHumanClub)
                                Plugin.Log.LogInfo($"[DynamicPotential:Backfill:Club] Verified PA: {job.DisplayName} -> {job.NewPa}");
                            else if (_backfillLoggedGlobal < 5)
                            {
                                _backfillLoggedGlobal++;
                                Plugin.Log.LogInfo($"[DynamicPotential:Backfill:Verify] Native PA write confirmed: {job.DisplayName} -> {job.NewPa}");
                            }
                        }
                        else
                        {
                            _backfillVerifiedFail++;
                            if (_backfillVerifiedFail <= 5)
                            {
                                Plugin.Log.LogWarning($"[DynamicPotential:Backfill:Verify] Mismatch for {job.DisplayName}: expected={job.NewPa}, PersonPA={personPa}, EditorPA={editorPa}");
                            }
                            if (_backfillVerifiedFail >= 10 && _backfillVerifiedOk == 0 && _pendingPaWrites.Count > 0)
                            {
                                Plugin.Log.LogWarning("[DynamicPotential:Backfill] First 10 writes failed verification — aborting early and preserving backfill file.");
                                _pendingPaWrites.Clear();
                            }
                        }
                    }
                    else
                    {
                        if (confirmed)
                        {
                            _paWritesConfirmedThisCycle++;
                            if (_verifiedWritesLoggedThisCycle < 3)
                            {
                                _verifiedWritesLoggedThisCycle++;
                                Plugin.Log.LogInfo($"[DynamicPotential:Verify] Native PA write confirmed: {job.DisplayName} -> {job.NewPa}");
                            }
                        }
                        else
                        {
                            _paWritesFailedThisCycle++;
                            _failedNormalCycleWrites.Add(job);
                            if (_paWritesFailedThisCycle <= 5)
                            {
                                Plugin.Log.LogWarning($"[DynamicPotential:Verify] PA write mismatch for {job.DisplayName}: expected={job.NewPa}, PersonPA={personPa}, EditorPA={editorPa}");
                            }
                        }
                    }

                    wSlot.WaitingWriteFlush = false;
                    wSlot.Busy = false;
                }
                else
                {
                    wSlot.TicksWaiting++;
                    if (!wSlot.EditorPaReady)
                        StepEditorPaWalker(wSlot);

                    bool ready;
                    if (wSlot.EditorPaReady && wSlot.EditorPaArrived)
                    {
                        wSlot.SettleTicks++;
                        ready = wSlot.SettleTicks >= 1;
                    }
                    else
                    {
                        ready = wSlot.TicksWaiting >= PaWriteTimeoutTicks;
                    }

                    if (!ready)
                    {
                        busyCount++;
                        continue;
                    }

                    var job = wSlot.Job!;
                    if (!wSlot.EditorPaReady || !wSlot.EditorPaArrived)
                    {
                        var edTv = _bindings!.Get(ref wSlot.EditorKey);
                        bool editorUnavailable = edTv == null || edTv.IsNull;
                        if (!editorUnavailable && job.Retries < 2)
                        {
                            job.Retries++;
                            _pendingPaWrites.Enqueue(job);
                        }
                        else if (editorUnavailable)
                        {
                            if (_paWriteTimeoutsLogged < 3)
                            {
                                _paWriteTimeoutsLogged++;
                                Plugin.Log.LogInfo($"[DynamicPotential:Verify] Skipping uneditable player {job.DisplayName} (UID={job.UniqueId}, Editor=null).");
                            }
                            if (_isBackfillPass)
                            {
                                _backfillSkipped++;
                                _pendingBackfill.Remove(job.UniqueId);
                            }
                        }
                        else
                        {
                            if (_paWriteTimeoutsLogged < 3)
                            {
                                _paWriteTimeoutsLogged++;
                                string edIds = "";
                                if (edTv != null && !edTv.IsNull && edTv.TryGet<EditorReference>(out var er) && er?.m_id != null)
                                {
                                    var sb = new StringBuilder();
                                    for (int pIdx = 0; pIdx < er.m_id.Count; pIdx++)
                                    {
                                        if (pIdx > 0) sb.Append(',');
                                        sb.Append($"0x{er.m_id[pIdx].m_id:X}={er.m_id[pIdx].m_value}");
                                    }
                                    edIds = sb.ToString();
                                }
                                Plugin.Log.LogWarning($"[DynamicPotential:Verify] Editor timeout for {job.DisplayName} (UID={job.UniqueId}): guid={wSlot.CurrentEditorGuid}, depth={wSlot.EditorWalkDepth}, ready={wSlot.EditorPaReady}, edArr={wSlot.EditorPaArrived}, edIds=[{edIds}], paSec={DescribeListPaths(_bindings.Get(ref wSlot.EditorPaSecListKey))}");
                            }

                            if (_isBackfillPass)
                            {
                                _backfillVerifiedFail++;
                            }
                            else
                            {
                                _paWritesFailedThisCycle++;
                                _failedNormalCycleWrites.Add(job);
                            }
                        }
                        wSlot.Busy = false;
                    }
                    else
                    {
                        var editorValKey = wSlot.EditorPaValueKey;
                        _bindings!.Set(ref editorValKey, TypedValue.Create(job.NewPa), Bindings.SetFlags.UpdateHandler);
                        wSlot.WaitingWriteFlush = true;
                        wSlot.TicksWaiting = 0;
                        busyCount++;
                        continue;
                    }
                }
            }

            if (i < activeLimit && _pendingPaWrites.Count > 0)
            {
                var job = _pendingPaWrites.Dequeue();
                wSlot.Job = job;
                wSlot.Busy = true;
                wSlot.WaitingWriteFlush = false;
                wSlot.TicksWaiting = 0;
                wSlot.PreviousEditorGuid = wSlot.CurrentEditorGuid;
                wSlot.CurrentEditorGuid = 0;
                wSlot.EditorWalkDepth = 0;
                wSlot.EditorPaReady = false;
                wSlot.EditorPaArrived = false;
                wSlot.SettleTicks = 0;

                _bindings!.Set(ref wSlot.PersonKey, TypedValue.Create(new PersonReference(job.DbIndex)), Bindings.SetFlags.ForceUpdateValue);
                busyCount++;
            }
        }

        if (busyCount == 0 && _pendingPaWrites.Count == 0)
        {
            FinishCycleOrBackfill();
        }
    }

    private void FinishCycleOrBackfill()
    {
        _phase = ScanPhase.Idle;
        _cycleStopwatch.Stop();

        if (_isBackfillPass)
        {
            FinishBackfillPass();
            return;
        }

        if (_isRadarOnlyRefresh)
        {
            _isRadarOnlyRefresh = false;
            if (_cfg.EnableStaffReports.Value)
            {
                Plugin.ReportStore.SetRadarSnapshot(_currentDateStr, _currentTotalDays, _cycleRadarBuffer, _radarTargetDbIndices);
                Plugin.ReportStore.SetTrainingSnapshot(_cycleTrainingBuffer);
            }
            Plugin.Log.LogInfo($"[DynamicPotential] Club Radar refreshed in {_cycleStopwatch.Elapsed.TotalSeconds:F2}s ({_currentDateStr}, {_radarTargetDbIndices.Count} club players, {_cycleRadarBuffer.Count} flagged, {_cycleTrainingBuffer.Count} prospects).");
            return;
        }

        _state.Save();
        _state.SavePlayerCache(_cachedPlayerDbIndices, _cachedPosOffsets, _highWaterDbIndex, _lastFullRescanCycle);

        if (_cfg.EnableStaffReports.Value)
        {
            var humanIndices = new List<int>(_lastHumanClubCandidates.Count);
            for (int i = 0; i < _lastHumanClubCandidates.Count; i++)
                humanIndices.Add(_lastHumanClubCandidates[i].Record.DbIndex);

            Plugin.ReportStore.SetRadarSnapshot(_currentDateStr, _currentTotalDays, _cycleRadarBuffer, humanIndices);
            Plugin.ReportStore.SetTrainingSnapshot(_cycleTrainingBuffer);
            if (_cycleReportBuffer.Count > 0)
            {
                Plugin.ReportStore.AddCycleEntries(_cycleReportBuffer, _cfg.WriteStaffReportTextFile.Value);
                Plugin.Overlay?.NotifyNewReports(_cycleReportBuffer.Count);
            }
        }

        if (_failedNormalCycleWrites.Count > 0)
        {
            SaveFailedNormalWritesToBackfill();
        }

        Plugin.Log.LogInfo($"[DynamicPotential] <<< Cycle #{_state.EvaluationCycleCount} completed in {_cycleStopwatch.Elapsed.TotalSeconds:F2}s ({_currentDateStr}): evaluated={_evaluatedPlayers}, grown={_grownPlayers}, decayed={_decayedPlayers}, verifiedWrites={_paWritesConfirmedThisCycle}, failedWrites={_paWritesFailedThisCycle}, clubPlayers={_lastHumanClubCandidates.Count}, clubReports={_cycleReportBuffer.Count}, clubRadar={_cycleRadarBuffer.Count}.");
    }

    private void SaveFailedNormalWritesToBackfill()
    {
        try
        {
            string path = _state.GetBackfillFilePath();
            var merged = new Dictionary<int, BackfillEntry>();

            if (File.Exists(path))
            {
                foreach (var rawLine in File.ReadAllLines(path, Encoding.UTF8))
                {
                    var line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith('#')) continue;
                    var parts = line.Split('\t');
                    if (parts.Length < 2) continue;
                    if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int uid) || uid == 0) continue;
                    if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int delta) || delta == 0) continue;
                    int oldPa = parts.Length >= 3 && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) ? p : 0;
                    string name = parts.Length >= 4 ? parts[3].Trim() : "";
                    merged[uid] = new BackfillEntry(uid, delta, oldPa, name);
                }
            }

            foreach (var job in _failedNormalCycleWrites)
            {
                int delta = job.NewPa - job.OldPa;
                if (delta == 0) continue;
                if (merged.TryGetValue(job.UniqueId, out var existing))
                    merged[job.UniqueId] = existing with { NetDelta = existing.NetDelta + delta };
                else
                    merged[job.UniqueId] = new BackfillEntry(job.UniqueId, delta, job.OldPa, job.DisplayName);
            }

            if (merged.Count == 0) return;

            var sb = new StringBuilder();
            sb.AppendLine("# UniqueId\tNetDelta\tOldPA\tName");
            foreach (var entry in merged.Values)
            {
                if (entry.NetDelta != 0)
                    sb.AppendLine($"{entry.UniqueId}\t{entry.NetDelta}\t{entry.ExpectedOldPa}\t{entry.Name}");
            }
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            _autoBackfillAttemptsRemaining = 3;
            Plugin.Log.LogWarning($"[DynamicPotential:Backfill] Saved {_failedNormalCycleWrites.Count} failed write(s) to '{Path.GetFileName(path)}'. Will auto-retry on the next in-game day (or click 'Apply Backfill' in F9 -> Reports).");
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"[DynamicPotential:Backfill] Failed to save failed cycle writes to backfill file: {ex.Message}");
        }
    }

    public bool IsScanInProgress => _phase != ScanPhase.Idle;

    public bool RequestRadarRefresh(bool forceFullDiscovery = false)
    {
        if (_phase != ScanPhase.Idle || !_slotsInitialized)
            return false;

        RefreshHumanClubInfo();
        _radarTargetDbIndices.Clear();
        if (!forceFullDiscovery)
        {
            if (_lastHumanClubCandidates.Count > 0)
            {
                for (int i = 0; i < _lastHumanClubCandidates.Count; i++)
                    _radarTargetDbIndices.Add(_lastHumanClubCandidates[i].Record.DbIndex);
            }
            else
            {
                var persisted = Plugin.ReportStore.GetHumanClubDbIndicesSnapshot();
                if (persisted.Count > 0)
                    _radarTargetDbIndices.AddRange(persisted);
            }
        }

        if (_radarTargetDbIndices.Count == 0)
        {
            // Full club discovery in read-only radar mode (uses player cache + new indices if available, or full DB scan).
            _cacheCursor = 0;
            _nextScanDbIndex = _hasPlayerCache ? _highWaterDbIndex + 1 : 0;
            _consecutiveNullPersons = 0;
            _scannedPersons = 0;
            if (!_hasPlayerCache)
                _highWaterDbIndex = 0;
        }

        _cycleStopwatch.Restart();
        _isRadarOnlyRefresh = true;
        _radarTargetCursor = 0;
        _stage1Records.Clear();
        _cycleRadarBuffer.Clear();
        _cycleTrainingBuffer.Clear();
        _candidateQueue.Clear();

        for (int i = 0; i < PreFilterSlotCount; i++)
            _preSlots[i].Busy = false;

        _phase = ScanPhase.Stage1PreFilter;
        return true;
    }

    public bool TryOpenPlayerProfile(int uniqueId)
    {
        if (uniqueId == 0 || !_uidToDbIndex.TryGetValue(uniqueId, out int dbIdx) || dbIdx < 0)
        {
            Plugin.Log.LogInfo($"[DynamicPotential] Profile navigation unavailable for UID={uniqueId} yet (click Refresh first).");
            return false;
        }

        try
        {
            var tabsModule = Plugin.TabsModule ?? UnityEngine.Object.FindFirstObjectByType<GameWorldTabsAndBookmarksModule>();
            if (tabsModule == null)
            {
                Plugin.Log.LogWarning("[DynamicPotential] GameWorldTabsAndBookmarksModule not found in scene.");
                return false;
            }

            Plugin.TabsModule = tabsModule;
            var evt = new NavigateToSiblingEntityEvent
            {
                SiblingEntity = TypedValue.Create(new PersonReference(dbIdx)),
                SiblingReferenceID = PersonReference.Identifier
            };
            tabsModule.OnNavigateToSiblingEntityEvent(evt);
            return true;
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"[DynamicPotential] Failed to open player profile (UID={uniqueId}, DbIdx={dbIdx}): {ex.Message}");
            return false;
        }
    }

    private void QueueBackfillWriteFromDetailSlot(DetailSlot dSlot)
    {
        var cand = dSlot.Candidate;
        if (cand == null || !_pendingBackfill.TryGetValue(cand.Record.UniqueId, out var bf))
            return;

        int ca = dSlot.PropKeys.TryGetValue("PlayerCurrentAbility", out var caKey) ? ReadInt(_bindings!.Get(ref caKey)) : 0;
        int pa = dSlot.PropKeys.TryGetValue("PlayerPotentialAbility", out var paKey) ? ReadInt(_bindings!.Get(ref paKey)) : 0;
        string name = dSlot.PropKeys.TryGetValue("Name", out var nmKey)
            ? CleanPersonName(ReadString(_bindings!.Get(ref nmKey)), cand.Record.DbIndex)
            : bf.Name;

        if (pa <= 0)
        {
            _backfillSkipped++;
            _pendingBackfill.Remove(cand.Record.UniqueId);
            return;
        }

        int targetPa = Math.Clamp(pa + bf.NetDelta, Math.Max(1, ca), 200);
        if (targetPa == pa)
        {
            _backfillSkipped++;
            _pendingBackfill.Remove(cand.Record.UniqueId);
            return;
        }

        _pendingPaWrites.Enqueue(new PaWriteJob
        {
            DbIndex = cand.Record.DbIndex,
            UniqueId = cand.Record.UniqueId,
            DisplayName = $"{name} ({pa} -> {targetPa}, {bf.NetDelta:+0;-0})",
            OldPa = pa,
            NewPa = targetPa,
            IsHumanClub = TryMatchHumanClubRelation(cand.Record, out _)
        });
    }

    private static string FormatListCount(TypedValue? tv)
    {
        if (tv == null || tv.IsNull) return "null";
        try
        {
            if (tv.TryGet<Il2CppSystem.Collections.Generic.List<TypedValue>>(out var list) && list != null)
                return list.Count.ToString(CultureInfo.InvariantCulture);
        }
        catch { }
        return "?";
    }

    private static string DescribeTypedValue(TypedValue? tv)
    {
        if (tv == null) return "null";
        if (tv.IsNull) return $"Null({tv.DataType?.Name ?? "?"})";
        string dt = tv.DataType?.Name ?? "?";
        string s;
        try { s = tv.AsString() ?? ""; } catch { s = "?"; }
        if (s.Length > 80) s = s.Substring(0, 80) + "...";
        return $"{dt}:'{s}'";
    }

    private void FinishBackfillPass()
    {
        _isBackfillPass = false;
        int notFound = Math.Max(0, _pendingBackfill.Count - _backfillMatchedUids.Count);
        string path = _activeBackfillPath;
        _activeBackfillPath = "";

        if (_backfillVerifiedFail == 0 && _pendingBackfill.Count == 0 && (_backfillVerifiedOk > 0 || _backfillSkipped > 0))
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    string donePath = path + ".done";
                    if (File.Exists(donePath))
                        File.Delete(donePath);
                    File.Move(path, donePath);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[DynamicPotential:Backfill] Applied successfully, but failed to rename '{path}' to .done: {ex.Message}");
            }

            Plugin.Log.LogInfo($"[DynamicPotential:Backfill] Completed in {_cycleStopwatch.Elapsed.TotalSeconds:F2}s: verified={_backfillVerifiedOk}, skipped={_backfillSkipped}, failed=0, notFound={notFound}. Marked .backfill.tsv.done — remember to SAVE your game in FM 27!");
        }
        else if (_backfillVerifiedOk > 0 || _backfillSkipped > 0)
        {
            // Partial success: rewrite backfill file with only remaining unapplied entries so retry never double-applies!
            try
            {
                if (!string.IsNullOrEmpty(path))
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("# UniqueId\tNetDelta\tOldPA\tName");
                    foreach (var rem in _pendingBackfill.Values)
                        sb.AppendLine($"{rem.UniqueId}\t{rem.NetDelta}\t{rem.ExpectedOldPa}\t{rem.Name}");
                    File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[DynamicPotential:Backfill] Failed to update residual backfill file '{path}': {ex.Message}");
            }
            Plugin.Log.LogWarning($"[DynamicPotential:Backfill] Partial completion in {_cycleStopwatch.Elapsed.TotalSeconds:F2}s: verified={_backfillVerifiedOk}, skipped={_backfillSkipped}, failed={_backfillVerifiedFail}, remaining={_pendingBackfill.Count}. Click 'Apply Backfill' again to finish the rest (and SAVE when done).");
        }
        else
        {
            Plugin.Log.LogWarning($"[DynamicPotential:Backfill] Finished with 0 verified writes (skipped={_backfillSkipped}, failed={_backfillVerifiedFail}, notFound={notFound}). Kept '{Path.GetFileName(path)}' intact for retry.");
        }

        _pendingBackfill.Clear();
        _backfillMatchedUids.Clear();
    }

    private void EvaluateAndQueueDetailSlot(DetailSlot dSlot)
    {
        var cand = dSlot.Candidate;
        if (cand == null) return;

        var r = cand.Record;
        if (!cand.IsHumanClubRadarOnly)
            _evaluatedPlayers++;

        TypedValue? GetProp(string name)
        {
            if (dSlot.PropKeys.TryGetValue(name, out var k))
                return _bindings!.Get(ref k);
            return null;
        }

        int ReadAttrVal(Bindings.Key valKey, string fallbackProp)
        {
            int v = ReadInt(_bindings!.Get(ref valKey));
            if (v is >= 1 and <= 20) return v;
            v = ReadInt(GetProp(fallbackProp));
            return v is >= 1 and <= 20 ? v : 0;
        }

        int rawMinutes = ReadFormattedInt(GetProp("Minutes"));
        int starts = Math.Max(0, ReadInt(_bindings!.Get(ref dSlot.StartingAppsKey)));
        int subs = Math.Max(0, ReadInt(_bindings!.Get(ref dSlot.SubAppsKey)));
        int seasonMinutes;
        if (rawMinutes is >= 1 and <= 6500)
        {
            seasonMinutes = rawMinutes;
        }
        else if ((starts + subs) > 0)
        {
            seasonMinutes = starts * 82 + subs * 22;
        }
        else
        {
            int effectiveApps = r.LoanClubIndex >= 0 ? Math.Max(r.ClubApps, r.LoanApps) : (r.ClubApps + r.LoanApps);
            seasonMinutes = effectiveApps * 70;
        }

        int gkAbility = ReadInt(GetProp("AbilityGoalkeeper"));
        string posStr = CleanPersonName(ReadString(GetProp("PositionCombinedString")), 0);
        if (posStr.StartsWith("Player#", StringComparison.Ordinal)) posStr = "";
        bool isGk = gkAbility >= 15 ||
                    posStr.Contains("GK", StringComparison.OrdinalIgnoreCase) ||
                    posStr.Contains("GR", StringComparison.OrdinalIgnoreCase);
        float posRatingOffset = ComputePositionRatingOffset(
            gkAbility,
            ReadInt(GetProp("AbilityCentreBack")),
            ReadInt(GetProp("AbilityDefensiveMidfielder")),
            ReadInt(GetProp("AbilityCentreMidfielder")),
            ReadInt(GetProp("AbilityLeftBack")),
            ReadInt(GetProp("AbilityRightBack")),
            ReadInt(GetProp("AbilityLeftWingBack")),
            ReadInt(GetProp("AbilityRightWingBack")),
            ReadInt(GetProp("AbilityAttackingMidfielder")),
            ReadInt(GetProp("AbilityLeftMidfielder")),
            ReadInt(GetProp("AbilityRightMidfielder")),
            ReadInt(GetProp("AbilityLeftWinger")),
            ReadInt(GetProp("AbilityRightWinger")),
            ReadInt(GetProp("AbilityForward")),
            isGk);
        if (_cfg.EnablePositionRatingOffsets.Value)
            _cachedPosOffsets[r.DbIndex] = posRatingOffset;
        string teamName = "";
        if (r.TeamIndex >= 0 && _teamNameCache.TryGetValue(r.TeamIndex, out var cachedTeamName))
            teamName = cachedTeamName;
        if (string.IsNullOrWhiteSpace(teamName))
            teamName = CleanPersonName(ReadString(_bindings!.Get(ref dSlot.TeamNameKey)), 0);
        if (string.IsNullOrWhiteSpace(teamName) || teamName.StartsWith("Player#", StringComparison.Ordinal))
            teamName = CleanPersonName(ReadString(_bindings!.Get(ref dSlot.TeamShortNameKey)), 0);
        if (teamName.StartsWith("Player#", StringComparison.Ordinal)) teamName = "";

        int trainFac = 0;
        int youthFac = 0;
        if (_cfg.EnableFacilitiesModifier.Value &&
            r.TrainingClubIndex >= 0 &&
            _clubFacilitiesCache.TryGetValue(r.TrainingClubIndex, out var fac))
        {
            trainFac = fac.Training;
            youthFac = fac.Youth;
        }

        int leagueRep = 0;
        if (_cfg.EnableLeagueReputationModifier.Value &&
            r.DivisionIndex >= 0 &&
            _divisionRepCache.TryGetValue(r.DivisionIndex, out int cachedDivRep))
        {
            leagueRep = cachedDivRep;
        }

        var snap = new PlayerSnapshot
        {
            DbIndex = r.DbIndex,
            UniqueId = r.UniqueId,
            Name = CleanPersonName(ReadString(GetProp("Name")), r.DbIndex),
            Age = r.Age,
            IsRetired = ReadBool(GetProp("IsRetired")),
            IsGoalkeeper = isGk,
            PositionRatingOffset = posRatingOffset,
            IsActiveLeague = cand.IsActiveLeague,
            IsOnActiveLoan = cand.IsOnActiveLoan,
            CA = ReadInt(GetProp("PlayerCurrentAbility")),
            PA = ReadInt(GetProp("PlayerPotentialAbility")),
            SeasonMinutes = seasonMinutes,
            AverageRating = cand.EffectiveRating,
            InternationalApps = Math.Max(0, ReadInt(GetProp("InternationalAppearancesThisSeason"))),
            InternationalRating = NormalizeRating(ReadFloat(GetProp("InternationalAverageRatingThisSeason"))),
            Determination = ReadAttrVal(dSlot.DeterminationValKey, "Determination"),
            Ambition = ReadAttrVal(dSlot.AmbitionValKey, "AttributeAmbition"),
            Professionalism = ReadAttrVal(dSlot.ProfessionalismValKey, "AttributeProfessionalism"),
            InjuryProneness = ReadAttrVal(dSlot.InjuryPronenessValKey, "InjuryProneness"),
            IsCurrentlyInjured = ReadBool(GetProp("IsInjured")),
            DaysMissedThisSeason = r.DaysMissed,
            TrainingFacilityRating = trainFac,
            YouthFacilityRating = youthFac,
            LeagueReputation = leagueRep
        };

        int finalPa = snap.PA;
        PlayerHistoryEntry? hist = null;

        if (!cand.IsHumanClubRadarOnly)
        {
            hist = _state.GetOrCreate(r.UniqueId, snap.SeasonMinutes);
            var decision = DynamicPotentialEvaluator.Evaluate(in snap, hist, _cfg, _rng);

            if (decision.Delta != 0)
            {
                bool isHumanClub = TryMatchHumanClubRelation(r, out var relation);
                _pendingPaWrites.Enqueue(new PaWriteJob
                {
                    DbIndex = r.DbIndex,
                    UniqueId = r.UniqueId,
                    DisplayName = snap.Name,
                    OldPa = decision.OldPA,
                    NewPa = decision.NewPA,
                    IsHumanClub = isHumanClub
                });
                finalPa = decision.NewPA;

                if (decision.Delta > 0) _grownPlayers++;
                else _decayedPlayers++;

                if (_cfg.EnableStaffReports.Value && isHumanClub)
                {
                    float effectiveFac = snap.Age <= 19 && snap.YouthFacilityRating > 0
                        ? (snap.TrainingFacilityRating + snap.YouthFacilityRating) * 0.5f
                        : snap.TrainingFacilityRating;

                    _cycleReportBuffer.Add(StaffReportStore.BuildReportEntry(
                        _currentDateStr,
                        _state.EvaluationCycleCount,
                        snap.UniqueId,
                        snap.Name,
                        snap.Age,
                        relation,
                        snap.CA,
                        decision.OldPA,
                        decision.NewPA,
                        snap.AverageRating,
                        snap.SeasonMinutes,
                        snap.DaysMissedThisSeason,
                        effectiveFac,
                        decision.Reason,
                        _assistantManagerName,
                        teamName,
                        posStr));
                }

                RecordAuditChange(in snap, in decision, isHumanClub);
            }
        }
        else
        {
            _state.TryGet(r.UniqueId, out hist);
        }

        if (_cfg.EnableStaffReports.Value && TryMatchHumanClubRelation(r, out var radarRelation))
        {
            var radarSnap = snap;
            radarSnap.PA = finalPa;

            if (DynamicPotentialEvaluator.TryClassifyRadar(in radarSnap, hist, _cfg, out var rStatus, out var rTag, out var rSummary))
            {
                int deltaM = hist != null
                    ? Math.Max(0, radarSnap.SeasonMinutes - hist.LastSeasonMinutes)
                    : Math.Min(radarSnap.SeasonMinutes, 200);

                _cycleRadarBuffer.Add(new ClubRadarEntry
                {
                    UniqueId = radarSnap.UniqueId,
                    PlayerName = radarSnap.Name,
                    Age = radarSnap.Age,
                    Relation = radarRelation,
                    Status = rStatus,
                    Tag = rTag,
                    Summary = rSummary,
                    AvgRating = radarSnap.AverageRating,
                    SeasonMinutes = radarSnap.SeasonMinutes,
                    DeltaMinutes = deltaM,
                    DaysMissed = radarSnap.DaysMissedThisSeason,
                    CA = radarSnap.CA,
                    PA = radarSnap.PA,
                    TeamName = teamName,
                    Position = posStr,
                    LeagueReputation = radarSnap.LeagueReputation,
                    GrowthRemainder = hist?.GrowthRemainder ?? 0f
                });
            }

            if (DynamicPotentialEvaluator.TryClassifyTraining(in radarSnap, hist, _cfg, out var tStatus, out var tTag, out var tSummary, out bool isNearCeiling))
            {
                _cycleTrainingBuffer.Add(new ClubTrainingEntry
                {
                    UniqueId = radarSnap.UniqueId,
                    PlayerName = radarSnap.Name,
                    Age = radarSnap.Age,
                    Relation = radarRelation,
                    Status = tStatus,
                    Tag = tTag,
                    Summary = tSummary,
                    CA = radarSnap.CA,
                    PA = radarSnap.PA,
                    IsNearCeiling = isNearCeiling,
                    Professionalism = radarSnap.Professionalism,
                    Ambition = radarSnap.Ambition,
                    Determination = radarSnap.Determination,
                    SeasonMinutes = radarSnap.SeasonMinutes,
                    DaysMissed = radarSnap.DaysMissedThisSeason,
                    TeamName = teamName,
                    Position = posStr,
                    LeagueReputation = radarSnap.LeagueReputation,
                    GrowthRemainder = hist?.GrowthRemainder ?? 0f
                });
            }
        }

    }

    private bool TryMatchHumanClubRelation(Stage1Record r, out PlayerClubRelation relation)
    {
        relation = PlayerClubRelation.Squad;
        if (_humanClubDbIndex < 0) return false;

        if (r.ClubIndex == _humanClubDbIndex)
        {
            if (r.LoanClubIndex >= 0 && r.LoanClubIndex != _humanClubDbIndex)
            {
                if (!_cfg.IncludeLoanedOutPlayers.Value) return false;
                relation = PlayerClubRelation.LoanedOut;
                return true;
            }

            relation = PlayerClubRelation.Squad;
            return true;
        }

        if (r.LoanClubIndex == _humanClubDbIndex)
        {
            if (!_cfg.IncludeLoanedInPlayers.Value) return false;
            relation = PlayerClubRelation.LoanedIn;
            return true;
        }

        return false;
    }

    private void RecordAuditChange(in PlayerSnapshot p, in EvaluationDecision d, bool isHumanClub)
    {
        if (_cfg.EnableDebugLog.Value && (isHumanClub || _consolePlayerLogsThisCycle < _cfg.MaxConsolePlayerLogsPerCycle.Value))
        {
            if (!isHumanClub)
                _consolePlayerLogsThisCycle++;
            string sign = d.Delta > 0 ? $"+{d.Delta}" : d.Delta.ToString(CultureInfo.InvariantCulture);
            string tag = isHumanClub ? "[DynamicPotential:PA:Club]" : "[DynamicPotential:PA]";
            Plugin.Log.LogInfo($"{tag} {p.Name} ({p.Age}y, UID={p.UniqueId}) | CA={p.CA} | PA {d.OldPA} -> {d.NewPA} ({sign}) | {d.Reason}");
        }

        if (!_cfg.WriteAuditCsv.Value)
            return;

        try
        {
            bool writeHeader = !File.Exists(_auditCsvPath);
            using var sw = new StreamWriter(_auditCsvPath, append: true, Encoding.UTF8);
            if (writeHeader)
                sw.WriteLine("GameDate,UniqueId,Name,Age,CA,OldPA,NewPA,Delta,SeasonMinutes,AvgRating,FacilityRating,Reason");

            string safeName = p.Name.Replace('"', '\'');
            sw.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"\"{_currentDateStr}\",{p.UniqueId},\"{safeName}\",{p.Age},{p.CA},{d.OldPA},{d.NewPA},{d.Delta},{p.SeasonMinutes},{p.AverageRating:F2},{d.EffectiveFacilityRating:F1},\"{d.Reason}\""));
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"[DynamicPotential] Failed to write audit CSV: {ex.Message}");
        }
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private float ComputePositionRatingOffset(
        int gk, int dc, int dm, int mc,
        int dl, int dr, int wbl, int wbr,
        int amc, int ml, int mr, int aml, int amr, int st,
        bool isGkFallback)
    {
        if (!_cfg.EnablePositionRatingOffsets.Value)
            return 0f;

        if (isGkFallback && gk >= 15)
            return _cfg.OffsetGoalkeeper.Value;

        // (Ability, Offset, IsDefOrMidOrFb, IsStriker)
        ReadOnlySpan<(int Ability, float Offset, bool IsDefOrMidOrFb, bool IsStriker)> positions = stackalloc (int, float, bool, bool)[]
        {
            (gk,  _cfg.OffsetGoalkeeper.Value,        true,  false),
            (dc,  _cfg.OffsetCentreBackAndDM.Value,   true,  false),
            (dm,  _cfg.OffsetCentreBackAndDM.Value,   true,  false),
            (mc,  _cfg.OffsetCentralMidfielder.Value, true,  false),
            (dl,  _cfg.OffsetFullBackAndWingBack.Value, true, false),
            (dr,  _cfg.OffsetFullBackAndWingBack.Value, true, false),
            (wbl, _cfg.OffsetFullBackAndWingBack.Value, true, false),
            (wbr, _cfg.OffsetFullBackAndWingBack.Value, true, false),
            (amc, _cfg.OffsetAttackingMidfielder.Value, false, false),
            (ml,  _cfg.OffsetWingerAndWideMid.Value,  false, false),
            (mr,  _cfg.OffsetWingerAndWideMid.Value,  false, false),
            (aml, _cfg.OffsetWingerAndWideMid.Value,  false, false),
            (amr, _cfg.OffsetWingerAndWideMid.Value,  false, false),
            (st,  _cfg.OffsetStriker.Value,           false, true),
        };

        int maxAbility = 0;
        bool hasNatural20 = false;
        for (int i = 0; i < positions.Length; i++)
        {
            int a = positions[i].Ability;
            if (a > maxAbility) maxAbility = a;
            if (a >= 20) hasNatural20 = true;
        }

        if (maxAbility < 10)
            return isGkFallback ? _cfg.OffsetGoalkeeper.Value : 0f;

        int targetThreshold = hasNatural20 ? 20 : maxAbility;

        bool hasNaturalStriker = false;
        bool hasNaturalDefOrMidOrFb = false;
        float maxOffset = float.NegativeInfinity;
        float sumOffset = 0f;
        int count = 0;

        for (int i = 0; i < positions.Length; i++)
        {
            if (positions[i].Ability < targetThreshold)
                continue;

            float off = positions[i].Offset;
            if (off > maxOffset) maxOffset = off;
            sumOffset += off;
            count++;

            if (positions[i].IsStriker) hasNaturalStriker = true;
            if (positions[i].IsDefOrMidOrFb) hasNaturalDefOrMidOrFb = true;
        }

        if (count == 0)
            return 0f;

        // Polivalência híbrida:
        // - Defesas/Médios/Laterais sem ST natural: escolhe o offset mais vantajoso (máximo).
        // - Atacantes (ST natural ou apenas AMC/Extremos/ST): média simples dos offsets naturais.
        if (!hasNaturalStriker && hasNaturalDefOrMidOrFb)
            return maxOffset;

        return sumOffset / count;
    }

    private static string CleanPersonName(string raw, int fallbackIdx)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return $"Player#{fallbackIdx}";

        string cleaned = Regex.Replace(raw, @"[\x00-\x1F]+", " ");
        cleaned = Regex.Replace(cleaned, @"(?<![A-Za-z0-9+/])[A-Za-z0-9+/]{24,}={0,2}(?![A-Za-z0-9+/=])", " ");
        cleaned = Regex.Replace(cleaned, @"^\s*=+\s*", "");
        cleaned = Regex.Replace(cleaned, @"\s{2,}", " ").Trim();
        return string.IsNullOrEmpty(cleaned) ? $"Player#{fallbackIdx}" : cleaned;
    }

    private static string ExtractPackedDateOrHash(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var m = Regex.Match(raw, @"Data1\s*=\s*(-?\d+)");
        if (m.Success) return m.Groups[1].Value;
        if (long.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v))
            return v.ToString(CultureInfo.InvariantCulture);
        return "";
    }

    private static int ReadDbRecordIndex(TypedValue? tv)
    {
        if (tv == null || tv.IsNull) return -1;
        try
        {
            var rec = tv.Get()?.TryCast<DatabaseRecordReference>();
            if (rec != null && rec.Index >= 0) return rec.Index;
        }
        catch { }
        return -1;
    }

    private static float ComputeEffectiveRating(int clubApps, float clubRtg, int loanApps, float loanRtg)
    {
        if (clubApps > 0 && clubRtg > 0f && loanApps > 0 && loanRtg > 0f)
            return (clubApps * clubRtg + loanApps * loanRtg) / (clubApps + loanApps);
        if (loanApps > 0 && loanRtg > 0f)
            return loanRtg;
        return clubRtg;
    }

    private static float NormalizeRating(float r)
    {
        if (r <= 0f) return 0f;
        if (r > 20f) return r / 100f;
        return r;
    }

    private static bool TryDecodeGameDate(TypedValue? tv, out System.DateTime result)
    {
        result = default;
        string s = ReadString(tv);
        if (string.IsNullOrEmpty(s))
            return false;

        long raw;
        if (!long.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out raw))
        {
            var m = Regex.Match(s, @"Data1\s*=\s*(-?\d+)");
            if (!m.Success || !long.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out raw))
                return false;
        }

        uint packed = unchecked((uint)raw);
        int year = (int)(packed >> 17);
        int dayOfYear = (int)((packed >> 8) & 0x1FF);
        if (year < 1900 || year > 2500 || dayOfYear < 1 || dayOfYear > 366)
            return false;

        try
        {
            result = new System.DateTime(year, 1, 1).AddDays(dayOfYear - 1);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string ReadString(TypedValue? tv)
    {
        if (tv == null || tv.IsNull) return "";
        try { return tv.AsString() ?? ""; } catch { return ""; }
    }

    private static int ReadFormattedInt(TypedValue? tv)
    {
        int direct = ReadInt(tv);
        if (direct > 0) return direct;
        string s = ReadString(tv);
        if (string.IsNullOrWhiteSpace(s)) return 0;
        var digits = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (char.IsDigit(s[i]))
                digits.Append(s[i]);
        }
        return digits.Length > 0 && int.TryParse(digits.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : 0;
    }

    private static int ReadInt(TypedValue? tv)
    {
        if (tv == null || tv.IsNull) return 0;
        try
        {
            if (tv.TryGet<int>(out int iv)) return iv;
            if (tv.TryGet<float>(out float fv)) return (int)Math.Round(fv);
        }
        catch { }

        string s = ReadString(tv);
        if (string.IsNullOrEmpty(s)) return 0;
        if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) return v;
        if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) return (int)Math.Round(f);
        return 0;
    }

    private static float ReadFloat(TypedValue? tv)
    {
        string s = ReadString(tv).Replace(',', '.');
        if (string.IsNullOrEmpty(s)) return 0f;
        return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : 0f;
    }

    private static bool ReadBool(TypedValue? tv)
    {
        string s = ReadString(tv);
        if (string.IsNullOrEmpty(s)) return false;
        if (bool.TryParse(s, out bool b)) return b;
        return s == "1";
    }

    private static int ParseDurationDays(TypedValue? tv)
    {
        string s = ReadString(tv).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(s)) return 0;
        if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int exactDays))
            return Math.Max(0, exactDays);

        var m = Regex.Match(s, @"(\d+)");
        if (!m.Success || !int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num))
            return 0;

        if (s.Contains("month") || s.Contains("mes") || s.Contains("mês"))
            return num * 30;
        if (s.Contains("week") || s.Contains("sem"))
            return num * 7;
        return num;
    }
}
