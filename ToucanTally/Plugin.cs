using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using ToucanTally.Events;
using ToucanTally.Hooks;
using ToucanTally.Rendering;
using ToucanTally.Windows;

namespace ToucanTally;

/**
 * 
  _______                       _______    _ _        
 |__   __|                     |__   __|  | | |       
    | | ___  _   _  ___ __ _ _ __ | | __ _| | |_   _  
    | |/ _ \| | | |/ __/ _` | '_ \| |/ _` | | | | | | 
    | | (_) | |_| | (_| (_| | | | | | (_| | | | |_| | 
    |_|\___/ \__,_|\___\__,_|_| |_|_|\__,_|_|_|\__, | 
                                                __/ | 
                                               |___/  
 * 
                          _,---._      __,...-----...___
                      _,-:::,,--.`,--''                 `'--._
                    ,':::::/((##)):                           `-.
                  ,':.::::/  `--' :         _____.....______ (:::\
                 /:::::::/        :__,.-''''..- - - - --  -- .`_-:\
                /:,:::.::|        ::.          ____....-----.....`.
               /,:::::::/          ::::__.--'''
               |:::::::|           _:'
               |:.:::::|         ,'
               |:::::::|         |
              /::::.:::|         |
         __,-'::.::::::|         |
  _,.--''::::_::::::::::\        |
''::_::,:--''  `'--.:::::\       ;
-'''::::::::::::::::\:::::`.     ;
:::::::::::::::::::::|:.::::`-..-
::;::::::::::::::::::|::::::::::/
:/::::::/::::::;:::::|::::.::::/
(::::::/::::::/::::::):.::::::'
:`:__,;::::::;:::::,':::::::'
,-':::`.__,-'::::,'::::::-'
:::::,-'::::::,-':::_:-'
_,-':::::::,-'::_:-'
     ::::,-_:--''
::,::--''
 *
 * Toucan Tally
 *
 * Created by Astraea
 * Requested by Nihal
 * Extended fork maintained by BahamutxD\n * Cheers to the Toucan Team
 *
 */
public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider GameInteropProvider { get; private set; } = null!;
    [PluginService] internal static IFlyTextGui FlyTextGui { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IGameConfig GameConfig { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;

    private const string CommandName = "/toucanex";

    public Configuration Configuration { get; private set; }

    public readonly WindowSystem WindowSystem = new("ToucanTallyExtended");

    internal EventLog EventLog { get; }
    internal Names Names { get; }
    internal StatusMemory StatusMemory { get; }
    internal HealMemory HealMemory { get; }
    internal HpTracker HpTracker { get; }
    internal ShieldTracker ShieldTracker { get; }
    internal TickMemory TickMemory { get; } = new();
    internal EventBuilder EventBuilder { get; }
    internal Overlay Overlay { get; }
    internal GameSettings GameSettings { get; }
    internal ScreenLogHook ScreenLogHook { get; }
    internal ActionEffectHook ActionEffectHook { get; }
    internal ActorControlHook ActorControlHook { get; }
    internal FlyTextHook FlyTextHook { get; }
    internal PeriodicObserver PeriodicObserver { get; }

    private ConfigWindow ConfigWindow { get; init; }
    private DebugWindow DebugWindow { get; init; }

    public Plugin()
    {
        var existing = PluginInterface.GetPluginConfig() as Configuration;
        Configuration = existing ?? ConfigurationMigration.TryImport() ?? new Configuration();
        Configuration.EnsureDefaults();
        if (existing == null) SaveConfiguration();

        EventLog = new EventLog(this);
        Names = new Names();
        StatusMemory = new StatusMemory();
        HealMemory = new HealMemory();
        HpTracker = new HpTracker();
        EventBuilder = new EventBuilder(Names, StatusMemory, HealMemory, HpTracker, TickMemory)
        {
            Trace = message => EventLog.Add("Tick", message),
            TraceEnabled = () => EventLog.Enabled,
        };
        EventBuilder.BuffIcons = () => Configuration.BuffIcons;
        Overlay = new Overlay(this);
        ShieldTracker = new ShieldTracker(this);
        GameSettings = new GameSettings(EventLog);
        PeriodicObserver = new PeriodicObserver(this);
        ScreenLogHook = new ScreenLogHook(this);
        ActionEffectHook = new ActionEffectHook(this);
        ActorControlHook = new ActorControlHook(this);
        FlyTextHook = new FlyTextHook(this);

        Actors.ClearOwnership();
        // Both event paths are installed before selecting a saved authority.
        PeriodicObserver.SetGrouped(Configuration.UseGroupedDots);
        PeriodicObserver.SetGroupedHot(Configuration.UseGroupedHots);
        ClientState.TerritoryChanged += OnTerritoryChanged;
        ClientState.InstanceChanged += OnTerritoryChanged;
        ClientState.Login += ClearActorCorrelations;
        ClientState.Logout += OnLogout;

        ConfigWindow = new ConfigWindow(this);
        DebugWindow = new DebugWindow(this);
        WindowSystem.AddWindow(ConfigWindow);
        WindowSystem.AddWindow(DebugWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open ToucanTally Extended settings. '/toucanex move' toggles area placement, '/toucanex debug' opens the debug window.",
        });

        PluginInterface.UiBuilder.Draw += WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleConfigUi;
        PluginInterface.UiBuilder.OpenMainUi += ToggleConfigUi;

        Log.Information("ToucanTally Extended loaded. Hooks: kind={0} message={1} entry={2} actionEffect={3}",
            ScreenLogHook.KindHookState, ScreenLogHook.MessageHookState, ScreenLogHook.EntryHookState, ActionEffectHook.HookState);
    }

    public void Dispose()
    {
        ClientState.TerritoryChanged -= OnTerritoryChanged;
        ClientState.InstanceChanged -= OnTerritoryChanged;
        ClientState.Login -= ClearActorCorrelations;
        ClientState.Logout -= OnLogout;
        PluginInterface.UiBuilder.Draw -= WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleConfigUi;

        WindowSystem.RemoveAllWindows();
        CommandManager.RemoveHandler(CommandName);

        PeriodicObserver.Dispose();
        FlyTextHook.Dispose();
        ActorControlHook.Dispose();
        ActionEffectHook.Dispose();
        ScreenLogHook.Dispose();
        StopCorrelationCapture();
        ClearActorCorrelations();
        GameSettings.Dispose();
        ShieldTracker.Dispose();
        HpTracker.Dispose();
        Overlay.Dispose();
    }

    internal bool CorrelationCaptureArmed { get; private set; }

    internal void ArmCorrelationCapture() => CorrelationCaptureArmed = true;

    internal void StopCorrelationCapture()
    {
        CorrelationCaptureArmed = false;
        EventBuilder.Casts.Capture = null;
        TickMemory.Capture = null;
        HealMemory.Capture = null;
        EventLog.EndCorrelation();
    }

    private void OnTerritoryChanged(uint _) => ClearActorCorrelations();
    private void OnLogout(int type, int code) => ClearActorCorrelations();

    // Entity IDs and pending packet correlations must not carry over to another zone or character.
    private void ClearActorCorrelations()
    {
        // Clear zone-specific state, but retain the already selected authority.
        Overlay.InvalidateWorldTargets();
        PeriodicObserver.Invalidate(keepAuthority: true);
        var startCapture = CorrelationCaptureArmed && EventLog.Enabled;
        StopCorrelationCapture();
        Actors.ClearOwnership();
        EventBuilder.ClearCorrelations();
        TickMemory.Clear();
        HealMemory.Clear();
        StatusMemory.Clear();
        HpTracker.Clear();
        ShieldTracker.Clear();
        if (startCapture)
        {
            EventLog.BeginCorrelation();
            if (EventLog.CorrelationActive)
            {
                EventBuilder.Casts.Capture = EventLog.RecordCorrelation;
                TickMemory.Capture = EventLog.RecordCorrelation;
                HealMemory.Capture = EventLog.RecordCorrelation;
            }
        }
    }

    public void SaveConfiguration()
    {
        PluginInterface.SavePluginConfig(Configuration);
    }

    public void ResetConfiguration()
    {
        PeriodicObserver.Invalidate();
        Configuration = new Configuration();
        Configuration.EnsureDefaults();
        Overlay.Clear();
        SaveConfiguration();
    }

    public void ToggleConfigUi() => ConfigWindow.Toggle();

    private void OnCommand(string command, string args)
    {
        switch (args.Trim().ToLowerInvariant())
        {
            case "debug":
                DebugWindow.Toggle();
                break;
            case "move":
                Overlay.MoveMode = !Overlay.MoveMode;
                break;
            default:
                ConfigWindow.Toggle();
                break;
        }
    }
}
