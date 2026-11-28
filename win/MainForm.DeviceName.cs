namespace EasyDKiosk;

public sealed partial class MainForm
{
    private readonly ComboBox _nameCategory = new()
    {
        Width = 220, DropDownStyle = ComboBoxStyle.DropDown, MaxLength = 40
    };
    private readonly NumericUpDown _nameNumber = new()
    {
        Width = 70, Minimum = 1, Maximum = DeviceName.MaxNumber, Value = 1, DecimalPlaces = 0
    };
    private readonly Label _namePreview = new()
    {
        AutoSize = true, Font = new Font("Segoe UI Semibold", 16f), ForeColor = Ui.Brand,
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
    private readonly CheckBox _batchName = new()
    {
        Text = "Name each TV (EasyDisplay-Category-01, 02, …)",
        AutoSize = true, Checked = true, Margin = new Padding(0, 8, 0, 2)
    };
    private readonly ComboBox _batchCategory = new()
    {
        Width = 220, DropDownStyle = ComboBoxStyle.DropDown, MaxLength = 40
    };
    private readonly NumericUpDown _batchNumber = new()
    {
        Width = 70, Minimum = 1, Maximum = DeviceName.MaxNumber, Value = 1, DecimalPlaces = 0
    };
    private readonly Label _batchNamePreview = Ui.Text("", 640, Ui.Muted);
    private readonly FlowLayoutPanel _batchNameFields = new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 6)
    };

    private string _namePageSerial;
    private string _deviceName;
    private string _appliedDeviceName;
    private string _appliedNameSerial;
    private string _deviceNameNote;
    private bool _suppressNameNumberSync;

    private Control PageName()
    {
        var p = Ui.Page();
        p.Controls.Add(Ui.Heading("Name the TV"));
        p.Controls.Add(Ui.Text(
            "Give this TV a name so you can tell it apart on the network and when you set up several in one visit. Names look like EasyDisplay-Entrance-01. The number goes up for each TV in the same category, and is remembered on this PC.",
            640, Ui.Muted));

        foreach (var c in DeviceName.SuggestedCategories) _nameCategory.Items.Add(c);
        _nameCategory.Text = "Entrance";
        _nameCategory.TextChanged += (_, _) => OnNameCategoryChanged();
        _nameNumber.ValueChanged += (_, _) => RefreshNamePreview();

        p.Controls.Add(Ui.Row(new Label { Text = "Category", AutoSize = true }, _nameCategory,
            new Label { Text = "Number", AutoSize = true }, _nameNumber));
        p.Controls.Add(Ui.Text("Pick a common place, or type your own (letters, numbers and hyphens, no spaces).", 640, Ui.Muted));
        p.Controls.Add(_namePreview);
        p.Controls.Add(_nameCurrent);
        _nameApply.Click += async (_, _) => await ApplyDeviceNameFromPageAsync(advance: false);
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
        var store = DeviceNameStore.Load();
        var cat = DeviceName.HasValidCategory(store.LastCategory) ? DeviceName.SanitizeCategory(store.LastCategory) : "Entrance";
        _batchCategory.Text = cat;
        _batchNumber.Value = store.PeekNext(cat);
        _batchName.CheckedChanged += (_, _) =>
        {
            _batchNameFields.Visible = _batchName.Checked;
            RefreshBatchNamePreview();
        };
        _batchCategory.TextChanged += (_, _) =>
        {
            var key = DeviceName.SanitizeCategory(_batchCategory.Text);
            if (key.Length > 0)
            {
                var n = DeviceNameStore.Load().PeekNext(key);
                if (_batchNumber.Value != n)
                {
                    var old = _suppressNameNumberSync;
                    _suppressNameNumberSync = true;
                    _batchNumber.Value = n;
                    _suppressNameNumberSync = old;
                }
            }
            RefreshBatchNamePreview();
        };
        _batchNumber.ValueChanged += (_, _) => RefreshBatchNamePreview();
        _batchNameFields.Controls.Add(Ui.Row(new Label { Text = "Category", AutoSize = true }, _batchCategory,
            new Label { Text = "First number", AutoSize = true }, _batchNumber));
        _batchNameFields.Controls.Add(_batchNamePreview);
        RefreshBatchNamePreview();
    }

    private void RefreshBatchNamePreview()
    {
        if (_batchNamePreview == null) return;
        if (!_batchName.Checked)
        {
            _batchNamePreview.Text = "";
            return;
        }
        var cat = DeviceName.SanitizeCategory(_batchCategory.Text);
        if (cat.Length == 0)
        {
            _batchNamePreview.Text = "Type a category to see the names.";
            return;
        }
        int start = (int)_batchNumber.Value;
        int count = _tvHits?.Count(h => h.Pick != null && h.Pick.Checked) ?? 0;
        if (count < 1) count = 1;
        var names = new List<string>();
        for (int i = 0; i < Math.Min(count, 6); i++)
        {
            int n = start + i;
            if (n > DeviceName.MaxNumber) n = DeviceName.MaxNumber;
            names.Add(DeviceName.Format(cat, n));
        }
        if (count > 6) names.Add("…");
        _batchNamePreview.Text = "Names:  " + string.Join(", ", names);
    }

    private void OnNameCategoryChanged()
    {
        if (!_suppressNameNumberSync)
        {
            var cat = DeviceName.SanitizeCategory(_nameCategory.Text);
            if (cat.Length > 0)
            {
                int next = DeviceNameStore.Load().PeekNext(cat);
                if (_nameNumber.Value != next)
                {
                    _suppressNameNumberSync = true;
                    _nameNumber.Value = next;
                    _suppressNameNumberSync = false;
                }
            }
        }
        RefreshNamePreview();
    }

    private void RefreshNamePreview()
    {
        var name = DeviceName.Format(_nameCategory.Text, (int)_nameNumber.Value);
        _namePreview.Text = name.Length > 0 ? "Preview:  " + name : "Preview:  type a category first";
        _namePreview.ForeColor = name.Length > 0 ? Ui.Brand : Ui.Muted;
        _nameApply.Enabled = name.Length > 0 && _serial != null;
    }

    private void PrepareNamePage()
    {
        bool fresh = _namePageSerial != _serial;
        if (fresh)
        {
            _namePageSerial = _serial;
            var store = DeviceNameStore.Load();
            var cat = DeviceName.HasValidCategory(store.LastCategory) ? DeviceName.SanitizeCategory(store.LastCategory) : "Entrance";
            _suppressNameNumberSync = true;
            if (!_nameCategory.Items.Contains(cat) && cat.Length > 0)
                _nameCategory.Items.Add(cat);
            _nameCategory.Text = cat;
            _nameNumber.Value = store.PeekNext(cat);
            _suppressNameNumberSync = false;
            _nameResult.Text = "";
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
        }
        catch (Exception ex)
        {
            _nameCurrent.Text = "Could not read the current name: " + ex.Message;
        }
    }

    /// <summary>Applies the preview name over ADB. Soft-fails if the TV rejects it. When <paramref name="advance"/> is true, continues to the next step even on a soft failure (but not if the category is empty).</summary>
    private async Task<bool> ApplyDeviceNameFromPageAsync(bool advance)
    {
        var name = DeviceName.Format(_nameCategory.Text, (int)_nameNumber.Value);
        if (name.Length == 0)
        {
            _nameResult.ForeColor = Ui.Warn;
            _nameResult.Text = "Choose a category from the list, or type one (letters, numbers and hyphens).";
            Status("Choose or type a category first.");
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
            _appliedDeviceName = result.DeviceName;
            _appliedNameSerial = _serial;
            _deviceName = result.DeviceName;
            _deviceNameNote = result.BluetoothOk ? null : result.Note;
            if (DeviceName.TryParseNumber(result.Requested, out var cat, out var parsed))
            {
                var store = DeviceNameStore.Load();
                store.Record(cat, number > 0 ? number : parsed);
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

    private string CurrentPreviewName() => DeviceName.Format(_nameCategory.Text, (int)_nameNumber.Value);

    private void ResetNameUiForAnotherTv()
    {
        _namePageSerial = null;
        _deviceName = null;
        _appliedDeviceName = null;
        _appliedNameSerial = null;
        _deviceNameNote = null;
        _nameCurrent.Text = "";
        _nameResult.Text = "";
        _doneNameNote.Text = "";
        var store = DeviceNameStore.Load();
        var cat = DeviceName.HasValidCategory(store.LastCategory) ? DeviceName.SanitizeCategory(store.LastCategory) : "Entrance";
        _suppressNameNumberSync = true;
        _nameCategory.Text = cat;
        _nameNumber.Value = store.PeekNext(cat);
        _batchCategory.Text = cat;
        _batchNumber.Value = store.PeekNext(cat);
        _suppressNameNumberSync = false;
        RefreshNamePreview();
        RefreshBatchNamePreview();
    }
}
