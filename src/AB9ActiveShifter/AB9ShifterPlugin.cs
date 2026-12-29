using System;
using System.ComponentModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AB9ActiveShifter.Core;
using AB9ActiveShifter.Effects;
using AB9ActiveShifter.Updates;
using GameReaderCommon;
using SimHub.Plugins;

namespace AB9ActiveShifter
{
    /// <summary>
    /// SimHub entry point. Turns a MOZA AB9 in flight mode into an H-pattern shifter with a
    /// real 7+R gate, including the push-through lockout that the base's own shifter mode
    /// does not provide, and publishes the selected gear through vJoy or Control Mapper roles.
    /// </summary>
    [PluginDescription("Renders an H-pattern, sequential or PRND shift gate in force feedback on an AB9 flight base, plays telemetry effects through the lever, and outputs the selected gear through vJoy or native SimHub Control Mapper roles. Unofficial third-party plugin, not affiliated with MOZA. Drives a 12 Nm device - see the Setup tab.")]
    [PluginAuthor("Gugic")]
    [PluginName("AB9 Active Shifter")]
    public partial class AB9ShifterPlugin : IPlugin, IDataPlugin, IWPFSettingsV2, IReusable
    {
        private const string SettingsKey = "GeneralSettings";

        /// <summary>
        /// The engine outlives the plugin object: SimHub rebuilds plugins at game change,
        /// and dropping force feedback every time the user switches game would be wrong.
        /// </summary>
        private static ShifterEngine _engine;
        private static UpdateService _updates;
        private static NativeEffectsService _nativeEffects;
        private readonly ScsShiftTelemetryReader _shiftTelemetryReader = new ScsShiftTelemetryReader();
        private readonly string _floatSessionId = Guid.NewGuid().ToString("N");
        private int _floatSession;
        public NativeEffectsService Effects { get { return _nativeEffects; } }

        private static readonly object EngineSync = new object();
        private bool _processExitHooked;

        /// <summary>Last car-model telemetry value seen, so auto-switch acts on a change, not every tick.</summary>
        private volatile string _lastCarModel;
        private volatile string _pendingCarModel;
        private volatile string _pendingGame;
        private volatile string _currentGame;
        private bool _vehicleContextActive;
        private bool _vehicleTuneSaved;
        private bool _vehicleTuneDirty;
        private readonly System.Collections.Generic.Dictionary<string, ShifterSettings> _unsavedVehicleDrafts =
            new System.Collections.Generic.Dictionary<string, ShifterSettings>(StringComparer.OrdinalIgnoreCase);

        public bool VehicleTuneDirty { get { return _vehicleTuneDirty; } }
        public string CurrentGame { get { return _currentGame; } }
        public bool VehicleTuneSaved { get { return _vehicleTuneSaved; } }
        public string CurrentVehicleLabel
        {
            get { return string.IsNullOrWhiteSpace(_lastCarModel) ? "No vehicle detected" :
                (string.IsNullOrWhiteSpace(_currentGame) ? _lastCarModel : _lastCarModel + " — " + _currentGame); }
        }
        /// <summary>
        /// Retained for compatibility with the settings page lifecycle. Vehicle discovery now
        /// runs independently so the recent list is populated even when the page is closed.
        /// </summary>
        private volatile bool _watchingCarModel;

        /// <summary>Told by the settings page when it appears and disappears.</summary>
        public void WatchCarModel(bool watching)
        {
            _watchingCarModel = watching;
        }

        /// <summary>
        /// The most recent car-model value seen, for the Setup tab's vehicle association controls. Written from <see cref="DataUpdate"/> (SimHub's data thread), read
        /// from the UI thread - a single writer and a plain reference read/write needs no lock,
        /// and a stale read for a moment is harmless for a display value.
        /// </summary>
        public string LastCarModel { get { return _lastCarModel; } }

        public ShifterSettings Settings { get; private set; }

        /// <summary>Every profile plus which one is live. What actually gets persisted.</summary>
        public ProfileStore Store { get; private set; }

        /// <summary>Raised after the active profile changes, so the UI can rebind.</summary>
        public event Action ProfileChanged;

        public PluginManager PluginManager { get; set; }

        public string LeftMenuTitle { get { return "AB9 Shifter"; } }

        public ImageSource PictureIcon
        {
            get
            {
                try
                {
                    return new BitmapImage(
                        new Uri("pack://application:,,,/AB9ActiveShifter;component/Resources/menuicon.png"));
                }
                catch
                {
                    return null;
                }
            }
        }

        public static ShifterEngine Engine { get { return _engine; } }
        public UpdateService Updates { get { return _updates; } }

        public void Init(PluginManager pluginManager)
        {
            StartNativeSettingsUpdates();
            PluginManager = pluginManager;
            Log.Info("Init (plugin instance created).");

            // The factory runs only when there is nothing saved, which is the signal that this is
            // a first start: take the shipped profiles and write them out below, so from the next
            // start they are ordinary saved settings with no special case anywhere.
            //
            // Nothing is riding on that being true, deliberately. The write below saves whatever
            // Store ends up holding after the file has been read, so if SimHub ever called this
            // factory on a start that did have settings, the worst it could do is rewrite the
            // settings that were just loaded. It can never put the shipped tuning over a user's.
            bool firstStart = false;
            Store = this.ReadCommonSettings<ProfileStore>(SettingsKey, () =>
            {
                firstStart = true;
                return DefaultProfiles.Create();
            });
            if (Store == null) Store = new ProfileStore();

            if (Store.FindActive() == null)
            {
                // A settings file from before profiles existed: it deserialises into an empty
                // store, so re-read it as the flat settings it was and carry every tuned dial
                // into the first profile. A fresh install never lands here - the factory above
                // already gave it profiles.
                ShifterSettings legacy =
                    this.ReadCommonSettings<ShifterSettings>(SettingsKey, () => new ShifterSettings());

                Store.Profiles = new System.Collections.Generic.List<ShifterProfile>
                {
                    new ShifterProfile { Name = "Default", Settings = legacy ?? new ShifterSettings() }
                };
                Store.ActiveProfile = "Default";
                Log.Info("Settings migrated into profile 'Default'.");
            }

            // The shipped presets, rebuilt on every start rather than only on the first. They are
            // the fixed starting points a tune is measured against, so they have to be present and
            // current whatever the file says - a user who never sees a first start still gets them,
            // and a retune of one that shipped earlier reaches an install that already exists.
            //
            // This cannot disturb anything tuned here: presets carry a reserved prefix no local
            // profile is allowed to hold, so there is no name for the two to collide on and nothing
            // to migrate. Everything already in the file stays exactly as it is.
            Store.EnsurePresets(DefaultProfiles.Presets());
            Store.MigrateOperatingMode();

            ShifterProfile active = Store.FindActive();
            Store.ActiveProfile = active.Name;
            Settings = active.Settings;

            // The live switches belong to the session, not to a profile. A settings file written
            // before that was true has no value here, so adopt whatever the profile that happens
            // to be active says - which is exactly what used to decide it - and from then on the
            // store is the authority and activating a profile can never change it.
            if (!Store.SessionEnabled.HasValue) Store.SessionEnabled = Settings.Enabled;
            if (!Store.SessionFreeStick.HasValue) Store.SessionFreeStick = Settings.FreeStick;

            Settings.ApplyLiveSwitches(Store.SessionEnabled, Store.SessionFreeStick);

            // What this rig measured and what it is plugged into, adopted the same way and for the
            // same reason. A file written before the store carried them has the answer on whichever
            // profile was last active, which is where it always used to live.
            if (Store.Machine == null) Store.Machine = SettingsCloner.Clone(Settings);
            else ProfileTransfer.CopyMachineFacts(Store.Machine, Settings);

            if (firstStart)
            {
                // Write them out now rather than waiting for shutdown, so the file exists from
                // the first run and a crash before then cannot cost the user their starting
                // point. Forces are off and the polarity cap is on, as the defaults say.
                Log.Info("No saved settings; installed the shipped profiles and made '" +
                         Store.ActiveProfile + "' active.");
                SaveStore();
            }

            lock (EngineSync)
            {
                if (_engine == null)
                {
                    _engine = new ShifterEngine(cfg => cfg.OutputMode == GearOutputMode.ControlMapper
                        ? (Output.IGearOutput)new Output.ControlMapperGearOutput(
                            new Output.SimHubControlMapperRoles(pluginManager), GearOutputConfig.RolesForPattern(cfg.ControlMapperRoles, cfg.Pattern),
                            cfg.Pattern != GatePattern.Sequential && cfg.Pattern != GatePattern.Prnd && cfg.Pattern != GatePattern.Handbrake,
                            cfg.Pattern == GatePattern.Handbrake)
                        : cfg.OutputMode == GearOutputMode.LinuxUdp
                            ? (Output.IGearOutput)new Output.LinuxUdpGearOutput(cfg.LinuxUdpAddress, cfg.LinuxUdpPort)
                            : new Output.VJoyGearOutput(cfg.VJoyDeviceId, cfg.Pattern == GatePattern.Handbrake));
                    Log.Info("FFB engine created.");
                }
            }

            _engine.GearChanged -= OnGearChanged;
            _engine.GearChanged += OnGearChanged;

            _engine.LockoutEngagedChanged -= OnLockoutEngagedChanged;
            _engine.LockoutEngagedChanged += OnLockoutEngagedChanged;

            _engine.CalibrationCompleted -= OnCalibrationCompleted;
            _engine.CalibrationCompleted += OnCalibrationCompleted;

            _engine.CalibrationFinished -= OnCalibrationFinished;
            _engine.CalibrationFinished += OnCalibrationFinished;

            _engine.BaseCheckNeeded -= OnBaseCheckNeeded;
            _engine.BaseCheckNeeded += OnBaseCheckNeeded;

            _engine.PedalCaptureCompleted -= OnPedalCaptureCompleted;
            _engine.PedalCaptureCompleted += OnPedalCaptureCompleted;

            Settings.PropertyChanged -= OnSettingsChanged;
            Settings.PropertyChanged += OnSettingsChanged;

            try
            {
                System.Windows.Application.Current.Dispatcher.Invoke((Action)(() =>
                {
                    if (_nativeEffects == null) _nativeEffects = new NativeEffectsService(this, pluginManager);
                    _nativeEffects.Bind(this);
                }));
            }
            catch (Exception ex) { Log.Error("SimHub's native Effects editor is unavailable", ex); }

            EngineConfig initialConfig = Settings.ToEngineConfig();
            initialConfig.BaseEffectsViaDirectInput = CurrentOperatingMode == OperatingMode.GenericFfbStick;
            initialConfig.NativeEffectsEnabled = true;
            initialConfig.GrindEnabled = false;
            if (_nativeEffects != null) _nativeEffects.Configure(initialConfig);
            initialConfig.FloatProfileKey = Store == null ? "" : Store.ActiveProfile;
            _engine.ApplyConfig(initialConfig);

            AttachProperties();
            RegisterActions();

            if (!_processExitHooked)
            {
                AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
                _processExitHooked = true;
            }

            DetectNativeAtStartup();
            ReplayPendingNativeSettings();
            PushSettingsToEngine();

            lock (EngineSync)
            {
                if (_updates == null)
                    _updates = new UpdateService(typeof(AB9ShifterPlugin).Assembly.Location, PluginInfo.Version);
                _updates.Configure(Store.CheckUpdatesAutomatically);
            }
        }

        /// <summary>
        /// Feeds the telemetry effects. The FFB loop itself deliberately does not run off this
        /// - it must work with no game running - so this only publishes a snapshot the engine
        /// reads at its own pace. Native ShakeIt envelopes are also copied here; a busy profile
        /// swap publishes silence instead of blocking SimHub's data thread.
        /// </summary>
        public void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            ShifterEngine engine = _engine;
            if (engine == null) return;

            if (data == null || !data.GameRunning || data.NewData == null)
            {
                engine.SetTelemetry(TelemetryState.Inactive);
                if (_nativeEffects != null) _nativeEffects.DataUpdate(pluginManager, ref data, 0);
                return;
            }

            StatusDataBase d = data.NewData;

            // Learn vehicle identities automatically so the settings page can offer a useful
            // recent-vehicle list even before the user creates any vehicle-specific tune. The
            // SimHub property lookup is kept here; all collection updates, profile resolution,
            // persistence and settings rebinding are marshalled to the UI thread and occur only
            // when the game or car identity changes.
            ProfileStore store = Store;
            try
            {
                if (store != null)
                {
                    object rawCar = pluginManager.GetPropertyValue("DataCorePlugin.GameData.CarModel");
                    string carModel = rawCar == null ? null : Convert.ToString(rawCar, System.Globalization.CultureInfo.InvariantCulture);
                    string game = null;
                    try { game = Convert.ToString(pluginManager.GetPropertyValue("DataCorePlugin.CurrentGame"), System.Globalization.CultureInfo.InvariantCulture); } catch { }
                    if (!string.IsNullOrWhiteSpace(carModel) &&
                        (!string.Equals(carModel, _pendingCarModel, StringComparison.Ordinal) ||
                         !string.Equals(game ?? string.Empty, _pendingGame ?? string.Empty, StringComparison.Ordinal)))
                    {
                        _pendingCarModel = carModel;
                        _pendingGame = game;
                        OnUiThread(() => HandleVehicleChanged(carModel, game));
                    }
                }
            }
            catch
            {
                // No car-model property on this game, or it is not a string. Auto-switch simply
                // never fires - not a reason to disturb telemetry processing.
            }

            // The custom effect's source property is sampled here, where the property system
            // lives; the engine only ever sees the value.
            double custom = 0;
            ShifterSettings settings = Settings;
            if (settings != null && (settings.FxCustomEnabled || (_nativeEffects != null && _nativeEffects.Ready))
                && !string.IsNullOrWhiteSpace(settings.FxCustomProperty))
            {
                try
                {
                    object raw = pluginManager.GetPropertyValue(settings.FxCustomProperty.Trim());
                    if (raw != null)
                    {
                        custom = Convert.ToDouble(raw, System.Globalization.CultureInfo.InvariantCulture);
                    }
                }
                catch
                {
                    custom = 0;
                }
            }

            string vehicleKey = null;
            ShiftTelemetry shift = null;
            if (settings != null && settings.FloatShiftingEnabled && settings.IsHPattern)
            {
                try
                {
                    string game = Convert.ToString(pluginManager.GetPropertyValue("DataCorePlugin.CurrentGame"));
                    string vehicle = string.IsNullOrWhiteSpace(d.CarId) ? d.CarModel : d.CarId;
                    if (!string.IsNullOrWhiteSpace(game) && !string.IsNullOrWhiteSpace(vehicle))
                        vehicleKey = _floatSessionId + ":" + _floatSession + ":" + game + ":" + vehicle;
                    shift = _shiftTelemetryReader.Read(d.GetRawDataObject(), settings.FloatScsHandlePositions, Environment.TickCount);
                }
                catch (Exception ex)
                {
                    shift = new ShiftTelemetry(new double[8], "unavailable", Environment.TickCount);
                    Log.ErrorThrottled("float-telemetry", "Float-shifting telemetry could not be read", ex);
                }
            }

            engine.SetTelemetry(new TelemetryState
            {
                GameRunning = true,
                Rpms = d.Rpms,
                MaxRpm = d.MaxRpm,
                SpeedKmh = d.SpeedKmh,
                Clutch = d.Clutch,
                Gear = d.Gear,
                VehicleKey = vehicleKey,
                Shift = shift,
                AbsActive = d.ABSActive != 0,
                TcActive = d.TCActive != 0,
                HeaveG = d.AccelerationHeave ?? 0.0,
                CustomValue = custom,
                CapturedAtTick = Environment.TickCount
            });
            if (_nativeEffects != null) _nativeEffects.DataUpdate(pluginManager, ref data, custom);
        }

        /// <summary>
        /// Called at plugin manager stop, which SimHub also does on every game change, so
        /// this only persists settings. Real teardown happens in <see cref="FinalizePlugin"/>.
        /// </summary>
        public void End(PluginManager pluginManager)
        {
            _floatSession++;
            Log.Info("End (saving settings; engine left running).");
            SaveStore();
            if (_nativeEffects != null) _nativeEffects.SaveNativeState();
        }

        /// <summary>IReusable: the genuine shutdown, when SimHub is really done with us.</summary>
        public void FinalizePlugin()
        {
            StopNativeSettingsUpdates();
            Log.Info("FinalizePlugin (shutting the engine down).");

            // Flush any edit the debounce was still holding; a duplicate save is harmless.
            SaveStore();
            if (_nativeEffects != null)
            {
                _nativeEffects.Stop();
                _nativeEffects = null;
            }

            ShifterEngine engine;
            UpdateService updates;
            lock (EngineSync)
            {
                engine = _engine;
                _engine = null;
                updates = _updates;
                _updates = null;
            }

            if (engine != null)
            {
                engine.GearChanged -= OnGearChanged;
                engine.LockoutEngagedChanged -= OnLockoutEngagedChanged;
                engine.CalibrationCompleted -= OnCalibrationCompleted;
                engine.CalibrationFinished -= OnCalibrationFinished;
                engine.BaseCheckNeeded -= OnBaseCheckNeeded;
                engine.PedalCaptureCompleted -= OnPedalCaptureCompleted;
                engine.Dispose();
            }

            updates?.Dispose();

            if (_processExitHooked)
            {
                AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
                _processExitHooked = false;
            }
        }

        public System.Windows.Controls.Control GetWPFSettingsControl(PluginManager pluginManager)
        {
            return new UI.SettingsControl(this);
        }

        /// <summary>The user chose Restart SimHub after an update; use the normal teardown.</summary>
        public bool RestartAfterUpdate()
        {
            if (Updates == null || !Updates.State.RestartRequired || PluginManager == null) return false;
            SaveStore();
            try
            {
                PluginManager.RequestApplicationExit(true);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Could not request SimHub restart after update", ex);
                return false;
            }
        }

        /// <summary>
        /// Makes the named profile live: rebinds the change notifications, pushes its
        /// configuration to the engine, and persists which profile is active. The engine
        /// handles the swap like any config change - gears release if the new geometry says
        /// the stick is not in one, and a sequential pulse in flight is cleared.
        /// </summary>
        public void ActivateProfile(string name, bool applyNative = true)
        {
            var app = System.Windows.Application.Current;
            if (app != null && !app.Dispatcher.CheckAccess())
            {
                OnUiThread(() => ActivateProfile(name, applyNative));
                return;
            }
            if (Store == null || Store.Profiles == null) return;

            ShifterProfile target = null;
            foreach (ShifterProfile p in Store.Profiles)
            {
                if (p != null && p.Name == name && p.Settings != null) { target = p; break; }
            }
            if (target == null || target.Settings == Settings) return;
            if (!CanActivateProfile(target)) return;
            // Flush the native editor before capturing the outgoing vehicle draft.
            string nativeBeforeSwitch = Settings == null ? null : Settings.NativeEffectsJson;
            if (_nativeEffects != null) _nativeEffects.SaveIfChanged(true);
            if (!string.Equals(nativeBeforeSwitch, Settings == null ? null : Settings.NativeEffectsJson, StringComparison.Ordinal))
                _vehicleTuneDirty = true;
            ShifterProfile outgoingProfile = Store.FindActive();
            if (_vehicleTuneDirty && outgoingProfile != null && !string.IsNullOrWhiteSpace(_lastCarModel) && Settings != null)
                _unsavedVehicleDrafts[VehicleDraftKey(_currentGame, _lastCarModel, outgoingProfile.Name)] = SettingsCloner.Clone(Settings);

            // Reserve the output pause before rebinding: the incoming virtual gate must not
            // run against the outgoing onboard tune. The session toggle remains the user's.
            bool applyOnboard = CurrentOperatingMode == OperatingMode.Ab9Native && applyNative;
            if (applyOnboard && !BeginNativeOperation(true)) return;
            CancelPendingNativeSettings();
            try
            {
                // The session's switches, not the outgoing profile's: an activation must never be the
                // thing that decides whether the shifter is running. Applied before the swap so the
                // engine sees one coherent config rather than the new gate with the old switch.
                target.Settings.ApplyLiveSwitches(Store.SessionEnabled, Store.SessionFreeStick);

                // And the machine's own facts, for the same reason and at the same moment. Without
                // this, activating a profile that was never calibrated here - every preset, by design -
                // re-arms the 10% force cap and unbinds the clutch pedal, purely as a side effect of
                // choosing a different gate.
                ProfileTransfer.CopyMachineFacts(Store.Machine, target.Settings);

                if (Settings != null) Settings.PropertyChanged -= OnSettingsChanged;

                Store.ActiveProfile = target.Name;
                Settings = CreateVehicleSettings(target, _currentGame, _lastCarModel);
                _vehicleContextActive = !string.IsNullOrWhiteSpace(_lastCarModel);
                _vehicleTuneSaved = Store.FindVehicleConfiguration(_currentGame, _lastCarModel, target.Name) != null;
                _vehicleTuneDirty = _unsavedVehicleDrafts.ContainsKey(VehicleDraftKey(_currentGame, _lastCarModel, target.Name));
                Settings.ApplyLiveSwitches(Store.SessionEnabled, Store.SessionFreeStick);
                ProfileTransfer.CopyMachineFacts(Store.Machine, Settings);
                Settings.PropertyChanged += OnSettingsChanged;

                if (_nativeEffects != null) _nativeEffects.SelectProfile(Settings);

                PushSettingsToEngine();
                SaveStore();
                RaiseProfileChanged();
                Log.Info("Profile '" + target.Name + "' activated.");
                if (applyOnboard) ApplyNativeProfileInBackground();
            }
            catch
            {
                if (applyOnboard) EndNativeOperation();
                throw;
            }
        }

        /// <summary>
        /// Associates a detected or previously detected vehicle with a profile from the Garage.
        /// If that vehicle is the one currently reported by the game, the new profile is applied
        /// immediately; otherwise the association is saved for the next time SimHub reports it.
        /// </summary>
        public bool AssignVehicleProfile(string game, string carModel, string profileName, out bool appliedLive)
        {
            appliedLive = false;
            if (Store == null || string.IsNullOrWhiteSpace(carModel) || Store.Profiles == null) return false;
            ShifterProfile target = null;
            foreach (ShifterProfile profile in Store.Profiles)
                if (profile != null && profile.Settings != null &&
                    string.Equals(profile.Name, profileName, StringComparison.Ordinal))
                { target = profile; break; }
            if (target == null) return false;

            bool isCurrent = string.Equals(carModel, _lastCarModel, StringComparison.OrdinalIgnoreCase)
                && string.Equals(game ?? string.Empty, _currentGame ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            bool needsLiveSwitch = isCurrent
                && !string.Equals(Store.ActiveProfile, target.Name, StringComparison.Ordinal);
            if (needsLiveSwitch && !CanActivateProfile(target)) return false;

            if (!Store.AssignCarModel(carModel, target.Name)) return false;
            SaveStore();

            if (needsLiveSwitch) ActivateProfile(target.Name);
            if (isCurrent)
                appliedLive = string.Equals(Store.ActiveProfile, target.Name, StringComparison.Ordinal);
            RaiseProfileChanged();
            return true;
        }

        /// <summary>
        /// Moves one step around the profile cycle. Called from a bound hotkey, so it can arrive
        /// at any moment - mid-corner, mid-shift, with a gear held - and everything that makes
        /// that safe is already in the config swap: rebuilding the gate releases the held gear
        /// button and clears any sequential pulse in flight before the new forces are applied.
        /// </summary>
        public void CycleProfile(int direction)
        {
            try
            {
                if (Store == null) return;

                string next = Store.NextInCycle(Store.ActiveProfile, direction, CanActivateProfile);
                if (string.IsNullOrEmpty(next)) return;

                ActivateProfile(next);
            }
            catch (Exception ex)
            {
                // An action runs on SimHub's thread; letting this escape would take a keypress
                // handler down with it rather than just failing to switch.
                Log.ErrorThrottled("cycle-profile", "Could not switch profile", ex);
            }
        }

        /// <summary>
        /// A convenience switch, not a safety one: activates whichever profile lists this car,
        /// if any, and never touches the active profile otherwise. Runs only on a car-model
        /// change (see <see cref="DataUpdate"/>), so a profile picked by hand stands until the
        /// car itself changes again - it never fights a manual switch mid-session.
        /// </summary>
        private static string VehicleDraftKey(string game, string carModel, string profileName)
        {
            return (game ?? string.Empty) + "\u001f" + (carModel ?? string.Empty) + "\u001f" + (profileName ?? string.Empty);
        }

        private ShifterSettings CreateVehicleSettings(ShifterProfile profile, string game, string carModel)
        {
            if (profile == null || profile.Settings == null) return new ShifterSettings();
            string draftKey = VehicleDraftKey(game, carModel, profile.Name);
            ShifterSettings draft;
            if (_unsavedVehicleDrafts.TryGetValue(draftKey, out draft)) return SettingsCloner.Clone(draft);
            ShifterSettings result = SettingsCloner.Clone(profile.Settings);
            VehicleConfiguration saved = Store == null ? null : Store.FindVehicleConfiguration(game, carModel, profile.Name);
            if (saved != null) SettingsCloner.CopyVehicleTuning(saved.Settings, result);
            return result;
        }

        private void HandleVehicleChanged(string carModel, string game)
        {
            if (Store == null || string.IsNullOrWhiteSpace(carModel)) return;
            if (string.Equals(carModel, _lastCarModel, StringComparison.Ordinal)
                && string.Equals(game ?? string.Empty, _currentGame ?? string.Empty, StringComparison.Ordinal)) return;
            string nativeBeforeSwitch = Settings == null ? null : Settings.NativeEffectsJson;
            if (_nativeEffects != null) _nativeEffects.SaveIfChanged(true);
            if (!string.Equals(nativeBeforeSwitch, Settings == null ? null : Settings.NativeEffectsJson, StringComparison.Ordinal))
                _vehicleTuneDirty = true;
            ShifterProfile outgoing = Store.FindActive();
            if (_vehicleTuneDirty && outgoing != null && !string.IsNullOrWhiteSpace(_lastCarModel) && Settings != null)
                _unsavedVehicleDrafts[VehicleDraftKey(_currentGame, _lastCarModel, outgoing.Name)] = SettingsCloner.Clone(Settings);
            _vehicleTuneDirty = false;
            _lastCarModel = carModel;
            _currentGame = game;
            if (Store.RecentVehicles == null) Store.RecentVehicles = new System.Collections.Generic.List<RecentVehicle>();
            RecentVehicle previousVehicle = null;
            foreach (RecentVehicle recent in Store.RecentVehicles)
            {
                if (recent != null
                    && string.Equals(recent.Game ?? string.Empty, game ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(recent.CarModel ?? string.Empty, carModel, StringComparison.OrdinalIgnoreCase))
                {
                    previousVehicle = recent;
                    break;
                }
            }
            Store.RecentVehicles.RemoveAll(v => v == null ||
                (string.Equals(v.Game ?? string.Empty, game ?? string.Empty, StringComparison.OrdinalIgnoreCase) &&
                 string.Equals(v.CarModel ?? string.Empty, carModel, StringComparison.OrdinalIgnoreCase)));
            Store.RecentVehicles.Insert(0, new RecentVehicle
            {
                Game = game,
                CarModel = carModel,
                LastSeenUtc = DateTime.UtcNow,
                ImagePath = previousVehicle == null ? null : previousVehicle.ImagePath
            });
            if (Store.RecentVehicles.Count > 60) Store.RecentVehicles.RemoveRange(60, Store.RecentVehicles.Count - 60);

            ShifterProfile match = Store.FindByCarModel(carModel);
            if (match != null && match.Name != Store.ActiveProfile)
            {
                ActivateProfile(match.Name);
                if (Store.ActiveProfile == match.Name) return;
            }
            ApplyVehicleContext();
            SaveStore();
            RaiseProfileChanged();
        }

        private void ApplyVehicleContext()
        {
            if (Store == null) return;
            ShifterProfile active = Store.FindActive();
            if (active == null) return;
            if (Settings != null) Settings.PropertyChanged -= OnSettingsChanged;
            Settings = string.IsNullOrWhiteSpace(_lastCarModel) ? active.Settings : CreateVehicleSettings(active, _currentGame, _lastCarModel);
            _vehicleContextActive = !string.IsNullOrWhiteSpace(_lastCarModel);
            _vehicleTuneSaved = _vehicleContextActive && Store.FindVehicleConfiguration(_currentGame, _lastCarModel, active.Name) != null;
            _vehicleTuneDirty = _vehicleContextActive && _unsavedVehicleDrafts.ContainsKey(VehicleDraftKey(_currentGame, _lastCarModel, active.Name));
            Settings.ApplyLiveSwitches(Store.SessionEnabled, Store.SessionFreeStick);
            ProfileTransfer.CopyMachineFacts(Store.Machine, Settings);
            Settings.PropertyChanged += OnSettingsChanged;
            if (_nativeEffects != null) _nativeEffects.SelectProfile(Settings);
            PushSettingsToEngine();
        }

        /// <summary>Explicitly stores the live tune as an overlay for the detected vehicle and active gate profile.</summary>
        public bool SaveVehicleSettings()
        {
            if (Store == null || Settings == null || string.IsNullOrWhiteSpace(_lastCarModel)) return false;
            if (_nativeEffects != null) _nativeEffects.SaveIfChanged(true);
            ShifterProfile active = Store.FindActive();
            if (active == null) return false;
            if (Store.VehicleConfigurations == null) Store.VehicleConfigurations = new System.Collections.Generic.List<VehicleConfiguration>();
            VehicleConfiguration existing = Store.FindVehicleConfiguration(_currentGame, _lastCarModel, active.Name);
            if (existing == null)
            {
                existing = new VehicleConfiguration { Game = _currentGame, CarModel = _lastCarModel, ProfileName = active.Name };
                Store.VehicleConfigurations.Add(existing);
            }
            existing.Settings = SettingsCloner.Clone(active.Settings);
            SettingsCloner.CopyVehicleTuning(Settings, existing.Settings);
            ProfileTransfer.CopyMachineFacts(Store.Machine, existing.Settings);
            _unsavedVehicleDrafts.Remove(VehicleDraftKey(_currentGame, _lastCarModel, active.Name));
            _vehicleTuneSaved = true;
            _vehicleTuneDirty = false;
            SaveStore();
            RaiseProfileChanged();
            return true;
        }

        /// <summary>Removes the vehicle overlay and reloads values inherited from the active profile.</summary>
        public bool ResetVehicleSettings()
        {
            if (Store == null || string.IsNullOrWhiteSpace(_lastCarModel)) return false;
            ShifterProfile active = Store.FindActive();
            if (active == null || Store.VehicleConfigurations == null) return false;
            int removed = Store.VehicleConfigurations.RemoveAll(v => v != null &&
                string.Equals(v.Game ?? string.Empty, _currentGame ?? string.Empty, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(v.CarModel ?? string.Empty, _lastCarModel, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(v.ProfileName ?? string.Empty, active.Name, StringComparison.OrdinalIgnoreCase));
            _unsavedVehicleDrafts.Remove(VehicleDraftKey(_currentGame, _lastCarModel, active.Name));
            if (removed == 0 && !_vehicleTuneDirty) return false;
            _vehicleTuneDirty = false;
            ApplyVehicleContext();
            SaveStore();
            RaiseProfileChanged();
            return true;
        }

        /// <summary>Adds a copy of the current profile under the given name and makes it live.</summary>
        public void AddProfileFromCurrent(string requestedName)
        {
            if (Store == null || !CanActivateProfile(Store.FindActive())) return;
            if (_nativeEffects != null) _nativeEffects.SaveIfChanged(true);
            if (Store.Profiles == null) Store.Profiles = new System.Collections.Generic.List<ShifterProfile>();

            var profile = new ShifterProfile
            {
                Name = Store.UniqueName(requestedName),
                Settings = SettingsCloner.Clone(Settings)
            };

            Store.Profiles.Insert(Store.FirstPresetIndex(), profile);
            ActivateProfile(profile.Name);
            if (Store.ActiveProfile != profile.Name)
            {
                SaveStore();
                RaiseProfileChanged();
            }
        }

        /// <summary>
        /// Adds an imported profile and makes it live. Its name is always made unique, so an
        /// import can only ever add - a shared file never lands on top of a tune you already
        /// have, however it happens to be named.
        /// </summary>
        public string AddImportedProfile(ShifterProfile imported)
        {
            if (Store == null || !CanActivateProfile(imported)) return null;
            if (Store.Profiles == null) Store.Profiles = new System.Collections.Generic.List<ShifterProfile>();

            imported.Name = Store.UniqueName(imported.Name);
            Store.Profiles.Insert(Store.FirstPresetIndex(), imported);
            Settings.Enabled = false;
            // Imported profiles follow the same provider routing, with virtual output off.
            ActivateProfile(imported.Name);
            SaveStore();
            RaiseProfileChanged();

            Log.Info("Imported profile '" + imported.Name + "'.");
            return imported.Name;
        }

        /// <summary>
        /// Deletes the active profile. The last profile cannot be deleted, and neither can a
        /// preset - it would be back at the next start anyway, so refusing is the honest answer
        /// rather than letting a row vanish and quietly return.
        /// </summary>
        public void DeleteActiveProfile()
        {
            if (Store == null || NativeWriteBusy || CurrentOperatingMode == OperatingMode.Ab9HPattern || Store.Profiles == null || Store.Profiles.Count <= 1) return;
            if (DefaultProfiles.IsPreset(Store.ActiveProfile)) return;

            ShifterProfile active = Store.FindActive();
            if (active == null) return;

            ShifterProfile next = Store.Profiles.Find(p => p != active && CanActivateProfile(p));
            if (next == null) return;
            if (_vehicleTuneDirty && !string.IsNullOrWhiteSpace(_lastCarModel) && Settings != null)
                _unsavedVehicleDrafts[VehicleDraftKey(_currentGame, _lastCarModel, active.Name)] = SettingsCloner.Clone(Settings);
            _vehicleTuneDirty = false;
            Store.Profiles.Remove(active);
            if (Store.VehicleConfigurations != null)
                Store.VehicleConfigurations.RemoveAll(v => v != null && string.Equals(v.ProfileName, active.Name, StringComparison.OrdinalIgnoreCase));
            ActivateProfile(next.Name);
        }

        /// <summary>
        /// Renames the active profile, keeping names unique. A preset cannot be renamed: its name
        /// is its identity, and <see cref="ProfileStore.EnsurePresets"/> would put it back under
        /// the shipped one at the next start. Tune it instead - the first change forks it into a
        /// local profile, and that one renames freely.
        /// </summary>
        public void RenameActiveProfile(string newName)
        {
            if (Store == null || NativeWriteBusy || CurrentOperatingMode == OperatingMode.Ab9HPattern || string.IsNullOrWhiteSpace(newName)) return;
            if (DefaultProfiles.IsPreset(Store.ActiveProfile)) return;

            ShifterProfile active = Store.FindActive();
            if (active == null || active.Name == newName.Trim()) return;

            string oldName = active.Name;
            string renamed = Store.UniqueName(newName);
            ShifterSettings draft;
            string oldDraftKey = VehicleDraftKey(_currentGame, _lastCarModel, oldName);
            if (_unsavedVehicleDrafts.TryGetValue(oldDraftKey, out draft))
            {
                _unsavedVehicleDrafts.Remove(oldDraftKey);
                _unsavedVehicleDrafts[VehicleDraftKey(_currentGame, _lastCarModel, renamed)] = draft;
            }
            if (Store.VehicleConfigurations != null)
                foreach (VehicleConfiguration vehicle in Store.VehicleConfigurations)
                    if (vehicle != null && string.Equals(vehicle.ProfileName, oldName, StringComparison.OrdinalIgnoreCase)) vehicle.ProfileName = renamed;
            active.Name = renamed;
            Store.ActiveProfile = active.Name;
            SaveStore();
            RaiseProfileChanged();
        }

        /// <summary>
        /// Writes the profile store out. Internal rather than private because the settings page
        /// edits the store directly for things that are not per-profile settings - which profiles
        /// a hotkey cycles through and the app's update preferences among them.
        /// </summary>
        internal void SaveStore()
        {
            if (_nativeEffects != null) _nativeEffects.SaveIfChanged(true);
            try { this.SaveCommonSettings(SettingsKey, Store); }
            catch (Exception ex) { Log.Error("Could not save profiles", ex); }
        }

        private void RaiseProfileChanged()
        {
            Action handler = ProfileChanged;
            if (handler == null) return;
            try { handler(); }
            catch (Exception ex) { Log.Error("Profile change handler failed", ex); }
        }

        /// <summary>Rebuilds the engine configuration from the current settings.</summary>
        public void PushSettingsToEngine()
        {
            ShifterEngine engine = _engine;
            if (engine == null || Settings == null || _nativeUpdatesStopped) return;

            EngineConfig cfg = Settings.ToEngineConfig();
            cfg.BaseEffectsViaDirectInput = CurrentOperatingMode == OperatingMode.GenericFfbStick;
            cfg.VirtualDeviceEnabled = VirtualControlsAvailable;
            cfg.RequireFreshBaseCheck = CurrentOperatingMode == OperatingMode.Ab9Native;
            cfg.NativeEffectsEnabled = true;
            cfg.GrindEnabled = false;
            if (_nativeEffects != null) _nativeEffects.Configure(cfg);
            cfg.FloatProfileKey = Store == null ? "" : Store.ActiveProfile;

            // How many times the lever thumps after a switch, so the profile can be counted by
            // hand. The count is the profile's own place in the store, which is a fact only the
            // plugin knows - ShifterSettings has no idea it lives in a list.
            cfg.ProfileConfirmPulses = Store != null && Store.ConfirmProfileSwitch
                ? Store.IndexOfActive() + 1
                : 0;

            engine.ApplyConfig(cfg);

            bool run = Settings.Enabled && GearOutputAvailable;
            if (!run)
                engine.Stop(TimeSpan.FromSeconds(2));
            else
            {
                // Native writes need the base completely stopped before touching CDC.
                // Keep the output reservation and restart a loop that only maintains it.
                if (!cfg.VirtualDeviceEnabled && engine.IsRunning)
                    engine.Stop(TimeSpan.FromSeconds(2), releaseOutput: false);
                if (!engine.IsRunning) engine.Start();
            }
        }

        private void OnSettingsChanged(object sender, PropertyChangedEventArgs e)
        {
            // Ticking Enabled or FreeStick is a decision about the session, so it is recorded
            // where the session lives. Without this the store would keep whatever was migrated at
            // startup and the switch would spring back on the next profile activation.
            if (Store != null && Settings != null)
            {
                if (Store.Machine != null && (e?.PropertyName == nameof(ShifterSettings.VendorId)
                    || e?.PropertyName == nameof(ShifterSettings.ProductId))
                    && (Store.Machine.VendorId != Settings.VendorId || Store.Machine.ProductId != Settings.ProductId))
                    InvalidatePolarity();
                if (e == null || e.PropertyName == null || e.PropertyName == "Enabled")
                {
                    Store.SessionEnabled = Settings.Enabled;
                }
                if (e == null || e.PropertyName == null || e.PropertyName == "FreeStick")
                {
                    Store.SessionFreeStick = Settings.FreeStick;
                }

                // Calibration finishing, a vJoy device picked, a clutch pedal captured: the store
                // is the authority for those, so what just landed on the active profile has to be
                // recorded there or the next activation would stamp the old answer back over it.
                // The whole set is copied rather than the one property, because a pedal capture
                // writes seven of them and fires a notification for each.
                if (e == null || e.PropertyName == null || ProfileTransfer.IsMachineFact(e.PropertyName))
                {
                    if (Store.Machine == null) Store.Machine = new ShifterSettings();
                    ProfileTransfer.CopyMachineFacts(Settings, Store.Machine);
                }

                // Geometry, pattern, gear mapping and lockout edits belong to the shared gate profile.
                // Only the explicit feel/effects whitelist remains local to this vehicle overlay.
                if (_vehicleContextActive && e != null && !string.IsNullOrEmpty(e.PropertyName)
                    && !SettingsCloner.IsVehicleTuningProperty(e.PropertyName)
                    && !ProfileTransfer.IsMachineFact(e.PropertyName))
                {
                    ShifterProfile activeProfile = Store.FindActive();
                    if (activeProfile != null && activeProfile.Settings != null)
                    {
                        var property = typeof(ShifterSettings).GetProperty(e.PropertyName);
                        if (property != null && property.CanRead && property.CanWrite)
                            property.SetValue(activeProfile.Settings, property.GetValue(Settings, null), null);
                    }
                }
            }

            if (_vehicleContextActive && e != null && SettingsCloner.IsVehicleTuningProperty(e.PropertyName))
                _vehicleTuneDirty = true;

            ForkActivePresetIfTuned(e == null ? null : e.PropertyName);
            ScheduleNativeSettings(e == null ? null : e.PropertyName);
            PushSettingsToEngine();
            ScheduleSave();
        }

        /// <summary>
        /// A preset is a fixed starting point, so the first tuning change made while one is active
        /// silently moves the edit onto a local profile and puts the preset back untouched. The
        /// user is left editing what they were editing, under a name that is now theirs.
        /// <para>
        /// It fires from the change notification rather than from anything in the UI because that
        /// is the one funnel every dial passes through: sliders, checkboxes, the pattern dropdown,
        /// a bound SimHub action, and the derived dials that write two properties at once. A guard
        /// on the settings page would miss all but the first.
        /// </para>
        /// <para>
        /// Two things deliberately do not fork. A notification with no property name is a bulk
        /// re-read - migration, or the session switches being applied on activation - and not an
        /// edit at all. And anything <see cref="ProfileTransfer.IsTuning"/> rejects is a fact about
        /// this machine rather than a tune: polarity calibration writes its measured result through
        /// exactly this path, and a preset that forked itself the moment calibration finished would
        /// be a copy nobody asked for, holding the one flag that lifts the 10% force cap.
        /// </para>
        /// </summary>
        private void ForkActivePresetIfTuned(string changedProperty)
        {
            if (Store == null || Settings == null) return;
            if (!DefaultProfiles.IsPreset(Store.ActiveProfile)) return;
            if (!ProfileTransfer.IsTuning(changedProperty)) return;

            string preset = Store.ActiveProfile;
            string local = Store.ForkPreset(preset, DefaultProfiles.BuildPreset(preset));
            if (local == null) return;

            // Settings is untouched on purpose - ForkPreset renames the profile around it, so the
            // object the settings page is bound to is still the one being edited. No reactivation.
            Log.Info("'" + preset + "' is a preset and cannot be changed; the edit moved to '" +
                     local + "'.");
            RaiseProfileChanged();
        }

        /// <summary>
        /// For edits that touch the store outside a settings dial - the vehicle-model list is on
        /// <see cref="ShifterProfile"/>, not <see cref="ShifterSettings"/>, so nothing fires
        /// <see cref="OnSettingsChanged"/> for it. Same debounce either way.
        /// <para>
        /// Assigning a car model to a preset is an edit like any other, so it forks first - and it
        /// has to happen before the save, or the store would be written with the model hung on a
        /// profile that is about to be replaced by a fresh one.
        /// </para>
        /// </summary>
        public void ScheduleProfilesSave()
        {
            ForkActivePresetIfTuned("CarModels");
            ScheduleSave();
        }

        private System.Windows.Threading.DispatcherTimer _saveDebounce;

        /// <summary>
        /// Persists the store shortly after the last dial change. Without this, edits only
        /// reached disk on a clean SimHub exit - and the deploy script force-kills SimHub, so
        /// an afternoon of tuning could vanish with the process. Debounced so dragging a
        /// slider writes once, not per pixel.
        /// </summary>
        private void ScheduleSave()
        {
            System.Windows.Application app = System.Windows.Application.Current;
            if (app == null)
            {
                SaveStore();
                return;
            }

            if (!app.Dispatcher.CheckAccess())
            {
                app.Dispatcher.BeginInvoke((Action)ScheduleSave);
                return;
            }

            if (_saveDebounce == null)
            {
                _saveDebounce = new System.Windows.Threading.DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(2)
                };
                _saveDebounce.Tick += (s, e) =>
                {
                    _saveDebounce.Stop();
                    SaveStore();
                };
            }

            _saveDebounce.Stop();
            _saveDebounce.Start();
        }

        private void OnGearChanged(int gear, int previousGear)
        {
            try
            {
                this.TriggerEvent(gear > 0 ? "GearEngaged" : "GearReleased");
            }
            catch (Exception ex)
            {
                Log.ErrorThrottled("trigger-event", "Could not raise gear event", ex);
            }
        }

        /// <summary>
        /// Stores a captured clutch pedal. Raised on the engine thread, so like the polarity
        /// result it is marshalled before touching settings WPF is bound to.
        /// <para>
        /// A capture that did not commit - cancelled, or nothing moved - deliberately leaves the
        /// existing binding alone. Clearing it would mean an accidental press of the button loses
        /// a working calibration and the clutch silently reverts to reading zero.
        /// </para>
        /// </summary>
        private void OnPedalCaptureCompleted(AxisCapture capture)
        {
            if (capture == null || capture.Phase != CapturePhase.Committed || capture.Result == null)
            {
                return;
            }

            OnUiThread(() =>
            {
                Settings.ApplyPedalCapture(capture.DeviceId, capture.AxisIndex, capture.Result);
                PushSettingsToEngine();
                SaveStore();
            });
        }

        /// <summary>
        /// Records what the measurement found. Raised on the engine thread, so it is marshalled to
        /// the UI thread before touching settings that WPF is bound to.
        /// </summary>
        private void OnCalibrationCompleted(CalibrationResult result)
        {
            if (result == null) return;

            OnUiThread(() =>
            {
                // Only a definite reading changes a flag; an inconclusive probe leaves whatever
                // was there rather than guessing.
                if (result.Outcome == CalibrationOutcome.Correct || result.Outcome == CalibrationOutcome.Inverted)
                {
                    bool inverted = result.Outcome == CalibrationOutcome.Inverted;
                    switch (result.Target)
                    {
                        case CalibrationTarget.ConstantX: Settings.InvertConstantX = inverted; break;
                        case CalibrationTarget.ConstantY: Settings.InvertConstantY = inverted; break;
                        // Spring signs are committed together only after every probe succeeds.
                        case CalibrationTarget.SpringX: break;
                        case CalibrationTarget.SpringY: break;
                    }
                }

                LastCalibration[result.Target] = result;
            });
        }

        /// <summary>
        /// Lifts the force cap only when both effect families were measured conclusively. An
        /// inconclusive run leaves the cap on, because an unmeasured direction is exactly the case
        /// the cap exists for.
        /// </summary>
        private void OnCalibrationFinished()
        {
            OnUiThread(() =>
            {
                bool conclusive = true;
                foreach (CalibrationTarget target in (CalibrationTarget[])Enum.GetValues(typeof(CalibrationTarget)))
                {
                    CalibrationResult r;
                    if (!LastCalibration.TryGetValue(target, out r) ||
                        r.Outcome == CalibrationOutcome.Inconclusive ||
                        r.Outcome == CalibrationOutcome.Pending)
                    {
                        conclusive = false;
                        break;
                    }
                }

                Settings.PolarityConfirmed = conclusive;
                Settings.BaseSpringPolarityConfirmed = false;
                if (conclusive)
                {
                    Settings.InvertSpringX = LastCalibration[CalibrationTarget.SpringX].Outcome == CalibrationOutcome.Inverted;
                    Settings.InvertSpringY = LastCalibration[CalibrationTarget.SpringY].Outcome == CalibrationOutcome.Inverted;
                    Settings.BaseSpringPolarityConfirmed = true;
                }
                CopyPolarityToEveryProfile();

                Log.Info(conclusive
                    ? "Calibration complete; force cap lifted."
                    : "Calibration incomplete; force cap stays on.");

                // Persist now rather than waiting for plugin shutdown. This result describes the
                // hardware and was earned by moving the stick; losing it to a crash would mean
                // running the gate backwards on the next start.
                try { this.SaveCommonSettings(SettingsKey, Store); }
                catch (Exception ex) { Log.Error("Could not save settings after calibration", ex); }
            });
        }

        /// <summary>
        /// Polarity describes the base, not a profile, so a measurement made in one is true in all
        /// of them. Profiles carry their own copy because settings are stored per profile, and
        /// leaving the others stale meant a user who calibrated in 7+R and then switched to
        /// Sequential silently dropped back to the 10% cap - with the tuning tabs disappearing
        /// with it, once they were gated on the same flag.
        /// </summary>
        private void CopyPolarityToEveryProfile()
        {
            if (Store == null || Store.Profiles == null || Settings == null) return;

            foreach (ShifterProfile profile in Store.Profiles)
            {
                if (profile == null || profile.Settings == null || profile.Settings == Settings) continue;

                profile.Settings.InvertConstantX = Settings.InvertConstantX;
                profile.Settings.InvertConstantY = Settings.InvertConstantY;
                profile.Settings.PolarityConfirmed = Settings.PolarityConfirmed;
                profile.Settings.InvertSpringX = Settings.InvertSpringX;
                profile.Settings.InvertSpringY = Settings.InvertSpringY;
                profile.Settings.BaseSpringPolarityConfirmed = Settings.BaseSpringPolarityConfirmed;
                profile.Settings.CalibrationForcePct = Settings.CalibrationForcePct;
            }
        }

        /// <summary>Most recent measurement per effect family, for the settings page to display.</summary>
        public readonly System.Collections.Generic.Dictionary<CalibrationTarget, CalibrationResult> LastCalibration =
            new System.Collections.Generic.Dictionary<CalibrationTarget, CalibrationResult>();

        private static void OnUiThread(Action action)
        {
            System.Windows.Application app = System.Windows.Application.Current;
            if (app == null || app.Dispatcher.CheckAccess())
            {
                try { action(); }
                catch (Exception ex) { Log.Error("UI-thread action failed", ex); }
                return;
            }

            app.Dispatcher.BeginInvoke(action);
        }

        private void OnProcessExit(object sender, EventArgs e)
        {
            ShifterEngine engine = _engine;
            if (engine != null) engine.EmergencyStop("SimHub is exiting");
        }

        private void AttachProperties()
        {
            // Stream Deck / Dashboard state. Names are intentionally plain scalar properties
            // so they can be bound directly by SimHub dashboards.
            this.AttachDelegate("ActiveProfileName", () => Store == null ? "" : (Store.ActiveProfile ?? ""));
            // Explicit aliases make the active-profile value easy to find in SimHub's
            // property picker; the original property remains for existing dashboards.
            this.AttachDelegate("ActiveProfileDisplay", () => Store == null ? "" : (Store.ActiveProfile ?? ""));
            this.AttachDelegate("ProfileName", () => Store == null ? "" : (Store.ActiveProfile ?? ""));
            this.AttachDelegate("DashboardProfileName", () => Store == null ? "" : (Store.ActiveProfile ?? ""));
            this.AttachDelegate("ActiveProfileIndex", () => ActiveProfileIndex());
            this.AttachDelegate("ActiveProfileCount", () => Store == null || Store.Profiles == null ? 0 : Store.Profiles.Count);
            this.AttachDelegate("ShifterEnabled", () => Settings != null && Settings.Enabled);
            this.AttachDelegate("ActivePattern", () => Settings == null ? "" : Settings.Pattern.ToString());

            this.AttachDelegate("CurrentGear", () => Snapshot().GearLabel);
            this.AttachDelegate("GearIndex", () => Snapshot().Gear);
            this.AttachDelegate("InGear", () => Snapshot().Gear > 0);
            this.AttachDelegate("GateState", () => Snapshot().State.ToString());
            this.AttachDelegate("GateColumn", () => Snapshot().Column.ToString());
            this.AttachDelegate("DeviceConnected", () => Snapshot().DeviceConnected);
            this.AttachDelegate("DeviceName", () => Snapshot().DeviceName);
            this.AttachDelegate("VJoyConnected", () => Snapshot().VJoyConnected);
            this.AttachDelegate("OutputConnected", () => Snapshot().OutputConnected);
            this.AttachDelegate("OutputError", () => Snapshot().OutputError ?? "");
            this.AttachDelegate("StickX", () => Snapshot().X);
            this.AttachDelegate("StickY", () => Snapshot().Y);
            this.AttachDelegate("LoopHz", () => (int)Math.Round(Snapshot().LoopHz));
            this.AttachDelegate("StatusMessage", () => Snapshot().StatusMessage);
            this.AttachDelegate("LockoutEngaged", () => Snapshot().LockoutEngaged);
            this.AttachDelegate("HandbrakePct", () => Snapshot().HandbrakePct);
            this.AttachDelegate("HandbrakeArmed", () => Snapshot().HandbrakeArmed);

            this.AddEvent("GearEngaged");
            this.AddEvent("GearReleased");
            this.AddEvent("LockoutEngaged");
            this.AddEvent("LockoutReleased");
        }

        /// <summary>
        /// Mirrors the engine's lockout state into SimHub events, so a dashboard can flash a
        /// range-lock light. Same defensive shape as the gear event: this runs on whichever
        /// thread flipped the state, and an event handler must not take that thread down.
        /// </summary>
        private void OnLockoutEngagedChanged(bool engaged)
        {
            try
            {
                this.TriggerEvent(engaged ? "LockoutEngaged" : "LockoutReleased");
            }
            catch (Exception ex)
            {
                Log.ErrorThrottled("lockout-event", "Lockout event handler threw", ex);
            }
        }

        private void RegisterActions()
        {
            this.AddAction("ToggleShifterFFB", (a, b) =>
            {
                if (Settings == null) return;
                bool enable = !Settings.Enabled;
                if (!enable) CancelNativeResume();
                OnUiThread(() =>
                {
                    if (Settings == null || (enable && !GearOutputAvailable)) return;
                    Settings.Enabled = enable;
                    Log.Info("Shifter toggled " + (enable ? "on" : "off") + ".");
                });
            });

            // Explicit idempotent actions are intended for Stream Deck multi-actions.
            // Unlike Toggle, repeated Enable/Disable calls cannot desynchronise a two-state key.
            this.AddAction("EnableShifter", (a, b) => OnUiThread(() =>
            {
                if (Settings == null || !GearOutputAvailable) return;
                Settings.Enabled = true;
                Log.Info("Shifter enabled by external action.");
            }));

            this.AddAction("DisableShifter", (a, b) => OnUiThread(() =>
            {
                CancelNativeResume();
                if (Settings != null) Settings.Enabled = false;
                Log.Info("Shifter disabled by external action.");
            }));

            // Refresh does not unload/reload the SimHub plugin. In native AB9 mode it re-reads
            // firmware/input mode; virtual-device backends already reconnect automatically.
            this.AddAction("RefreshShifter", (a, b) => OnUiThread(async () =>
            {
                try
                {
                    if (CurrentOperatingMode == OperatingMode.Ab9Native)
                        await RefreshNativeAsync();
                    else
                        Log.Info("Refresh requested: virtual FFB/output backends use automatic reconnect.");
                }
                catch (Exception ex) { Log.Error("Shifter refresh failed", ex); }
            }));

            // Select a profile by its exact displayed name. Action argument is the profile name.
            this.AddAction("SelectProfile", (a, b) =>
            {
                string requested = (b ?? "").Trim();
                if (requested.Length == 0) return;
                OnUiThread(() => ActivateProfile(requested));
            });

            this.AddAction("ReleaseAllGears", (a, b) =>
            {
                CancelNativeResume();
                ShifterEngine engine = _engine;
                if (engine != null) engine.EmergencyStop("manual release requested");
                OnUiThread(() => { if (Settings != null) Settings.Enabled = false; });
            });

            // Bindable to a wheel button or a key in SimHub's own Controls page, which is the
            // point: switching between an H gate and a sequential lever is a thing done between
            // sessions, or between cars, without reaching for a mouse.
            this.AddAction("NextProfile", (a, b) => OnUiThread(() => CycleProfile(1)));
            this.AddAction("PreviousProfile", (a, b) => OnUiThread(() => CycleProfile(-1)));

            // The hard lockout's keys. Toggle is the one-button binding; the explicit pair
            // exists for a two-position switch, which an edge-triggered toggle would desync
            // the first time a profile switch re-engaged the gate under it. All three are
            // no-ops unless a hard mode is configured, and deliberately touch no settings -
            // the engaged state is runtime, like free stick, never persisted.
            this.AddAction("ToggleLockout", (a, b) =>
            {
                ShifterEngine engine = _engine;
                if (engine != null) engine.ToggleLockoutRelease();
            });

            this.AddAction("EngageLockout", (a, b) =>
            {
                ShifterEngine engine = _engine;
                if (engine != null) engine.SetLockoutReleased(false);
            });

            this.AddAction("ReleaseLockout", (a, b) =>
            {
                ShifterEngine engine = _engine;
                if (engine != null) engine.SetLockoutReleased(true);
            });
        }

        private int ActiveProfileIndex()
        {
            if (Store == null || Store.Profiles == null) return 0;
            for (int i = 0; i < Store.Profiles.Count; i++)
                if (Store.Profiles[i] != null && Store.Profiles[i].Name == Store.ActiveProfile) return i + 1;
            return 0;
        }

        private static EngineSnapshot Snapshot()
        {
            ShifterEngine engine = _engine;
            return engine != null ? engine.Snapshot : new EngineSnapshot();
        }
    }
}
