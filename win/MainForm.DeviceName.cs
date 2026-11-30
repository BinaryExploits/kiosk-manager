namespace EasyDKiosk;

public sealed partial class MainForm
{
    private readonly RadioButton _nameKeep = new()
    {
        Text = "Don't rename this TV", AutoSize = true, Checked = true,
        Margin = new Padding(0, 6, 0, 2)
    };
    private readonly RadioButton _nameEasy = new()
    {
        Text = "Easy Display format", AutoSize = true, Margin = new Padding(0, 2, 0, 2)
    };
    private readonly RadioButton _nameCustom = new()
    {
        Text = "Custom name", AutoSize = true, Margin = new Padding(0, 2, 0, 2)
    };
    private readonly ComboBox _nameCategory = new()
    {
        Width = 220, DropDownStyle = ComboBoxStyle.DropDown, MaxLength = 40
    };
    private readonly TextBox _nameCustomText = new()
    {
        Width = 220, MaxLength = 40, PlaceholderText = "e.g. Shop-TV"
    };
    private readonly NumericUpDown _nameNumber = new()
    {
        Width = 70, Minimum = 1, Maximum = DeviceName.MaxNumber, Value = 1, DecimalPlaces = 0
    };
    private readonly FlowLayoutPanel _nameEasyFields = new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.TopDown, WrapContents = false, Visible = false, Margin = new Padding(0)
    };
    private readonly FlowLayoutPanel _nameCustomFields = new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.TopDown, WrapContents = false, Visible = false, Margin = new Padding(0)
    };
    private readonly FlowLayoutPanel _nameNumberRow = new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Visible = false, Margin = new Padding(0, 2, 0, 2)
    };
    private readonly Label _namePreview = new()
    {
        AutoSize = true, Font = new Font("Segoe UI Semibold", 16f), ForeColor = Ui.Muted,
        Margin = new Padding(0, 8, 0, 8)
    };
    private readonly Label _nameCurrent = Ui.Text("", 640, Ui.Muted);
    private readonly Label _nameResult = new()
    {
        AutoSize = true, MaximumSize = new Size(640, 0),
        Font = new Font("Segoe UI Semibold", 11f), Margin = new Padding(0, 8, 0, 4)
    };
    private readonly Button _nameApply = Ui.Primary("Set this name");
    private readonly Label _doneNameNote = Ui.Text("", 640, Ui.Muted);

    // batch naming
    private readonly RadioButton _batchKeep = new()
    {
        Text = "Don't rename the selected TVs", AutoSize = true, Checked = true,
        Margin = new Padding(0, 6, 0, 2)
    };
    private readonly RadioButton _batchEasy = new()
    {
        Text = "Easy Display format", AutoSize = true, Margin = new Padding(0, 2, 0, 2)
    };
    private readonly RadioButton _batchCustom = new()
    {
        Text = "Custom name", AutoSize = true, Margin = new Padding(0, 2, 0, 2)
    };
    private readonly ComboBox _batchCategory = new()
    {
        Width = 220, DropDownStyle = ComboBoxStyle.DropDown, MaxLength = 40
    };
    private readonly TextBox _batchCustomText = new()
    {
        Width = 220, MaxLength = 40, PlaceholderText = "e.g. Shop-TV"
    };
    private readonly NumericUpDown _batchNumber = new()
    {
        Width = 70, Minimum = 1, Maximum = DeviceName.MaxNumber, Value = 1, DecimalPlaces = 0
    };
    private readonly Label _batchNamePreview = Ui.Text("", 640, Ui.Muted);
    private readonly FlowLayoutPanel _batchNameFields = new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.TopDown, WrapContents = false,
        Visible = false, Margin = new Padding(0, 0, 0, 6)
    };
    private readonly FlowLayoutPanel _batchEasyRow = new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Visible = false, Margin = new Padding(0)
    };
    private readonly FlowLayoutPanel _batchCustomRow = new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Visible = false, Margin = new Padding(0)
    };

    private string _namePageSerial;
    private string _deviceName;
    private string _appliedDeviceName;
    private string _appliedNameSerial;
    private string _deviceNameNote;
    private bool _nameSkipped;
    private bool _suppressNameNumberSync;

    private DeviceNameMode SelectedNameMode()
        => _nameEasy.Checked ? DeviceNameMode.EasyDisplay
         : _nameCustom.Checked ? DeviceNameMode.Custom
         : DeviceNameMode.Keep;

    private DeviceNameMode SelectedBatchNameMode()
        => _batchEasy.Checked ? DeviceNameMode.EasyDisplay
         : _batchCustom.Checked ? DeviceNameMode.Custom
         : DeviceNameMode.Keep;

    private string NameModeInput(DeviceNameMode mode)
        => mode == DeviceNameMode.Custom ? _nameCustomText.Text : _nameCategory.Text;

    private string BatchNameModeInput(DeviceNameMode mode)
        => mode == DeviceNameMode.Custom ? _batchCustomText.Text : _batchCategory.Text;

    private Control PageName()
    {
        var p = Ui.Page();
        p.Controls.Add(Ui.Heading("Name the TV"));
        p.Controls.Add(Ui.Text(
            "Naming is optional. You can leave this TV’s current name, or give it a new one so you can tell it apart on the network and when you set up several in one visit.",
            640, Ui.Muted));

        var modes = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 4, 0, 8)
        };
        modes.Controls.Add(_nameKeep);
        modes.Controls.Add(Ui.Text("Keep the name already on the TV. Nothing is changed over ADB.", 640, Ui.Muted));
        modes.Controls.Add(_nameEasy);
        modes.Controls.Add(Ui.Text("Uses EasyDisplay-01, or EasyDisplay-Entrance-01 if you add a category. The number goes up for each TV with the same category (or with no category), and is remembered on this PC.", 640, Ui.Muted));
        modes.Controls.Add(_nameCustom);
        modes.Controls.Add(Ui.Text("Type your own name (letters, numbers and hyphens). The wizard adds -01, -02, and so on, remembered per name on this PC.", 640, Ui.Muted));
        p.Controls.Add(modes);

        foreach (var c in DeviceName.SuggestedCategories) _nameCategory.Items.Add(c);
        _nameCategory.Text = "";
        _nameCategory.TextChanged += (_, _) => OnNameInputChanged();
        _nameCustomText.TextChanged += (_, _) => OnNameInputChanged();
        _nameNumber.ValueChanged += (_, _) => RefreshNamePreview();
        _nameKeep.CheckedChanged += (_, _) => { if (_nameKeep.Checked) OnNameModeChanged(); };
        _nameEasy.CheckedChanged += (_, _) => { if (_nameEasy.Checked) OnNameModeChanged(); };
        _nameCustom.CheckedChanged += (_, _) => { if (_nameCustom.Checked) OnNameModeChanged(); };

        _nameEasyFields.Controls.Add(Ui.Row(new Label { Text = "Category (optional)", AutoSize = true }, _nameCategory));
        _nameEasyFields.Controls.Add(Ui.Text("Pick a common place, type your own, or leave this blank for EasyDisplay-01.", 640, Ui.Muted));
        _nameCustomFields.Controls.Add(Ui.Row(new Label { Text = "Name", AutoSize = true }, _nameCustomText));
        _nameNumberRow.Controls.Add(new Label { Text = "Number", AutoSize = true, Margin = new Padding(0, 10, 8, 0) });
        _nameNumberRow.Controls.Add(_nameNumber);

        p.Controls.Add(_nameEasyFields);
        p.Controls.Add(_nameCustomFields);
        p.Controls.Add(_nameNumberRow);
        p.Controls.Add(_namePreview);
        p.Controls.Add(_nameCurrent);
        _nameApply.Click += async (_, _) => await ApplyDeviceNameFromPageAsync(advance: false);
        _nameApply.Visible = false;
        _actionControls.Add(_nameApply);
        p.Controls.Add(Ui.Row(_nameApply));
        p.Controls.Add(_nameResult);
        RefreshNamePreview();
        return p;
    }

    private void InitBatchNameControls()
    {
        foreach (var c in DeviceName.SuggestedCategories)
        {
            if (!_batchCategory.Items.Contains(c)) _batchCategory.Items.Add(c);
        }
        PrefillNameFieldsFromStore();
        _batchKeep.CheckedChanged += (_, _) => { if (_batchKeep.Checked) OnBatchNameModeChanged(); };
        _batchEasy.CheckedChanged += (_, _) => { if (_batchEasy.Checked) OnBatchNameModeChanged(); };
        _batchCustom.CheckedChanged += (_, _) => { if (_batchCustom.Checked) OnBatchNameModeChanged(); };
        _batchCategory.TextChanged += (_, _) => OnBatchInputChanged();
        _batchCustomText.TextChanged += (_, _) => OnBatchInputChanged();
        _batchNumber.ValueChanged += (_, _) => RefreshBatchNamePreview();

        var modeHost = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 4)
        };
        modeHost.Controls.Add(_batchKeep);
        modeHost.Controls.Add(_batchEasy);
        modeHost.Controls.Add(_batchCustom);

        _batchEasyRow.Controls.Add(new Label { Text = "Category (optional)", AutoSize = true, Margin = new Padding(0, 10, 8, 0) });
        _batchEasyRow.Controls.Add(_batchCategory);
        _batchCustomRow.Controls.Add(new Label { Text = "Name", AutoSize = true, Margin = new Padding(0, 10, 8, 0) });
        _batchCustomRow.Controls.Add(_batchCustomText);
        _batchNameFields.Controls.Add(_batchEasyRow);
        _batchNameFields.Controls.Add(_batchCustomRow);
        _batchNameFields.Controls.Add(Ui.Row(new Label { Text = "First number", AutoSize = true }, _batchNumber));
        _batchNameFields.Controls.Add(_batchNamePreview);

        // Inserted by BuildBatchSetupPanel through these fields; also expose the mode radios.
        _batchModeHost = modeHost;
        OnBatchNameModeChanged();
    }

    private FlowLayoutPanel _batchModeHost;

    private void OnBatchNameModeChanged()
    {
        var mode = SelectedBatchNameMode();
        _batchNameFields.Visible = mode != DeviceNameMode.Keep;
        _batchEasyRow.Visible = mode == DeviceNameMode.EasyDisplay;
        _batchCustomRow.Visible = mode == DeviceNameMode.Custom;
        SyncBatchNumberFromStore();
        RefreshBatchNamePreview();
    }

    private void OnBatchInputChanged()
    {
        if (!_suppressNameNumberSync) SyncBatchNumberFromStore();
        RefreshBatchNamePreview();
    }

    private void SyncBatchNumberFromStore()
    {
        var mode = SelectedBatchNameMode();
        if (mode == DeviceNameMode.Keep) return;
        var key = DeviceName.BaseKey(mode, BatchNameModeInput(mode));
        if (key.Length == 0) return;
        int n = DeviceNameStore.Load().PeekNext(key);
        if (_batchNumber.Value != n)
        {
            var old = _suppressNameNumberSync;
            _suppressNameNumberSync = true;
            _batchNumber.Value = n;
            _suppressNameNumberSync = old;
        }
    }

    private void RefreshBatchNamePreview()
    {
        if (_batchNamePreview == null) return;
        var mode = SelectedBatchNameMode();
        if (mode == DeviceNameMode.Keep)
        {
            _batchNamePreview.Text = "Selected TVs will keep their current names.";
            return;
        }
        if (mode == DeviceNameMode.Custom && DeviceName.SanitizeCustomBase(_batchCustomText.Text).Length == 0)
        {
            _batchNamePreview.Text = "Type a name to see the list (letters, numbers and hyphens).";
            return;
        }
        int start = (int)_batchNumber.Value;
        int count = _tvHits?.Count(h => h.Pick != null && h.Pick.Checked) ?? 0;
        if (count < 1) count = 1;
        var names = new List<string>();
        var input = BatchNameModeInput(mode);
        for (int i = 0; i < Math.Min(count, 6); i++)
        {
            int n = start + i;
            if (n > DeviceName.MaxNumber) n = DeviceName.MaxNumber;
            names.Add(DeviceName.FormatName(mode, input, n));
        }
        if (count > 6) names.Add("…");
        _batchNamePreview.Text = "Names:  " + string.Join(", ", names);
    }

    private void OnNameModeChanged()
    {
        var mode = SelectedNameMode();
        bool rename = mode != DeviceNameMode.Keep;
        _nameEasyFields.Visible = mode == DeviceNameMode.EasyDisplay;
        _nameCustomFields.Visible = mode == DeviceNameMode.Custom;
        _nameNumberRow.Visible = rename;
        _nameApply.Visible = rename;
        if (rename && !_suppressNameNumberSync) SyncNameNumberFromStore();
        RefreshNamePreview();
    }

    private void OnNameInputChanged()
    {
        if (!_suppressNameNumberSync) SyncNameNumberFromStore();
        RefreshNamePreview();
    }

    private void SyncNameNumberFromStore()
    {
        var mode = SelectedNameMode();
        if (mode == DeviceNameMode.Keep) return;
        var key = DeviceName.BaseKey(mode, NameModeInput(mode));
        if (key.Length == 0) return;
        int next = DeviceNameStore.Load().PeekNext(key);
        if (_nameNumber.Value != next)
        {
            _suppressNameNumberSync = true;
            _nameNumber.Value = next;
            _suppressNameNumberSync = false;
        }
    }

    private void RefreshNamePreview()
    {
        var mode = SelectedNameMode();
        if (mode == DeviceNameMode.Keep)
        {
            var current = string.IsNullOrWhiteSpace(_deviceName) ? "its current name" : _deviceName;
            _namePreview.Text = "This TV will keep " + current + ".";
            _namePreview.ForeColor = Ui.Muted;
            _nameApply.Enabled = false;
            return;
        }
        var name = DeviceName.FormatName(mode, NameModeInput(mode), (int)_nameNumber.Value);
        if (name.Length == 0)
        {
            _namePreview.Text = mode == DeviceNameMode.Custom
                ? "Preview:  type a name first"
                : "Preview:  type a category first";
            _namePreview.ForeColor = Ui.Muted;
            _nameApply.Enabled = false;
            return;
        }
        _namePreview.Text = "Preview:  " + name;
        _namePreview.ForeColor = Ui.Brand;
        _nameApply.Enabled = _serial != null;
    }

    private void PrefillNameFieldsFromStore()
    {
        var store = DeviceNameStore.Load();
        var last = store.LastBase ?? "";
        var cat = DeviceNameStore.CategoryFromBase(last);
        _suppressNameNumberSync = true;
        if (cat.Length > 0)
        {
            if (!_nameCategory.Items.Contains(cat)) _nameCategory.Items.Add(cat);
            if (!_batchCategory.Items.Contains(cat)) _batchCategory.Items.Add(cat);
            _nameCategory.Text = cat;
            _batchCategory.Text = cat;
        }
        else
        {
            _nameCategory.Text = "";
            _batchCategory.Text = "";
        }
        if (last.Length > 0 && !last.Equals(DeviceName.Prefix, StringComparison.OrdinalIgnoreCase)
            && !last.StartsWith(DeviceName.Prefix + "-", StringComparison.OrdinalIgnoreCase))
        {
            _nameCustomText.Text = last;
            _batchCustomText.Text = last;
        }
        _nameNumber.Value = store.PeekNext(DeviceName.BaseKey(DeviceNameMode.EasyDisplay, _nameCategory.Text));
        _batchNumber.Value = store.PeekNext(DeviceName.BaseKey(DeviceNameMode.EasyDisplay, _batchCategory.Text));
        _suppressNameNumberSync = false;
    }

    private void PrepareNamePage()
    {
        bool fresh = _namePageSerial != _serial;
        if (fresh)
        {
            _namePageSerial = _serial;
            _nameKeep.Checked = true;
            PrefillNameFieldsFromStore();
            _nameResult.Text = "";
            _nameSkipped = false;
            OnNameModeChanged();
        }
        RefreshNamePreview();
        _ = ReadCurrentDeviceNameAsync();
    }

    private async Task ReadCurrentDeviceNameAsync()
    {
        if (_serial == null)
        {
            _nameCurrent.Text = "Connect to the TV first.";
            return;
        }
        try
        {
            var dev = (await _adb.ShellAsync(_serial, "settings get global device_name", true, 8000)).Out.Trim();
            var bt = (await _adb.ShellAsync(_serial, "settings get secure bluetooth_name", true, 8000)).Out.Trim();
            if (dev == "null") dev = "";
            if (bt == "null") bt = "";
            if (dev.Length > 0) _deviceName = dev;
            if (dev.Length == 0 && bt.Length == 0)
                _nameCurrent.Text = "This TV does not have a name set yet.";
            else if (bt.Length > 0 && !string.Equals(bt, dev, StringComparison.Ordinal))
                _nameCurrent.Text = "Current name on this TV:  " + (dev.Length > 0 ? dev : "(none)") + "   ·   Bluetooth:  " + bt;
            else
                _nameCurrent.Text = "Current name on this TV:  " + (dev.Length > 0 ? dev : bt);
            if (SelectedNameMode() == DeviceNameMode.Keep) RefreshNamePreview();
        }
        catch (Exception ex)
        {
            _nameCurrent.Text = "Could not read the current name: " + ex.Message;
        }
    }

    /// <summary>Applies the preview name over ADB, or skips when “Don't rename this TV” is selected. Soft-fails if the TV rejects a new name.</summary>
    private async Task<bool> ApplyDeviceNameFromPageAsync(bool advance)
    {
        var mode = SelectedNameMode();
        if (mode == DeviceNameMode.Keep)
        {
            _nameSkipped = true;
            _appliedDeviceName = null;
            _appliedNameSerial = _serial;
            _deviceNameNote = null;
            _nameResult.ForeColor = Ui.Muted;
            var current = string.IsNullOrWhiteSpace(_deviceName) ? "its current name" : _deviceName;
            _nameResult.Text = "This TV will keep " + current + ".";
            Status(_nameResult.Text);
            if (advance && CanEnter(AppPage)) ShowPage(AppPage);
            return true;
        }

        var name = DeviceName.FormatName(mode, NameModeInput(mode), (int)_nameNumber.Value);
        if (name.Length == 0)
        {
            _nameResult.ForeColor = Ui.Warn;
            _nameResult.Text = mode == DeviceNameMode.Custom
                ? "Type a name (letters, numbers and hyphens)."
                : "Choose or type a category, or leave it blank for EasyDisplay-01.";
            Status(_nameResult.Text);
            return false;
        }
        if (_serial == null)
        {
            _nameResult.ForeColor = Ui.Warn;
            _nameResult.Text = "Connect to the TV first.";
            return false;
        }

        if (string.Equals(_appliedDeviceName, name, StringComparison.Ordinal)
            && string.Equals(_appliedNameSerial, _serial, StringComparison.Ordinal))
        {
            _nameSkipped = false;
            _nameResult.ForeColor = Ui.Good;
            _nameResult.Text = "✔ This TV is already named " + name + ".";
            if (advance && CanEnter(AppPage)) ShowPage(AppPage);
            return true;
        }

        SetBusy(true, "Setting the TV name...");
        try
        {
            var result = await _ops.SetFriendlyNameAsync(_serial, name);
            ApplyNameResult(result, (int)_nameNumber.Value);
            if (advance && CanEnter(AppPage)) ShowPage(AppPage);
            return result.DeviceNameOk;
        }
        catch (Exception ex)
        {
            _nameSkipped = false;
            _deviceNameNote = "The TV name could not be set: " + ex.Message;
            _nameResult.ForeColor = Ui.Warn;
            _nameResult.Text = "⚠ " + _deviceNameNote;
            Log("Name TV: " + ex.Message);
            if (advance && CanEnter(AppPage)) ShowPage(AppPage);
            return false;
        }
        finally { if (_busy) SetBusy(false); }
    }

    private void ApplyNameResult(DeviceNameApplyResult result, int number)
    {
        if (result == null) return;
        if (result.DeviceNameOk)
        {
            _nameSkipped = false;
            _appliedDeviceName = result.DeviceName;
            _appliedNameSerial = _serial;
            _deviceName = result.DeviceName;
            _deviceNameNote = result.BluetoothOk ? null : result.Note;
            if (DeviceName.TryParseNumber(result.Requested, out var baseName, out var parsed))
            {
                var store = DeviceNameStore.Load();
                store.Record(baseName, number > 0 ? number : parsed);
                store.Save();
            }
            _nameResult.ForeColor = result.BluetoothOk ? Ui.Good : Ui.Warn;
            _nameResult.Text = result.BluetoothOk
                ? "✔ This TV is now named " + result.DeviceName + "."
                : "✔ Named " + result.DeviceName + ". " + result.Note;
            Status(_nameResult.Text);
            UpdateDeviceHeader();
        }
        else
        {
            _nameSkipped = false;
            _deviceNameNote = string.IsNullOrWhiteSpace(result.Note)
                ? "This TV did not accept the new name."
                : result.Note;
            _nameResult.ForeColor = Ui.Warn;
            _nameResult.Text = "⚠ " + _deviceNameNote;
            Status("The TV name could not be set, but you can continue.");
        }
        _ = ReadCurrentDeviceNameAsync();
    }

    private void UpdateDeviceHeader()
    {
        if (string.IsNullOrEmpty(_serial))
        {
            _lblDevice.Text = "No TV connected";
            return;
        }
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(_appliedDeviceName)) parts.Add(_appliedDeviceName);
        else if (!string.IsNullOrWhiteSpace(_deviceName)) parts.Add(_deviceName);
        if (!string.IsNullOrWhiteSpace(_deviceModel)) parts.Add(_deviceModel);
        if (!string.IsNullOrWhiteSpace(_deviceAndroid)) parts.Add("Android " + _deviceAndroid);
        parts.Add(_serial);
        _lblDevice.Text = "📺  " + string.Join("  ·  ", parts);
    }

    /// <summary>The name to apply during Make kiosk, or null/empty to keep the current name.</summary>
    private string CurrentPreviewName()
    {
        var mode = SelectedNameMode();
        if (mode == DeviceNameMode.Keep) return "";
        return DeviceName.FormatName(mode, NameModeInput(mode), (int)_nameNumber.Value);
    }

    private void ResetNameUiForAnotherTv()
    {
        _namePageSerial = null;
        _deviceName = null;
        _appliedDeviceName = null;
        _appliedNameSerial = null;
        _deviceNameNote = null;
        _nameSkipped = false;
        _hdmiOk = false;
        _hdmiNote = null;
        _nameCurrent.Text = "";
        _nameResult.Text = "";
        _doneNameNote.Text = "";
        _donePowerNote.Text = "";
        _nameKeep.Checked = true;
        _batchKeep.Checked = true;
        PrefillNameFieldsFromStore();
        OnNameModeChanged();
        OnBatchNameModeChanged();
    }
}
