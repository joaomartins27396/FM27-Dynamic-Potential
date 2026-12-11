using System.Text;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using FM.GamePlugin;
using FM.UI;
using HarmonyLib;
using SI.Bindable;
using SI.Bindable.Reference.Core;
using SI.Core;
using UnityEngine.UIElements;

namespace FM27DynamicPotential;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public class Plugin : BasePlugin
{
    public const string PluginGuid = "com.fm27.dynamicpotential";
    public const string PluginName = "FM27 Dynamic Potential";
    public const string PluginVersion = "0.2.5";

    internal static new ManualLogSource Log = null!;
    internal static Plugin Instance = null!;
    internal static GameInteropSubsystem? InteropSubsystem;
    internal static InteropDataHandler? DataHandler;
    internal static GameWorldTabsAndBookmarksModule? TabsModule;

    internal static ModConfig ModCfg = null!;
    internal static SaveStateTracker StateTracker = null!;
    internal static StaffReportStore ReportStore = null!;
    internal static StaffReportOverlay? Overlay;
    internal static InteropBridge Bridge = null!;

    private static bool _discoveryDumped;

    public override void Load()
    {
        Instance = this;
        Log = base.Log;

        ModCfg = new ModConfig(Config);
        StateTracker = new SaveStateTracker(Paths.BepInExRootPath);
        ReportStore = new StaffReportStore(Paths.BepInExRootPath);
        Bridge = new InteropBridge(ModCfg, StateTracker, Paths.BepInExRootPath);

        if (!ModCfg.EnableMod.Value)
        {
            Log.LogInfo($"{PluginName} is disabled in configuration.");
            return;
        }

        var harmony = new Harmony(PluginGuid);
        harmony.PatchAll(typeof(InteropHooks));

        Overlay = AddComponent<StaffReportOverlay>();

        Log.LogInfo($"{PluginName} v{PluginVersion} loaded successfully.");
    }

    internal static void TryDumpDiscovery()
    {
        if (_discoveryDumped || !ModCfg.DumpDiscoveryOnBoot.Value)
            return;

        _discoveryDumped = true;
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# FM27 Dynamic Potential - Property Discovery ({System.DateTime.UtcNow:O})");
            sb.AppendLine();

            DumpReferenceProperties(sb, "PersonReference", props => PersonReference.GetPropertiesInternal(props), id => PersonReference.GetPropertyTypeInternal(id).ToString(), id => PersonReference.GetPropertyDescriptionInternal(id));
            DumpReferenceProperties(sb, "IPlayerReference", props => IPlayerReference.GetPropertiesInternal(props), id => IPlayerReference.GetPropertyTypeInternal(id).ToString(), id => IPlayerReference.GetPropertyDescriptionInternal(id));
            DumpReferenceProperties(sb, "GameReference", props => GameReference.GetPropertiesInternal(props), id => GameReference.GetPropertyTypeInternal(id).ToString(), id => GameReference.GetPropertyDescriptionInternal(id));

            var outPath = Path.Combine(Paths.BepInExRootPath, "FM27DynamicPotential_Discovery.txt");
            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
            Log.LogInfo($"Property discovery exported to: {outPath}");
        }
        catch (Exception ex)
        {
            Log.LogError($"Failed to export property discovery: {ex}");
        }
    }

    private static void DumpReferenceProperties(
        StringBuilder sb,
        string refName,
        Action<Il2CppSystem.Collections.Generic.List<PropertyID>> getProps,
        Func<uint, string> getKind,
        Func<uint, string> getDesc)
    {
        sb.AppendLine($"## {refName}");
        var list = new Il2CppSystem.Collections.Generic.List<PropertyID>();
        getProps(list);
        sb.AppendLine($"Count: {list.Count}");

        for (int i = 0; i < list.Count; i++)
        {
            var prop = list[i];
            uint id = prop.ID;
            string name = IdentifierUtils.GetName(prop) ?? "<null>";
            string kind = "?";
            string desc = "";
            try { kind = getKind(id); } catch { }
            try { desc = getDesc(id) ?? ""; } catch { }
            sb.AppendLine($"  {id} | {name} | {kind} | {desc}");
        }
        sb.AppendLine();
    }
}

[HarmonyPatch]
internal static class InteropHooks
{
    [HarmonyPatch(typeof(GameInteropSubsystem), nameof(GameInteropSubsystem.Initialise))]
    [HarmonyPostfix]
    private static void OnInteropInitialise(GameInteropSubsystem __instance)
    {
        Plugin.InteropSubsystem = __instance;
        Plugin.Log.LogInfo("GameInteropSubsystem.Initialise captured.");
        Plugin.TryDumpDiscovery();
    }

    private static int _lastTickFrame = -1;

    [HarmonyPatch(typeof(GameInteropSubsystem), nameof(GameInteropSubsystem.ProcessReplies))]
    [HarmonyPostfix]
    private static void OnInteropTick()
    {
        int frame = UnityEngine.Time.frameCount;
        if (frame == _lastTickFrame)
            return;
        _lastTickFrame = frame;
        Plugin.Bridge.OnSubsystemTick();
    }

    [HarmonyPatch(typeof(InteropDataHandler), nameof(InteropDataHandler.OpenChannel))]
    [HarmonyPostfix]
    private static void OnDataHandlerOpenChannel(InteropDataHandler __instance)
    {
        if (Plugin.DataHandler == null)
        {
            Plugin.DataHandler = __instance;
            Plugin.Log.LogInfo("InteropDataHandler captured.");
        }
    }

    [HarmonyPatch(typeof(PanelEventHandler), nameof(PanelEventHandler.OnPointerDown))]
    [HarmonyPrefix]
    private static bool BlockUnderlyingPointerDown() => Plugin.Overlay == null || !Plugin.Overlay.IsPointerOverOverlay();

    [HarmonyPatch(typeof(PanelEventHandler), nameof(PanelEventHandler.OnPointerUp))]
    [HarmonyPrefix]
    private static bool BlockUnderlyingPointerUp() => Plugin.Overlay == null || !Plugin.Overlay.IsPointerOverOverlay();

    [HarmonyPatch(typeof(PanelEventHandler), nameof(PanelEventHandler.OnPointerClick))]
    [HarmonyPrefix]
    private static bool BlockUnderlyingPointerClick() => Plugin.Overlay == null || !Plugin.Overlay.IsPointerOverOverlay();

    [HarmonyPatch(typeof(PanelEventHandler), nameof(PanelEventHandler.OnScroll))]
    [HarmonyPrefix]
    private static bool BlockUnderlyingScroll() => Plugin.Overlay == null || !Plugin.Overlay.IsPointerOverOverlay();

    [HarmonyPatch(typeof(Bindings), nameof(Bindings.SetInternal))]
    [HarmonyPostfix]
    private static void OnBindingsSetInternal(ref Bindings.Key key, TypedValue value, Bindings.SetFlags flags)
    {
        Plugin.Bridge.OnBindingsSetInternalPostfix(key.m_key, value, flags);
    }

    [HarmonyPatch(typeof(GameReceiver), nameof(GameReceiver.SendEvent))]
    [HarmonyPostfix]
    private static void OnReceiverSendEvent(uint eventID)
    {
        if (eventID == (uint)InteropEventIDs.EventFmxLoadedSaveGame ||
            eventID == (uint)InteropEventIDs.EventFmxNewGameCreated)
        {
            Plugin.Bridge.ResetOnSaveLoad();
        }
        else if (eventID == (uint)InteropEventIDs.EventFmxDateChange)
        {
            Plugin.Bridge.OnDateChangedEvent();
        }
    }

    [HarmonyPatch(typeof(GameWorldTabsAndBookmarksModule), nameof(GameWorldTabsAndBookmarksModule.Init))]
    [HarmonyPostfix]
    private static void OnTabsModuleInit(GameWorldTabsAndBookmarksModule __instance)
    {
        Plugin.TabsModule = __instance;
    }
}
