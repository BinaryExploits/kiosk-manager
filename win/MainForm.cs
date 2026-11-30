using System.Text.RegularExpressions;

namespace EasyDKiosk;

public sealed partial class MainForm : Form
{
    private readonly Adb _adb;
    private readonly KioskOps _ops;

    // shell
    private readonly Label _lblDevice = new() { AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 10f), Text = "No TV connected" };
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Color.White };
    private readonly List<Label> _navItems = new();
    private readonly List<Control> _pages = new();
    private readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Consolas", 9f), BackColor = Color.FromArgb(250, 250, 250), BorderStyle = BorderStyle.None, WordWrap = true };
    private readonly ToolStripStatusLabel _status = new() { Text = "Ready", Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripProgressBar _progress = new() { Style = ProgressBarStyle.Marquee, Visible = false, Width = 140 };
    private FlowLayoutPanel _footer;
    private readonly Button _back = Ui.Secondary("◀  Back");
    private readonly Button _next = Ui.Primary("Next  ▶");
    private readonly List<Control> _actionControls = new();
    private int _page;
    private bool _busy;
    private CancellationTokenSource _pageCts = new();

    // state
    private string _serial;      // adb serial of the connected TV
    private string _deviceId;    // ro.serialno (stable across reconnects)
    private string _deviceModel;
    private string _deviceAndroid;
    private string _target = KioskOps.DefaultTarget;
    private string _targetLabel = KioskOps.DefaultTargetName;
    private bool _targetReady;
    private const int PreparePage = 0;
    private const int ConnectPage = 1;
    private const int NamePage = 2;
    private const int AppPage = 3;
    private const int KioskPage = 4;
    private const int DonePage = 5;
    private const int ResetPage = 6;
    private const int WifiTipsPage = 7;

    // page 2: pair
    private readonly ListBox _found = new() { Width = 560, Height = 90, IntegralHeight = false };
    private readonly TextBox _pairAddr = new() { Width = 220, PlaceholderText = "192.168.1.43:37123" };
    private readonly TextBox _pairCode = new() { Width = 120, MaxLength = 6, PlaceholderText = "123456", Font = new Font("Segoe UI", 12f) };
    private readonly Label _pairResult = Ui.Text("");
    // page 2: connect (IP or pairing)
    private readonly TabControl _prepTabs = new() { Width = 660, Height = 300, Margin = new Padding(0, 10, 0, 6) };
    private readonly RadioButton _modeIp = new()
    {
        Text = "Xiaomi / Android TV: Connect by IP (USB debugging)",
        AutoSize = true, Checked = true, Margin = new Padding(0, 8, 0, 2)
    };
    private readonly RadioButton _modePair = new()
    {
        Text = "Google TV / Chromecast: Pair with code (Wireless debugging)",
        AutoSize = true, Margin = new Padding(0, 2, 0, 10)
    };
    private readonly FlowLayoutPanel _ipPanel = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
    private readonly FlowLayoutPanel _pairPanel = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
    private readonly TextBox _ipAddr = new() { Width = 220, PlaceholderText = "192.168.1.43" };
    private readonly TextBox _connAddr = new() { Width = 220, PlaceholderText = "192.168.1.43:41234" };
    private readonly ComboBox _devices = new() { Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label _connResult = Ui.Text("");
    private bool _connectModePicked;
    private readonly Button _findTv = Ui.Secondary("🔍  Find my TV");
    private readonly Label _scanStatus = Ui.Text("", 640, Ui.Muted);
    private readonly Label _identifyBanner = new()
    {
        AutoSize = true, MaximumSize = new Size(640, 0),
        Font = new Font("Segoe UI Semibold", 22f), ForeColor = Ui.Brand,
        Margin = new Padding(0, 6, 0, 8), Visible = false
    };
    private readonly FlowLayoutPanel _foundTvs = new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.TopDown, WrapContents = false,
        Margin = new Padding(0, 4, 0, 8), Width = 660
    };
    private readonly Button _turnOffDebug = Ui.Secondary("Turn off debugging");
    private readonly Label _doneDebugNote = Ui.Text("", 640, Ui.Muted);
    private readonly Label _doneMenuNote = Ui.Text("", 640, Ui.Muted);
    // page 3: app (after Name the TV)
    private readonly Label _appStatus = new() { AutoSize = true, MaximumSize = new Size(640, 0), Font = new Font("Segoe UI Semibold", 13f), Margin = new Padding(0, 8, 0, 8) };
    private readonly Label _appHint = Ui.Text("", 640, Ui.Muted);
    // page 4: kiosk
    private readonly Label _targetInfo = new() { AutoSize = true, Font = new Font("Segoe UI Semibold", 11f), Margin = new Padding(0, 4, 0, 8) };
    private readonly CheckedListBox _homes = new() { Width = 640, Height = 90, CheckOnClick = true, IntegralHeight = false };
    private readonly ListView _steps = new() { View = View.Details, Width = 640, Height = 214, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable };
    private readonly Label _kioskResult = new() { AutoSize = true, MaximumSize = new Size(640, 0), Font = new Font("Segoe UI Semibold", 11f), Margin = new Padding(0, 6, 0, 0) };
    // done screen
    private readonly Label _doneTitle = new() { AutoSize = true, Font = new Font("Segoe UI Semibold", 28f), ForeColor = Ui.Good, Margin = new Padding(0, 8, 0, 4), Text = "All done!" };
    private readonly Label _doneSubtitle = new() { AutoSize = true, MaximumSize = new Size(640, 0), Font = new Font("Segoe UI Semibold", 14f), ForeColor = Color.FromArgb(33, 33, 33), Margin = new Padding(0, 4, 0, 12), Text = "This TV now opens Easy Display Player only" };
    private readonly Label _doneDevice = new() { AutoSize = true, MaximumSize = new Size(640, 0), Font = new Font("Segoe UI", 11f), ForeColor = Color.FromArgb(33, 33, 33), Margin = new Padding(0, 4, 0, 8) };
    private readonly Label _donePowerNote = Ui.Text("", 640, Ui.Muted);
    private bool _hdmiOk;
    private string _hdmiNote;

    private static readonly string[] NavTitles = { "1  Prepare the TV", "2  Connect", "3  Name the TV", "4  Easy Display Player", "5  Make Easy Display Kiosk" };

    public MainForm()
    {
        Text = "Kiosk Manager";
        Font = new Font("Segoe UI", 10f);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1040, 780);
        MinimumSize = new Size(900, 660);
        BackColor = Color.White;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        _adb = new Adb(Log);
        _ops = new KioskOps(_adb, Log);
        BuildShell();
        BuildPages();
        ShowPage(0);
        Shown += async (_, _) => await InitAdbAsync();
        FormClosing += (_, _) =>
        {
            _pageCts.Cancel();
            try { UninstallAllTempIdentifyAsync().Wait(15000); } catch { }
        };
    }

    // ───────────────────────────── layout ─────────────────────────────
    private void BuildShell()
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = Ui.Brand, Padding = new Padding(20, 10, 20, 10) };
        var titles = new FlowLayoutPanel { Dock = DockStyle.Left, FlowDirection = FlowDirection.TopDown, AutoSize = true, BackColor = Ui.Brand, WrapContents = false };
        titles.Controls.Add(new Label { Text = "Kiosk Manager", AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 17f), Margin = new Padding(0) });
        titles.Controls.Add(new Label { Text = "Make an Android TV / Google TV device show only Easy Display Player", AutoSize = true, ForeColor = Color.FromArgb(200, 215, 240), Margin = new Padding(2, 0, 0, 0) });
        header.Controls.Add(titles);
        var devHost = new Panel { Dock = DockStyle.Right, Width = 380, BackColor = Ui.Brand };
        _lblDevice.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        devHost.Controls.Add(_lblDevice);
        devHost.Resize += (_, _) => _lblDevice.Location = new Point(devHost.Width - _lblDevice.Width, 16);
        _lblDevice.SizeChanged += (_, _) => _lblDevice.Location = new Point(devHost.Width - _lblDevice.Width, 16);
        header.Controls.Add(devHost);

        var nav = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 210, BackColor = Ui.Nav, FlowDirection = FlowDirection.TopDown, Padding = new Padding(0, 16, 0, 0), WrapContents = false };
        for (int i = 0; i < NavTitles.Length; i++)
        {
            int idx = i;
            var l = new Label { Text = NavTitles[i], Width = 210, Height = 42, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(18, 0, 0, 0), Margin = new Padding(0), Cursor = Cursors.Hand, Font = new Font("Segoe UI", 10.5f) };
            l.Click += async (_, _) =>
            {
                if (_busy || _page == DonePage) return;
                if (_page == NamePage && idx != NamePage && idx > NamePage)
                {
                    if (SelectedNameMode() != DeviceNameMode.Keep && !string.IsNullOrEmpty(CurrentPreviewName()))
                        await ApplyDeviceNameFromPageAsync(advance: false);
                    else if (SelectedNameMode() == DeviceNameMode.Keep)
                        await ApplyDeviceNameFromPageAsync(advance: false);
                }
                if (CanEnter(idx)) ShowPage(idx);
            };
            _navItems.Add(l);
            nav.Controls.Add(l);
        }

        var logBox = new GroupBox { Text = "Log", Dock = DockStyle.Bottom, Height = 170, Padding = new Padding(8, 4, 8, 8), Font = new Font("Segoe UI", 9f) };
        logBox.Controls.Add(_log);
        var split = new Splitter { Dock = DockStyle.Bottom, Height = 4, BackColor = Ui.Nav };

        var status = new StatusStrip { SizingGrip = true, BackColor = Ui.Nav };
        status.Items.Add(_status);
        status.Items.Add(_progress);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 54, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(16, 4, 16, 4), BackColor = Color.White };
        _footer = footer;
        footer.Controls.Add(_next);
        footer.Controls.Add(_back);
        _back.Click += (_, _) => { if (_page > 0) ShowPage(_page - 1); };
        _next.Click += async (_, _) =>
        {
            if (_busy) return;
            if (_page == NamePage)
            {
                await ApplyDeviceNameFromPageAsync(advance: true);
                return;
            }
            if (_page < _pages.Count - 1 && CanEnter(_page + 1)) ShowPage(_page + 1);
        };

        var main = new Panel { Dock = DockStyle.Fill };
        main.Controls.Add(_content);
        main.Controls.Add(footer);

        Controls.Add(main);
        Controls.Add(split);
        Controls.Add(logBox);
        Controls.Add(nav);
        Controls.Add(header);
        Controls.Add(status);
    }

    private void BuildPages()
    {
        _pages.Add(PagePrepare());
        _pages.Add(PageConnect());
        _pages.Add(PageName());
        _pages.Add(PageApp());
        _pages.Add(PageKiosk());
        _pages.Add(PageDone());
        _pages.Add(PageReset());
        _pages.Add(PageWifiTips());
        foreach (var pg in _pages) _content.Controls.Add(pg);
    }

    private Control PagePrepare()
    {
        var p = Ui.Page();
        p.Controls.Add(Ui.Heading("Prepare the TV"));
        p.Controls.Add(Ui.Text("Do this once on each TV with the remote. Keep the TV on, and keep this PC on the same Wi-Fi as the TV."));
        p.Controls.Add(WifiTipsLink());
        _prepTabs.TabPages.Add(InstrTab("Android TV  (Xiaomi Mi TV Stick 4K, most TV boxes)",
            "1.  Open Settings  ›  Device Preferences  ›  About.\r\n" +
            "2.  Scroll to “Android TV OS build” (on some devices it’s just called “Build”) and press OK on it 7 times, until it says “You are now a developer”.\r\n" +
            "3.  Go back to Settings  ›  Device Preferences  ›  Developer options.\r\n" +
            "4.  Turn on “USB debugging”. Many Xiaomi sticks have no “Wireless debugging” entry — USB debugging is enough.\r\n" +
            "5.  Find the TV’s IP address under Settings  ›  Network & Internet  ›  your Wi‑Fi network. Click Next here and type that IP.\r\n\r\n" +
            "When the TV shows “Allow USB debugging?”, tick “Always allow from this computer” and press OK.\r\n" +
            "Needs Android TV 11 or newer. The older Mi TV Stick (Android 9) is not supported."));
        _prepTabs.TabPages.Add(InstrTab("Google TV  (Chromecast with Google TV, Google TV Streamer)",
            "1.  Open Settings  ›  System  ›  About.\r\n" +
            "2.  Scroll to “Android TV OS build” (on some devices it’s just called “Build”) and press OK on it 7 times (enter your PIN if asked) until it says “You are now a developer”.\r\n" +
            "3.  Go back to Settings  ›  System  ›  Developer options.\r\n" +
            "4.  Turn on “USB debugging”, then open “Wireless debugging” and turn it on.\r\n" +
            "5.  Inside Wireless debugging choose “Pair device with pairing code”. Leave that screen open and click Next here."));
        _prepTabs.SelectedIndexChanged += (_, _) =>
        {
            _connectModePicked = false;
            ApplyConnectModeFromPrepare();
        };
        p.Controls.Add(_prepTabs);
        p.Controls.Add(Ui.Text("Tip: if Windows Firewall asks about “adb”, click Allow (Private networks) so the TV can be found automatically.", 640, Ui.Muted));
        p.Controls.Add(ResetOptionsLink());
        return p;
    }

    private static TabPage InstrTab(string title, string body)
    {
        var t = new TabPage(title) { BackColor = Color.White, Padding = new Padding(12) };
        t.Controls.Add(new TextBox { Text = body, Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Color.White, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10.5f), TabStop = false });
        return t;
    }

    private Control PageConnect()
    {
        var p = Ui.Page();
        p.Controls.Add(Ui.Heading("Connect to the TV"));
        p.Controls.Add(Ui.Text("Choose how this PC should reach the TV. The default follows the menu type you picked in Prepare.", 640, Ui.Muted));
        _modeIp.Click += (_, _) => { _connectModePicked = true; ShowConnectMode(); };
        _modePair.Click += (_, _) => { _connectModePicked = true; ShowConnectMode(); };
        _modeIp.CheckedChanged += (_, _) => { if (_modeIp.Checked) ShowConnectMode(); };
        _modePair.CheckedChanged += (_, _) => { if (_modePair.Checked) ShowConnectMode(); };
        p.Controls.Add(_modeIp);
        p.Controls.Add(_modePair);

        _findTv.Click += async (_, _) => await FindTvsAsync();
        _actionControls.Add(_findTv);
        p.Controls.Add(Ui.Row(_findTv));
        p.Controls.Add(Ui.Text("Scans this Wi‑Fi for TVs (port 5555 and Google TV discovery). Select a row to connect one TV. Tick several TVs and click Set up selected TVs to make each one a kiosk in the same visit. Use Identify if several TVs look the same. You can still type an IP manually below.", 640, Ui.Muted));
        p.Controls.Add(_scanStatus);
        p.Controls.Add(_identifyBanner);
        p.Controls.Add(_foundTvs);
        p.Controls.Add(BuildBatchSetupPanel());

        _ipPanel.Controls.Add(Ui.Text(
            "On the TV, turn on Developer options (Settings › Device Preferences › About, then press “Android TV OS build” — or “Build” — 7 times) and turn on USB debugging. " +
            "Find the IP address under Settings › Network & Internet › your Wi‑Fi network. Type that IP below (port 5555 is used if you don’t add a port). " +
            "When the TV shows “Allow USB debugging?”, tick “Always allow from this computer” and press OK.",
            640, Ui.Muted));
        var ipConn = Ui.Primary("Connect");
        ipConn.Click += async (_, _) => await ConnectByIpAsync();
        _ipAddr.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await ConnectByIpAsync(); } };
        _actionControls.Add(ipConn);
        _ipPanel.Controls.Add(Ui.Row(Ui.Text("TV IP address"), _ipAddr, ipConn));

        _pairPanel.Controls.Add(Ui.Text("On the TV: Developer options › Wireless debugging › “Pair device with pairing code”. The TV shows a 6‑digit code and an IP address:port. Keep that screen open."));
        var scan = Ui.Secondary("🔍  Search for the TV");
        scan.Click += async (_, _) => await ScanAsync(forPairing: true, _pageCts.Token);
        _actionControls.Add(scan);
        _pairPanel.Controls.Add(Ui.Row(scan, Ui.Text("Found on the network:", 300, Ui.Muted)));
        _found.SelectedIndexChanged += (_, _) =>
        {
            if (_found.SelectedItem is MdnsService s)
            {
                if (s.Type == "pairing") _pairAddr.Text = s.Address; else _connAddr.Text = s.Address;
            }
        };
        _pairPanel.Controls.Add(_found);
        _pairPanel.Controls.Add(Ui.Row(Ui.Text("Pairing IP address:port"), _pairAddr));
        var pair = Ui.Primary("Pair");
        pair.Click += async (_, _) => await PairAsync();
        _actionControls.Add(pair);
        _pairCode.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await PairAsync(); } };
        _pairPanel.Controls.Add(Ui.Row(Ui.Text("Pairing code"), _pairCode, pair));
        _pairPanel.Controls.Add(_pairResult);
        _pairPanel.Controls.Add(Ui.Text("After pairing, the connect port is usually filled in automatically. If not, type the IP address:port shown at the top of the TV's Wireless debugging screen (it is different from the pairing port).", 640, Ui.Muted));
        var find = Ui.Secondary("🔍  Find automatically");
        find.Click += async (_, _) => await ScanAsync(forPairing: false, _pageCts.Token);
        var conn = Ui.Primary("Connect");
        conn.Click += async (_, _) => await ConnectWirelessAsync();
        _actionControls.Add(find); _actionControls.Add(conn);
        _pairPanel.Controls.Add(Ui.Row(Ui.Text("TV address (IP:port)"), _connAddr, conn, find));

        p.Controls.Add(_ipPanel);
        p.Controls.Add(_pairPanel);
        p.Controls.Add(_connResult);
        p.Controls.Add(Ui.Text("Already connected devices (for example over USB):", 640, Ui.Muted));
        var refresh = Ui.Secondary("Refresh");
        var use = Ui.Secondary("Use this device");
        refresh.Click += async (_, _) => await RefreshDevicesAsync();
        use.Click += async (_, _) => { if (_devices.SelectedItem is string s) await UseDeviceAsync(s); };
        _actionControls.Add(refresh); _actionControls.Add(use);
        p.Controls.Add(Ui.Row(_devices, use, refresh));
        p.Controls.Add(ResetOptionsLink());
        ApplyConnectModeFromPrepare();
        return p;
    }

    private void ApplyConnectModeFromPrepare()
    {
        if (_connectModePicked) { ShowConnectMode(); return; }
        bool ip = _prepTabs.TabPages.Count == 0 || _prepTabs.SelectedIndex <= 0;
        _modeIp.Checked = ip;
        _modePair.Checked = !ip;
        ShowConnectMode();
    }

    private void ShowConnectMode()
    {
        bool ip = _modeIp.Checked;
        _ipPanel.Visible = ip;
        _pairPanel.Visible = !ip;
    }

    private Control PageApp()
    {
        var p = Ui.Page();
        p.Controls.Add(Ui.Heading("Easy Display Player"));
        p.Controls.Add(Ui.Text($"The kiosk opens {KioskOps.DefaultTargetName} ({KioskOps.DefaultTarget}) every time the TV starts or Home is pressed. That is the only app this tool sets as the kiosk.", 640, Ui.Muted));
        p.Controls.Add(_appStatus);
        p.Controls.Add(_appHint);
        var again = Ui.Secondary("Open Play Store on the TV again");
        var check = Ui.Secondary("Check again");
        again.Click += async (_, _) => await OpenStoreAsync();
        check.Click += async (_, _) => await CheckTargetAsync(autoAdvance: true, _pageCts.Token);
        _actionControls.Add(again); _actionControls.Add(check);
        p.Controls.Add(Ui.Row(check, again));
        return p;
    }

    private Control PageKiosk()
    {
        var p = Ui.Page();
        p.Controls.Add(Ui.Heading("Make Easy Display Kiosk"));
        p.Controls.Add(_targetInfo);
        p.Controls.Add(Ui.Text("These home screens will be turned off (not deleted). All other apps stay installed. Untick anything you want to keep:", 640, Ui.Muted));
        p.Controls.Add(_homes);
        var make = Ui.Primary("✔  Make Easy Display Kiosk");
        make.BackColor = Ui.Good;
        make.Font = new Font("Segoe UI Semibold", 11.5f);
        var restore = Ui.Secondary("↺  Restore original");
        restore.ForeColor = Ui.Bad; restore.FlatAppearance.BorderColor = Ui.Bad;
        make.Click += async (_, _) => await MakeKioskAsync();
        restore.Click += async (_, _) => await RestoreAsync();
        _actionControls.Add(make); _actionControls.Add(restore);
        p.Controls.Add(Ui.Row(make, restore));
        _steps.Columns.Add("Step", 430);
        _steps.Columns.Add("Status", 190);
        p.Controls.Add(_steps);
        p.Controls.Add(_kioskResult);
        p.Controls.Add(Ui.Text("Hidden Kiosk menu on the TV: hold OK for 3 seconds, or press Up Up Down Down Left Right Left Right (also works while Easy Display Player is open), or press Home twice quickly. The menu can restart Easy Display Player, open its app settings, open TV Settings, or show all apps.", 640, Ui.Muted));
        return p;
    }

    private Control PageDone()
    {
        var p = Ui.Page();
        var check = new Label
        {
            Text = "✔", AutoSize = true, Font = new Font("Segoe UI Semibold", 72f),
            ForeColor = Ui.Good, Margin = new Padding(0, 12, 0, 0)
        };
        p.Controls.Add(check);
        p.Controls.Add(_doneTitle);
        p.Controls.Add(_doneSubtitle);
        p.Controls.Add(_doneDevice);
        p.Controls.Add(_doneNameNote);
        p.Controls.Add(_donePowerNote);
        _doneMenuNote.Text = "Hidden Kiosk menu: hold OK for 3 seconds, or press Up Up Down Down Left Right Left Right (also works while Easy Display Player is open), or press Home twice quickly. From there you can restart Easy Display Player, open App settings / Clear data, open TV Settings, or see all apps.";
        p.Controls.Add(_doneMenuNote);
        p.Controls.Add(_doneDebugNote);
        p.Controls.Add(BuildShopWifiSection());
        p.Controls.Add(ResetOptionsLink());
        var again = Ui.Primary("Set up another TV");
        _turnOffDebug.Click += async (_, _) => await TurnOffDebuggingAsync();
        var close = Ui.Secondary("Close");
        again.Click += async (_, _) => await ResetForAnotherTvAsync();
        close.Click += (_, _) => Close();
        _actionControls.Add(again); _actionControls.Add(_turnOffDebug); _actionControls.Add(close);
        p.Controls.Add(Ui.Row(again, _turnOffDebug, close));
        return p;
    }

    // ───────────────────────────── navigation ─────────────────────────────
    private bool CanEnter(int idx)
    {
        if (idx == ResetPage || idx == WifiTipsPage || idx <= ConnectPage) return true;
        if (_serial == null) { Status("Connect to the TV first."); return false; }
        if (idx == KioskPage && !_targetReady) { Status("The kiosk app is not installed on the TV yet."); return false; }
        return true;
    }

    private void ShowPage(int idx)
    {
        _pageCts.Cancel();
        _pageCts = new CancellationTokenSource();
        _page = idx;
        for (int i = 0; i < _pages.Count; i++) _pages[i].Visible = i == idx;
        RefreshNav();
        bool onDone = idx == DonePage;
        bool onExtra = idx == ResetPage || idx == WifiTipsPage;
        _back.Visible = idx > 0 && !onDone && !onExtra;
        _next.Visible = idx < KioskPage && !onExtra; // hide on Make Easy Display Kiosk, done, and extra pages
        if (_footer != null) _footer.Visible = !onDone && !onExtra;
        if (!onDone && !onExtra) StartPageWork(idx);
    }

    private void RefreshNav()
    {
        bool done = _page == DonePage;
        for (int i = 0; i < _navItems.Count; i++)
        {
            bool cur = !done && _page != ResetPage && _page != WifiTipsPage && i == _page;
            _navItems[i].Text = done
                ? "✔  " + System.Text.RegularExpressions.Regex.Replace(NavTitles[i], @"^\d+\s+", "")
                : NavTitles[i];
            _navItems[i].BackColor = cur ? Ui.BrandLight : Ui.Nav;
            _navItems[i].ForeColor = done ? Ui.Good
                : cur ? Ui.Brand
                : (CanEnterQuiet(i) ? Color.FromArgb(40, 40, 40) : Color.FromArgb(160, 160, 160));
            _navItems[i].Font = new Font((cur || done) ? "Segoe UI Semibold" : "Segoe UI", 10.5f);
        }
    }

    private void StartPageWork(int idx)
    {
        var token = _pageCts.Token;
        switch (idx)
        {
            case ConnectPage:
                ApplyConnectModeFromPrepare();
                _ = RefreshDevicesAsync();
                if (_modePair.Checked)
                    _ = ScanAsync(forPairing: true, token, quietIfNone: true);
                break;
            case NamePage:
                PrepareNamePage();
                break;
            case AppPage: _ = CheckTargetAsync(autoAdvance: true, token); break;
            case KioskPage: _ = PrepareKioskPageAsync(); break;
        }
    }

    private bool CanEnterQuiet(int idx) => idx <= ConnectPage || (_serial != null && (idx <= AppPage || _targetReady));

    private void SetBusy(bool busy, string text = null)
    {
        _busy = busy;
        _progress.Visible = busy;
        foreach (var c in _actionControls) c.Enabled = !busy;
        _next.Enabled = _back.Enabled = !busy;
        if (text != null) Status(text);
    }

    private void Status(string s) => _status.Text = s;

    private void Log(string s)
    {
        if (InvokeRequired) { BeginInvoke(() => Log(s)); return; }
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {s}\r\n");
    }

    // ───────────────────────────── actions ─────────────────────────────
    private async Task InitAdbAsync()
    {
        SetBusy(true, "Preparing adb...");
        try
        {
            await _adb.EnsureAsync();
            await _adb.RunAsync("start-server");
            var chk = await _adb.RunAsync(15000, true, "mdns", "check");
            Log("mDNS: " + chk.All.Replace("\n", " "));
            Status("Ready. Follow the steps on the left.");
        }
        catch (Exception ex)
        {
            Log("ERROR: " + ex.Message);
            Status("adb could not be prepared — see the log.");
            MessageBox.Show(this, "Could not prepare the Android tools (adb):\n\n" + ex.Message + "\n\nCheck your internet connection or antivirus and start the app again.", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { SetBusy(false); }
    }

    private async Task ScanAsync(bool forPairing, CancellationToken ct, bool quietIfNone = false)
    {
        if (string.IsNullOrEmpty(_adb.AdbPath)) return;
        string want = forPairing ? "pairing" : "connect";
        Status(forPairing ? "Searching for a TV that is waiting to pair..." : "Searching for the TV...");
        Log($"Searching the network for TVs (mDNS, {want})...");
        for (int i = 0; i < 12 && !ct.IsCancellationRequested; i++)
        {
            List<MdnsService> svcs;
            try { svcs = await _adb.MdnsServicesAsync(); } catch { break; }
            if (ct.IsCancellationRequested) return;
            var prevSel = _found.SelectedItem as MdnsService;
            _found.Items.Clear();
            foreach (var s in svcs) _found.Items.Add(s);
            var hit = svcs.FirstOrDefault(s => s.Type == want);
            if (hit != null)
            {
                if (forPairing) { if (string.IsNullOrWhiteSpace(_pairAddr.Text) || prevSel == null) _pairAddr.Text = hit.Address; _pairCode.Focus(); }
                else _connAddr.Text = hit.Address;
                Log($"Found {hit.Address} ({hit.Name}).");
                Status(forPairing ? "TV found. Type the pairing code shown on the TV and click Pair." : "TV found. Click Connect.");
                return;
            }
            try { await Task.Delay(2500, ct); } catch { return; }
        }
        if (ct.IsCancellationRequested) return;
        Log("No TV found automatically.");
        Status(forPairing
            ? "TV not found automatically — type the IP address:port shown under the pairing code."
            : "TV not found automatically — type the IP address:port shown on the Wireless debugging screen.");
        if (!quietIfNone) MessageBox.Show(this, "The TV was not found automatically.\n\nMake sure the TV is showing the Wireless debugging screen and that this PC is on the same Wi‑Fi, or type the address shown on the TV.", Text);
    }

    private static readonly Regex AddrRx = new(@"^\s*(\d{1,3}(?:\.\d{1,3}){3})(?::(\d{1,5}))?\s*$");

    private async Task PairAsync()
    {
        var m = AddrRx.Match(_pairAddr.Text);
        if (!m.Success || !m.Groups[2].Success) { MessageBox.Show(this, "Type the pairing address exactly as shown on the TV, e.g. 192.168.1.43:37123", Text); return; }
        var code = _pairCode.Text.Trim();
        if (!Regex.IsMatch(code, @"^\d{6}$")) { MessageBox.Show(this, "The pairing code has 6 digits.", Text); return; }
        _pageCts.Cancel();
        SetBusy(true, "Pairing...");
        try
        {
            var r = await _adb.RunAsync(30000, false, "pair", _pairAddr.Text.Trim(), code);
            if (r.All.Contains("Successfully paired"))
            {
                _pairResult.ForeColor = Ui.Good; _pairResult.Text = "✔ Paired. Connecting...";
                if (string.IsNullOrWhiteSpace(_connAddr.Text))
                {
                    // the connect port differs from the pairing port; find it via mDNS
                    for (int i = 0; i < 6 && string.IsNullOrWhiteSpace(_connAddr.Text); i++)
                    {
                        var svc = (await _adb.MdnsServicesAsync()).FirstOrDefault(s => s.Type == "connect" && s.Address.StartsWith(m.Groups[1].Value + ":"));
                        if (svc != null) _connAddr.Text = svc.Address; else await Task.Delay(1500);
                    }
                }
                SetBusy(false);
                if (!string.IsNullOrWhiteSpace(_connAddr.Text)) await ConnectWirelessAsync();
                else
                {
                    // mDNS auto-connect may already have attached the device
                    await RefreshDevicesAsync();
                    var auto = _devices.Items.Cast<string>().FirstOrDefault(d => d.StartsWith(m.Groups[1].Value + ":") || d.Contains("_adb-tls-connect"));
                    if (auto != null) await UseDeviceAsync(auto);
                    else Status("Paired. Now type the IP address:port shown at the top of the Wireless debugging screen and click Connect.");
                }
                return;
            }
            _pairResult.ForeColor = Ui.Bad;
            _pairResult.Text = "✖ Pairing failed. Check the code and address (the code changes each time you open the pairing screen).";
            Status("Pairing failed.");
        }
        finally { if (_busy) SetBusy(false); }
    }

    private async Task ConnectByIpAsync()
    {
        var raw = _ipAddr.Text.Trim();
        var m = AddrRx.Match(raw);
        if (!m.Success)
        {
            MessageBox.Show(this, "Type the TV’s IP address, e.g. 192.168.1.43 (port 5555 is used if you don’t specify one).", Text);
            return;
        }
        var addr = m.Groups[1].Value + ":" + (m.Groups[2].Success ? m.Groups[2].Value : "5555");
        _ipAddr.Text = addr;
        _pageCts.Cancel();
        var ct = _pageCts = new CancellationTokenSource();
        SetBusy(true, "Connecting...");
        _connResult.ForeColor = Color.FromArgb(33, 33, 33);
        _connResult.Text = "Connecting to " + addr + "…";
        try
        {
            var r = await _adb.RunAsync(20000, false, "connect", addr);
            if (ct.IsCancellationRequested) return;
            var all = (r.All ?? "").ToLowerInvariant();
            bool refused = r.TimedOut
                || all.Contains("refused")
                || all.Contains("no route")
                || all.Contains("timed out")
                || all.Contains("timeout")
                || all.Contains("failed to connect")
                || all.Contains("cannot connect")
                || all.Contains("connection reset");

            string lastState = null, serial = null;
            var deadline = DateTime.UtcNow.AddSeconds(60);
            while (!ct.IsCancellationRequested)
            {
                var devs = await _adb.DevicesAllAsync();
                if (ct.IsCancellationRequested) return;
                var hit = devs.FirstOrDefault(d => d.Serial == addr)
                    ?? devs.FirstOrDefault(d => d.Serial.StartsWith(m.Groups[1].Value + ":"));
                if (hit != null)
                {
                    lastState = hit.State;
                    serial = hit.Serial;
                    if (hit.State == "device")
                    {
                        SetBusy(false);
                        await UseDeviceAsync(serial);
                        return;
                    }
                    if (hit.State == "unauthorized")
                    {
                        _connResult.ForeColor = Ui.Warn;
                        _connResult.Text = "Look at the TV: tick Always allow from this computer and press OK.";
                        Status("Waiting for you to allow USB debugging on the TV...");
                    }
                }
                else if (refused)
                {
                    _connResult.ForeColor = Ui.Bad;
                    _connResult.Text = "✖ Could not connect. USB debugging is off, or wrong IP.";
                    Status("Not connected.");
                    return;
                }
                if (DateTime.UtcNow >= deadline) break;
                try { await Task.Delay(1000, ct.Token); } catch (TaskCanceledException) { return; }
            }
            if (ct.IsCancellationRequested) return;
            if (lastState == "unauthorized")
            {
                _connResult.ForeColor = Ui.Warn;
                _connResult.Text = "Look at the TV: tick Always allow from this computer and press OK. Timed out waiting — click Connect again after you allow it.";
                Status("Still waiting for the TV to allow this computer.");
            }
            else
            {
                _connResult.ForeColor = Ui.Bad;
                _connResult.Text = "✖ Could not connect. USB debugging is off, or wrong IP.";
                Status("Not connected.");
            }
        }
        finally { if (_busy) SetBusy(false); }
    }

    private async Task ConnectWirelessAsync()
    {
        var addr = _connAddr.Text.Trim();
        var m = AddrRx.Match(addr);
        if (!m.Success) { MessageBox.Show(this, "Type the TV address shown on the Wireless debugging screen, e.g. 192.168.1.43:41234", Text); return; }
        if (!m.Groups[2].Success) addr += ":5555";
        _pageCts.Cancel();
        SetBusy(true, "Connecting...");
        try
        {
            await _adb.RunAsync(20000, false, "connect", addr);
            string serial = null;
            for (int i = 0; i < 6 && serial == null; i++)
            {
                var devs = await _adb.DevicesAsync();
                serial = devs.FirstOrDefault(d => d == addr) ?? devs.FirstOrDefault(d => d.StartsWith(m.Groups[1].Value + ":"));
                if (serial == null) await Task.Delay(1000);
            }
            if (serial == null)
            {
                var st = await _adb.RunAsync(10000, true, "-s", addr, "get-state");
                if (st.Out.Trim() == "unauthorized")
                {
                    _connResult.ForeColor = Ui.Warn;
                    _connResult.Text = "Look at the TV: tick Always allow from this computer and press OK, then click Connect again.";
                }
                else
                {
                    _connResult.ForeColor = Ui.Bad;
                    _connResult.Text = "✖ Could not connect. Check that Wireless debugging is on, the address is right, and this PC is paired.";
                }
                Status("Not connected.");
                return;
            }
            SetBusy(false);
            await UseDeviceAsync(serial);
        }
        finally { if (_busy) SetBusy(false); }
    }

    private async Task RefreshDevicesAsync()
    {
        if (string.IsNullOrEmpty(_adb.AdbPath)) return;
        var devs = await _adb.DevicesAsync();
        _devices.Items.Clear();
        foreach (var d in devs) _devices.Items.Add(d);
        if (_devices.Items.Count > 0) _devices.SelectedIndex = 0;
    }

    private async Task UseDeviceAsync(string serial)
    {
        SetBusy(true, "Reading device details...");
        try
        {
            var model = await _ops.PropAsync(serial, "ro.product.model");
            var rel = await _ops.PropAsync(serial, "ro.build.version.release");
            int.TryParse(await _ops.PropAsync(serial, "ro.build.version.sdk"), out var sdk);
            _deviceId = await _ops.PropAsync(serial, "ro.serialno");
            if (string.IsNullOrEmpty(_deviceId)) _deviceId = serial;
            if (string.IsNullOrEmpty(model) && sdk == 0)
            {
                _connResult.ForeColor = Ui.Bad; _connResult.Text = "✖ The device did not answer. Accept the “Allow debugging?” prompt on the TV and try again.";
                return;
            }
            _serial = serial;
            _deviceModel = model;
            _deviceAndroid = rel;
            _lblDevice.Text = $"📺  {model}  ·  Android {rel}  ·  {serial}";
            Log($"Connected: {model}, Android {rel} (SDK {sdk}), serial {serial}");
            _connResult.ForeColor = Ui.Good;
            _connResult.Text = $"✔ Connected to {model} (Android {rel}).";
            if (sdk > 0 && sdk < 30)
            {
                _connResult.ForeColor = Ui.Warn;
                _connResult.Text += "\nThis device runs Android older than 11, which the kiosk app does not support.";
                MessageBox.Show(this, $"{model} runs Android {rel}. The kiosk needs Android 11 or newer.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            SetBusy(false);
            ShowPage(NamePage);
        }
        finally { if (_busy) SetBusy(false); }
    }

    private async Task CheckTargetAsync(bool autoAdvance, CancellationToken ct)
    {
        if (_serial == null) return;
        _target = KioskOps.DefaultTarget;
        _targetLabel = KioskOps.DefaultTargetName;
        bool openedStore = false;
        _appStatus.ForeColor = Color.FromArgb(33, 33, 33);
        _appStatus.Text = $"Checking for {_targetLabel}...";
        _appHint.Text = "";
        Status($"Checking whether {_targetLabel} is installed...");
        _targetReady = false;
        var started = DateTime.Now;
        while (!ct.IsCancellationRequested)
        {
            bool installed;
            try { installed = await _ops.IsInstalledAsync(_serial, _target, quiet: !openedStore ? false : true); }
            catch { return; }
            if (ct.IsCancellationRequested) return;
            if (installed)
            {
                var ver = await _ops.VersionNameAsync(_serial, _target);
                _targetReady = true;
                _appStatus.ForeColor = Ui.Good;
                _appStatus.Text = $"✔ {_targetLabel} is installed{(ver.Length > 0 ? " (version " + ver + ")" : "")}.";
                _appHint.Text = $"Package: {_target}";
                Log($"{_target} is installed {ver}.");
                Status("Ready to make the kiosk.");
                RefreshNav();
                if (autoAdvance && _page == AppPage)
                {
                    await Task.Delay(1200);
                    if (_page == AppPage) ShowPage(KioskPage);
                }
                return;
            }
            if (!openedStore)
            {
                openedStore = true;
                Log($"{_target} is not installed. Opening its Play Store page on the TV.");
                await OpenStoreAsync();
            }
            if (DateTime.Now - started > TimeSpan.FromMinutes(15))
            {
                _appHint.Text = "Still not installed. Install it on the TV, then click “Check again”.";
                Status("Waiting stopped.");
                return;
            }
            try { await Task.Delay(4000, ct); } catch { return; }
        }
    }

    private async Task OpenStoreAsync()
    {
        if (_serial == null) return;
        var r = await _ops_StartStore();
        _appStatus.ForeColor = Ui.Warn;
        if (r.All.Contains("Error") || r.All.Contains("unable to resolve"))
        {
            _appStatus.Text = $"Install {KioskOps.DefaultTargetName} on the TV";
            _appHint.Text = $"The Play Store could not be opened on the TV. Install {KioskOps.DefaultTargetName} on the TV another way — this page continues automatically once it is installed.";
        }
        else
        {
            _appStatus.Text = "Press Install on the TV with your remote";
            _appHint.Text = $"The {KioskOps.DefaultTargetName} page is open in the Play Store on the TV. This page continues automatically once it is installed.";
        }
        Status($"Waiting for {KioskOps.DefaultTargetName} to be installed on the TV...");
    }

    private Task<AdbResult> _ops_StartStore()
        => _adb.ShellAsync(_serial, $"am start -a android.intent.action.VIEW -d market://details?id={KioskOps.DefaultTarget}");


    private async Task PrepareKioskPageAsync()
    {
        _targetInfo.Text = $"Kiosk app: {_targetLabel}  ({_target})";
        _kioskResult.Text = "";
        if (_serial == null) return;
        SetBusy(true, "Looking for home screens on the TV...");
        try
        {
            var cands = await _ops.CandidatesToDisableAsync(_serial, _target);
            _homes.Items.Clear();
            foreach (var c in cands) _homes.Items.Add(c, c.Recommended);
            if (cands.Count == 0) Log("No other home screens are currently enabled.");
            var kioskThere = await _ops.IsInstalledAsync(_serial, KioskOps.KioskPkg);
            var res = kioskThere ? await _ops.ResolveHomeAsync(_serial) : "";
            if (res.StartsWith(KioskOps.KioskPkg))
            {
                _kioskResult.ForeColor = Ui.Good; _kioskResult.Text = "This TV is already in kiosk mode. You can run it again or restore the original.";
            }
            Status("Review the list, then click Make Easy Display Kiosk.");
        }
        finally { SetBusy(false); }
    }

    private void ResetSteps(params string[] names)
    {
        _steps.Items.Clear();
        foreach (var n in names) _steps.Items.Add(new ListViewItem(new[] { n, "○ Waiting" }) { ForeColor = Ui.Muted });
    }

    private void SetStep(int i, StepState s, string note = null)
    {
        var it = _steps.Items[i];
        (string txt, Color col) = s switch
        {
            StepState.Running => ("… Working", Ui.Brand),
            StepState.Done => ("✔ Done", Ui.Good),
            StepState.Failed => ("✖ Failed", Ui.Bad),
            StepState.Skipped => ("– Skipped", Ui.Muted),
            _ => ("○ Waiting", Ui.Muted),
        };
        it.SubItems[1].Text = note == null ? txt : $"{txt} · {note}";
        it.ForeColor = col;
        if (s == StepState.Running) Status(it.Text + "...");
    }

    private void Fail(string msg)
    {
        _kioskResult.ForeColor = Ui.Bad;
        _kioskResult.Text = "✖ " + msg;
        Log("FAILED: " + msg);
        Status("Stopped — nothing further was changed.");
    }

    private async Task MakeKioskAsync()
    {
        if (_serial == null) return;
        var toDisable = _homes.CheckedItems.Cast<HomeCandidate>().Select(c => c.Package).ToList();
        if (MessageBox.Show(this,
                $"Make this TV a kiosk for {_targetLabel}?\n\nThe TV will open {_targetLabel} at start-up and whenever Home is pressed. " +
                (toDisable.Count > 0 ? "These home screens will be turned off:\n  " + string.Join("\n  ", toDisable) : "No home screens will be turned off.") +
                "\n\nThe stick will be set to stay on when the TV is turned off (so HDMI-CEC does not put it to sleep)." +
                "\n\nYou can undo this any time with “Restore original”.",
                Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

        ResetSteps($"Check {_targetLabel} is installed", "Install the kiosk launcher", $"Set {_targetLabel} as the kiosk app",
            "Turn on the kiosk menu shortcut",
            "Check the kiosk works as a home screen", "Turn off the other home screens", "Make the kiosk the default home", "Go to the home screen",
            "Keep the stick awake when the TV is off",
            "Set the TV name");
        _kioskResult.Text = "";
        SetBusy(true);
        try
        {
            Log("=== Make Easy Display Kiosk ===");
            var plannedName = CurrentPreviewName();
            if (string.IsNullOrEmpty(plannedName)) _nameSkipped = true;
            var result = await RunMakeKioskCoreAsync(_serial, _deviceId, _target, _targetLabel, toDisable,
                plannedName,
                (i, st, note) => SetStep(i, st, note), _pageCts.Token);
            if (result.Ok)
            {
                _kioskResult.ForeColor = result.Warn ? Ui.Warn : Ui.Good;
                _kioskResult.Text = result.Message;
                Status("Kiosk ready.");
                Log("=== Kiosk ready ===");
                if (!string.IsNullOrWhiteSpace(result.DeviceName))
                {
                    _appliedDeviceName = result.DeviceName;
                    _appliedNameSerial = _serial;
                    _deviceName = result.DeviceName;
                }
                if (!string.IsNullOrWhiteSpace(result.DeviceNameNote))
                    _deviceNameNote = result.DeviceNameNote;
                _hdmiOk = result.HdmiOk;
                _hdmiNote = result.HdmiNote;
                if (result.ShowDone)
                {
                    SetBusy(false);
                    try { await Task.Delay(1200, _pageCts.Token); }
                    catch (TaskCanceledException) { return; }
                    ShowDone(restored: false);
                }
            }
            else Fail(result.Message);
        }
        catch (Exception ex) { Fail(ex.Message); }
        finally { if (_busy) SetBusy(false); }
    }

    private async Task RestoreAsync()
    {
        if (_serial == null) return;
        if (MessageBox.Show(this, "Restore the TV's original home screen and remove the kiosk launcher?\n\nHDMI auto-off will also be turned back on, so the stick may sleep when the TV is turned off.", Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        ResetSteps("Turn the original home screens back on", "Turn off the kiosk menu shortcut", "Remove the kiosk launcher",
            "Restore HDMI auto-off", "Go to the home screen");
        _kioskResult.Text = "";
        SetBusy(true);
        var s = _serial;
        try
        {
            Log("=== Restore original ===");
            SetStep(0, StepState.Running);
            var recorded = await _ops.LoadStateAsync(s, _deviceId);
            var disabled = await _ops.PackagesAsync(s, "-d");
            var toEnable = recorded.Concat(KioskOps.KnownStock).Where(disabled.Contains).Distinct().ToList();
            Log(toEnable.Count == 0 ? "Nothing to re-enable." : "Re-enabling: " + string.Join(", ", toEnable));
            foreach (var p in toEnable) await _adb.ShellAsync(s, $"pm enable {p}");
            SetStep(0, StepState.Done, $"{toEnable.Count} turned on");

            SetStep(1, StepState.Running);
            bool a11yOff = await _ops.DisableMenuShortcutAsync(s);
            SetStep(1, a11yOff ? StepState.Done : StepState.Failed);

            SetStep(2, StepState.Running);
            if (await _ops.IsInstalledAsync(s, KioskOps.KioskPkg))
            {
                await _ops.BroadcastAsync(s, "com.easyd.kiosk.DISABLE_HOME");
                var r = await _adb.RunAsync(60000, false, "-s", s, "uninstall", KioskOps.KioskPkg);
                SetStep(2, r.Out.Contains("Success") ? StepState.Done : StepState.Failed);
            }
            else SetStep(2, StepState.Skipped, "not installed");
            await _ops.ClearStateAsync(s, _deviceId);

            // Prefer the stock launcher as default again if several homes exist.
            var homes = await _ops.HomeActivitiesAsync(s);
            var stock = homes.FirstOrDefault(h => h.Pkg == "com.google.android.apps.tv.launcherx");
            if (stock.Pkg == null) stock = homes.FirstOrDefault(h => h.Pkg == "com.google.android.tvlauncher");
            if (stock.Pkg != null) await _adb.ShellAsync(s, $"cmd package set-home-activity --user 0 {stock.Component}");

            SetStep(3, StepState.Running);
            var hdmi = await _ops.SetHdmiAutoDeviceOffAsync(s, enableAutoOff: true);
            _hdmiOk = hdmi.Ok;
            _hdmiNote = hdmi.Note;
            SetStep(3, hdmi.Ok ? StepState.Done : StepState.Failed, hdmi.Ok ? null : "could not restore");

            SetStep(4, StepState.Running);
            await _adb.ShellAsync(s, "input keyevent KEYCODE_HOME");
            SetStep(4, StepState.Done);
            _kioskResult.ForeColor = hdmi.Ok ? Ui.Good : Ui.Warn;
            _kioskResult.Text = hdmi.Ok
                ? "✔ Restored. The TV is back to its original home screen."
                : "✔ Restored. The TV is back to its original home screen. " + hdmi.Note;
            Status("Restored.");
            Log("=== Restored ===");
            SetBusy(false);
            try { await Task.Delay(1200, _pageCts.Token); }
            catch (TaskCanceledException) { return; }
            ShowDone(restored: true);
        }
        catch (Exception ex) { Fail(ex.Message); }
        finally { if (_busy) SetBusy(false); }
    }

    private void ShowDone(bool restored)
    {
        _doneTitle.Text = "All done!";
        _doneSubtitle.Text = restored
            ? "Restored: the original home screen is back"
            : $"This TV now opens {_targetLabel} only";
        var parts = new List<string>();
        if (!restored && !string.IsNullOrWhiteSpace(_appliedDeviceName)) parts.Add(_appliedDeviceName);
        else if (!string.IsNullOrWhiteSpace(_deviceName)) parts.Add(_deviceName);
        parts.Add(string.IsNullOrWhiteSpace(_deviceModel) ? "TV" : _deviceModel);
        if (!string.IsNullOrWhiteSpace(_serial)) parts.Add(_serial);
        if (!string.IsNullOrWhiteSpace(_deviceAndroid)) parts.Add("Android " + _deviceAndroid);
        _doneDevice.Text = string.Join("  ·  ", parts);
        if (!restored && !string.IsNullOrWhiteSpace(_appliedDeviceName))
        {
            _doneNameNote.ForeColor = string.IsNullOrWhiteSpace(_deviceNameNote) ? Ui.Good : Ui.Warn;
            _doneNameNote.Text = string.IsNullOrWhiteSpace(_deviceNameNote)
                ? "This TV is named " + _appliedDeviceName + "."
                : "This TV is named " + _appliedDeviceName + ". " + _deviceNameNote;
        }
        else if (!restored && (_nameSkipped || SelectedNameMode() == DeviceNameMode.Keep))
        {
            _doneNameNote.ForeColor = Ui.Muted;
            _doneNameNote.Text = string.IsNullOrWhiteSpace(_deviceName)
                ? "This TV kept its current name."
                : "This TV kept its current name: " + _deviceName + ".";
        }
        else if (!restored && !string.IsNullOrWhiteSpace(_deviceNameNote))
        {
            _doneNameNote.ForeColor = Ui.Warn;
            _doneNameNote.Text = _deviceNameNote + " You can rename it later from Settings › Device Preferences › About › Device name, or come back to Name the TV.";
        }
        else
        {
            _doneNameNote.ForeColor = Ui.Muted;
            _doneNameNote.Text = "";
        }
        if (restored)
        {
            _donePowerNote.ForeColor = _hdmiOk ? Ui.Muted : Ui.Warn;
            _donePowerNote.Text = string.IsNullOrWhiteSpace(_hdmiNote)
                ? (_hdmiOk ? "HDMI auto-off was turned back on, so the stick may sleep when the TV is turned off." : "")
                : _hdmiNote;
        }
        else
        {
            _donePowerNote.ForeColor = _hdmiOk ? Ui.Muted : Ui.Warn;
            _donePowerNote.Text = string.IsNullOrWhiteSpace(_hdmiNote) ? "" : _hdmiNote;
        }
        _turnOffDebug.Enabled = _serial != null;
        _doneDebugNote.ForeColor = Ui.Muted;
        _doneDebugNote.Text = "When you have finished with this TV, you can press Turn off debugging so this PC can no longer reach it. If you are going to save the shop Wi-Fi on this TV, do that first — this PC cannot do that after debugging is off.";
        PrepareShopWifiOnDone();
        ShowPage(DonePage);
        Status(restored ? "Restored." : "Kiosk ready.");
    }

    private async Task ResetForAnotherTvAsync()
    {
        _pageCts.Cancel();
        _pageCts = new CancellationTokenSource();
        SetBusy(true, "Disconnecting...");
        try { await UninstallAllTempIdentifyAsync(); } catch (Exception ex) { Log("Identify cleanup: " + ex.Message); }
        try
        {
            if (!string.IsNullOrEmpty(_serial) && !string.IsNullOrEmpty(_adb.AdbPath))
            {
                try { await _adb.RunAsync(15000, false, "disconnect", _serial); }
                catch (Exception ex) { Log("disconnect: " + ex.Message); }
            }
        }
        finally { SetBusy(false); }

        _serial = null;
        _deviceId = null;
        _deviceModel = null;
        _deviceAndroid = null;
        _target = KioskOps.DefaultTarget;
        _targetLabel = KioskOps.DefaultTargetName;
        _targetReady = false;
        _connectModePicked = false;
        ResetNameUiForAnotherTv();
        _lblDevice.Text = "No TV connected";
        _found.Items.Clear();
        _pairAddr.Text = "";
        _pairCode.Text = "";
        _pairResult.Text = "";
        _ipAddr.Text = "";
        _connAddr.Text = "";
        _connResult.Text = "";
        _scanStatus.Text = "";
        _identifyBanner.Text = "";
        _identifyBanner.Visible = false;
        _foundTvs.Controls.Clear();
        _turnOffDebug.Enabled = true;
        _doneDebugNote.Text = "";
        ClearShopWifiSecrets();
        _wifiSsid.Text = "";
        _wifiSecurity.SelectedIndex = 0;
        ClearBatchSecrets();
        _devices.Items.Clear();
        _appStatus.Text = "";
        _appHint.Text = "";
        _homes.Items.Clear();
        _steps.Items.Clear();
        _kioskResult.Text = "";
        _targetInfo.Text = "";
        ApplyConnectModeFromPrepare();
        Log("--- Set up another TV ---");
        ShowPage(0);
        Status("Ready. Follow the steps on the left.");
    }

    private async Task PrepareKioskPageAsyncSilent()
    {
        var cands = await _ops.CandidatesToDisableAsync(_serial, _target);
        _homes.Items.Clear();
        foreach (var c in cands) _homes.Items.Add(c, c.Recommended);
    }
}
