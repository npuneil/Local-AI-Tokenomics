using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using SurfaceTokenomics.Core;
using Windows.Foundation;
using Windows.UI;
using CoreProjection = SurfaceTokenomics.Core.Projection;

namespace SurfaceTokenomics_App.Controls;

public sealed partial class SurfaceDashboard : UserControl
{
    private readonly DataSpine _data;
    private readonly TokenomicsEngine _engine;
    private readonly ComputeForecaster _forecaster;
    private readonly List<string> _siliconKeys;
    private readonly List<string> _siliconLabels;
    private static readonly string[] SizeOrder = { "XS", "S", "M", "L", "XL", "XXL" };

    private ClientConfig _client = new();
    private readonly List<RowState> _rows = new();
    private CoreProjection? _last;
    // Deployed on-prem edge tier (complex-work offload target): null => auto-derive from
    // the fleet's silicon; else "ondevice" | "desktop" | "departmental". Caps how much
    // complex (M/L) work can move local — the Dev Box upsell lever.
    private string? _edgeTier;
    private bool _loading;
    private List<CloudModel> _catalog = new();

    // ---- device x silicon lookups (fleet editor) ----
    private readonly List<string> _deviceOrder = new();
    private readonly Dictionary<string, List<string>> _silByDevice = new();
    private readonly Dictionary<string, string> _tierByDs = new();
    private List<string> _personaKeys = new();
    private List<string> _personaLabels = new();

    // ---- process-flow state ----
    private int _step = 1;
    private static readonly (string Title, string Time)[] StepDefs =
    {
        ("The Fleet", "~2 min"),
        ("Cloud AI Intake", "~2 min"),
        ("The Memory Tax", "~3 min"),
        ("Three Plans", "~4 min"),
        ("What Moves to the Edge", "~4 min"),
        ("The Surface Investment", "~3 min"),
        ("The Payoff", "~3 min"),
        ("The Roadmap", "~3 min"),
    };
    private StackPanel[] _stepPanels = Array.Empty<StackPanel>();
    private Border[] _chipBorders = Array.Empty<Border>();
    private Border[] _chipBadges = Array.Empty<Border>();
    private TextBlock[] _chipBadgeTexts = Array.Empty<TextBlock>();
    private TextBlock[] _chipTitles = Array.Empty<TextBlock>();

    // Surface palette
    private static readonly Color CNavy = Hex("#0A1F44");
    private static readonly Color CBlue = Hex("#0078D4");
    private static readonly Color CGreen = Hex("#1E7A46");
    private static readonly Color CRed = Hex("#B23A2A");
    private static readonly Color CAmber = Hex("#B97C14");
    private static readonly Color CMuted = Hex("#6B7280");
    private static readonly Color CLine = Hex("#D9DCE3");

    private sealed class RowState
    {
        public string Persona = "";
        public string Label = "Seat";
        public double TasksPerDay = 10;
        public double RoutineShare = 0.8;
        public int Count;
        public string Silicon = "snapdragon_x2";
        public string LocalSize = "XS";
        public int? Ram;   // null => use the silicon tier's default memory_gb
    }

    public SurfaceDashboard()
    {
        InitializeComponent();
        _data = DataSpine.Load();
        _engine = new TokenomicsEngine(_data);
        _forecaster = new ComputeForecaster(_data);
        _siliconKeys = _data.Silicon.Tiers.Keys.ToList();
        _siliconLabels = _siliconKeys
            .Select(k => _data.Silicon.Tiers[k].Label.Replace("Surface \u00d7 ", "")).ToList();

        BuildSiliconLookups();
        _personaKeys = _data.Personas.Library.Keys.ToList();
        _personaLabels = _personaKeys.Select(k => _data.Personas.Library[k].Label).ToList();
        PopulatePricing();

        foreach (var c in _data.ListClients())
            ClientPicker.Items.Add(c);
        // Default to the flagship demo client (prefer Zava University for the
        // Higher-Ed demo, then zava, else first non-template).
        var clients = _data.ListClients();
        var initial = clients.Contains("zava_university") ? "zava_university"
            : clients.Contains("zava") ? "zava"
            : clients.FirstOrDefault(c => c != "_template") ?? clients.First();
        ClientPicker.SelectedItem = initial;

        BuildStepRail();
        ApplyStep(1);
    }

    // ---- process flow (guided 6-step conversation) -------------------------
    private void BuildSiliconLookups()
    {
        string[] silOrder = { "Snapdragon", "Intel", "NVIDIA" };
        foreach (var kv in _data.Silicon.Tiers)
        {
            var t = kv.Value;
            if (string.IsNullOrEmpty(t.Device) || string.IsNullOrEmpty(t.Silicon)) continue;
            _tierByDs[t.Device + "|" + t.Silicon] = kv.Key;
            if (!_silByDevice.ContainsKey(t.Device)) { _silByDevice[t.Device] = new(); _deviceOrder.Add(t.Device); }
            if (!_silByDevice[t.Device].Contains(t.Silicon)) _silByDevice[t.Device].Add(t.Silicon);
        }
        foreach (var d in _deviceOrder.ToList())
            _silByDevice[d] = _silByDevice[d].OrderBy(s => Array.IndexOf(silOrder, s)).ToList();
    }

    private string TierFromDs(string device, string silicon)
    {
        if (_tierByDs.TryGetValue(device + "|" + silicon, out var k)) return k;
        if (_silByDevice.TryGetValue(device, out var sl) && sl.Count > 0
            && _tierByDs.TryGetValue(device + "|" + sl[0], out var k2)) return k2;
        return _siliconKeys.Count > 0 ? _siliconKeys[0] : "snapdragon_x2";
    }

    private void BuildStepRail()
    {
        _stepPanels = new[] { Step1, StepIntake, Step2, Step3, Step4, Step5, Step6, Step7 };
        int n = StepDefs.Length;
        _chipBorders = new Border[n];
        _chipBadges = new Border[n];
        _chipBadgeTexts = new TextBlock[n];
        _chipTitles = new TextBlock[n];
        StepRail.Children.Clear();
        for (int i = 0; i < n; i++)
        {
            int stepNo = i + 1;
            var badgeText = new TextBlock
            {
                Text = stepNo.ToString(), FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            var badge = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12),
                VerticalAlignment = VerticalAlignment.Center, Child = badgeText,
            };
            var title = new TextBlock
            {
                Text = StepDefs[i].Title, FontSize = 12.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var inner = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            inner.Children.Add(badge);
            inner.Children.Add(title);
            var chip = new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(11, 7, 13, 7),
                Tag = stepNo, Child = inner,
            };
            chip.Tapped += StepChip_Click;
            _chipBorders[i] = chip; _chipBadges[i] = badge; _chipBadgeTexts[i] = badgeText; _chipTitles[i] = title;
            StepRail.Children.Add(chip);
        }
    }

    private void ApplyStep(int n)
    {
        int total = StepDefs.Length;
        _step = Math.Clamp(n, 1, total);

        for (int i = 0; i < _stepPanels.Length; i++)
            _stepPanels[i].Visibility = (i == _step - 1) ? Visibility.Visible : Visibility.Collapsed;

        int pct = (int)Math.Round(_step * 100.0 / total);
        StepProgress.Value = pct;
        StepCounterText.Text = $"{pct}% complete \u00b7 Step {_step} of {total}";
        StepTitleText.Text = StepDefs[_step - 1].Title;
        StepTimeText.Text = StepDefs[_step - 1].Time;

        var navy = new SolidColorBrush(CNavy);
        var green = new SolidColorBrush(CGreen);
        var white = new SolidColorBrush(Hex("#FFFFFF"));
        var muted = new SolidColorBrush(CMuted);
        var doneTint = new SolidColorBrush(Hex("#E2F1E8"));
        var line = new SolidColorBrush(CLine);
        for (int i = 0; i < _chipBorders.Length; i++)
        {
            bool current = i == _step - 1;
            bool done = i < _step - 1;
            _chipBorders[i].Background = current ? navy : (done ? doneTint : null);
            _chipBorders[i].BorderThickness = new Thickness(current ? 0 : 1);
            _chipBorders[i].BorderBrush = line;
            _chipBadges[i].Background = current ? white : (done ? green : null);
            _chipBadges[i].BorderThickness = new Thickness(current || done ? 0 : 1);
            _chipBadges[i].BorderBrush = muted;
            _chipBadgeTexts[i].Text = done ? "\u2713" : (i + 1).ToString();
            _chipBadgeTexts[i].Foreground = current ? navy : (done ? white : muted);
            _chipTitles[i].Foreground = current ? white : (done ? green : muted);
        }

        BackButton.IsEnabled = _step > 1;
        NextButton.IsEnabled = _step < total;
        StepScroller?.ChangeView(null, 0, null, true);
    }

    private void StepChip_Click(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is int n) ApplyStep(n);
    }
    private void Back_Click(object sender, RoutedEventArgs e) => ApplyStep(_step - 1);
    private void Next_Click(object sender, RoutedEventArgs e) => ApplyStep(_step + 1);

    // ---- export the on-device workload catalog to Excel --------------------
    private async void ExportWorkloads_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (App.Window is null) return;
            var picker = new Windows.Storage.Pickers.FileSavePicker
            {
                SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary,
                SuggestedFileName = "Surface Tokenomics - On-Device Workloads",
            };
            picker.FileTypeChoices.Add("Excel Workbook", new List<string> { ".xlsx" });
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.Window);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            // Write to a memory stream, then through the picked StorageFile (MSIX-safe).
            using var ms = new System.IO.MemoryStream();
            WorkloadsXlsx.Export(_data.Workloads, _data.Silicon.Tiers.Keys.ToList(),
                _data.Personas.Library.Keys.ToList(), ms);
            await Windows.Storage.FileIO.WriteBytesAsync(file, ms.ToArray());

            await ShowInfo("Workloads exported",
                $"{_data.Workloads.Library.Count} workloads written to:\n{file.Path}\n\n" +
                "Edit ROI and difficulty in the spreadsheet, then run the workloads import tool to feed it back in.");
        }
        catch (Exception ex)
        {
            await ShowInfo("Export failed", ex.Message);
        }
    }

    // ---- export the roadmap as a shareable HTML page ----------------------
    private async void ExportRoadmap_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (App.Window is null) return;
            var picker = new Windows.Storage.Pickers.FileSavePicker
            {
                SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary,
                SuggestedFileName = (_client?.DisplayName ?? "Surface AI Factory") + " - Local AI Roadmap",
            };
            picker.FileTypeChoices.Add("Web page", new List<string> { ".html" });
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.Window);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSaveFileAsync();
            if (file is null) return;
            string html = RoadmapHtml.Build(_data.Workloads, _client?.DisplayName, _client?.Industry);
            await Windows.Storage.FileIO.WriteTextAsync(file, html);
            await ShowInfo("Roadmap exported",
                $"Saved to:\n{file.Path}\n\nShareable HTML \u2014 opens in any browser and prints to PDF.");
        }
        catch (Exception ex)
        {
            await ShowInfo("Export failed", ex.Message);
        }
    }

    private async System.Threading.Tasks.Task ShowInfo(string title, string body)
    {
        var dlg = new ContentDialog
        {
            Title = title, Content = body, CloseButtonText = "OK", XamlRoot = this.XamlRoot,
        };
        await dlg.ShowAsync();
    }

    // ---- client load -------------------------------------------------------
    private void ClientPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ClientPicker.SelectedItem is not string name) return;
        LoadClient(name);
    }

    private void LoadClient(string name)
    {
        _loading = true;
        try
        {
            _client = _data.LoadClient(name);
            HeaderTitle.Text = _client.DisplayName + " · Surface Tokenomics";
            HeaderSubtitle.Text = string.IsNullOrWhiteSpace(_client.Subtitle)
                ? "Local AI on Surface — the financial case" : _client.Subtitle;
            HeaderTagline.Text = _client.Tagline ?? "";
            ApplyLogo(_client);

            // scenario sliders from client config
            var sc = _client.Scenario ?? new ScenarioConfig();
            var abs = sc.LocalComplexAbsorption;
            Y2Slider.Value = SnapTo5((abs != null && abs.Count > 1 ? abs[1] : 0.40) * 100);
            Y3Slider.Value = SnapTo5((abs != null && abs.Count > 2 ? abs[2] : 0.65) * 100);
            GrowthSlider.Value = SnapTo5(sc.TaskGrowthYoy * 100);
            DeclineSlider.Value = Math.Round(sc.PriceDeclineYoy * 100);
            DaysSlider.Value = SnapTo5(sc.BusinessDays);

            // On-prem edge tier: null => Auto (from fleet). Map to the combo (0=Auto).
            _edgeTier = string.IsNullOrWhiteSpace(sc.EdgeTier) ? null : sc.EdgeTier!.Trim().ToLowerInvariant();
            if (EdgeTierCombo != null)
                EdgeTierCombo.SelectedIndex = _edgeTier switch
                {
                    "ondevice" or "on_device" => 1,
                    "desktop" or "on_prem_desktop" => 2,
                    "departmental" or "on_prem_departmental" => 3,
                    _ => 0,
                };

            BuildFleet();

            // Prefill Step-1 intake from the client's subscription config, if present.
            if (SubPeriodCombo != null)
            {
                if (_client.Subscription is { Enabled: true } sub && sub.PerSeatPerYear > 0)
                {
                    SubEnabledToggle.IsOn = true;
                    SubProductBox.Text = string.IsNullOrWhiteSpace(sub.Label) ? "Microsoft 365 Copilot" : sub.Label;
                    SubCostBox.Value = Math.Round(sub.PerSeatPerYear);
                    SubPeriodCombo.SelectedIndex = 1; // seat / year
                    SubUsersBox.Value = 0;
                }
                else
                {
                    SubEnabledToggle.IsOn = true;
                    SubProductBox.Text = "Microsoft 365 Copilot";
                    SubCostBox.Value = 30;
                    SubPeriodCombo.SelectedIndex = 0; // seat / month (representative M365 Copilot)
                    SubUsersBox.Value = 0;
                }
                // Metered baseline is a live-intake input; no shipped client carries one.
                MeteredKnownToggle.IsOn = false;
                MeteredAnnualBox.Value = 0;
                RecomputeIntakeState();
            }
        }
        finally { _loading = false; }
        Recompute();
    }

    private static double SnapTo5(double v) => Math.Round(v / 5.0) * 5.0;

    // ---- fleet editor ------------------------------------------------------
    private void BuildFleet()
    {
        _rows.Clear();
        foreach (var row in _client.Fleet)
        {
            _data.Personas.Library.TryGetValue(row.Persona ?? "", out var arch);
            var rs = new RowState
            {
                Persona = row.Persona ?? "",
                Label = !string.IsNullOrWhiteSpace(row.Label) ? row.Label! : arch?.Label ?? "Seat",
                TasksPerDay = row.TasksPerDay ?? arch?.TasksPerDay ?? 10,
                RoutineShare = row.RoutineShare ?? arch?.RoutineShare ?? 0.8,
                Count = (int)Math.Round(row.Count),
                Silicon = row.Silicon ?? arch?.DefaultSilicon ?? "snapdragon_x2",
                LocalSize = row.LocalSize ?? arch?.DefaultLocalSize ?? "XS",
                Ram = row.RamGb is double rg ? (int)Math.Round(rg) : (int?)null,
            };
            if (!_data.Silicon.Tiers.ContainsKey(rs.Silicon)) rs.Silicon = _siliconKeys[0];
            _rows.Add(rs);
        }
        RenderFleet();
    }

    private void RenderFleet()
    {
        FleetPanel.Children.Clear();
        foreach (var rs in _rows) FleetPanel.Children.Add(BuildFleetRow(rs));
        FleetTotalText.Text = "Fleet " + FmtInt(_rows.Sum(r => r.Count));
    }

    private void AddPersona_Click(object sender, RoutedEventArgs e)
    {
        string pkey = _personaKeys.Contains("knowledge_worker") ? "knowledge_worker"
            : (_personaKeys.Count > 0 ? _personaKeys[0] : "");
        _data.Personas.Library.TryGetValue(pkey, out var arch);
        var rs = new RowState
        {
            Persona = pkey,
            Label = "New persona",
            TasksPerDay = arch?.TasksPerDay ?? 10,
            RoutineShare = arch?.RoutineShare ?? 0.8,
            Count = 1000,
            Silicon = _data.Silicon.Tiers.ContainsKey("snapdragon_x2") ? "snapdragon_x2" : _siliconKeys[0],
            LocalSize = arch?.DefaultLocalSize ?? "S",
        };
        _rows.Add(rs);
        RenderFleet();
        Recompute();
    }

    private FrameworkElement BuildFleetRow(RowState rs)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(74) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });

        // 0: editable persona name
        var name = new TextBox { Text = rs.Label, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
        name.TextChanged += (s, e) => rs.Label = name.Text;
        Grid.SetColumn(name, 0);

        // 1: role (archetype). Its SelectionChanged is wired AFTER the device/silicon/size
        // pickers exist, so it can auto-suggest them from the persona's defaults.
        var role = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 };
        foreach (var lbl in _personaLabels) role.Items.Add(lbl);
        role.SelectedIndex = _personaKeys.IndexOf(rs.Persona);
        Grid.SetColumn(role, 1);

        // 2: seats
        var count = new NumberBox
        {
            Value = rs.Count, SmallChange = 100, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden,
            Minimum = 0, VerticalAlignment = VerticalAlignment.Center, FontSize = 12,
        };
        count.ValueChanged += (s, e) =>
        {
            if (!double.IsNaN(count.Value)) rs.Count = Math.Max(0, (int)Math.Round(count.Value));
            Recompute();
        };
        Grid.SetColumn(count, 2);

        // 3: device, 4: silicon. Pro/Laptop mix-and-match Snapdragon or Intel; Laptop Ultra is always NVIDIA.
        var tier = _data.Silicon.Tiers.TryGetValue(rs.Silicon, out var td) ? td : null;
        string curDevice = tier?.Device ?? (_deviceOrder.Count > 0 ? _deviceOrder[0] : "");
        string curSil = tier?.Silicon ?? "";

        var deviceCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 };
        foreach (var dvc in _deviceOrder) deviceCombo.Items.Add(dvc);
        deviceCombo.SelectedIndex = Math.Max(0, _deviceOrder.IndexOf(curDevice));
        Grid.SetColumn(deviceCombo, 3);

        var silCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 };
        Grid.SetColumn(silCombo, 4);

        bool sync = false, applying = false;
        void FillSilicon(string device, string preferred)
        {
            sync = true;
            silCombo.Items.Clear();
            var list = _silByDevice.TryGetValue(device, out var l) ? l : new List<string>();
            foreach (var s in list) silCombo.Items.Add(s);
            int idx = list.IndexOf(preferred);
            silCombo.SelectedIndex = idx >= 0 ? idx : (list.Count > 0 ? 0 : -1);
            silCombo.IsEnabled = list.Count > 1;   // single-silicon device (Ultra -> NVIDIA) locks the picker
            sync = false;
        }
        FillSilicon(curDevice, curSil);

        // 5: RAM — configurable (8/16/32/64) on Snapdragon/Intel; fixed on NVIDIA.
        var ramOptions = _data.Silicon.RamOptionsGb.Count > 0
            ? _data.Silicon.RamOptionsGb : new List<int> { 8, 16, 32, 64 };
        var ramCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 };
        Grid.SetColumn(ramCombo, 5);
        bool ramSync = false;
        bool RamConfigurable(SiliconTier? t) =>
            t != null && !string.Equals(t.Vendor, "NVIDIA", StringComparison.OrdinalIgnoreCase) && _data.Silicon.RamPricing != null;
        void RefreshRam()
        {
            ramSync = true;
            var t = _data.Silicon.Tiers.TryGetValue(rs.Silicon, out var tt) ? tt : null;
            ramCombo.Items.Clear();
            if (RamConfigurable(t))
            {
                foreach (var r in ramOptions) ramCombo.Items.Add($"{r} GB");
                int def = rs.Ram ?? (int)Math.Round(t!.MemoryGb);
                int ix = ramOptions.IndexOf(def);
                ramCombo.SelectedIndex = ix >= 0 ? ix : Math.Max(0, ramOptions.IndexOf(16));
                ramCombo.IsEnabled = true;
            }
            else
            {
                ramCombo.Items.Add($"{(int)Math.Round(t?.MemoryGb ?? 0)} GB");
                ramCombo.SelectedIndex = 0;
                ramCombo.IsEnabled = false;   // NVIDIA is a fixed-RAM tier
            }
            ramSync = false;
        }
        // 6: local ceiling — AUTO-DERIVED from silicon + RAM via SCOPE (read-only).
        // The largest t-shirt size a device can host interactively is a physics result,
        // not a manual pick: DeviceCeiling(silicon, RAM). This keeps the fleet honest
        // (you can't ask a Snapdragon to host a 70B) and ties the local-headroom signal
        // to the two things that actually move it — silicon and memory.
        var sizeText = new TextBlock
        {
            FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        var sizeBadge = new Border
        {
            CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 3, 8, 3),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Child = sizeText,
        };
        Grid.SetColumn(sizeBadge, 6);

        void UpdateLocalCeiling()
        {
            var t = _data.Silicon.Tiers.TryGetValue(rs.Silicon, out var tt) ? tt : null;
            double? ramForCalc = (t != null && RamConfigurable(t)) ? rs.Ram : null;
            string? ceiling = t != null ? _forecaster.DeviceCeiling(t, ramForCalc) : null;
            rs.LocalSize = ceiling ?? "XS";
            var (bg, fg) = SizeBadgeColors(rs.LocalSize);
            sizeText.Text = ceiling ?? "\u2014";
            sizeText.Foreground = new SolidColorBrush(fg);
            sizeBadge.Background = new SolidColorBrush(WithAlpha(bg, 34));
            int ramShown = (int)Math.Round(ramForCalc ?? t?.MemoryGb ?? 0);
            string band = (t != null && ceiling != null) ? _forecaster.Band(ramShown, ceiling).ToString() : "";
            ToolTipService.SetToolTip(sizeBadge, t == null ? "Local ceiling"
                : $"SCOPE local ceiling for {t.Label} @ {ramShown} GB: {ceiling ?? "none"}"
                  + (band.Length > 0 ? $"  \u00b7  a {ceiling} model runs {band} at {ramShown} GB" : "")
                  + ". Auto-derived from silicon + memory — the largest model this device hosts interactively.");
        }

        ramCombo.SelectionChanged += (s, e) =>
        {
            if (ramSync || ramCombo.SelectedIndex < 0) return;
            var t = _data.Silicon.Tiers.TryGetValue(rs.Silicon, out var tt) ? tt : null;
            if (RamConfigurable(t) && ramCombo.SelectedIndex < ramOptions.Count)
                rs.Ram = ramOptions[ramCombo.SelectedIndex];
            UpdateLocalCeiling();
            if (!applying) Recompute();
        };
        RefreshRam();

        deviceCombo.SelectionChanged += (s, e) =>
        {
            if (applying || deviceCombo.SelectedIndex < 0) return;
            var dvc = _deviceOrder[deviceCombo.SelectedIndex];
            FillSilicon(dvc, silCombo.SelectedItem as string ?? "");
            rs.Silicon = TierFromDs(dvc, silCombo.SelectedItem as string ?? "");
            RefreshRam();
            UpdateLocalCeiling();
            Recompute();
        };
        silCombo.SelectionChanged += (s, e) =>
        {
            if (sync || applying || deviceCombo.SelectedIndex < 0 || silCombo.SelectedIndex < 0) return;
            var dvc = _deviceOrder[deviceCombo.SelectedIndex];
            rs.Silicon = TierFromDs(dvc, (string)silCombo.SelectedItem);
            RefreshRam();
            UpdateLocalCeiling();
            Recompute();
        };
        UpdateLocalCeiling();

        // Role auto-suggest: picking a role fills in the device, silicon and local size from
        // that persona's defaults. The seller can still override any of them afterward.
        role.SelectionChanged += (s, e) =>
        {
            if (role.SelectedIndex < 0) return;
            rs.Persona = _personaKeys[role.SelectedIndex];
            if (_data.Personas.Library.TryGetValue(rs.Persona, out var a))
            {
                rs.TasksPerDay = a.TasksPerDay;
                rs.RoutineShare = a.RoutineShare;
                applying = true;
                if (!string.IsNullOrEmpty(a.DefaultSilicon)
                    && _data.Silicon.Tiers.TryGetValue(a.DefaultSilicon, out var dt))
                {
                    int di = _deviceOrder.IndexOf(dt.Device);
                    if (di >= 0) deviceCombo.SelectedIndex = di;
                    FillSilicon(dt.Device, dt.Silicon);
                    rs.Silicon = a.DefaultSilicon;
                    rs.Ram = null;   // follow the suggested tier's default RAM
                    RefreshRam();
                }
                UpdateLocalCeiling();   // local ceiling follows the suggested silicon + RAM
                applying = false;
            }
            Recompute();
        };

        // 6: remove this persona (keep at least one)
        var remove = new Button
        {
            Content = new FontIcon { Glyph = "\uE74D", FontSize = 12 },
            Padding = new Thickness(7, 5, 7, 5), VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTipService.SetToolTip(remove, "Remove this persona");
        remove.Click += (s, e) =>
        {
            if (_rows.Count <= 1) return;
            _rows.Remove(rs);
            RenderFleet();
            Recompute();
        };
        Grid.SetColumn(remove, 7);

        grid.Children.Add(name);
        grid.Children.Add(role);
        grid.Children.Add(count);
        grid.Children.Add(deviceCombo);
        grid.Children.Add(silCombo);
        grid.Children.Add(ramCombo);
        grid.Children.Add(sizeBadge);
        grid.Children.Add(remove);
        return grid;
    }

    // ---- input events ------------------------------------------------------
    private void OnSliderChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (Y3Slider != null && Y2Slider != null && Y3Slider.Value < Y2Slider.Value && sender == Y2Slider)
            Y3Slider.Value = Y2Slider.Value;
        Recompute();
    }

    private void OnToggleChanged(object sender, RoutedEventArgs e) => Recompute();

    // On-prem edge tier selector: 0=Auto(null), 1=ondevice, 2=desktop, 3=departmental.
    private void EdgeTier_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _edgeTier = (EdgeTierCombo?.SelectedIndex ?? 0) switch
        {
            1 => "ondevice",
            2 => "desktop",
            3 => "departmental",
            _ => null,
        };
        Recompute();
    }

    // Live explanation of the effective complex-absorption ceiling: what the deployed
    // edge tier lets the sliders actually capture. Green when the edge fully unlocks the
    // complex pool; amber when the fleet caps it (the Dev Box upsell moment).
    private void UpdateEdgeNote(Scenario scn)
    {
        if (EdgeNote == null) return;
        double ceiling = _engine.EffectiveComplexCeiling(scn, scn.Industry);
        int pct = (int)Math.Round(ceiling * 100);
        string rung = _edgeTier switch
        {
            "ondevice" => "on-device NPU only",
            "desktop" => "a desktop GPU (RTX laptop concept)",
            "departmental" => "a departmental Surface RTX Spark Dev Box",
            _ => "the fleet's own silicon",
        };
        bool full = ceiling >= 0.999;
        if (EdgeNoteBorder != null)
            EdgeNoteBorder.Background = new SolidColorBrush(WithAlpha(full ? CGreen : CAmber, 28));
        EdgeNote.Foreground = new SolidColorBrush(full ? CGreen : CAmber);
        EdgeNote.Text = full
            ? $"With {rung}, complex work can run local up to your slider targets \u2014 the on-prem edge hosts the whole M/L pool ({pct}% ceiling). The Year-2/3 dials below are the adoption ramp."
            : pct <= 1
                ? $"With {rung}, complex M/L work can't run locally ({pct}% ceiling) \u2014 the laptop NPU caps at small models. Add a desktop GPU or a departmental Surface RTX Spark Dev Box to unlock the complex-work savings; the dials below then take effect."
                : $"With {rung}, only {pct}% of the complex pool can run local \u2014 the rest needs a heavier edge. Your Year-2/3 dials are capped to this ceiling; a departmental Dev Box lifts it to 100%.";
    }

    private void Preset_Skeptic(object sender, RoutedEventArgs e)
    {
        GrowthSlider.Value = 50; Y2Slider.Value = 20; Y3Slider.Value = 35; Recompute();
    }
    private void Preset_Default(object sender, RoutedEventArgs e)
    {
        GrowthSlider.Value = 100; DeclineSlider.Value = 25; Y2Slider.Value = 40; Y3Slider.Value = 65; Recompute();
    }
    private void Preset_Aggressive(object sender, RoutedEventArgs e)
    {
        GrowthSlider.Value = 150; DeclineSlider.Value = 15; Y2Slider.Value = 80; Y3Slider.Value = 90; Recompute();
    }

    // ---- cloud token pricing -----------------------------------------------
    private void PopulatePricing()
    {
        _catalog = _data.CloudModels.Models;
        string Display(CloudModel m) => m.IsDefault
            ? "Default (placeholder rate card)"
            : $"{m.Label} — ${FmtRate(m.InputPerM!.Value)}/{FmtRate(m.OutputPerM!.Value)} per M";
        foreach (var combo in new[] { FrontierModelCombo, FlagshipModelCombo, BudgetModelCombo })
        {
            combo.Items.Clear();
            foreach (var m in _catalog) combo.Items.Add(Display(m));
            combo.SelectedIndex = 0; // default = built-in card, so load matches golden numbers
        }
        var dr = _engine.DefaultRates;
        FrontierIn.Value = dr["frontier"].InputBase; FrontierOut.Value = dr["frontier"].OutputBase;
        FlagshipIn.Value = dr["flagship"].InputBase; FlagshipOut.Value = dr["flagship"].OutputBase;
        BudgetIn.Value = dr["budget"].InputBase; BudgetOut.Value = dr["budget"].OutputBase;
        PricingStamp.Text = _data.CloudModels.Stamp;
    }

    private void OnPricingModeChanged(object sender, SelectionChangedEventArgs e)
    {
        bool custom = PricingMode?.SelectedIndex == 1;
        if (KnownModelsPanel != null) KnownModelsPanel.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;
        if (CustomRatesPanel != null) CustomRatesPanel.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        Recompute();
    }

    private void OnPricingValueChanged(object sender, SelectionChangedEventArgs e) => Recompute();

    private void OnPricingNumberChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => Recompute();

    private CloudModel? ModelFromCombo(ComboBox combo)
    {
        if (combo == null) return null;
        int i = combo.SelectedIndex;
        if (i < 0 || i >= _catalog.Count) return null;
        var m = _catalog[i];
        return m.IsDefault ? null : m;
    }

    private Dictionary<string, RateTier>? ResolveRates()
    {
        if (PricingMode == null) return null;
        var dr = _engine.DefaultRates;
        if (PricingMode.SelectedIndex == 1)
        {
            RateTier Build(NumberBox bi, NumberBox bo, string tier)
            {
                double i = (bi != null && !double.IsNaN(bi.Value)) ? Math.Max(0, bi.Value) : dr[tier].InputBase;
                double o = (bo != null && !double.IsNaN(bo.Value)) ? Math.Max(0, bo.Value) : dr[tier].OutputBase;
                return RateTier.FromPerMillion(i, o, "Custom " + tier);
            }
            return new Dictionary<string, RateTier>
            {
                ["frontier"] = Build(FrontierIn, FrontierOut, "frontier"),
                ["flagship"] = Build(FlagshipIn, FlagshipOut, "flagship"),
                ["budget"] = Build(BudgetIn, BudgetOut, "budget"),
            };
        }
        var f = ModelFromCombo(FrontierModelCombo);
        var fl = ModelFromCombo(FlagshipModelCombo);
        var b = ModelFromCombo(BudgetModelCombo);
        if (f == null && fl == null && b == null) return null;
        RateTier For(CloudModel? m, string tier) =>
            m != null ? RateTier.FromPerMillion(m.InputPerM!.Value, m.OutputPerM!.Value, m.Label) : dr[tier];
        return new Dictionary<string, RateTier>
        {
            ["frontier"] = For(f, "frontier"),
            ["flagship"] = For(fl, "flagship"),
            ["budget"] = For(b, "budget"),
        };
    }

    private void UpdatePricingUi(Dictionary<string, RateTier>? rates)
    {
        if (EffectiveRatesText == null) return;
        var dr = _engine.DefaultRates;
        RateTier Eff(string tier) => (rates != null && rates.TryGetValue(tier, out var rt)) ? rt : dr[tier];
        var f = Eff("frontier"); var fl = Eff("flagship"); var b = Eff("budget");
        EffectiveRatesText.Text =
            $"Effective $/M — Codex ${FmtRate(f.InputBase)}/{FmtRate(f.OutputBase)} · " +
            $"Azure ${FmtRate(fl.InputBase)}/{FmtRate(fl.OutputBase)} · " +
            $"Anthropic ${FmtRate(b.InputBase)}/{FmtRate(b.OutputBase)}";
    }

    private static string FmtRate(double v) => v >= 1 ? v.ToString("0.##") : v.ToString("0.###");

    // ---- recompute + render ------------------------------------------------
    // ---- Step 1 intake: subscription + metered baselines -------------------
    private double _subPerSeatYear;
    private bool _subOn = true;
    private string _subLabel = "Microsoft 365 Copilot";
    private double? _meteredBaseline;

    private void Intake_Changed(object sender, RoutedEventArgs e) => RefreshIntake();
    private void IntakeNum_Changed(NumberBox sender, NumberBoxValueChangedEventArgs e) => RefreshIntake();

    private void RefreshIntake()
    {
        if (_loading) return;
        RecomputeIntakeState();
        Recompute();
    }

    // Reads the intake controls into state + updates the live helper text. Split out
    // so it can run during client load (under _loading) without triggering Recompute.
    private void RecomputeIntakeState()
    {
        _subOn = SubEnabledToggle?.IsOn ?? false;
        _subLabel = string.IsNullOrWhiteSpace(SubProductBox?.Text) ? "Subscription" : SubProductBox!.Text.Trim();
        double cost = SubCostBox != null && !double.IsNaN(SubCostBox.Value) ? Math.Max(0, SubCostBox.Value) : 0;
        int period = Math.Max(0, SubPeriodCombo?.SelectedIndex ?? 1); // 0 seat/mo, 1 seat/yr, 2 total/yr
        double users = SubUsersBox != null && !double.IsNaN(SubUsersBox.Value) ? Math.Max(0, SubUsersBox.Value) : 0;
        int fleet = _rows.Sum(r => r.Count);
        double effUsers = users > 0 ? users : fleet;
        double realPerSeatYear = period switch
        {
            0 => cost * 12.0,
            2 => effUsers > 0 ? cost / effUsers : 0.0,
            _ => cost,
        };
        double totalAnnual = realPerSeatYear * effUsers;
        // Feed the engine an effective per-seat so the Subscription lane equals
        // realPerSeatYear x licensed users \u2014 honours a licence count that differs from
        // the modelled fleet. When users = 0 (all seats) effUsers == fleet, so this
        // reduces to realPerSeatYear exactly and the goldens are untouched.
        _subPerSeatYear = fleet > 0 ? totalAnnual / fleet : realPerSeatYear;

        if (SubInputsPanel != null) SubInputsPanel.Visibility = _subOn ? Visibility.Visible : Visibility.Collapsed;
        if (SubUsersHint != null)
            SubUsersHint.Text = users > 0 ? "licensed seats" : $"0 = all {FmtInt(fleet)} seats";
        if (SubPerSeatText != null)
        {
            string usersWord = users > 0 ? "licensed users" : "seats (all)";
            SubPerSeatText.Text = !_subOn
                ? "No subscription \u2014 the Subscription lane is off."
                : realPerSeatYear > 0
                    ? $"= {FmtUsd(realPerSeatYear)}/seat/yr  \u00d7  {FmtInt(effUsers)} {usersWord}  =  {FmtUsd(totalAnnual)}/yr  \u2192  {_subLabel} sets the Subscription lane."
                    : "Enter a cost to set the Subscription baseline.";
        }

        bool known = MeteredKnownToggle?.IsOn ?? false;
        if (MeteredInputsPanel != null) MeteredInputsPanel.Visibility = known ? Visibility.Visible : Visibility.Collapsed;
        if (MeteredEstimateText != null) MeteredEstimateText.Visibility = known ? Visibility.Collapsed : Visibility.Visible;
        double annual = MeteredAnnualBox != null && !double.IsNaN(MeteredAnnualBox.Value) ? Math.Max(0, MeteredAnnualBox.Value) : 0;
        _meteredBaseline = known && annual > 0 ? annual : (double?)null;
        if (MeteredNoteText != null)
            MeteredNoteText.Text = _meteredBaseline is double b
                ? $"\u2192 We\u2019ll anchor the whole model to {FmtUsd(b)}/yr of current consumption spend."
                : "Enter your current annual consumption spend to anchor the model.";
    }

    private Scenario ScenarioFromUi(Dictionary<string, RateTier>? rates)
    {
        var fleet = _rows.Select(r => new PersonaSeat
        {
            Label = r.Label, Count = r.Count, TasksPerDay = r.TasksPerDay,
            RoutineShare = r.RoutineShare, Silicon = r.Silicon, LocalSize = r.LocalSize, Persona = r.Persona,
            RamGb = r.Ram,
        }).ToList();
        double y2 = Y2Slider.Value / 100.0;
        double y3 = Math.Max(y2, Y3Slider.Value / 100.0);
        return new Scenario
        {
            Fleet = fleet,
            BusinessDays = (int)Math.Round(DaysSlider.Value),
            PriceDeclineYoy = DeclineSlider.Value / 100.0,
            TaskGrowthYoy = GrowthSlider.Value / 100.0,
            LocalComplexAbsorption = new[] { 0.0, y2, y3 },
            ShowFullTco = FullTcoToggle.IsOn,
            RateOverride = rates,
            Subscription = _subOn && _subPerSeatYear > 0
                ? new SubscriptionConfig { Label = _subLabel, PerSeatPerYear = _subPerSeatYear, Enabled = true }
                : null,
            MeteredBaselineAnnual = _meteredBaseline,
            Industry = _client?.Industry ?? "",
            EdgeTier = _edgeTier,
        };
    }

    private void Recompute()
    {
        if (_loading || _rows.Count == 0) return;

        Y2Out.Text = $"{Y2Slider.Value:0}%";
        Y3Out.Text = $"{Y3Slider.Value:0}%";
        GrowthOut.Text = $"{GrowthSlider.Value:0}%";
        DeclineOut.Text = $"{DeclineSlider.Value:0}%";
        DaysOut.Text = $"{DaysSlider.Value:0}";
        FleetTotalText.Text = "Fleet " + FmtInt(_rows.Sum(r => r.Count));

        var rates = ResolveRates();
        var scenario = ScenarioFromUi(rates);
        if (scenario.FleetSize <= 0) return;
        UpdateEdgeNote(scenario);
        var d = _engine.Run(scenario, _client);
        _last = d;

        RenderHero(d);
        RenderSummary(d);
        RenderLanes(d);
        RenderSilicon(d);
        RenderMatrix(d);
        RenderHeadroom();
        RenderWorkloads(d);
        RenderRoadmap();
        DrawChart(d);
        UpdatePricingUi(rates);
        StampText.Text = d.RatesStamp + "   ·   " + d.SiliconStamp
            + (rates != null ? "   ·   custom cloud rates in use" : "");
    }

    private void RenderHero(CoreProjection d)
    {
        var s = d.Summary;
        HeroNet.Text = (s.Net3yrVsOptimized >= 0 ? "+" : "") + FmtUsd(s.Net3yrVsOptimized);
        HeroNet.Foreground = new SolidColorBrush(s.Net3yrVsOptimized >= 0 ? CGreen : CRed);
        var pb = s.PaybackMonthsVsOptimized;
        HeroNetSub.Text = $"on a {FmtUsd(s.CapexTotal)} one-time Surface premium · payback "
                          + (pb.HasValue ? $"{pb} months" : "beyond 36 months");
        HeroLocalPct.Text = $"{d.Years[2].OverallLocalSharePct}%";

        // Step-1 intake incentive: foreground the projected payoff so the customer sees
        // the ROI before filling the form; it sharpens live as they enter real numbers.
        if (IntakeRoiText != null)
        {
            string net = (s.Net3yrVsOptimized >= 0 ? "+" : "") + FmtUsd(s.Net3yrVsOptimized);
            string pay = pb.HasValue ? $"~{pb} months" : "beyond 36 months";
            int localPct = d.Years[2].OverallLocalSharePct;
            IntakeRoiText.Text = s.Net3yrVsOptimized >= 0
                ? $"Your projected payoff: net {net} over 3 years  \u00b7  payback {pay}  \u00b7  {localPct}% of AI work kept local. The numbers sharpen as you complete the intake below."
                : $"At today's inputs this fleet nets {net} over 3 years (payback {pay}), with {localPct}% of AI work kept local. Refine the fleet and cloud rates \u2014 the payoff updates live as you complete the intake.";
        }
    }

    private void RenderSummary(CoreProjection d)
    {
        var s = d.Summary;
        string basis = s.CapexBasis == "full_device" ? "full device cost" : "upgrade premium";
        var cards = new List<(string label, string val, string sub, Color accent, Color valColor)>
        {
            ("FLEET", FmtInt(s.FleetSize), "Surface seats", CBlue, CNavy),
            ("SURFACE HARDWARE (" + basis + ")", FmtUsd(s.CapexTotal), "one-time", CAmber, CNavy),
            ("3-YR CLOUD, ARCHITECT'S BEST", FmtUsd(s.Cum3yrCloudOptimized), "the line to beat", CAmber, CNavy),
            ("3-YR HYBRID + CAPEX", FmtUsd(s.Cum3yrHybridTotalWithCapex), "the Surface plan", CGreen, CNavy),
            ("3-YR NET vs BEST CASE", (s.Net3yrVsOptimized >= 0 ? "+" : "") + FmtUsd(s.Net3yrVsOptimized),
                s.Net3yrVsOptimized >= 0 ? "saved" : "shortfall", CGreen, s.Net3yrVsOptimized >= 0 ? CGreen : CRed),
            ("PAYBACK", s.PaybackMonthsVsOptimized.HasValue ? $"{s.PaybackMonthsVsOptimized} mo" : ">36 mo",
                "vs architect's plan", CBlue, CNavy),
            ("BREAK-EVEN USAGE", d.BreakEvenTasksPerUserDay.HasValue ? $"{d.BreakEvenTasksPerUserDay} /day" : "—",
                "blended, to go positive", CBlue, CNavy),
        };

        SummaryPanel.Children.Clear();
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        for (int c = 0; c < 3; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        int rows = (int)Math.Ceiling(cards.Count / 3.0);
        for (int r = 0; r < rows; r++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int i = 0; i < cards.Count; i++)
        {
            var card = MakeStatCard(cards[i].label, cards[i].val, cards[i].sub, cards[i].accent, cards[i].valColor);
            Grid.SetColumn(card, i % 3);
            Grid.SetRow(card, i / 3);
            grid.Children.Add(card);
        }
        SummaryPanel.Children.Add(grid);
    }

    private Border MakeStatCard(string label, string val, string sub, Color accent, Color valColor)
    {
        var outer = new Border
        {
            Background = new SolidColorBrush(Hex("#FFFFFF")),
            BorderBrush = new SolidColorBrush(CLine),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(0),
        };
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var bar = new Border { Background = new SolidColorBrush(accent), CornerRadius = new CornerRadius(10, 0, 0, 10) };
        Grid.SetColumn(bar, 0);
        var sp = new StackPanel { Padding = new Thickness(13, 11, 12, 11), Spacing = 1 };
        Grid.SetColumn(sp, 1);
        sp.Children.Add(new TextBlock { Text = label, FontSize = 10, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(CMuted), TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(new TextBlock { Text = val, FontSize = 25, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = new SolidColorBrush(valColor) });
        sp.Children.Add(new TextBlock { Text = sub, FontSize = 10.5, Foreground = new SolidColorBrush(CMuted), TextWrapping = TextWrapping.Wrap });
        g.Children.Add(bar);
        g.Children.Add(sp);
        outer.Child = g;
        return outer;
    }

    // ---- Three billing lanes (Subscription · Metered · Local) --------------
    private void RenderLanes(CoreProjection d)
    {
        var s = d.Summary;
        LanesPanel.Children.Clear();
        bool subOn = s.SubscriptionEnabled;

        LanesPanel.Children.Add(LaneCard(CBlue,
            subOn ? s.SubscriptionLabel : "Subscription",
            subOn ? FmtUsd(s.Cum3yrSubscription) : "—",
            subOn ? $"{s.SubscriptionLabel} · {FmtUsd(s.SubscriptionPerSeatYear)}/seat/yr × {FmtInt(s.FleetSize)} seats × 3yr"
                  : "No AI subscription modeled for this client",
            "per-seat · cloud · complementary"));
        LanesPanel.Children.Add(LaneCard(CAmber, "Metered · Cloud", FmtUsd(s.Cum3yrMetered),
            "Pay-per-token agentic work on Codex, Azure and Anthropic — still on the cloud meter in the hybrid plan, the lane that grows with usage.",
            "grows with usage · cloud"));
        LanesPanel.Children.Add(LaneCard(CGreen, "Local · Unmetered", FmtUsd(s.Cum3yrLocalUnmeteredValue),
            "Value of the work moved onto Surface — what metering it would have cost. Variable cost on-device: $0.",
            "$0 variable · on-device · private"));

        LanesNote.Text = subOn
            ? $"Across 3 years this fleet's AI spend spans all three lanes. {FmtUsd(s.Cum3yrSubscription)} is the "
              + $"{s.SubscriptionLabel} subscription you already pay — Surface doesn't touch it. Of the agentic work, Surface "
              + $"moves {FmtUsd(s.Cum3yrLocalUnmeteredValue)} into the unmetered Local lane, leaving {FmtUsd(s.Cum3yrMetered)} metered. "
              + "The unmetered lane is the only one that doesn't scale with usage and keeps data on-device."
            : $"Surface moves {FmtUsd(s.Cum3yrLocalUnmeteredValue)} of agentic work into the unmetered Local lane, leaving "
              + $"{FmtUsd(s.Cum3yrMetered)} on the meter. Add this client's per-seat AI subscription (e.g. M365 Copilot) to its config "
              + "to show the full picture.";
    }

    private Border LaneCard(Color accent, string head, string val, string desc, string tag)
    {
        var sp = new StackPanel { Spacing = 4, Width = 230 };
        sp.Children.Add(new TextBlock { Text = head.ToUpperInvariant(), FontSize = 11,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(CMuted),
            TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(new TextBlock { Text = val, FontSize = 24,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = new SolidColorBrush(accent) });
        sp.Children.Add(new TextBlock { Text = desc, FontSize = 11.5, Foreground = new SolidColorBrush(CMuted),
            TextWrapping = TextWrapping.Wrap });
        var pill = new Border
        {
            Background = new SolidColorBrush(WithAlpha(accent, 28)), CornerRadius = new CornerRadius(999),
            Padding = new Thickness(9, 3, 9, 3), Margin = new Thickness(0, 4, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new TextBlock { Text = tag, FontSize = 10.5,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(accent) },
        };
        sp.Children.Add(pill);
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var bar = new Border { Background = new SolidColorBrush(accent), CornerRadius = new CornerRadius(10, 0, 0, 10) };
        Grid.SetColumn(bar, 0); g.Children.Add(bar);
        var inner = new Border { Padding = new Thickness(14, 13, 14, 13), Child = sp };
        Grid.SetColumn(inner, 1); g.Children.Add(inner);
        return new Border
        {
            Background = new SolidColorBrush(Hex("#FFFFFF")), BorderBrush = new SolidColorBrush(CLine),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Child = g,
        };
    }

    private static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    // ---- Client logo mark (monogram) ---------------------------------------
    private void ApplyLogo(ClientConfig client)
    {
        string text = client.Logo?.Text;
        if (string.IsNullOrWhiteSpace(text)) text = DeriveMonogram(client.DisplayName);
        LogoText.Text = text;
        LogoText.FontSize = text.Length > 2 ? 12 : 15;
        LogoText.Foreground = new SolidColorBrush(ParseHexOr(client.Logo?.Fg, Colors.White));
        var bg = ParseHexOr(client.Logo?.Bg,
            ParseHexOr(client.Brand.TryGetValue("primary", out var p) ? p : null, Hex("#176A4E")));
        LogoMark.Background = new SolidColorBrush(bg);
    }

    private static string DeriveMonogram(string name)
    {
        var words = (name ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "·";
        if (words.Length == 1) return words[0].Substring(0, Math.Min(2, words[0].Length)).ToUpperInvariant();
        return ("" + words[0][0] + words[1][0]).ToUpperInvariant();
    }

    private static Color ParseHexOr(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try { return Hex(hex); } catch { return fallback; }
    }

    private void RenderSilicon(CoreProjection d)
    {
        SiliconPanel.Children.Clear();
        SiliconPanel.Children.Add(SiliconRow("Device · Silicon", "Seats", "Share", "Device price", "Premium", "Capex", true, false));
        foreach (var key in _siliconKeys)
        {
            if (!d.SiliconMix.Tiers.TryGetValue(key, out var t) || t.Seats == 0) continue;
            var def = _data.Silicon.Tiers[key];
            string capex = d.Summary.CapexBasis == "full_device"
                ? FmtUsd(t.CapexFull) : FmtUsd(t.CapexPremium);
            bool pending = t.PendingPricing;
            string nm = string.IsNullOrEmpty(def.Device)
                ? t.Label
                : $"{def.Device} · {def.Silicon}" + (string.IsNullOrEmpty(def.ProductTier) ? "" : $" · {def.ProductTier}");
            SiliconPanel.Children.Add(SiliconRow(
                nm + (def.Status == "real" ? "  ·  real" : "  ·  placeholder"),
                FmtInt(t.Seats), $"{t.SeatSharePct}%",
                FmtUsdFull(t.DevicePrice), FmtUsdFull(t.Premium), capex, false, pending));
        }
        SiliconPanel.Children.Add(SiliconRow("Total", FmtInt(d.Summary.FleetSize), "100%", "", "",
            FmtUsd(d.Summary.CapexTotal), false, false, isTotal: true,
            totalNote: $"{d.SiliconMix.HeavySharePct}% on M/L-capable silicon"));

        int pendCount = d.Summary.PendingPricingSeats;
        SiliconNote.Text = pendCount > 0
            ? $"{string.Join(", ", d.Summary.PendingPricingTiers)} pricing is pending — {FmtInt(pendCount)} seats are not yet costed, so the capex above excludes them."
            : "";
    }

    private FrameworkElement SiliconRow(string name, string seats, string share, string price,
        string premium, string capex, bool header, bool pending, bool isTotal = false, string? totalNote = null)
    {
        var grid = new Grid { Padding = new Thickness(0, 7, 0, 7) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.4, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var fg = header ? new SolidColorBrush(CMuted) : new SolidColorBrush(Hex("#16213A"));
        double fs = header ? 10.5 : 12.5;
        var weight = (header || isTotal) ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;

        void Cell(string t, int col, bool right)
        {
            var tb = new TextBlock { Text = t, FontSize = fs, Foreground = fg, FontWeight = weight,
                HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                TextWrapping = TextWrapping.Wrap };
            if (col == 0 && !string.IsNullOrEmpty(totalNote))
            {
                var sp = new StackPanel();
                sp.Children.Add(tb);
                sp.Children.Add(new TextBlock { Text = totalNote, FontSize = 10.5, Foreground = new SolidColorBrush(CMuted) });
                Grid.SetColumn(sp, col); grid.Children.Add(sp); return;
            }
            Grid.SetColumn(tb, col); grid.Children.Add(tb);
        }
        Cell(name, 0, false);
        Cell(seats, 1, true);
        Cell(share, 2, true);
        Cell(price, 3, true);
        Cell(premium, 4, true);
        Cell(capex, 5, true);

        if (header || isTotal)
        {
            var border = new Border
            {
                Child = grid,
                BorderBrush = new SolidColorBrush(CLine),
                BorderThickness = isTotal ? new Thickness(0, 2, 0, 0) : new Thickness(0, 0, 0, 1),
            };
            return border;
        }
        var rowBorder = new Border { Child = grid, BorderBrush = new SolidColorBrush(Hex("#EEF0F4")), BorderThickness = new Thickness(0, 0, 0, 1) };
        return rowBorder;
    }

    private void RenderMatrix(CoreProjection d)
    {
        MatrixPanel.Children.Clear();
        MatrixPanel.Children.Add(MatrixRow("Year", "Tasks/user/day", "Local share", "Complex local",
            "Cloud-Opt opex", "Hybrid opex", "Avoided", true));
        foreach (var y in d.Years)
            MatrixPanel.Children.Add(MatrixRow($"Year {y.Year}", $"{y.TasksPerUserDay}",
                $"{y.OverallLocalSharePct}%", $"{y.LocalComplexAbsorptionPct}%",
                FmtUsd(y.CloudOptimizedOpex), FmtUsd(y.HybridOpex), FmtUsd(y.AvoidedVsOptimized), false));
    }

    private FrameworkElement MatrixRow(string c0, string c1, string c2, string c3, string c4, string c5, string c6, bool header)
    {
        var grid = new Grid { Padding = new Thickness(0, 7, 0, 7) };
        for (int i = 0; i < 7; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 0 ? 0.9 : 1, GridUnitType.Star) });
        var fg = header ? new SolidColorBrush(CMuted) : new SolidColorBrush(Hex("#16213A"));
        double fs = header ? 10.5 : 12.5;
        var vals = new[] { c0, c1, c2, c3, c4, c5, c6 };
        for (int i = 0; i < 7; i++)
        {
            var tb = new TextBlock
            {
                Text = vals[i], FontSize = fs, Foreground = i == 6 && !header ? new SolidColorBrush(CGreen) : fg,
                FontWeight = (header || i == 6) ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                HorizontalAlignment = i == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right,
            };
            Grid.SetColumn(tb, i);
            grid.Children.Add(tb);
        }
        return new Border { Child = grid, BorderBrush = new SolidColorBrush(Hex("#EEF0F4")),
            BorderThickness = new Thickness(0, 0, 0, header ? 0 : 1) };
    }

    // ---- Live local-AI demos for this fleet (deck → demo → dollars) --------
    // ---- roadmap (ROI x difficulty 2x2, live from the workload catalog) ----
    private void RenderRoadmap()
    {
        RoadmapPanel.Children.Clear();
        var industry = _client?.Industry ?? "";
        var items = _data.Workloads.Library.Where(w => TokenomicsEngine.IsRelevant(w, industry)).ToList();

        var quick = new List<Workload>(); var big = new List<Workload>();
        var fill = new List<Workload>(); var defer = new List<Workload>();
        foreach (var w in items)
        {
            bool hi = w.Roi >= 4, hard = w.Difficulty >= 4;
            (hi ? (hard ? big : quick) : (hard ? defer : fill)).Add(w);
        }
        void Sort(List<Workload> l) => l.Sort((a, b) => b.Roi != a.Roi ? b.Roi - a.Roi : a.Difficulty - b.Difficulty);
        Sort(quick); Sort(big); Sort(fill); Sort(defer);

        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        void Place(FrameworkElement fe, int r, int c) { Grid.SetRow(fe, r); Grid.SetColumn(fe, c); grid.Children.Add(fe); }
        Place(QuadCard("Quick Wins", "High ROI \u00b7 low effort \u2014 start here", CGreen, quick), 0, 0);
        Place(QuadCard("Big Bets", "High ROI \u00b7 higher effort \u2014 fund deliberately", CBlue, big), 0, 1);
        Place(QuadCard("Fill-ins", "Lower ROI \u00b7 low effort \u2014 bundle opportunistically", CAmber, fill), 1, 0);
        Place(QuadCard("Deprioritize / Keep Cloud", "Lower ROI \u00b7 higher effort \u2014 defer or leave in cloud", CMuted, defer), 1, 1);
        RoadmapPanel.Children.Add(grid);
    }

    private FrameworkElement QuadCard(string title, string sub, Color color, List<Workload> ws)
    {
        var panel = new StackPanel { Spacing = 5 };
        panel.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle
        {
            Height = 3, RadiusX = 2, RadiusY = 2, Fill = new SolidColorBrush(color),
            HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 5),
        });
        panel.Children.Add(new TextBlock
        {
            Text = $"{title}  ({ws.Count})", FontSize = 14.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(color),
        });
        panel.Children.Add(new TextBlock
        {
            Text = sub, FontSize = 11.5, Foreground = new SolidColorBrush(CMuted), TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 4),
        });
        if (ws.Count == 0)
            panel.Children.Add(new TextBlock { Text = "\u2014 none in view \u2014", FontSize = 11.5, Foreground = new SolidColorBrush(CMuted) });
        foreach (var w in ws)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, Margin = new Thickness(0, 2, 0, 0) };
            var (_, leaf) = WorkloadLeaf(w.Leaf);
            row.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(leaf), VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = w.Label, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = $"R{w.Roi}/D{w.Difficulty}", FontSize = 10.5, Foreground = new SolidColorBrush(CMuted), VerticalAlignment = VerticalAlignment.Center });
            if (string.Equals(w.Demo, "live", StringComparison.OrdinalIgnoreCase))
                row.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Hex("#E7F3E7")), CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 1, 6, 1), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = "LIVE", FontSize = 9.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(Hex("#2A7A2A")) },
                });
            panel.Children.Add(row);
        }
        return new Border
        {
            Child = panel, Background = new SolidColorBrush(Hex("#FFFFFF")),
            BorderBrush = new SolidColorBrush(CLine), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12, 14, 12),
            VerticalAlignment = VerticalAlignment.Top,
        };
    }

    private static (string Label, Color Color) WorkloadLeaf(string leaf) => leaf switch
    {
        "ondevice" => ("On-device NPU", CGreen),
        "desktop" => ("Desktop GPU", CBlue),
        "departmental" => ("Departmental", CNavy),
        _ => ("Cloud frontier", CAmber),
    };

    // ---- Local AI Headroom — t-shirt size modeling (SCOPE) -----------------
    private static (string Label, Color Color) HeadroomLeaf(string leaf) => leaf switch
    {
        "on_device" or "ondevice" => ("on-device", CGreen),
        "on_prem_desktop" or "desktop" => ("desktop GPU", CBlue),
        "on_prem_departmental" or "departmental" => ("departmental", CNavy),
        _ => ("cloud", CAmber),
    };

    // Colour a t-shirt-size ceiling badge on the same scale as the headroom card:
    // XS/S run on the device NPU (green), M is desktop-GPU class (blue), L is the
    // departmental edge (navy), XL/XXL are the NVIDIA heavy tiers (purple).
    private static (Color Bg, Color Fg) SizeBadgeColors(string size) => size switch
    {
        "XS" or "S" => (CGreen, CGreen),
        "M" => (CBlue, CBlue),
        "L" => (CNavy, CNavy),
        "XL" or "XXL" => (Hex("#6B3FA0"), Hex("#5A3488")),
        _ => (CMuted, CMuted),
    };

    private void RenderHeadroom()
    {
        HeadroomMatrixPanel.Children.Clear();
        HeadroomMatrixPanel.Children.Add(HeadroomMatrixRow(
            "Surface silicon", "XS · 3.8B", "S · 8B", "M · 18B", "L · 100B", "Ceiling",
            null, header: true));

        foreach (var row in _forecaster.HeadroomMatrix())
        {
            var bySize = row.Sizes.ToDictionary(s => s.Size, s => s);
            string Short(string sz) => bySize.TryGetValue(sz, out var h)
                ? (h.Hostable ? $"{h.DecodeTokS:0} t/s" : (h.FitsMemory ? $"{h.DecodeTokS:0} t/s" : "\u2014"))
                : "\u2014";
            var host = new Dictionary<string, bool>
            {
                ["XS"] = bySize["XS"].Hostable, ["S"] = bySize["S"].Hostable,
                ["M"] = bySize["M"].Hostable, ["L"] = bySize["L"].Hostable,
            };
            HeadroomMatrixPanel.Children.Add(HeadroomMatrixRow(
                row.Label.Replace("Surface \u00d7 ", ""),
                Short("XS"), Short("S"), Short("M"), Short("L"),
                row.Ceiling ?? "\u2014", host, header: false,
                ceilingColor: HeadroomLeaf(row.Leaf).Color));
        }

        HeadroomLadderPanel.Children.Clear();
        foreach (var rung in _forecaster.WorkloadLadder())
        {
            var (_, color) = HeadroomLeaf(rung.CeilingLeaf);
            HeadroomLadderPanel.Children.Add(HeadroomLadderRow(
                rung.CeilingLabel, $"hosts \u2264 {rung.CeilingSize}", rung.LocalPct, color));
        }

        int deskPct = _forecaster.WorkloadRollup("desktop").LocalPct;
        HeadroomNote.Text =
            "Ceiling scales with RAM: a 16 GB Surface Pro (Snapdragon X2 / Intel) tops out at S (8B); a 32 GB+ "
            + "Surface Laptop reaches M (14-20B) on-device at an agentic pace \u2014 beef up RAM to lift the ceiling. "
            + "An unpriced RTX laptop concept reaches XL and the pre-release Surface RTX Spark Dev Box reaches "
            + $"XXL; NVIDIA is a compute / TOPS tier only \u2014 never priced. At the +Desktop GPU ceiling, {deskPct}% of "
            + "workload volume stays local; the rest escalates to a heavier tier or stays on the cloud frontier (XL, by design).";
    }

    private FrameworkElement HeadroomMatrixRow(string device, string xs, string s, string m, string l,
        string ceiling, Dictionary<string, bool>? hostable, bool header, Color? ceilingColor = null)
    {
        var grid = new Grid { Padding = new Thickness(0, 7, 0, 7) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) });
        for (int i = 0; i < 4; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) });

        var muted = new SolidColorBrush(CMuted);
        double fs = header ? 10.5 : 12;

        void Cell(string text, int col, string? sizeKey)
        {
            bool ok = !header && sizeKey != null && hostable != null && hostable[sizeKey];
            var tb = new TextBlock
            {
                Text = text, FontSize = fs,
                Foreground = header ? muted : (ok ? new SolidColorBrush(CGreen) : muted),
                FontWeight = (header || ok) ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                HorizontalAlignment = col == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Center,
            };
            Grid.SetColumn(tb, col); grid.Children.Add(tb);
        }
        Cell(device, 0, null);
        Cell(xs, 1, "XS"); Cell(s, 2, "S"); Cell(m, 3, "M"); Cell(l, 4, "L");

        var ceilTb = new TextBlock
        {
            Text = ceiling, FontSize = header ? 10.5 : 13,
            Foreground = header ? muted : new SolidColorBrush(ceilingColor ?? CNavy),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        Grid.SetColumn(ceilTb, 5); grid.Children.Add(ceilTb);

        return new Border { Child = grid, BorderBrush = new SolidColorBrush(Hex("#EEF0F4")),
            BorderThickness = new Thickness(0, 0, 0, header ? 0 : 1) };
    }

    private FrameworkElement HeadroomLadderRow(string label, string sub, int pct, Color color)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.6, GridUnitType.Star) });

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock { Text = label, FontSize = 12.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(Hex("#16213A")) });
        left.Children.Add(new TextBlock { Text = sub, FontSize = 10.5, Foreground = new SolidColorBrush(CMuted) });
        Grid.SetColumn(left, 0); grid.Children.Add(left);

        var track = new Grid { Height = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
        track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1, pct), GridUnitType.Star) });
        track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1, 100 - pct), GridUnitType.Star) });
        var fill = new Border { Background = new SolidColorBrush(color), CornerRadius = new CornerRadius(7) };
        Grid.SetColumn(fill, 0); track.Children.Add(fill);
        var trackWrap = new Border
        {
            Child = track, Background = new SolidColorBrush(Hex("#EEF0F4")),
            CornerRadius = new CornerRadius(7), BorderBrush = new SolidColorBrush(CLine), BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(trackWrap, 1); grid.Children.Add(trackWrap);

        var pctTb = new TextBlock { Text = $"{pct}%", FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = new SolidColorBrush(color), HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(pctTb, 2); grid.Children.Add(pctTb);

        return grid;
    }

    // ---- exact workloads moving local --------------------------------------
    private void RenderWorkloads(CoreProjection d)
    {
        WorkloadsPanel.Children.Clear();
        WorkloadsPanel.Children.Add(WorkloadHeaderRow());
        foreach (var w in d.Workloads)
            WorkloadsPanel.Children.Add(WorkloadDataRow(w));

        double sum = d.Workloads.Sum(w => w.OffMeter3yr);
        int live = d.Workloads.Count(w => string.Equals(w.Demo, "live", StringComparison.OrdinalIgnoreCase));
        WorkloadsNote.Text =
            $"Twelve workloads · {live} with live on-device demos. Rows sum to {FmtUsd(sum)} off the cloud meter over three years — "
            + $"before the one-time {FmtUsd(d.Summary.CapexTotal)} Surface premium, netting {FmtUsd(d.Summary.Net3yrVsOptimized)}. "
            + "Deep Research stays on the cloud frontier by design \u2014 the residual we never claim as a local saving.";
    }

    private static Grid WorkloadGrid()
    {
        var grid = new Grid { Padding = new Thickness(0, 7, 0, 7), ColumnSpacing = 6 };
        double[] stars = { 2.6, 0.7, 1.5, 0.85, 1.05, 0.7, 1.15 };
        foreach (var st in stars)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(st, GridUnitType.Star) });
        return grid;
    }

    private static (string label, Color color) LeafInfo(string leaf) => leaf switch
    {
        "ondevice" => ("On-device NPU", CGreen),
        "desktop" => ("On-prem desktop GPU", CBlue),
        "departmental" => ("On-prem departmental", CNavy),
        "cloud" => ("Cloud frontier", CAmber),
        _ => (leaf, CMuted),
    };

    private FrameworkElement WorkloadHeaderRow()
    {
        var grid = WorkloadGrid();
        var fg = new SolidColorBrush(CMuted);
        string[] heads = { "Workload", "Size", "Runs on", "Seats", "Tokens/yr", "Local", "$ off the meter" };
        bool[] right = { false, false, false, true, true, true, true };
        for (int i = 0; i < heads.Length; i++)
        {
            var tb = new TextBlock
            {
                Text = heads[i], FontSize = 10.5, Foreground = fg,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                HorizontalAlignment = right[i] ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                TextWrapping = TextWrapping.Wrap,
            };
            Grid.SetColumn(tb, i);
            grid.Children.Add(tb);
        }
        return new Border { Child = grid, BorderBrush = new SolidColorBrush(CLine), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    private FrameworkElement WorkloadDataRow(WorkloadRow w)
    {
        var grid = WorkloadGrid();
        var ink = new SolidColorBrush(Hex("#16213A"));
        bool residual = string.Equals(w.Tier, "residual", StringComparison.OrdinalIgnoreCase);
        bool live = string.Equals(w.Demo, "live", StringComparison.OrdinalIgnoreCase);

        var c0 = new StackPanel { Spacing = 2 };
        c0.Children.Add(new TextBlock
        {
            Text = w.Label, FontSize = 12.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ink, TextWrapping = TextWrapping.Wrap,
        });
        var meta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        meta.Children.Add(new TextBlock
        {
            Text = w.Dept, FontSize = 10.5, Foreground = new SolidColorBrush(CMuted),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var badge = new Border
        {
            Background = new SolidColorBrush(live ? Hex("#E2F1E8") : Hex("#EFF0F3")),
            CornerRadius = new CornerRadius(3), Padding = new Thickness(5, 0, 5, 1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        badge.Child = new TextBlock
        {
            Text = live ? "LIVE DEMO" : "DEMO SOON", FontSize = 8.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(live ? CGreen : CMuted),
        };
        meta.Children.Add(badge);
        c0.Children.Add(meta);
        Grid.SetColumn(c0, 0);
        grid.Children.Add(c0);

        var (leafLabel, leafColor) = LeafInfo(w.Leaf);
        WlCell(grid, 1, w.Size, ink, false, false);
        WlCell(grid, 2, leafLabel, new SolidColorBrush(leafColor), false, true);
        WlCell(grid, 3, FmtInt(w.SeatsTouched), ink, true, false);
        WlCell(grid, 4, FmtTokens(w.AnnualTokensY3), ink, true, false);
        WlCell(grid, 5, residual ? "cloud" : $"{w.LocalSharePct}%", new SolidColorBrush(residual ? CMuted : Hex("#16213A")), true, false);
        WlCell(grid, 6, residual ? "\u2014" : FmtUsd(w.OffMeter3yr), new SolidColorBrush(residual ? CMuted : CGreen), true, true);

        return new Border { Child = grid, BorderBrush = new SolidColorBrush(Hex("#EEF0F4")), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    private void WlCell(Grid grid, int col, string text, Brush fg, bool right, bool semibold)
    {
        var tb = new TextBlock
        {
            Text = text, FontSize = 12, Foreground = fg,
            FontWeight = semibold ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
            HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
        };
        Grid.SetColumn(tb, col);
        grid.Children.Add(tb);
    }

    // ---- chart -------------------------------------------------------------
    private void ChartCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_last != null) DrawChart(_last);
    }

    private void DrawChart(CoreProjection d)
    {
        var canvas = ChartCanvas;
        double w = canvas.ActualWidth, h = canvas.Height;
        if (w <= 1) return;
        canvas.Children.Clear();

        var cum = d.Cumulative;
        double padL = 64, padR = 14, padT = 10, padB = 26;
        double plotW = Math.Max(10, w - padL - padR);
        double plotH = Math.Max(10, h - padT - padB);
        // Scale to the tallest of ALL three series so the hybrid line — which starts
        // at the full Surface capex from month zero — is never drawn off the top of
        // the frame (it can exceed the cloud lines when the cloud rate card is cheap).
        double maxY = 0;
        foreach (var s in new[] { cum.Unoptimized, cum.Optimized, cum.HybridWithCapex })
            if (s.Count > 0) maxY = Math.Max(maxY, s.Max());
        maxY = NiceCeiling(maxY);
        int n = cum.Months.Count;

        double X(int i) => padL + plotW * i / (n - 1);
        double Y(double v) => padT + plotH * (1 - v / maxY);

        // gridlines + y labels (0, 25, 50, 75, 100% of max)
        for (int g = 0; g <= 4; g++)
        {
            double val = maxY * g / 4.0;
            double yy = Y(val);
            canvas.Children.Add(new Line
            {
                X1 = padL, Y1 = yy, X2 = padL + plotW, Y2 = yy,
                Stroke = new SolidColorBrush(Hex("#E6E8EE")), StrokeThickness = 1,
            });
            var lbl = new TextBlock { Text = FmtUsd(val), FontSize = 10, Foreground = new SolidColorBrush(CMuted) };
            Canvas.SetLeft(lbl, 6); Canvas.SetTop(lbl, yy - 8);
            canvas.Children.Add(lbl);
        }

        // x labels (0, 12, 24, 36)
        foreach (int mx in new[] { 0, 12, 24, 36 })
        {
            var lbl = new TextBlock { Text = $"M{mx}", FontSize = 10, Foreground = new SolidColorBrush(CMuted) };
            Canvas.SetLeft(lbl, X(mx) - 8); Canvas.SetTop(lbl, padT + plotH + 6);
            canvas.Children.Add(lbl);
        }

        Polyline Series(List<double> data, Color color)
        {
            var pl = new Polyline { Stroke = new SolidColorBrush(color), StrokeThickness = 2.6 };
            var pts = new PointCollection();
            for (int i = 0; i < data.Count; i++) pts.Add(new Point(X(i), Y(data[i])));
            pl.Points = pts;
            return pl;
        }
        canvas.Children.Add(Series(cum.Unoptimized, CRed));
        canvas.Children.Add(Series(cum.Optimized, CAmber));
        canvas.Children.Add(Series(cum.HybridWithCapex, CGreen));

        // payback marker
        var pb = d.Summary.PaybackMonthsVsOptimized;
        if (pb.HasValue && pb.Value <= 36)
        {
            double px = X(pb.Value);
            canvas.Children.Add(new Line
            {
                X1 = px, Y1 = padT, X2 = px, Y2 = padT + plotH,
                Stroke = new SolidColorBrush(CNavy), StrokeThickness = 1.4,
                StrokeDashArray = new DoubleCollection { 4, 3 },
            });
            var lbl = new TextBlock { Text = $"Payback {pb} mo", FontSize = 10.5,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(CNavy) };
            Canvas.SetLeft(lbl, Math.Min(px + 5, padL + plotW - 70)); Canvas.SetTop(lbl, padT + 2);
            canvas.Children.Add(lbl);
        }
    }

    // Round a raw max up to a clean 1 / 2 / 2.5 / 5 x 10^n gridline ceiling.
    private static double NiceCeiling(double v)
    {
        if (v <= 0) return 1;
        double mag = Math.Pow(10, Math.Floor(Math.Log10(v)));
        double norm = v / mag;
        double nice = norm <= 1 ? 1 : norm <= 2 ? 2 : norm <= 2.5 ? 2.5 : norm <= 5 ? 5 : 10;
        return nice * mag;
    }

    // ---- formatting --------------------------------------------------------
    private static string FmtUsd(double? v)
    {
        if (v is null) return "\u2014";
        double a = Math.Abs(v.Value);
        string sign = v.Value < 0 ? "-" : "";
        if (a >= 1e6) return $"{sign}${a / 1e6:0.00}M";
        if (a >= 1e3) return $"{sign}${a / 1e3:0}K";
        return $"{sign}${a:0}";
    }
    private static string FmtUsdFull(double? v)
    {
        if (v is null) return "\u2014";
        string sign = v.Value < 0 ? "-" : "";
        return $"{sign}${Math.Abs(v.Value):#,##0}";
    }
    private static string FmtInt(double v) => v.ToString("#,##0");

    private static string FmtTokens(double v)
    {
        double a = Math.Abs(v);
        if (a >= 1e9) return $"{v / 1e9:0.0}B";
        if (a >= 1e6) return $"{v / 1e6:0.0}M";
        if (a >= 1e3) return $"{v / 1e3:0.0}K";
        return $"{v:0}";
    }

    private static Color Hex(string hex)
    {
        hex = hex.TrimStart('#');
        byte r = Convert.ToByte(hex.Substring(0, 2), 16);
        byte g = Convert.ToByte(hex.Substring(2, 2), 16);
        byte b = Convert.ToByte(hex.Substring(4, 2), 16);
        return Color.FromArgb(255, r, g, b);
    }
}
