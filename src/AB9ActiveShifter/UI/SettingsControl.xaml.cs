using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AB9ActiveShifter.Core;
using AB9ActiveShifter.Device;
using AB9ActiveShifter.Output;
using SimHub.Plugins.UI;

namespace AB9ActiveShifter.UI
{
    public sealed class GarageVehicleItem
    {
        public string Game { get; set; }
        public string CarModel { get; set; }
        public DateTime LastSeenUtc { get; set; }
        public string ProfileName { get; set; }
        public string ProfileLabel { get; set; }
        public string StateLabel { get; set; }
        public bool IsCurrent { get; set; }
        public bool HasSavedTune { get; set; }
        public ImageSource VehicleImage { get; set; }
        public string VehicleImagePath { get; set; }
        public string Key { get { return (Game ?? string.Empty) + "\n" + (CarModel ?? string.Empty); } }
    }

    public partial class SettingsControl : UserControl
    {
        private readonly StatusModel _status = new StatusModel();
        private readonly DispatcherTimer _timer;

        public AB9ShifterPlugin Plugin { get; private set; }

        public SettingsControl()
        {
            InitializeComponent();
            LanguageSelector.SelectedIndex = AB9Localization.IsFrench ? 1 : 0;

            _undoMenuItem.Click += OnUndoSlider;
            _sliderContextMenu.Items.Add(_undoMenuItem);
            _sliderContextMenu.Opened += OnSliderContextMenuOpened;

            IndexSliders();
            BindScaleNotices(this);

            VersionText.Text = "Version " + PluginInfo.Version;
            AboutVersionText.Text = "AB9 Active Shifter " + PluginInfo.Version;

            _timer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(200)
            };
            _timer.Tick += (s, e) => RefreshStatus();

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }


        private ShifterSettings _boundSettings;
        private object _boundEffectsProfile;
        private bool _refreshingProfiles;
        private bool _refreshingVJoy;
        private bool _refreshingGarage;
        private bool _refreshingGarageProfile;
        private string _garageProfileVehicleKey = string.Empty;
        private string _garageProfileItemsSignature = string.Empty;
        private string _garageSignature = string.Empty;
        private static readonly Dictionary<string, ImageSource> GarageImageCache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        // Slider undo and the modified-since-profile-opened marker. Built once from the
        // logical tree in the constructor - LogicalTreeHelper rather than VisualTreeHelper,
        // because at this point SHTabControl's tab content and SHSection's template have not
        // necessarily had ApplyTemplate() called yet, and the logical tree reflects the
        // XAML-declared content regardless of template realization timing.
        private readonly Dictionary<string, List<TitledSlider>> _slidersByProperty = new Dictionary<string, List<TitledSlider>>();
        private readonly Dictionary<TitledSlider, string> _propertyBySlider = new Dictionary<TitledSlider, string>();
        private readonly Dictionary<TitledSlider, string> _originalTitle = new Dictionary<TitledSlider, string>();

        // Undo stores exact settings values. Pattern-specific slider instances share one
        // history; their 0-100 display values never replace that saved history.
        private readonly Dictionary<string, double> _previousValue = new Dictionary<string, double>();
        private readonly HashSet<TitledSlider> _gestureActive = new HashSet<TitledSlider>();
        private Dictionary<string, object> _profileBaseline = new Dictionary<string, object>();

        // Built and wired entirely in code, not XAML: a MenuItem's inline Click="..." handler
        // placed inside UserControl.Resources shifts the compiler's connectionId numbering and
        // throws an unrelated cast exception at load (see the comment in SettingsControl.xaml).
        // One shared instance handed to every slider; ContextMenu.PlacementTarget tells
        // OnSliderContextMenuOpened/OnUndoSlider which one was actually right-clicked.
        private readonly ContextMenu _sliderContextMenu = new ContextMenu();
        private readonly MenuItem _undoMenuItem = new MenuItem { Header = "Undo to previous value" };

        private static readonly Brush DirtyBrush = MakeDirtyBrush();

        private static Brush MakeDirtyBrush()
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromRgb(0xC7, 0x3B, 0x3B));
            brush.Freeze();
            return brush;
        }

        /// <summary>Last answer from the cheap repeated check on the chosen vJoy device.</summary>
        private bool _vjoyReady;
        private int _outputPollTicks;

        /// <summary>Set by "Measure again", so the collapsed calibration panel opens back up.</summary>
        private bool _recalibrating;

        public SettingsControl(AB9ShifterPlugin plugin) : this()
        {
            Plugin = plugin;

            StatusPanel.DataContext = _status;
            ReadingsPanel.DataContext = _status;

            BindActiveProfile();
            RefreshProfiles();
            RefreshOutputSettings();
            UpdateCalibrationSection();

            plugin.ProfileChanged += OnProfileChanged;
        }

        /// <summary>Points every binding at the plugin's current settings object.</summary>
        private void BindActiveProfile()
        {
            if (_boundSettings != null) _boundSettings.PropertyChanged -= OnSettingsChanged;

            ShifterSettings previous = _boundSettings;
            _boundSettings = Plugin != null ? Plugin.Settings : null;
            DataContext = _boundSettings;

            if (_boundSettings != null)
            {
                _boundSettings.PropertyChanged += OnSettingsChanged;
                Visualizer.Attach(_boundSettings);
                GeometryGate.Attach(_boundSettings);
                DetentCurve.Attach(_boundSettings);
                GateWallCurve.Attach(_boundSettings);
                SlidingAcrossGateCurve.Attach(_boundSettings);
                SlotMouthCurve.Attach(_boundSettings);
                PrndLaneCurve.Attach(_boundSettings);
                HandbrakeCurve.Attach(_boundSettings);
            }

            // A fresh baseline for "modified since I opened this profile" - not since the last
            // autosave, which fires a couple of seconds after every edit and would make the
            // marker flash and clear on its own. Only on an actual profile change: SimHub
            // re-fires Loaded on every navigation back to this page, and re-binding the SAME
            // settings object on one of those must not wipe markers for edits already sitting
            // on the current profile.
            if (!ReferenceEquals(previous, _boundSettings)) RefreshProfileBaseline();
            BindEffectsEditor();
            RefreshWorkspace();
        }

        private void BindEffectsEditor()
        {
            if (NativeEffectsEditor == null || Plugin == null) return;
            if (Plugin.Effects == null)
            {
                NativeEffectsEditor.Content = new TextBlock
                {
                    Text = "SimHub's native effects editor is unavailable. See the SimHub log for details.",
                    TextWrapping = TextWrapping.Wrap
                };
                return;
            }
            EffectsMasterPanel.DataContext = Plugin.Effects.Settings;
            // Preset forking keeps the same native profile and slider alive mid-drag.
            if (NativeEffectsEditor.Content != null && ReferenceEquals(_boundEffectsProfile, Plugin.Effects.ProfileIdentity)) return;
            _boundEffectsProfile = Plugin.Effects.ProfileIdentity;
            NativeEffectsEditor.Content = Plugin.Effects.CreateEditor();
        }

        /// <summary>
        /// Walks the logical tree once for every ui:TitledSlider, so the undo gesture and the
        /// dirty marker work generically without an x:Name or extra markup on each of the ~40
        /// sliders across every tab. Reads each slider's Value binding path to learn which
        /// ShifterSettings property it shows, rather than requiring one to be declared.
        /// </summary>
        private void IndexSliders()
        {
            foreach (TitledSlider slider in FindTitledSliders(this))
            {
                DependencyProperty valueProperty = slider is ScaledTitledSlider
                    ? ScaledTitledSlider.RawValueProperty : TitledSlider.ValueProperty;
                BindingExpression expr = BindingOperations.GetBindingExpression(slider, valueProperty);
                string property = expr != null && expr.ParentBinding != null && expr.ParentBinding.Path != null
                    ? expr.ParentBinding.Path.Path
                    : null;
                if (string.IsNullOrEmpty(property)) continue;

                List<TitledSlider> sliders;
                if (!_slidersByProperty.TryGetValue(property, out sliders))
                    _slidersByProperty[property] = sliders = new List<TitledSlider>();
                sliders.Add(slider);
                _propertyBySlider[slider] = property;
                _originalTitle[slider] = slider.Title;
                slider.ContextMenu = _sliderContextMenu;
                slider.IsVisibleChanged += (s, e) => RefreshDirtyMarker(property);
            }
        }

        private static IEnumerable<TitledSlider> FindTitledSliders(DependencyObject root)
        {
            foreach (object child in LogicalTreeHelper.GetChildren(root))
            {
                DependencyObject element = child as DependencyObject;
                if (element == null) continue;

                TitledSlider slider = element as TitledSlider;
                if (slider != null) yield return slider;

                foreach (TitledSlider nested in FindTitledSliders(element)) yield return nested;
            }
        }

        // ---------------------------------------------------------------- slider undo

        /// <summary>
        /// Brackets one adjustment: whichever event gets there first between a mouse press and a
        /// key press snapshots the value, and its matching end event closes the bracket. A held
        /// drag or a held +/- repeat is one adjustment this way, whatever the interaction,
        /// without guessing from a settle timer. Deliberately not also bracketed by keyboard
        /// focus - see the comment on the Style in SettingsControl.xaml for why that broke undo.
        /// </summary>
        private void BeginGesture(TitledSlider slider)
        {
            if (slider == null || _gestureActive.Contains(slider)) return;
            _gestureActive.Add(slider);

            string key = CanonicalKeyFor(slider);
            if (key != null) _previousValue[key] = CurrentRawValue(key);
        }

        private void EndGesture(TitledSlider slider)
        {
            if (slider != null) _gestureActive.Remove(slider);
        }

        private void OnSliderGestureStartMouse(object sender, MouseButtonEventArgs e) { BeginGesture(sender as TitledSlider); }
        private void OnSliderGestureEndMouse(object sender, MouseButtonEventArgs e) { EndGesture(sender as TitledSlider); }
        private void OnSliderGestureStartKey(object sender, KeyEventArgs e) { BeginGesture(sender as TitledSlider); }
        private void OnSliderGestureEndKey(object sender, KeyEventArgs e) { EndGesture(sender as TitledSlider); }

        /// <summary>
        /// Undo is filed under the saved property, independent of its display scale or which
        /// pattern-specific control currently shows it.
        /// </summary>
        private string CanonicalKeyFor(TitledSlider slider)
        {
            string property;
            if (slider == null || !_propertyBySlider.TryGetValue(slider, out property)) return null;

            return property;
        }

        /// <summary>The live raw count for a canonical key, read from the settings object itself rather than any slider's Value - so it is correct regardless of which view (if either) is currently on screen.</summary>
        private double CurrentRawValue(string canonicalKey)
        {
            if (Plugin == null || Plugin.Settings == null) return 0;
            PropertyInfo prop = typeof(ShifterSettings).GetProperty(canonicalKey);
            return prop != null ? Convert.ToDouble(prop.GetValue(Plugin.Settings, null)) : 0;
        }

        /// <summary>Formats an undo value in the control's displayed scale.</summary>
        private double ToSliderUnits(TitledSlider slider, double rawValue)
        {
            var scaled = slider as ScaledTitledSlider;
            return scaled != null ? scaled.ToDisplayValue(rawValue) : rawValue;
        }

        private void OnSliderContextMenuOpened(object sender, RoutedEventArgs e)
        {
            TitledSlider slider = _sliderContextMenu.PlacementTarget as TitledSlider;
            string key = CanonicalKeyFor(slider);

            double previousRaw = 0;
            bool hasPrevious = key != null && _previousValue.TryGetValue(key, out previousRaw)
                               && previousRaw != CurrentRawValue(key);

            _undoMenuItem.IsEnabled = hasPrevious;
            _undoMenuItem.Header = hasPrevious
                ? string.Format("Undo to previous value ({0:0.##})", ToSliderUnits(slider, previousRaw))
                : "Undo to previous value";
        }

        private void OnUndoSlider(object sender, RoutedEventArgs e)
        {
            TitledSlider slider = _sliderContextMenu.PlacementTarget as TitledSlider;
            string key = CanonicalKeyFor(slider);
            if (key == null) return;

            double previousRaw;
            if (_previousValue.TryGetValue(key, out previousRaw))
            {
                var scaled = slider as ScaledTitledSlider;
                if (scaled != null) scaled.RestoreRawValue(previousRaw);
                else slider.Value = previousRaw;
            }
        }

        // ---------------------------------------------------------------- modified-since-open marker

        /// <summary>
        /// Snapshots every slider-bound property's current value as the baseline "as opened"
        /// state, and clears every dirty marker back to it. Called whenever the bound settings
        /// object changes - a profile switch or the initial load - never by the autosave, so
        /// the marker means "since you opened this profile," not "since the last debounced save."
        /// </summary>
        private void RefreshProfileBaseline()
        {
            _profileBaseline = new Dictionary<string, object>();
            if (Plugin == null || Plugin.Settings == null) return;

            foreach (KeyValuePair<string, List<TitledSlider>> pair in _slidersByProperty)
            {
                PropertyInfo prop = typeof(ShifterSettings).GetProperty(pair.Key);
                if (prop == null) continue;

                _profileBaseline[pair.Key] = prop.GetValue(Plugin.Settings, null);
                foreach (TitledSlider slider in pair.Value) SetDirty(slider, false);
            }
        }

        /// <summary>
        /// Compare saved values, never rounded display values. Pattern-specific controls share
        /// one history; visibility changes refresh the appropriate control when its form opens.
        /// </summary>
        private void RefreshDirtyMarker(string propertyName)
        {
            if (string.IsNullOrEmpty(propertyName)) return;

            string rawName = propertyName;
            List<TitledSlider> sliders;
            if (!_slidersByProperty.TryGetValue(rawName, out sliders)) return;

            PropertyInfo prop = typeof(ShifterSettings).GetProperty(rawName);
            if (prop == null || Plugin == null || Plugin.Settings == null) return;

            object baseline;
            object current = prop.GetValue(Plugin.Settings, null);
            bool dirty = !_profileBaseline.TryGetValue(rawName, out baseline) || !Equals(baseline, current);

            foreach (TitledSlider slider in sliders) SetDirty(slider, dirty && slider.IsVisible);
        }

        private readonly Dictionary<TitledSlider, Adorner> _dirtyAdorners = new Dictionary<TitledSlider, Adorner>();

        /// <summary>
        /// An Adorner paints the whole marked-up label directly over the control from outside
        /// its template: setting TitledSlider's Foreground externally had no visible effect
        /// (confirmed on hardware) - its template evidently hardcodes the title's brush rather
        /// than binding it to the control's own Foreground. The real Title is blanked while
        /// dirty so the (uncoloured) original text underneath cannot show through or double up
        /// with the red one drawn on top; restoring it is why the original has to be tracked.
        /// </summary>
        private void SetDirty(TitledSlider slider, bool dirty)
        {
            string original;
            if (!_originalTitle.TryGetValue(slider, out original)) return;

            Adorner existing;
            if (_dirtyAdorners.TryGetValue(slider, out existing))
            {
                AdornerLayer layer = VisualTreeHelper.GetParent(existing) as AdornerLayer;
                if (layer != null) layer.Remove(existing);
                _dirtyAdorners.Remove(slider);
            }

            slider.Title = original;
            if (dirty)
            {
                AdornerLayer layer = AdornerLayer.GetAdornerLayer(slider);
                if (layer != null)
                {
                    slider.Title = string.Empty;
                    Adorner adorner = new DirtyMarkerAdorner(slider, "* " + original, DirtyBrush);
                    layer.Add(adorner);
                    _dirtyAdorners[slider] = adorner;
                }
            }
        }

        /// <summary>
        /// Paints the whole label in red over a slider's title area, independent of its
        /// template. Position and size are a best-effort match to TitledSlider's own title
        /// text - there is no source to read the real values from - so this is the one part of
        /// the feature most likely to need a visual nudge once seen on the actual control.
        /// </summary>
        private sealed class DirtyMarkerAdorner : Adorner
        {
            private readonly string _text;
            private readonly Brush _brush;

            public DirtyMarkerAdorner(UIElement adorned, string text, Brush brush) : base(adorned)
            {
                _text = text;
                _brush = brush;
                IsHitTestVisible = false;
            }

            protected override void OnRender(DrawingContext drawingContext)
            {
                Typeface typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                FormattedText text = new FormattedText(
                    _text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 13, _brush, 1.0);
                drawingContext.DrawText(text, new Point(0, 0));
            }
        }

        private void OnProfileChanged()
        {
            BindActiveProfile();
            RefreshProfiles();
            RefreshCarModels();
            RefreshLockoutSummary();
            RefreshLockoutPlacementSummary();
            RefreshWallRampSummary();
            RefreshChannelFreeDepthSummary();
            RefreshSlotThrowSummary();
            RefreshPrndLaneSummary();

            // All output mappings belong to the rig; readiness follows the active pattern.
            RefreshOutputSettings();
            UpdateCalibrationSection();
        }

        private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded)
            {
                AB9Localization.IsFrench = LanguageSelector.SelectedIndex == 1;
                ApplyLanguage(AB9Localization.IsFrench);
            }
        }

        private void ApplyLanguage(bool french)
        {
            TranslateTree(this, french);
            _garageSignature = string.Empty;
            if (_undoMenuItem != null)
                _undoMenuItem.Header = AB9Localization.Translate("Undo to previous value", french);
        }

        private static void TranslateTree(DependencyObject parent, bool french)
        {
            if (parent == null) return;
            TextBlock text = parent as TextBlock;
            if (text != null && !BindingOperations.IsDataBound(text, TextBlock.TextProperty)
                && text.ReadLocalValue(TextBlock.TextProperty) != DependencyProperty.UnsetValue)
                text.Text = AB9Localization.Translate(text.Text, french);

            TitledSlider slider = parent as TitledSlider;
            if (slider != null && !string.IsNullOrEmpty(slider.Title))
                slider.Title = AB9Localization.Translate(slider.Title, french);

            ContentControl content = parent as ContentControl;
            if (content != null && content.Content is string
                && !BindingOperations.IsDataBound(content, ContentControl.ContentProperty))
                content.Content = AB9Localization.Translate((string)content.Content, french);

            HeaderedContentControl headered = parent as HeaderedContentControl;
            if (headered != null && headered.Header is string)
                headered.Header = AB9Localization.Translate((string)headered.Header, french);

            FrameworkElement frameworkElement = parent as FrameworkElement;
            if (frameworkElement != null)
            {
                if (frameworkElement.ToolTip is string)
                    frameworkElement.ToolTip = AB9Localization.Translate((string)frameworkElement.ToolTip, french);

                // SimHub's SHSection exposes its heading through a Title property rather
                // than Header, so the original tree walker silently left section headings
                // in English. Handle string Title properties without depending on the
                // concrete SimHub control assembly/type.
                PropertyInfo titleProperty = frameworkElement.GetType().GetProperty("Title");
                if (titleProperty != null && titleProperty.CanRead && titleProperty.CanWrite
                    && titleProperty.PropertyType == typeof(string))
                {
                    string title = titleProperty.GetValue(frameworkElement, null) as string;
                    if (!string.IsNullOrEmpty(title))
                        titleProperty.SetValue(frameworkElement, AB9Localization.Translate(title, french), null);
                }
            }

            foreach (object child in System.Windows.LogicalTreeHelper.GetChildren(parent))
            {
                DependencyObject dependency = child as DependencyObject;
                if (dependency != null) TranslateTree(dependency, french);
            }
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            // SimHub keeps this control alive across page navigation: every leave fires
            // Unloaded, every return fires Loaded, and the constructor only ever runs once.
            // Everything the constructor wired must be re-wired here, or the first navigation
            // away permanently disconnects the profile UI - Duplicate then created and
            // activated profiles the combo never showed (read, reasonably, as the button
            // doing nothing), and the dials stayed bound to the previously active profile.
            if (Plugin != null)
            {
                Plugin.ProfileChanged -= OnProfileChanged;
                Plugin.ProfileChanged += OnProfileChanged;
            }

            AttachUpdates();
            AB9Localization.IsFrench = LanguageSelector.SelectedIndex == 1;
            ApplyLanguage(AB9Localization.IsFrench);

            BindActiveProfile();
            RefreshStatus();
            RefreshLockoutSummary();
            RefreshLockoutPlacementSummary();
            RefreshWallRampSummary();
            RefreshChannelFreeDepthSummary();
            RefreshSlotThrowSummary();
            RefreshPrndLaneSummary();
            RefreshProfiles();
            RefreshCarModels();
            RefreshOutputSettings();
            RefreshPedalDevices();
            RefreshCycleList();
            UpdateCalibrationSection();

            // Lets the data thread look up the current car even when no profile lists one yet,
            // which is the only way the "add last used vehicle" button has anything to offer.
            if (Plugin != null) Plugin.WatchCarModel(true);
            RefreshBaseConnection();

            _timer.Start();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _timer.Stop();
            if (_tuningWindow != null) _tuningWindow.Close();
            if (_stopAfterCalibration && Plugin != null)
            {
                AB9ShifterPlugin.Engine?.CancelCalibration();
                _stopAfterCalibration = false;
                Plugin.Settings.Enabled = false;
            }
            DetachUpdates();

            if (Plugin != null) Plugin.WatchCarModel(false);

            if (_boundSettings != null)
            {
                _boundSettings.PropertyChanged -= OnSettingsChanged;
                _boundSettings = null;
            }

            if (Plugin != null) Plugin.ProfileChanged -= OnProfileChanged;
        }

        private void RefreshProfiles()
        {
            if (Plugin == null || Plugin.Store == null || Plugin.Store.Profiles == null || ProfileCombo == null) return;

            _refreshingProfiles = true;
            try
            {
                // Own the view order: local profiles first, presets last, even if an older
                // session appended a duplicate/import after the preset block. Preserve the
                // existing order within each group rather than sorting names together.
                if (ProfileCombo.Items.CanSort) ProfileCombo.Items.SortDescriptions.Clear();
                ProfileCombo.Items.Clear();
                for (int group = 0; group < 2; group++)
                {
                    foreach (ShifterProfile p in Plugin.Store.Profiles)
                    {
                        if (p == null || DefaultProfiles.IsPreset(p.Name) != (group == 1)) continue;
                        var item = new ComboBoxItem
                        {
                            Content = p.Name,
                            Tag = p.Name,
                            IsEnabled = Plugin.CanActivateProfile(p)
                        };
                        ProfileCombo.Items.Add(item);
                        if (p.Name == Plugin.Store.ActiveProfile) ProfileCombo.SelectedItem = item;
                    }
                }
                ProfileCombo.Text = Plugin.Store.ActiveProfile;
            }
            finally
            {
                _refreshingProfiles = false;
            }

            // A preset is a fixed starting point: it cannot be renamed or deleted, so the buttons
            // that would say otherwise go grey. Tuning one is still allowed and is the intended
            // way in - the first change forks it into a local profile, which renames and deletes
            // like any other. Duplicate stays live, because a copy of a preset is a local profile
            // and is the deliberate way to start from one without touching a dial.
            bool preset = DefaultProfiles.IsPreset(Plugin.Store.ActiveProfile);
            if (RenameProfileButton != null) RenameProfileButton.IsEnabled = !preset;
            if (DeleteProfileButton != null) DeleteProfileButton.IsEnabled = !preset;
            if (ProfileCombo != null) ProfileCombo.IsEditable = !preset;
            if (PresetNote != null)
            {
                PresetNote.Visibility = preset ? Visibility.Visible : Visibility.Collapsed;
            }

            // The cycle list names profiles, so it has to follow every add, rename and delete -
            // otherwise a renamed profile silently drops out of a bound hotkey's walk.
            RefreshCycleList();
        }

        private bool _refreshingCarModels;

        private void RefreshCarModels()
        {
            if (CarModelsBox == null || Plugin == null || Plugin.Store == null) return;

            ShifterProfile active = Plugin.Store.FindActive();
            if (active == null) return;

            _refreshingCarModels = true;
            try
            {
                CarModelsBox.Text = active.CarModels == null
                    ? string.Empty
                    : string.Join(Environment.NewLine, active.CarModels);
            }
            finally
            {
                _refreshingCarModels = false;
            }

            RefreshLastCarModelButton();
        }

        /// <summary>
        /// Commits the vehicle list on focus loss, the same trigger the vendor/product id boxes
        /// use - a per-keystroke save would fight typing, and this list has no live force effect
        /// to preview, so there is nothing lost by waiting for the box to be left.
        /// </summary>
        private void OnCarModelsChanged(object sender, RoutedEventArgs e)
        {
            if (_refreshingCarModels || Plugin == null || Plugin.Store == null || CarModelsBox == null) return;

            ShifterProfile active = Plugin.Store.FindActive();
            if (active == null) return;

            active.CarModels = ReadCarModelLines();
            Plugin.ScheduleProfilesSave();
        }

        /// <summary>The vehicle box as a clean list: one trimmed id per non-blank line.</summary>
        private System.Collections.Generic.List<string> ReadCarModelLines()
        {
            var models = new System.Collections.Generic.List<string>();
            if (CarModelsBox == null) return models;

            foreach (string line in (CarModelsBox.Text ?? string.Empty)
                     .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = line.Trim();
                if (trimmed.Length > 0) models.Add(trimmed);
            }

            return models;
        }

        /// <summary>
        /// Shows what the running game most recently reported, the same convenience SimHub's own
        /// Motion profile properties dialog offers - polled on the existing status timer rather
        /// than wired to a change event, since <see cref="AB9ShifterPlugin.LastCarModel"/> is a
        /// plain field with no notification.
        /// </summary>
        private void RefreshLastCarModelButton()
        {
            if (AddLastCarButton == null || Plugin == null) return;

            string last = Plugin.LastCarModel;
            string detail = string.IsNullOrEmpty(last) ? "No vehicle reported yet." : "Last vehicle: " + last;
            if (!string.Equals(LastCarModelText.Text, detail, StringComparison.Ordinal))
                LastCarModelText.Text = detail;
            AddLastCarButton.ToolTip = string.IsNullOrEmpty(last)
                ? "Start a game so it can report a vehicle ID." : last;

            AddLastCarButton.IsEnabled = !string.IsNullOrEmpty(last);
            RefreshRecentVehicles();
            RefreshGarage();
            if (VehicleTuneStatus != null)
            {
                bool saved = Plugin.VehicleTuneSaved;
                bool dirty = Plugin.VehicleTuneDirty;
                VehicleTuneStatus.Text = string.IsNullOrEmpty(last)
                    ? (AB9Localization.IsFrench ? "Lance une session pour détecter les voitures." : "Start a session to detect vehicles.")
                    : (AB9Localization.IsFrench
                        ? (dirty ? "Modifications propres à cette voiture non enregistrées." : (saved ? "Réglages spécifiques enregistrés pour cette voiture." : "Cette voiture utilise les réglages du profil. Enregistre pour créer ses réglages spécifiques."))
                        : (dirty ? "Unsaved changes for this vehicle." : (saved ? "Vehicle-specific settings are saved for this car." : "This car inherits the profile settings. Save to create its own tune.")));
            }
            if (SaveVehicleTuneButton != null) SaveVehicleTuneButton.IsEnabled = !string.IsNullOrEmpty(last);
            if (ResetVehicleTuneButton != null) ResetVehicleTuneButton.IsEnabled = !string.IsNullOrEmpty(last) && (Plugin.VehicleTuneSaved || Plugin.VehicleTuneDirty);
        }

        private void RefreshRecentVehicles()
        {
            if (RecentVehiclesCombo == null || Plugin == null || Plugin.Store == null) return;
            var labels = new System.Collections.Generic.List<string>();
            if (Plugin.Store.RecentVehicles != null)
            {
                foreach (RecentVehicle vehicle in Plugin.Store.RecentVehicles)
                {
                    if (vehicle == null || string.IsNullOrWhiteSpace(vehicle.CarModel)) continue;
                    labels.Add(vehicle.ToString());
                }
            }
            bool same = labels.Count == RecentVehiclesCombo.Items.Count;
            if (same)
                for (int i = 0; i < labels.Count; i++)
                    if (!string.Equals(labels[i], Convert.ToString(RecentVehiclesCombo.Items[i]), StringComparison.Ordinal)) { same = false; break; }
            if (same) return;
            string selected = RecentVehiclesCombo.SelectedItem as string;
            RecentVehiclesCombo.Items.Clear();
            foreach (string label in labels) RecentVehiclesCombo.Items.Add(label);
            if (!string.IsNullOrEmpty(selected) && RecentVehiclesCombo.Items.Contains(selected))
                RecentVehiclesCombo.SelectedItem = selected;
            else if (RecentVehiclesCombo.Items.Count > 0) RecentVehiclesCombo.SelectedIndex = 0;
        }

        private string ResolveGarageProfileName(string game, string carModel, bool isCurrent)
        {
            ShifterProfile mapped = Plugin.Store.FindByCarModel(carModel);
            if (mapped != null) return mapped.Name;
            if (Plugin.Store.VehicleConfigurations != null)
            {
                foreach (VehicleConfiguration configuration in Plugin.Store.VehicleConfigurations)
                {
                    if (configuration != null
                        && string.Equals(configuration.Game ?? string.Empty, game ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(configuration.CarModel ?? string.Empty, carModel ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                        return configuration.ProfileName ?? string.Empty;
                }
            }
            ShifterProfile active = isCurrent ? Plugin.Store.FindActive() : null;
            return active != null ? active.Name : string.Empty;
        }

        private void RefreshGarage()
        {
            if (GarageVehiclesList == null || Plugin == null || Plugin.Store == null) return;
            var vehicles = new List<GarageVehicleItem>();
            if (Plugin.Store.RecentVehicles != null)
            {
                foreach (RecentVehicle recent in Plugin.Store.RecentVehicles)
                {
                    if (recent == null || string.IsNullOrWhiteSpace(recent.CarModel)) continue;
                    bool current = string.Equals(recent.CarModel, Plugin.LastCarModel, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(recent.Game ?? string.Empty, Plugin.CurrentGame ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                    string profileName = ResolveGarageProfileName(recent.Game, recent.CarModel, current);
                    VehicleConfiguration tune = Plugin.Store.FindVehicleConfiguration(recent.Game, recent.CarModel, profileName);
                    vehicles.Add(new GarageVehicleItem
                    {
                        Game = recent.Game ?? "",
                        CarModel = recent.CarModel,
                        LastSeenUtc = recent.LastSeenUtc,
                        ProfileName = profileName,
                        ProfileLabel = string.IsNullOrEmpty(profileName) ? AB9Localization.Translate("No profile associated", AB9Localization.IsFrench) : AB9Localization.Translate("Profile: ", AB9Localization.IsFrench) + profileName,
                        StateLabel = AB9Localization.Translate(current ? "CURRENT" : (tune != null ? "TUNED" : "DETECTED"), AB9Localization.IsFrench),
                        IsCurrent = current,
                        HasSavedTune = tune != null,
                        VehicleImage = LoadGarageImage(recent.ImagePath),
                        VehicleImagePath = recent.ImagePath
                    });
                }
            }
            string signature = string.Join("|", vehicles.ConvertAll(v => v.Key + ":" + v.ProfileName + ":" + v.HasSavedTune + ":" + v.IsCurrent + ":" + v.LastSeenUtc.Ticks + ":" + (v.VehicleImagePath ?? string.Empty)));
            if (!string.Equals(signature, _garageSignature, StringComparison.Ordinal))
            {
                string selectedKey = (GarageVehiclesList.SelectedItem as GarageVehicleItem)?.Key;
                _garageSignature = signature;
                ApplyGarageFilter(vehicles, selectedKey);
            }
            else if (GarageCountText != null)
            {
                GarageCountText.Text = vehicles.Count + AB9Localization.Translate(" vehicle(s) detected", AB9Localization.IsFrench);
            }
            RefreshGarageDetails();
        }

        private void ApplyGarageFilter(List<GarageVehicleItem> vehicles, string selectedKey)
        {
            if (GarageVehiclesList == null) return;
            _refreshingGarage = true;
            try
            {
                string query = GarageSearchBox != null ? (GarageSearchBox.Text ?? "").Trim() : "";
                var filtered = vehicles.FindAll(v => string.IsNullOrEmpty(query)
                    || v.CarModel.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || (v.Game ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
                GarageVehiclesList.ItemsSource = filtered;
                GarageCountText.Text = filtered.Count + AB9Localization.Translate(" / ", AB9Localization.IsFrench) + vehicles.Count + (AB9Localization.IsFrench ? " véhicule(s)" : " vehicle(s)");
                GarageVehiclesList.SelectedItem = filtered.Find(v => string.Equals(v.Key, selectedKey, StringComparison.OrdinalIgnoreCase));
                if (GarageVehiclesList.SelectedItem == null && filtered.Count > 0)
                    GarageVehiclesList.SelectedIndex = 0;
            }
            finally { _refreshingGarage = false; }
            RefreshGarageDetails();
        }

        private void OnGarageSearchChanged(object sender, TextChangedEventArgs e)
        {
            if (_refreshingGarage || Plugin == null || Plugin.Store == null) return;
            var vehicles = new List<GarageVehicleItem>();
            if (Plugin.Store.RecentVehicles != null)
            {
                foreach (RecentVehicle recent in Plugin.Store.RecentVehicles)
                {
                    if (recent == null || string.IsNullOrWhiteSpace(recent.CarModel)) continue;
                    bool current = string.Equals(recent.CarModel, Plugin.LastCarModel, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(recent.Game ?? string.Empty, Plugin.CurrentGame ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                    string profileName = ResolveGarageProfileName(recent.Game, recent.CarModel, current);
                    VehicleConfiguration tune = Plugin.Store.FindVehicleConfiguration(recent.Game, recent.CarModel, profileName);
                    vehicles.Add(new GarageVehicleItem { Game = recent.Game ?? "", CarModel = recent.CarModel, LastSeenUtc = recent.LastSeenUtc, ProfileName = profileName,
                        ProfileLabel = string.IsNullOrEmpty(profileName) ? AB9Localization.Translate("No profile associated", AB9Localization.IsFrench) : AB9Localization.Translate("Profile: ", AB9Localization.IsFrench) + profileName,
                        StateLabel = AB9Localization.Translate(current ? "CURRENT" : (tune != null ? "TUNED" : "DETECTED"), AB9Localization.IsFrench), IsCurrent = current, HasSavedTune = tune != null,
                        VehicleImage = LoadGarageImage(recent.ImagePath), VehicleImagePath = recent.ImagePath });
                }
            }
            ApplyGarageFilter(vehicles, (GarageVehiclesList.SelectedItem as GarageVehicleItem)?.Key);
        }

        private void OnGarageVehicleSelected(object sender, SelectionChangedEventArgs e)
        {
            if (!_refreshingGarage) RefreshGarageDetails();
        }

        private void RefreshGarageDetails()
        {
            if (GarageSelectedName == null || Plugin == null || Plugin.Store == null) return;
            GarageVehicleItem item = GarageVehiclesList != null ? GarageVehiclesList.SelectedItem as GarageVehicleItem : null;
            if (item == null)
            {
                GarageSelectedName.Text = AB9Localization.Translate("Select a vehicle", AB9Localization.IsFrench);
                GarageSelectedGame.Text = GarageSelectedProfile.Text = GarageSelectedTune.Text = GarageSelectedLastSeen.Text = "";
                GarageSelectedNotice.Text = "";
                GarageSelectedImage.Source = null;
                GarageChooseImageButton.IsEnabled = GarageRemoveImageButton.IsEnabled = false;
                GarageSaveButton.IsEnabled = GarageResetButton.IsEnabled = false;
                GarageProfileCombo.Items.Clear();
                _garageProfileVehicleKey = string.Empty;
                _garageProfileItemsSignature = string.Empty;
                GarageProfileCombo.IsEnabled = GarageAssignProfileButton.IsEnabled = false;
                return;
            }
            string profileName = ResolveGarageProfileName(item.Game, item.CarModel, item.IsCurrent);
            VehicleConfiguration tune = Plugin.Store.FindVehicleConfiguration(item.Game, item.CarModel, profileName);
            GarageSelectedName.Text = item.CarModel;
            GarageSelectedGame.Text = item.Game;
            RecentVehicle selectedVehicle = FindRecentVehicle(item.Game, item.CarModel);
            GarageSelectedImage.Source = selectedVehicle == null ? null : LoadGarageImage(selectedVehicle.ImagePath);
            GarageChooseImageButton.IsEnabled = true;
            GarageRemoveImageButton.IsEnabled = selectedVehicle != null && !string.IsNullOrWhiteSpace(selectedVehicle.ImagePath);
            GarageSelectedProfile.Text = string.IsNullOrEmpty(profileName) ? AB9Localization.Translate("No profile associated", AB9Localization.IsFrench) : profileName;
            // RefreshLastCarModelButton is polled on the 200 ms status timer and calls
            // RefreshGarageDetails repeatedly. Rebuilding this ComboBox on every poll clears
            // the user's pending selection before they can click Assign. Only rebuild when
            // the selected vehicle or the profile list actually changes; preserve a pending
            // selection for the same vehicle across ordinary status refreshes.
            string vehicleKey = item.Key;
            bool vehicleChanged = !string.Equals(_garageProfileVehicleKey, vehicleKey, StringComparison.OrdinalIgnoreCase);
            var profileNames = new List<string>();
            if (Plugin.Store.Profiles != null)
                foreach (ShifterProfile profile in Plugin.Store.Profiles)
                    if (profile != null && profile.Settings != null) profileNames.Add(profile.Name);
            string profileItemsSignature = string.Join("\n", profileNames);
            bool profilesChanged = !string.Equals(_garageProfileItemsSignature, profileItemsSignature, StringComparison.Ordinal);
            if (vehicleChanged || profilesChanged)
            {
                string pendingSelection = vehicleChanged ? profileName : GarageProfileCombo.SelectedItem as string;
                if (!profileNames.Contains(pendingSelection)) pendingSelection = profileName;
                _refreshingGarageProfile = true;
                try
                {
                    if (profilesChanged)
                    {
                        GarageProfileCombo.Items.Clear();
                        foreach (string name in profileNames) GarageProfileCombo.Items.Add(name);
                        _garageProfileItemsSignature = profileItemsSignature;
                    }
                    GarageProfileCombo.SelectedItem = string.IsNullOrEmpty(pendingSelection) ? null : pendingSelection;
                    _garageProfileVehicleKey = vehicleKey;
                }
                finally { _refreshingGarageProfile = false; }
            }
            GarageProfileCombo.IsEnabled = GarageProfileCombo.Items.Count > 0;
            ShifterProfile selectedProfile = null;
            if (Plugin.Store.Profiles != null)
                foreach (ShifterProfile profile in Plugin.Store.Profiles)
                    if (profile != null && string.Equals(profile.Name, GarageProfileCombo.SelectedItem as string, StringComparison.Ordinal))
                    { selectedProfile = profile; break; }
            GarageAssignProfileButton.IsEnabled = GarageProfileCombo.SelectedItem != null
                && (!item.IsCurrent || string.Equals(selectedProfile?.Name, Plugin.Store.ActiveProfile, StringComparison.Ordinal)
                    || Plugin.CanActivateProfile(selectedProfile));
            GarageSelectedTune.Text = tune != null
                ? AB9Localization.Translate("Custom vehicle settings saved for this profile.", AB9Localization.IsFrench)
                : AB9Localization.Translate("Uses the settings inherited from its associated profile.", AB9Localization.IsFrench);
            GarageSelectedLastSeen.Text = item.LastSeenUtc == DateTime.MinValue ? "" : AB9Localization.Translate("Last detected: ", AB9Localization.IsFrench) + item.LastSeenUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
            bool current = string.Equals(item.CarModel, Plugin.LastCarModel, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.Game ?? string.Empty, Plugin.CurrentGame ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            GarageSelectedNotice.Text = AB9Localization.Translate(current ? "This is the vehicle currently reported by the game." : "Inspection only — this vehicle is not currently loaded.", AB9Localization.IsFrench);
            GarageSaveButton.IsEnabled = current;
            GarageResetButton.IsEnabled = current && (tune != null || Plugin.VehicleTuneDirty);
        }

        private void OnGarageProfileSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_refreshingGarageProfile || GarageAssignProfileButton == null || Plugin == null) return;
            GarageVehicleItem item = GarageVehiclesList != null ? GarageVehiclesList.SelectedItem as GarageVehicleItem : null;
            string name = GarageProfileCombo == null ? null : GarageProfileCombo.SelectedItem as string;
            ShifterProfile target = null;
            if (Plugin.Store != null && Plugin.Store.Profiles != null)
                foreach (ShifterProfile profile in Plugin.Store.Profiles)
                    if (profile != null && string.Equals(profile.Name, name, StringComparison.Ordinal))
                    { target = profile; break; }
            GarageAssignProfileButton.IsEnabled = item != null && target != null
                && (!item.IsCurrent || string.Equals(target.Name, Plugin.Store.ActiveProfile, StringComparison.Ordinal)
                    || Plugin.CanActivateProfile(target));
        }

        private void OnGarageAssignProfile(object sender, RoutedEventArgs e)
        {
            GarageVehicleItem item = GarageVehiclesList != null ? GarageVehiclesList.SelectedItem as GarageVehicleItem : null;
            string profileName = GarageProfileCombo == null ? null : GarageProfileCombo.SelectedItem as string;
            if (item == null || string.IsNullOrWhiteSpace(profileName) || Plugin == null) return;

            bool appliedLive;
            if (!Plugin.AssignVehicleProfile(item.Game, item.CarModel, profileName, out appliedLive))
            {
                GarageSelectedNotice.Text = AB9Localization.Translate("Profile could not be changed while the base is busy or unavailable.", AB9Localization.IsFrench);
                return;
            }

            string status = AB9Localization.Translate(
                appliedLive ? "Profile assigned and applied to the current vehicle." : "Profile association saved for the next time this vehicle is loaded.",
                AB9Localization.IsFrench);
            _garageSignature = string.Empty;
            _garageProfileVehicleKey = string.Empty;
            RefreshGarage();
            GarageSelectedNotice.Text = status;
            RefreshLastCarModelButton();
        }

        private RecentVehicle FindRecentVehicle(string game, string carModel)
        {
            if (Plugin == null || Plugin.Store == null || Plugin.Store.RecentVehicles == null) return null;
            foreach (RecentVehicle vehicle in Plugin.Store.RecentVehicles)
                if (vehicle != null
                    && string.Equals(vehicle.Game ?? string.Empty, game ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(vehicle.CarModel ?? string.Empty, carModel ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                    return vehicle;
            return null;
        }

        private static ImageSource LoadGarageImage(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
                FileInfo info = new FileInfo(path);
                string cacheKey = info.FullName + "|" + info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + info.Length.ToString(CultureInfo.InvariantCulture);
                lock (GarageImageCache)
                {
                    ImageSource cached;
                    if (GarageImageCache.TryGetValue(cacheKey, out cached)) return cached;
                }
                BitmapImage image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                image.DecodePixelWidth = 1200;
                image.UriSource = new Uri(info.FullName, UriKind.Absolute);
                image.EndInit();
                image.Freeze();
                lock (GarageImageCache)
                {
                    GarageImageCache[cacheKey] = image;
                    if (GarageImageCache.Count > 120) GarageImageCache.Clear();
                }
                return image;
            }
            catch (Exception ex)
            {
                Log.Warn("Could not load a garage vehicle image: " + ex.Message);
                return null;
            }
        }

        private static string GarageImageFolder()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AB9ActiveShifter", "VehicleImages");
        }

        private static string GarageImageFileName(string game, string carModel, string extension)
        {
            string key = (game ?? string.Empty) + "\u001f" + (carModel ?? string.Empty);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(key));
                StringBuilder hex = new StringBuilder(hash.Length * 2);
                foreach (byte value in hash) hex.Append(value.ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString() + extension.ToLowerInvariant();
            }
        }

        private void OnGarageChooseImage(object sender, RoutedEventArgs e)
        {
            GarageVehicleItem item = GarageVehiclesList != null ? GarageVehiclesList.SelectedItem as GarageVehicleItem : null;
            if (item == null || Plugin == null || Plugin.Store == null) return;
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = AB9Localization.IsFrench ? "Choisir une photo du véhicule" : "Choose a vehicle photo",
                Filter = "Vehicle images (*.jpg;*.jpeg;*.png;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif|All files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                FileInfo source = new FileInfo(dialog.FileName);
                string extension = source.Extension.ToLowerInvariant();
                string[] allowed = { ".jpg", ".jpeg", ".png", ".bmp", ".gif" };
                if (Array.IndexOf(allowed, extension) < 0) throw new InvalidOperationException(AB9Localization.IsFrench ? "Format d'image non pris en charge." : "Unsupported image format.");
                if (source.Length <= 0 || source.Length > 15 * 1024 * 1024) throw new InvalidOperationException(AB9Localization.IsFrench ? "L'image doit faire moins de 15 Mo." : "The image must be smaller than 15 MB.");

                string folder = GarageImageFolder();
                Directory.CreateDirectory(folder);
                string destination = Path.Combine(folder, GarageImageFileName(item.Game, item.CarModel, extension));
                File.Copy(source.FullName, destination, true);

                RecentVehicle vehicle = FindRecentVehicle(item.Game, item.CarModel);
                if (vehicle == null)
                {
                    vehicle = new RecentVehicle { Game = item.Game, CarModel = item.CarModel, LastSeenUtc = DateTime.UtcNow };
                    if (Plugin.Store.RecentVehicles == null) Plugin.Store.RecentVehicles = new List<RecentVehicle>();
                    Plugin.Store.RecentVehicles.Add(vehicle);
                }
                string previousPath = vehicle.ImagePath;
                vehicle.ImagePath = destination;
                Plugin.SaveStore();
                if (!string.IsNullOrWhiteSpace(previousPath) && !string.Equals(previousPath, destination, StringComparison.OrdinalIgnoreCase) && File.Exists(previousPath))
                    File.Delete(previousPath);
                _garageSignature = string.Empty;
                RefreshGarage();
                SelectGarageVehicle(item.Game, item.CarModel);
            }
            catch (Exception ex)
            {
                Log.Error("Could not save garage vehicle image", ex);
                MessageBox.Show((AB9Localization.IsFrench ? "Impossible d'enregistrer cette image.\n\n" : "Could not save this image.\n\n") + ex.Message,
                    "AB9 Active Shifter", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnGarageRemoveImage(object sender, RoutedEventArgs e)
        {
            GarageVehicleItem item = GarageVehiclesList != null ? GarageVehiclesList.SelectedItem as GarageVehicleItem : null;
            if (item == null || Plugin == null || Plugin.Store == null) return;
            RecentVehicle vehicle = FindRecentVehicle(item.Game, item.CarModel);
            if (vehicle == null || string.IsNullOrWhiteSpace(vehicle.ImagePath)) return;
            try
            {
                string path = vehicle.ImagePath;
                vehicle.ImagePath = null;
                Plugin.SaveStore();
                if (File.Exists(path)) File.Delete(path);
                _garageSignature = string.Empty;
                RefreshGarage();
                SelectGarageVehicle(item.Game, item.CarModel);
            }
            catch (Exception ex)
            {
                Log.Error("Could not remove garage vehicle image", ex);
                MessageBox.Show((AB9Localization.IsFrench ? "Impossible de supprimer cette image.\n\n" : "Could not remove this image.\n\n") + ex.Message,
                    "AB9 Active Shifter", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void SelectGarageVehicle(string game, string carModel)
        {
            if (GarageVehiclesList == null) return;
            foreach (GarageVehicleItem candidate in GarageVehiclesList.Items)
                if (string.Equals(candidate.Game ?? string.Empty, game ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(candidate.CarModel ?? string.Empty, carModel ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                {
                    GarageVehiclesList.SelectedItem = candidate;
                    candidate.VehicleImage = LoadGarageImage((FindRecentVehicle(game, carModel) ?? new RecentVehicle()).ImagePath);
                    GarageVehiclesList.Items.Refresh();
                    break;
                }
        }

        private void OnGarageSaveCurrent(object sender, RoutedEventArgs e)
        {
            GarageVehicleItem item = GarageVehiclesList != null ? GarageVehiclesList.SelectedItem as GarageVehicleItem : null;
            if (item == null || !string.Equals(item.CarModel, Plugin.LastCarModel, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(item.Game ?? string.Empty, Plugin.CurrentGame ?? string.Empty, StringComparison.OrdinalIgnoreCase)) return;
            if (Plugin.SaveVehicleSettings()) { _garageSignature = string.Empty; RefreshGarage(); RefreshLastCarModelButton(); }
        }

        private void OnGarageResetCurrent(object sender, RoutedEventArgs e)
        {
            GarageVehicleItem item = GarageVehiclesList != null ? GarageVehiclesList.SelectedItem as GarageVehicleItem : null;
            if (item == null || !string.Equals(item.CarModel, Plugin.LastCarModel, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(item.Game ?? string.Empty, Plugin.CurrentGame ?? string.Empty, StringComparison.OrdinalIgnoreCase)) return;
            if (Plugin.ResetVehicleSettings()) { _garageSignature = string.Empty; RefreshGarage(); RefreshLastCarModelButton(); }
        }

        private void OnSaveVehicleTune(object sender, RoutedEventArgs e)
        {
            if (Plugin == null || !Plugin.SaveVehicleSettings()) return;
            RefreshLastCarModelButton();
        }

        private void OnResetVehicleTune(object sender, RoutedEventArgs e)
        {
            if (Plugin == null || !Plugin.ResetVehicleSettings()) return;
            RefreshLastCarModelButton();
        }

        private void OnAddLastCarModel(object sender, RoutedEventArgs e)
        {
            if (Plugin == null || Plugin.Store == null || CarModelsBox == null) return;

            string last = Plugin.LastCarModel;
            if (string.IsNullOrEmpty(last)) return;

            ShifterProfile active = Plugin.Store.FindActive();
            if (active == null) return;

            System.Collections.Generic.List<string> models = ReadCarModelLines();

            bool alreadyThere = models.Exists(m => string.Equals(m, last, StringComparison.OrdinalIgnoreCase));
            if (!alreadyThere) models.Add(last);

            active.CarModels = models;
            CarModelsBox.Text = string.Join(Environment.NewLine, models);
            Plugin.ScheduleProfilesSave();
        }

        /// <summary>
        /// A lighter stand-in for SimHub's own chip-list "+": rather than a full add/remove chip
        /// control, this opens a blank line in the box and focuses it, so typing and the existing
        /// LostFocus commit handle the rest.
        /// </summary>
        private void OnAddBlankCarModelLine(object sender, RoutedEventArgs e)
        {
            if (CarModelsBox == null) return;

            string text = CarModelsBox.Text ?? string.Empty;
            if (text.Length > 0 && !text.EndsWith(Environment.NewLine, StringComparison.Ordinal))
            {
                text += Environment.NewLine;
            }

            CarModelsBox.Text = text;
            CarModelsBox.Focus();
            CarModelsBox.CaretIndex = CarModelsBox.Text.Length;
        }

        /// <summary>
        /// Asks vJoy what exists and offers it. Runs whenever the page appears and on demand,
        /// because a user creating a device in vJoyConf does it with this page open in front of
        /// them - and because the answer changes when another program grabs a device.
        /// </summary>
        private void RefreshVJoyDevices()
        {
            if (VJoyCombo == null || _boundSettings == null) return;

            _refreshingVJoy = true;
            try
            {
                uint selected = _boundSettings.VJoyDeviceId;
                VJoyProbeResult probe = VJoyDeviceProbe.Probe(selected);

                VJoyCombo.Items.Clear();

                _vjoyReady = false;

                if (!probe.DriverPresent || probe.Devices.Count == 0)
                {
                    // No choice to offer. Keep the saved number visible rather than blanking the
                    // control, so the setting is still legible when vJoy comes back.
                    ComboBoxItem placeholder = new ComboBoxItem
                    {
                        Content = "Device " + selected + " - vJoy not available",
                        Tag = selected
                    };
                    VJoyCombo.Items.Add(placeholder);
                    VJoyCombo.SelectedIndex = 0;
                    VJoyCombo.IsEnabled = false;
                    VJoyHint.Text = probe.Problem ?? "vJoy is not available.";
                    return;
                }

                VJoyCombo.IsEnabled = true;

                foreach (VJoyDeviceInfo device in probe.Devices)
                {
                    ComboBoxItem item = new ComboBoxItem { Content = device.Describe(), Tag = device.Id };
                    VJoyCombo.Items.Add(item);
                    if (device.Id == selected)
                    {
                        VJoyCombo.SelectedItem = item;
                        _vjoyReady = CanCarryGears(device);
                    }
                }

                if (VJoyCombo.SelectedItem == null && VJoyCombo.Items.Count > 0)
                {
                    VJoyCombo.SelectedIndex = 0;
                }

                VJoyHint.Text = HintFor(probe, selected, _boundSettings.IsHandbrake);
            }
            catch (Exception ex)
            {
                Log.Error("Could not enumerate vJoy devices", ex);
                VJoyHint.Text = "Could not read the vJoy device list: " + ex.Message;
            }
            finally
            {
                _refreshingVJoy = false;
            }

            UpdateTabGate();
        }

        /// <summary>
        /// Whether gears can actually reach this device. A shortfall of buttons is a warning
        /// rather than a blocker - eight buttons still carries every gear, and the connect path
        /// treats it the same way - so it does not hold the gate shut.
        /// </summary>
        private static bool CanCarryGears(VJoyDeviceInfo device)
        {
            return device != null &&
                   (device.State == VJoyDeviceState.Free || device.State == VJoyDeviceState.Owned);
        }

        /// <summary>The sentence under the picker: what is wrong with the chosen device, if anything.</summary>
        private static string HintFor(VJoyProbeResult probe, uint selected, bool handbrake = false)
        {
            VJoyDeviceInfo chosen = null;
            foreach (VJoyDeviceInfo d in probe.Devices)
            {
                if (d.Id == selected) { chosen = d; break; }
            }

            if (chosen == null) return "";

            switch (chosen.State)
            {
                case VJoyDeviceState.Missing:
                    return "Device " + selected + " has not been created. Make it in vJoyConf with at least " +
                           VJoyDeviceInfo.ButtonsNeeded + " buttons, or pick one from the list that exists.";

                case VJoyDeviceState.Busy:
                    return "Device " + selected + " is held by another program, so gears cannot be sent to it. " +
                           "Close that program or pick a free device.";

                case VJoyDeviceState.Unknown:
                    return "vJoy will not say what state device " + selected + " is in.";

                default:
                    if (handbrake) return chosen.HasHandbrakeAxis
                        ? "Ready. Bind this device's Z axis as the game's handbrake."
                        : "Enable this device's Z axis in vJoyConf, then refresh and re-enable the plugin.";
                    return chosen.Buttons >= VJoyDeviceInfo.ButtonsNeeded
                        ? "Ready. Bind gears 1-7 and reverse to buttons 1-8, the sequential up/down to 9 and 10, and PRND's P, R, N and D to 11-14."
                        : "Device " + selected + " has only " + chosen.Buttons + " buttons. Gears need 1-8, " +
                          "sequential needs 9-10 and PRND needs 11-14, so raise the count in vJoyConf.";
            }
        }

        private void OnVJoyDeviceSelected(object sender, SelectionChangedEventArgs e)
        {
            if (_refreshingVJoy || _boundSettings == null) return;

            ComboBoxItem item = VJoyCombo.SelectedItem as ComboBoxItem;
            if (item == null || !(item.Tag is uint)) return;

            uint id = (uint)item.Tag;
            if (id == _boundSettings.VJoyDeviceId) return;

            // The engine notices the change and reconnects on its own; this only records it.
            _boundSettings.VJoyDeviceId = id;
            RefreshVJoyDevices();
        }

        private void OnCaptureHandbrakeEndpoint(object sender, RoutedEventArgs e)
        {
            ShifterEngine engine = AB9ShifterPlugin.Engine;
            if (_boundSettings == null || engine == null || !engine.Snapshot.DeviceConnected
                || !_boundSettings.FreeStick || engine.IsCalibrating)
            {
                HandbrakeCaptureHint.Text = "Run the plugin with free stick enabled, then capture travel.";
                return;
            }
            var button = sender as Button;
            if (button != null && Convert.ToString(button.Tag) == "Rest")
                _boundSettings.HandbrakeRestY = engine.Snapshot.RawY;
            else _boundSettings.HandbrakeFullPullY = engine.Snapshot.RawY;
            var model = new HandbrakeModel(_boundSettings.ToEngineConfig());
            HandbrakeCaptureHint.Text = model.IsValid
                ? "Travel captured. Turn free stick off and release the lever to arm vJoy Z."
                : "Capture both endpoints at least 8000 counts apart. Output stays released until travel is valid.";
        }

        private void OnRefreshVJoyDevices(object sender, RoutedEventArgs e)
        {
            // Forget a cached failure too: this button is what a user presses after installing
            // vJoy, and it should not need a SimHub restart to be believed.
            VJoyDeviceProbe.Forget();
            RefreshVJoyDevices();
        }

        // ---------- the clutch pedal ----------

        private bool _refreshingPedals;

        /// <summary>
        /// Offers every attached controller. Enumeration opens each device briefly and lets it
        /// go, so this is safe to run with the engine holding the base - the one device it will
        /// not offer is that base, which cannot hold a clutch and would only be picked by mistake.
        /// </summary>
        private void RefreshPedalDevices()
        {
            if (PedalCombo == null || _boundSettings == null) return;

            _refreshingPedals = true;
            try
            {
                string selected = _boundSettings.PedalDeviceId ?? "";
                PedalCombo.Items.Clear();

                List<PedalDeviceInfo> devices =
                    PedalDevice.Enumerate(_boundSettings.VendorId, _boundSettings.ProductId);

                bool matched = false;
                foreach (PedalDeviceInfo info in devices)
                {
                    var item = new ComboBoxItem { Content = info.Describe(), Tag = info.Id };
                    item.IsEnabled = info.Usable;
                    PedalCombo.Items.Add(item);

                    if (info.Id == selected)
                    {
                        PedalCombo.SelectedItem = item;
                        matched = true;
                    }
                }

                if (devices.Count == 0)
                {
                    PedalCombo.Items.Add(new ComboBoxItem
                    {
                        Content = "No game controllers found",
                        IsEnabled = false
                    });
                }
                else if (!matched && !string.IsNullOrEmpty(selected))
                {
                    // The bound pedals are not attached right now. Say so rather than silently
                    // selecting something else, which would rebind the clutch to another device.
                    var missing = new ComboBoxItem
                    {
                        Content = "Bound pedals not connected",
                        Tag = selected
                    };
                    PedalCombo.Items.Insert(0, missing);
                    PedalCombo.SelectedItem = missing;
                }
            }
            catch (Exception ex)
            {
                Log.Debug("Could not list pedal devices: " + ex.Message);
            }
            finally
            {
                _refreshingPedals = false;
            }
        }

        private void OnPedalDeviceSelected(object sender, SelectionChangedEventArgs e)
        {
            if (_refreshingPedals || _boundSettings == null) return;

            ComboBoxItem item = PedalCombo.SelectedItem as ComboBoxItem;
            string id = item != null ? item.Tag as string : null;
            if (string.IsNullOrEmpty(id) || id == _boundSettings.PedalDeviceId) return;

            // Changing device invalidates the axis: index 3 on one pedal set is not index 3 on
            // another. Clearing it forces a fresh capture rather than leaving a binding that
            // silently reads the brake.
            _boundSettings.PedalDeviceId = id;
            _boundSettings.PedalAxisIndex = -1;
            _boundSettings.PedalRawMin = 0;
            _boundSettings.PedalRawMax = 0;
        }

        private void OnRefreshPedalDevices(object sender, RoutedEventArgs e)
        {
            RefreshPedalDevices();
        }

        private void OnCapturePedal(object sender, RoutedEventArgs e)
        {
            ShifterEngine engine = AB9ShifterPlugin.Engine;
            if (engine == null || !engine.IsRunning)
            {
                PedalCaptureHint.Text = "Enable the shifter first - the pedal is read by the same loop.";
                return;
            }

            if (engine.PedalCaptureHint != null) engine.CancelPedalCapture();
            else engine.RequestPedalCapture();
        }

        /// <summary>
        /// The pedal section's live parts, driven by the same 200 ms poll as the rest of the
        /// status. Kept to plain text rather than a bar: what a user needs while binding is
        /// "is this the pedal I am pressing", and a number answers that at a glance.
        /// </summary>
        private void RefreshPedalStatus()
        {
            if (PedalPanel == null || _boundSettings == null) return;

            PedalPanel.Visibility = _boundSettings.ClutchSource == ClutchSource.Pedal
                ? Visibility.Visible
                : Visibility.Collapsed;

            if (PedalPanel.Visibility != Visibility.Visible) return;

            ShifterEngine engine = AB9ShifterPlugin.Engine;
            string hint = engine != null ? engine.PedalCaptureHint : null;

            if (hint != null)
            {
                PedalCaptureHint.Text = hint;
                PedalCaptureButton.Content = "Cancel";
            }
            else
            {
                PedalCaptureButton.Content = _boundSettings.PedalCalibrated
                    ? "Bind it again"
                    : "Press the clutch to bind it";
                if (PedalCaptureHint.Text == "Listening…") PedalCaptureHint.Text = "";
            }

            if (!_boundSettings.PedalCalibrated)
            {
                PedalReading.Text = "No pedal bound yet.";
                return;
            }

            PedalReading.Text = engine != null
                ? string.Format("Axis {0}{1} - reading {2:0}% (raw {3})",
                                _boundSettings.PedalAxisIndex,
                                _boundSettings.PedalInvert ? ", inverted" : "",
                                engine.PedalPercent, engine.PedalRaw)
                : "Axis " + _boundSettings.PedalAxisIndex + " bound.";
        }

        // ---------- which profiles a hotkey walks through ----------

        /// <summary>One profile's membership of the cycle, for the checkbox list.</summary>
        private sealed class CycleEntry : INotifyPropertyChanged
        {
            private readonly SettingsControl _owner;
            private bool _inCycle;

            public CycleEntry(SettingsControl owner, string name, bool inCycle)
            {
                _owner = owner;
                Name = name;
                _inCycle = inCycle;
            }

            public string Name { get; private set; }

            public bool InCycle
            {
                get { return _inCycle; }
                set
                {
                    if (_inCycle == value) return;
                    _inCycle = value;
                    _owner.SaveCycleMembership();
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("InCycle"));
                }
            }

            public event PropertyChangedEventHandler PropertyChanged;
        }

        private readonly List<CycleEntry> _cycleEntries = new List<CycleEntry>();

        private void OnConfirmProfileSwitchChanged(object sender, RoutedEventArgs e)
        {
            if (Plugin == null || Plugin.Store == null || ConfirmSwitchCheck == null) return;

            Plugin.Store.ConfirmProfileSwitch = ConfirmSwitchCheck.IsChecked == true;
            Plugin.SaveStore();

            // The count reaches the engine through the config, so it needs a push to take effect
            // on the next switch rather than the one after.
            Plugin.PushSettingsToEngine();
        }

        private void RefreshCycleList()
        {
            if (CycleList == null || Plugin == null || Plugin.Store == null) return;

            if (ConfirmSwitchCheck != null)
            {
                ConfirmSwitchCheck.IsChecked = Plugin.Store.ConfirmProfileSwitch;
            }

            _cycleEntries.Clear();

            List<string> chosen = Plugin.Store.CycleProfiles ?? new List<string>();
            foreach (ShifterProfile p in Plugin.Store.Profiles ?? new List<ShifterProfile>())
            {
                if (p == null || p.Name == null) continue;
                _cycleEntries.Add(new CycleEntry(this, p.Name, chosen.Contains(p.Name)));
            }

            CycleList.ItemsSource = null;
            CycleList.ItemsSource = _cycleEntries;
        }

        private void SaveCycleMembership()
        {
            if (Plugin == null || Plugin.Store == null) return;

            var chosen = new List<string>();
            foreach (CycleEntry entry in _cycleEntries)
            {
                if (entry.InCycle) chosen.Add(entry.Name);
            }

            // An all-ticked list is the same walk as none ticked, and storing nothing keeps a
            // later-added profile automatically included rather than silently left out.
            Plugin.Store.CycleProfiles = chosen.Count == _cycleEntries.Count ? null : chosen;
            Plugin.SaveStore();
        }

        /// <summary>Setup is a persisted milestone, not a live connection gate.</summary>
        private void UpdateTabGate()
        {
            RefreshWorkspace();
        }

        /// <summary>
        /// The measurement is a one-off, so once it is made the section collapses to its result
        /// and a way back in. Leaving four paragraphs of explanation on the page forever suggests
        /// there is something left to do.
        /// </summary>
        private void UpdateCalibrationSection()
        {
            if (CalibrationDonePanel == null || _boundSettings == null) return;

            bool done = _boundSettings.PolarityConfirmed && !_recalibrating;

            CalibrationDonePanel.Visibility = done ? Visibility.Visible : Visibility.Collapsed;
            CalibrationFullPanel.Visibility = done ? Visibility.Collapsed : Visibility.Visible;

            if (done)
            {
                CalibrationSummary.Text =
                    "Polarity measured on this base: a push is " +
                    (_boundSettings.InvertConstantX ? "inverted" : "normal") + " left/right and " +
                    (_boundSettings.InvertConstantY ? "inverted" : "normal") + " forward/back. " +
                    "The force cap is off. This is a property of the base, not of a profile, so it " +
                    "only needs measuring again if you change hardware or the gate pushes the wrong way.";
            }
        }

        private void OnRecalibrate(object sender, RoutedEventArgs e)
        {
            _recalibrating = true;
            UpdateCalibrationSection();
        }

        private void OnProfileSelected(object sender, SelectionChangedEventArgs e)
        {
            if (_refreshingProfiles || Plugin == null || Plugin.Store == null) return;

            string name = (ProfileCombo.SelectedItem as ComboBoxItem)?.Tag as string;
            if (!string.IsNullOrEmpty(name) && name != Plugin.Store.ActiveProfile)
            {
                Plugin.ActivateProfile(name);
            }
        }

        private void OnAddProfile(object sender, RoutedEventArgs e)
        {
            if (Plugin == null || Plugin.Store == null) return;

            // Duplicating a copy counts up instead of piling the word on: "5+R copy",
            // "5+R copy 2", never "5+R copy copy".
            string name = System.Text.RegularExpressions.Regex.Replace(
                Plugin.Store.ActiveProfile ?? "Profile", @"\s+copy(\s+\d+)?$", "");
            Plugin.AddProfileFromCurrent(name + " copy");
        }

        private void OnRenameProfile(object sender, RoutedEventArgs e)
        {
            if (Plugin == null || ProfileCombo == null) return;
            Plugin.RenameActiveProfile(ProfileCombo.Text);
        }

        private void OnDeleteProfile(object sender, RoutedEventArgs e)
        {
            if (Plugin == null || Plugin.Store == null ||
                Plugin.Store.Profiles == null || Plugin.Store.Profiles.Count <= 1)
            {
                return;
            }

            if (MessageBox.Show(
                    "Delete profile '" + Plugin.Store.ActiveProfile + "'?",
                    "AB9 Active Shifter", MessageBoxButton.OKCancel, MessageBoxImage.Question)
                != MessageBoxResult.OK)
            {
                return;
            }

            Plugin.DeleteActiveProfile();
        }

        private void OnExportProfile(object sender, RoutedEventArgs e)
        {
            if (Plugin == null || Plugin.Store == null) return;
            if (Plugin.Effects != null) Plugin.Effects.SaveIfChanged(true);

            ShifterProfile active = Plugin.Store.FindActive();
            if (active == null) return;

            Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Export profile",
                FileName = SafeFileName(active.Name) + ProfileTransfer.FileExtension,
                DefaultExt = ".json",
                Filter = "AB9 shifter profile (*.json)|*.json|All files (*.*)|*.*",
                AddExtension = true,
                OverwritePrompt = true
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                System.IO.File.WriteAllText(dialog.FileName, ProfileTransfer.Export(active),
                    new System.Text.UTF8Encoding(false));
                Log.Info("Exported profile '" + active.Name + "'.");
            }
            catch (Exception ex)
            {
                Log.Error("Could not export profile", ex);
                MessageBox.Show("Could not write that file.\n\n" + ex.Message,
                    "AB9 Active Shifter", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnImportProfile(object sender, RoutedEventArgs e)
        {
            if (Plugin == null) return;

            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Import profile",
                DefaultExt = ".json",
                Filter = "AB9 shifter profile (*.json)|*.json|All files (*.*)|*.*",
                CheckFileExists = true
            };
            if (dialog.ShowDialog() != true) return;

            ProfileImportResult result;
            try
            {
                result = ProfileTransfer.Import(System.IO.File.ReadAllText(dialog.FileName), Plugin.Settings);
            }
            catch (ProfileTransferException ex)
            {
                // Expected: the file is not one of ours, or is unreadable. Say what, not how.
                MessageBox.Show(ex.Message, "AB9 Active Shifter",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            catch (Exception ex)
            {
                Log.Error("Could not import profile", ex);
                MessageBox.Show("Could not read that file.\n\n" + ex.Message,
                    "AB9 Active Shifter", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string name = Plugin.AddImportedProfile(result.Profile);
            if (name == null) return;

            // Tell them what actually arrived. A silent import that quietly dropped or clamped
            // half a file is how someone ends up debugging a feel they never chose.
            string message = "Imported as '" + name + "'" + (Plugin.Store.ActiveProfile == name
                ? " and made active.\n\n"
                : ". Saved for later use.\n\n") +
                             result.Applied + " settings applied.";
            if (result.Clamped > 0)
            {
                message += "\n" + result.Clamped + " were outside the supported range and were " +
                           "brought back into it.";
            }
            if (result.Unknown > 0)
            {
                message += "\n" + result.Unknown + " were not recognised by this version and were ignored.";
            }
            message += "\n\nForces are off, and your own measured polarity has been kept.";
            if (Plugin.CurrentOperatingMode == OperatingMode.Ab9Native)
                message += " Base effects update automatically.";

            MessageBox.Show(message, "AB9 Active Shifter", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        /// <summary>A profile name with anything Windows refuses in a filename taken out.</summary>
        private static string SafeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "profile";

            System.Text.StringBuilder sb = new System.Text.StringBuilder(name.Length);
            char[] invalid = System.IO.Path.GetInvalidFileNameChars();
            foreach (char c in name)
            {
                sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
            }
            return sb.ToString().Trim();
        }

        private void OnSettingsChanged(object sender, PropertyChangedEventArgs e)
        {
            RefreshLockoutSummary();
            RefreshLockoutPlacementSummary();
            RefreshWallRampSummary();
            RefreshChannelFreeDepthSummary();
            RefreshSlotThrowSummary();
            RefreshPrndLaneSummary();
            if (e != null) RefreshDirtyMarker(e.PropertyName);

            if (e == null || e.PropertyName == nameof(ShifterSettings.OutputMode)
                || e.PropertyName == nameof(ShifterSettings.LinuxUdpPort) || e.PropertyName == nameof(ShifterSettings.LinuxUdpAddress)
                || e.PropertyName == nameof(ShifterSettings.Pattern))
                RefreshOutputSettings();
            else if (e.PropertyName == nameof(ShifterSettings.ControlMapperRoles) && UsesControlMapper)
            {
                RefreshControlMapperRoles(!_editingOutputRole);
                UpdateTabGate();
            }

            // Calibration writes the flag from the engine thread; this is how the gate and the
            // collapsed calibration panel find out that the measurement landed.
            if (e == null || e.PropertyName == "PolarityConfirmed" ||
                e.PropertyName == "InvertConstantX" || e.PropertyName == "InvertConstantY")
            {
                if (_boundSettings != null && _boundSettings.PolarityConfirmed) _recalibrating = false;
                UpdateCalibrationSection();
                UpdateTabGate();
            }
        }

        private void RefreshStatus()
        {
            ShifterEngine engine = AB9ShifterPlugin.Engine;
            EngineSnapshot snap = engine != null ? engine.Snapshot : new EngineSnapshot();
            _status.Update(snap, _boundSettings != null ? _boundSettings.OutputMode : GearOutputMode.VJoy,
                engine != null && engine.IsRunning);
            RevMatchResult match = snap.RevMatch;
            FloatShiftStatus.Text = _boundSettings == null || !_boundSettings.FloatShiftingEnabled
                ? "Float shifting is off."
                : (match.TargetGear == 0
                    ? "Push toward a gear to compare RPM. Learned gears this session: " + match.LearnedGears
                    : (!match.Available ? "Target RPM unavailable - use the clutch."
                        : string.Format(CultureInfo.InvariantCulture, "{0}: target {1:0} RPM, error {2:+0;-0;0} RPM - {3}",
                            match.Source == RevMatchSource.GameTelemetry ? "Game telemetry"
                                : (match.Source == RevMatchSource.Configured ? "Configured ratio" : "Learned ratio"),
                            match.TargetRpm, match.ErrorRpm, match.Matched ? "matched" : "match the revs")));
            RefreshLastCarModelButton();

            bool calibrating = engine != null && engine.IsCalibrating;
            CalibrateButton.IsEnabled = !calibrating && !_preparingCalibration && (Plugin == null || (!Plugin.NativeBusy && Plugin.VirtualControlsAvailable));
            if (_stopAfterCalibration)
            {
                if (calibrating) _calibrationStarted = true;
                else if (_calibrationStarted)
                {
                    _stopAfterCalibration = false;
                    CompleteCalibrationSetup();
                }
            }
            CancelCalibrationButton.IsEnabled = calibrating;

            MainRecordStatus.Text = RecordStatus.Text;
            RefreshCalibrationResults();
            RefreshPedalStatus();
            // Render the last checked native snapshot; the status timer never opens its port.
            RefreshNativeUi();

            // Attachment warnings stay current even with the master switch off. This worker
            // only enumerates controllers and port names; native settings remain on demand.
            if (++_basePollTicks >= 25)
            {
                _basePollTicks = 0;
                RefreshBaseConnection();
            }

            // Recheck the selected output every two seconds without rebuilding its dropdowns.
            // Role edits and vJoy ownership can change while this page stays open. Firmware
            // H-pattern owns its buttons and does not use either plugin output.
            if (++_outputPollTicks >= 10)
            {
                _outputPollTicks = 0;
                if (_boundSettings != null && Plugin.CurrentOperatingMode != OperatingMode.Ab9HPattern)
                {
                    if (UsesControlMapper)
                        RefreshControlMapperRoles(false);
                    else if (!UsesLinuxUdp)
                    {
                        _vjoyReady = CanCarryGears(VJoyDeviceProbe.ProbeOne(_boundSettings.VJoyDeviceId));
                    }
                    UpdateTabGate();
                }
            }
        }

        /// <summary>
        /// The lockout is a share of the overall gain, so the number that actually matters is
        /// the product. Spell it out rather than making the user multiply - and say where the
        /// gate actually landed, asked of a freshly built geometry rather than re-derived,
        /// because repairs (a gap the pattern lacks, a slot that holds no gear) are reported
        /// here instead of being applied silently.
        /// </summary>
        private void RefreshLockoutSummary()
        {
            if (LockoutSummary == null || Plugin == null || Plugin.Settings == null) return;

            ShifterSettings s = Plugin.Settings;
            EngineConfig cfg = s.ToEngineConfig();
            GateGeometry geo = cfg.BuildGeometry();

            string capped = cfg.PolarityConfirmed
                ? ""
                : "  Gain is capped at " + EngineConfig.UnconfirmedGainCapPct +
                  "% until polarity is measured, so everything will feel light.";

            string hardNote = " (hard - released by the key bound in Options)";
            double toll = cfg.EffectiveGain * (s.IsLockoutHardMode ? 100 : s.LockoutForcePct);

            if (!s.IsHPattern)
            {
                string lane = string.Format(
                    "Of what the base can produce: push resistance about {0:0}%, lateral rail about {1:0}%.",
                    cfg.EffectiveGain * s.DetentResistPct,
                    cfg.EffectiveGain * s.ColumnPinForcePct);

                if (s.IsPrnd && s.HasPrndLockout)
                {
                    string gapName = s.PrndLockoutGap == PrndLockoutGap.PR ? "P-R"
                        : s.PrndLockoutGap == PrndLockoutGap.RN ? "R-N" : "N-D";
                    double band = cfg.EffectiveGain * (s.IsPrndLockoutHardMode ? 100 : s.PrndLockoutForcePct);

                    lane += string.Format("  The {0} lockout runs about {1:0}%{2}.",
                        gapName, band, s.IsPrndLockoutHardMode ? hardNote : "");
                }

                LockoutSummary.Text = lane + capped;
                return;
            }

            double wall = cfg.EffectiveGain * s.ChannelWallForcePct;

            string gate;
            if (geo.LockoutIsSlot)
            {
                int gear = geo.GearFor(geo.LockoutSlotColumn, geo.LockoutSlotDir);
                gate = string.Format(", the {0} slot's lockout about {1:0}%{2}",
                    geo.LabelFor(gear), toll, s.IsLockoutHardMode ? hardNote : "");
            }
            else if (geo.HasLockout)
            {
                gate = string.Format(", the lockout between {0} and {1} about {2:0}%{3}",
                    ColumnGears(geo, (Column)geo.LockoutGapIndex),
                    ColumnGears(geo, (Column)(geo.LockoutGapIndex + 1)),
                    toll, s.IsLockoutHardMode ? hardNote : "");
            }
            else
            {
                gate = ", no lockout";
            }

            string repaired = "";
            if (geo.LockoutPlacementRepaired)
            {
                repaired = geo.EffectiveLockoutPlacement == LockoutPlacement.Off
                    ? "  The chosen slot holds no gear in this pattern, so the lockout is off."
                    : "  This pattern has no such gap, so the gate guards its last one.";
            }

            LockoutSummary.Text = string.Format(
                "Of what the base can produce: gate walls about {0:0}%{1}.{2}{3}",
                wall, gate, repaired, capped);
        }

        /// <summary>The two gears a device column holds, as the plan view would label them.</summary>
        private static string ColumnGears(GateGeometry geo, Column c)
        {
            int fwd = geo.GearFor(c, ShiftDir.Fwd);
            int back = geo.GearFor(c, ShiftDir.Back);
            return (fwd > 0 ? geo.LabelFor(fwd) : "-") + "/" + (back > 0 ? geo.LabelFor(back) : "-");
        }

        private double DisplayedTuningValue(string property, double raw)
        {
            List<TitledSlider> sliders;
            if (_slidersByProperty.TryGetValue(property, out sliders))
            {
                foreach (TitledSlider slider in sliders)
                {
                    var scaled = slider as ScaledTitledSlider;
                    if (scaled != null) return scaled.ToDisplayValue(raw);
                }
            }
            return raw;
        }

        /// <summary>
        /// The line under the lockout dials: where the gate actually landed, in the gears'
        /// own labels, with any repair spelled out. Asks a freshly built geometry - the
        /// effective answer lives there, never re-derived here.
        /// </summary>
        private void RefreshLockoutPlacementSummary()
        {
            if (LockoutPlacementSummary == null || Plugin == null || Plugin.Settings == null) return;

            ShifterSettings s = Plugin.Settings;
            if (!s.IsHPattern) return;

            GateGeometry geo = s.ToEngineConfig().BuildGeometry();

            bool french = AB9Localization.IsFrench;
            string text;
            if (geo.LockoutIsSlot)
            {
                int gear = geo.GearFor(geo.LockoutSlotColumn, geo.LockoutSlotDir);
                text = string.Format(AB9Localization.Translate("The lockout guards the {0} slot.", french),
                    geo.LabelFor(gear));
                if (gear == GateGeometry.ReverseGearNumber)
                    text += " " + AB9Localization.Translate(
                        "It arms at 20 km/h in a forward gear, stays latched through neutral, and releases below 15 km/h or immediately in reverse. Stale telemetry fails open.", french);
            }
            else if (geo.HasLockout)
            {
                text = string.Format(AB9Localization.Translate("The lockout guards the crossing between {0} and {1}.", french),
                    ColumnGears(geo, (Column)geo.LockoutGapIndex),
                    ColumnGears(geo, (Column)(geo.LockoutGapIndex + 1)));
            }
            else
            {
                text = AB9Localization.Translate("No lockout on this pattern.", french);
            }

            if (geo.LockoutPlacementRepaired)
            {
                text += geo.EffectiveLockoutPlacement == LockoutPlacement.Off
                    ? AB9Localization.Translate(" The chosen slot holds no gear in this pattern, so the lockout is off.", french)
                    : AB9Localization.Translate(" This pattern has no such gap, so the gate guards its last one.", french);
            }

            LockoutPlacementSummary.Text = text;
        }

        /// <summary>
        /// The Wall bite distance slider accepts up to 6000, but the geometry silently clamps
        /// the effective bite lower whenever the corridor leaves no room for it (see
        /// <see cref="ForceComposer.WallRampCeiling"/>). Spelling that out here is what item
        /// #1 of the enhancement brief asked for: a user should see a value being overridden
        /// immediately, not discover it through a support conversation and empirical testing.
        /// </summary>
        private void RefreshWallRampSummary()
        {
            if (WallRampSummary == null || Plugin == null || Plugin.Settings == null) return;

            ShifterSettings s = Plugin.Settings;
            EngineConfig cfg = s.ToEngineConfig();
            ForceComposer composer = new ForceComposer(cfg.BuildGeometry(), cfg);
            int ceiling = composer.WallRampCeiling;

            WallRampSummary.Text = ceiling < s.WallRamp
                ? string.Format(
                    "Limited here to {0:0.##} / 100. Widen Pattern width or narrow Gear-slot width to allow a softer wall. Your requested value is kept.",
                    DisplayedTuningValue("WallRamp", ceiling))
                : "The wall uses the bite distance you selected.";
        }

        /// <summary>
        /// Same clamp-visibility treatment as <see cref="RefreshWallRampSummary"/>, for item #2
        /// of the enhancement brief: the Neutral tunnel width slider accepts up to 4000, but
        /// <see cref="ForceComposer.ChannelFreeDepthCeiling"/> silently clamps it to the neutral
        /// channel's own enter band. One mechanism for both dials rather than two one-off
        /// displays.
        /// </summary>
        private void RefreshChannelFreeDepthSummary()
        {
            if (ChannelFreeDepthSummary == null || Plugin == null || Plugin.Settings == null) return;

            ShifterSettings s = Plugin.Settings;
            EngineConfig cfg = s.ToEngineConfig();
            ForceComposer composer = new ForceComposer(cfg.BuildGeometry(), cfg);
            int ceiling = composer.ChannelFreeDepthCeiling;
            int halfWidth = composer.NeutralFreeHalfWidth;

            ChannelFreeDepthSummary.Text = ceiling < s.ChannelFreeDepth
                ? string.Format(
                    "Free width in use: {0:0.##} / 100. Returning to neutral currently limits this width. Your requested value is kept.",
                    DisplayedTuningValue("ChannelFreeDepth", halfWidth))
                : "The blue band shows the free space you selected.";
        }

        /// <summary>
        /// The two numbers a hand actually cares about on a short-throw gate - where the gear
        /// seats and where the lever stops - and neither is the number on any one slider. The
        /// landing carries its own floor, a wall asked for past the end of travel is simply never
        /// met, and with the stop at zero there is no bottom at all. Same clamp-visibility
        /// treatment as the two summaries above, and the same reason: a user should see a value
        /// being overridden immediately rather than discover it by feel.
        /// </summary>
        private void RefreshSlotThrowSummary()
        {
            if (SlotThrowSummary == null || Plugin == null || Plugin.Settings == null) return;

            ShifterSettings s = Plugin.Settings;
            if (!s.IsHPattern) return;

            EngineConfig cfg = s.ToEngineConfig();
            ForceComposer composer = new ForceComposer(cfg.BuildGeometry(), cfg);

            int seat = composer.StrokeSeatDepth;
            int stop = composer.StrokeStopDepth;

            string text;
            if (s.SlotStopForcePct <= 0)
            {
                text = "The gear can register early, but the lever still travels to the base stop. Enable Gear-slot end stop in Feel to give it a shorter, definite finish.";
            }
            else if (stop >= GateGeometry.AxisCenter)
            {
                text = "The selected end stop is beyond the base travel. Shorten Gear throw length or Room past the seated gear to bring it within reach.";
            }
            else
            {
                text = "The gear has its own end stop, with room to settle after it engages.";
            }

            if (s.SlotOvertravel < s.WallRamp)
            {
                text += " Extra room has been kept for smooth contact. Lower Wall bite distance if you want a shorter finish.";
            }

            if (seat <= s.ChannelHalfExit)
            {
                text += " The gear registers while the lever is still close to neutral. Increase Gear throw length or reduce Leaving neutral under Advanced gear detection.";
            }

            SlotThrowSummary.Text = text;
        }

        /// <summary>
        /// Where the four PRND positions actually land, and the same clamp-visibility treatment as
        /// the two summaries above for the notch: it is bounded by the room the hump beside it
        /// needs, which is a fact about the lane length and the wall bite rather than about the
        /// notch slider.
        /// </summary>
        private void RefreshPrndLaneSummary()
        {
            if (PrndLaneSummary == null || Plugin == null || Plugin.Settings == null) return;

            ShifterSettings s = Plugin.Settings;
            if (!s.IsPrnd) return;

            EngineConfig cfg = s.ToEngineConfig();
            ForceComposer composer = new ForceComposer(cfg.BuildGeometry(), cfg);
            PrndLane lane = cfg.BuildPrndLane();

            string text = string.Format("Selector order: {0} / {1} / {2} / {3}.",
                lane.LabelFor(0), lane.LabelFor(1), lane.LabelFor(2), lane.LabelFor(3));

            int ceiling = composer.PrndNotchHalfWidthCeiling;
            if (ceiling < s.PrndNotchHalfWidth)
            {
                text += ceiling > 0
                    ? string.Format(
                        " Free movement is limited here to {0:0.##} / 100. Increase PRND selector travel or lower Wall bite distance for more room.",
                        DisplayedTuningValue("PrndNotchHalfWidth", ceiling))
                    : " The positions are too close for free movement. Increase PRND selector travel for smoother clicks.";
            }

            if (s.HasPrndLockout)
            {
                int band = composer.PrndLockoutEffectiveHalfWidth;
                if (band <= 0)
                {
                    text += " There is no room for this lockout. Increase selector travel or reduce free movement at each position.";
                }
                else if (band != s.PrndLockoutHalfWidth)
                {
                    text += " The lockout is narrower than requested so both neighbouring positions remain usable.";
                }
                else
                {
                    text += " The lockout uses the width you selected.";
                }
            }

            PrndLaneSummary.Text = text;
        }

        private async void OnCalibrate(object sender, RoutedEventArgs e)
        {
            if (Plugin == null || _preparingCalibration) return;
            _preparingCalibration = true;
            CalibrateButton.IsEnabled = false;
            try
            {
                if (!await Plugin.PrepareCalibrationAsync()) return;
                ShifterEngine engine = AB9ShifterPlugin.Engine;
                if (engine == null) return;
                Plugin.LastCalibration.Clear();
                _renderedCalibrationCount = -1;
                CalibrationResultBorder.Visibility = Visibility.Collapsed;
                _stopAfterCalibration = true;
                _calibrationStarted = false;
                // Queue the probes before Start: acquiring the device must never run the
                // previous profile's ordinary forces while this first-run action waits.
                engine.RequestCalibration();
                Plugin.Settings.Enabled = true;
                Plugin.PushSettingsToEngine();
                // Device acquisition remains on the engine thread. The UI stays responsive
                // while the same Measure action opens the base for a first-run calibration.
                for (int attempt = 0; attempt < 30 && (engine == null || !engine.IsRunning || !engine.Snapshot.DeviceConnected); attempt++)
                {
                    await System.Threading.Tasks.Task.Delay(200);
                    engine = AB9ShifterPlugin.Engine;
                }
                if (engine == null || !engine.IsRunning || !engine.Snapshot.DeviceConnected)
                {
                    string detail = engine != null ? engine.Snapshot.StatusMessage : null;
                    if (engine != null) engine.CancelCalibration();
                    _stopAfterCalibration = false;
                    Plugin.Settings.Enabled = false;
                    string message = "The base could not be opened. Check its connection and close other applications using it.";
                    if (!string.IsNullOrWhiteSpace(detail)) message += "\n\n" + detail;
                    MessageBox.Show(message,
                        "AB9 Active Shifter", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
            }
            catch (Exception ex)
            {
                AB9ShifterPlugin.Engine?.CancelCalibration();
                _stopAfterCalibration = false;
                Plugin.Settings.Enabled = false;
                Log.Error("Could not measure polarity", ex);
                CalibrationResultPanel.Children.Add(new TextBlock { Text = ex.Message, TextWrapping = TextWrapping.Wrap });
                CalibrationResultBorder.Visibility = Visibility.Visible;
            }
            finally
            {
                _preparingCalibration = false;
                RefreshWorkspace();
            }
        }

        private async void CompleteCalibrationSetup()
        {
            if (Plugin == null) return;
            Plugin.Settings.Enabled = false;
            bool measured = true;
            foreach (CalibrationTarget target in (CalibrationTarget[])Enum.GetValues(typeof(CalibrationTarget)))
            {
                CalibrationResult result;
                if (!Plugin.LastCalibration.TryGetValue(target, out result) ||
                    (result.Outcome != CalibrationOutcome.Correct && result.Outcome != CalibrationOutcome.Inverted))
                    measured = false;
            }
            if (measured && Plugin.CurrentOperatingMode == OperatingMode.Ab9Native)
            {
                // Calibration temporarily removed onboard resistance. Restore this profile's
                // shared percentages as the final setup action, keeping virtual output off.
                _preparingCalibration = true;
                try { await Plugin.ApplyNativeProfileAsync(); }
                catch (Exception ex) { Log.Error("Could not restore base effects after calibration", ex); }
                finally { _preparingCalibration = false; }
            }
            RefreshNativeUi();
            UpdateCalibrationSection();
        }

        private void OnCancelCalibration(object sender, RoutedEventArgs e)
        {
            ShifterEngine engine = AB9ShifterPlugin.Engine;
            if (engine != null) engine.CancelCalibration();
        }

        private int _renderedCalibrationCount = -1;

        private void RefreshCalibrationResults()
        {
            if (Plugin == null || CalibrationResultPanel == null) return;

            int count = Plugin.LastCalibration.Count;
            if (count == _renderedCalibrationCount) return;
            _renderedCalibrationCount = count;

            CalibrationResultPanel.Children.Clear();

            if (count == 0)
            {
                CalibrationResultBorder.Visibility = Visibility.Collapsed;
                return;
            }

            CalibrationResultBorder.Visibility = Visibility.Visible;

            foreach (CalibrationTarget target in (CalibrationTarget[])Enum.GetValues(typeof(CalibrationTarget)))
            {
                CalibrationResult result;
                if (!Plugin.LastCalibration.TryGetValue(target, out result)) continue;

                CalibrationResultPanel.Children.Add(new TextBlock
                {
                    Text = result.Message,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 1, 0, 1),
                    Foreground = ResultBrush(result.Outcome)
                });
            }
        }

        private void OnToggleRecord(object sender, RoutedEventArgs e)
        {
            ShifterEngine engine = AB9ShifterPlugin.Engine;
            if (engine == null) return;

            // Anything recorded is savable, not only a recording still running. The buffer wraps
            // now so it no longer stops itself - but a trace held from an earlier session, or one
            // the engine stopped for its own reasons, must still be reachable. This used to test
            // IsRecording alone, and the press meant to save a full buffer fell straight through
            // to Start() and threw the trace away without a word.
            if (engine.Trace.IsRecording || engine.Trace.Count > 0)
            {
                try
                {
                    int ticks = engine.Trace.Count;
                    long dropped = engine.Trace.Dropped;
                    string path = engine.SaveTrace(null, PluginInfo.Version);

                    RecordStatus.Text = dropped > 0
                        ? "Saved the last " + ticks + " ticks (of " + (dropped + ticks) +
                          " recorded) to " + path
                        : "Saved " + ticks + " ticks to " + path;
                }
                catch (Exception ex)
                {
                    RecordStatus.Text = "Could not save the trace: " + ex.Message;
                }

                RecordButton.Content = "Start recording";
                return;
            }

            engine.Trace.Start();
            RecordButton.Content = "Stop and save";
            RecordStatus.Text = "Recording the last two minutes. Make the movement that misbehaves, " +
                                "then stop - or leave this running and stop it after something goes wrong.";
        }

        private void OnOpenTraces(object sender, RoutedEventArgs e)
        {
            ShifterEngine engine = AB9ShifterPlugin.Engine;
            if (engine == null) return;

            try
            {
                System.IO.Directory.CreateDirectory(engine.TraceDirectory);
                System.Diagnostics.Process.Start(engine.TraceDirectory);
            }
            catch (Exception ex)
            {
                RecordStatus.Text = "Could not open the folder: " + ex.Message;
            }
        }

        private void OnResetForces(object sender, RoutedEventArgs e)
        {
            Reset(ShifterSettings.ResetScope.Forces, "force settings");
        }

        private void OnResetGeometry(object sender, RoutedEventArgs e)
        {
            Reset(ShifterSettings.ResetScope.Geometry, "gate geometry");
        }

        private void OnResetEffects(object sender, RoutedEventArgs e)
        {
            Reset(ShifterSettings.ResetScope.Effects, "the telemetry effects (all back to off)");
        }

        private void OnResetEverything(object sender, RoutedEventArgs e)
        {
            Reset(ShifterSettings.ResetScope.Everything,
                  "every setting, including the measured polarity (you will need to calibrate again)");
        }

        private void Reset(ShifterSettings.ResetScope scope, string description)
        {
            if (Plugin == null || Plugin.Settings == null) return;

            if (MessageBox.Show(
                    "Reset " + description + " to defaults?",
                    "AB9 Active Shifter", MessageBoxButton.OKCancel, MessageBoxImage.Question)
                != MessageBoxResult.OK)
            {
                return;
            }

            Plugin.Settings.ResetToDefaults(scope);
            if (scope == ShifterSettings.ResetScope.Everything)
            {
                Plugin.Store.SetupCompleted = false;
                Plugin.SaveStore();
                RefreshWorkspace();
            }
            if (scope == ShifterSettings.ResetScope.Effects || scope == ShifterSettings.ResetScope.Everything)
            {
                if (Plugin.Effects != null) Plugin.Effects.Reset();
                Plugin.PushSettingsToEngine();
                BindEffectsEditor();
            }
            RefreshLockoutSummary();
            RefreshLockoutPlacementSummary();
            RefreshWallRampSummary();
            RefreshChannelFreeDepthSummary();
            RefreshSlotThrowSummary();
            RefreshPrndLaneSummary();
        }

        private static Brush ResultBrush(CalibrationOutcome outcome)
        {
            switch (outcome)
            {
                case CalibrationOutcome.Correct: return new SolidColorBrush(Color.FromRgb(0x36, 0xC7, 0x6A));
                case CalibrationOutcome.Inverted: return new SolidColorBrush(Color.FromRgb(0xE8, 0x8A, 0x1A));
                case CalibrationOutcome.Inconclusive: return new SolidColorBrush(Color.FromRgb(0xC7, 0x3B, 0x3B));
                default: return SystemColors.ControlTextBrush;
            }
        }

        /// <summary>Bindable view of the engine snapshot for the status panels.</summary>
        private sealed class StatusModel : INotifyPropertyChanged
        {
            private string _status = "Not started";
            private string _deviceText = "Base: -";
            private string _outputText = "Output: -";
            private string _gearText = "Gear: -";
            private string _loopText = "Loop: -";
            private string _axisText = "X: -   Y: -";
            private string _stateText = "State: -";

            public string Status { get { return _status; } private set { Set(ref _status, value, "Status"); } }
            public string DeviceText { get { return _deviceText; } private set { Set(ref _deviceText, value, "DeviceText"); } }
            public string OutputText { get { return _outputText; } private set { Set(ref _outputText, value, nameof(OutputText)); } }
            public string GearText { get { return _gearText; } private set { Set(ref _gearText, value, "GearText"); } }
            public string LoopText { get { return _loopText; } private set { Set(ref _loopText, value, "LoopText"); } }
            public string AxisText { get { return _axisText; } private set { Set(ref _axisText, value, "AxisText"); } }
            public string StateText { get { return _stateText; } private set { Set(ref _stateText, value, "StateText"); } }

            public void Update(EngineSnapshot snap, GearOutputMode selectedOutput, bool running)
            {
                Status = snap.StatusMessage ?? "";

                DeviceText = snap.DeviceConnected
                    ? "Base: connected" + (string.IsNullOrEmpty(snap.DeviceName) ? "" : " (" + snap.DeviceName + ")")
                    : "Base: not connected";

                string outputName = selectedOutput == GearOutputMode.LinuxUdp ? "Linux UDP"
                    : selectedOutput == GearOutputMode.ControlMapper ? "Control Mapper" : "vJoy";
                OutputText = !running ? outputName + ": not active"
                    : snap.OutputMode != selectedOutput ? outputName + ": changing output"
                    : snap.OutputConnected ? outputName + (selectedOutput == GearOutputMode.ControlMapper ? ": roles active" : ": connected")
                    : outputName + ": " + (snap.OutputError ?? "not connected");
                GearText = (snap.HandbrakeMode ? "Handbrake: " : "Gear: ") + snap.GearLabel;
                LoopText = snap.LoopHz > 0 ? "Loop: " + Math.Round(snap.LoopHz) + " Hz" : "Loop: idle";
                AxisText = "X: " + snap.X + "   Y: " + snap.Y;
                StateText = "State: " + snap.State + (snap.Column == Column.None ? "" : " in column " + snap.Column);
            }

            public event PropertyChangedEventHandler PropertyChanged;

            private void Set(ref string field, string value, string name)
            {
                if (field == value) return;
                field = value;

                PropertyChangedEventHandler handler = PropertyChanged;
                if (handler != null) handler(this, new PropertyChangedEventArgs(name));
            }
        }
    }
}
