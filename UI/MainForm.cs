using HighResIconPicker.Core;

namespace HighResIconPicker.UI;

public sealed class MainForm : Form
{
    private readonly AppSettingsStore _settingsStore = new();
    private readonly IconTagStore _tagStore = new();

    private readonly TextBox _folderPathBox;
    private readonly ComboBox _systemFoldersBox;
    private readonly TextBox _libraryPathBox;
    private readonly ComboBox _recentLibrariesBox;
    private readonly ComboBox _presetLibrariesBox;
    private readonly TextBox _filterBox;
    private readonly CheckBox _favoritesOnlyCheckBox;
    private readonly CheckBox _taggedOnlyCheckBox;
    private readonly TrackBar _zoomTrackBar;
    private readonly Label _zoomValueLabel;
    private readonly ComboBox _backgroundModeBox;
    private readonly CheckBox _contextMenuCheckBox;

    private readonly VirtualIconGrid _iconGrid;
    private readonly PictureBox _previewBox;
    private readonly Label _previewTitleLabel;
    private readonly Label _previewDetailsLabel;
    private readonly TextBox _tagsInputBox;
    private readonly CheckBox _favoriteCheckBox;
    private readonly Button _saveTagsButton;
    private readonly Button _applyButton;
    private readonly Button _resetButton;
    private readonly ToolStripStatusLabel _statusLabel;

    private FolderTarget? _activeTarget;
    private string? _currentLibrary;
    private string? _currentLibraryKey;
    private bool _suppressContextMenuEvent;
    private bool _suppressRecentSelectionEvent;
    private bool _suppressSystemFolderEvent;
    private bool _suppressTagEditorEvents;
    private Icon? _windowIcon;

    public MainForm(string? initialTargetFolder = null)
    {
        Text = "High-Res Icon Picker";
        MinimumSize = new Size(1060, 680);
        Size = new Size(1280, 800);
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;
        LoadWindowIcon();

        _iconGrid = new VirtualIconGrid { Dock = DockStyle.Fill };

        var topPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(10, 8, 10, 8),
            ColumnCount = 1,
            RowCount = 3
        };

        var folderRow = CreateToolbarRow();
        folderRow.Controls.Add(new Label
        {
            Text = "Target:",
            AutoSize = true,
            Margin = new Padding(0, 6, 6, 0)
        });

        _folderPathBox = new TextBox
        {
            Width = 340,
            ReadOnly = true,
            PlaceholderText = "Select or drop a target folder..."
        };
        folderRow.Controls.Add(_folderPathBox);

        var browseFolderButton = new Button { Text = "Browse Folder...", AutoSize = true };
        browseFolderButton.Click += (_, _) => BrowseTargetFolder();
        folderRow.Controls.Add(browseFolderButton);

        folderRow.Controls.Add(new Label
        {
            Text = "System / Home:",
            AutoSize = true,
            Margin = new Padding(12, 6, 4, 0)
        });

        _systemFoldersBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 195
        };
        PopulateSystemFolders();
        _systemFoldersBox.SelectedIndexChanged += OnSystemFolderSelected;
        folderRow.Controls.Add(_systemFoldersBox);

        _contextMenuCheckBox = new CheckBox
        {
            Text = "Explorer Context Menu (HKCU)",
            AutoSize = true,
            Margin = new Padding(14, 5, 0, 0)
        };
        _contextMenuCheckBox.CheckedChanged += OnContextMenuToggleChanged;
        folderRow.Controls.Add(_contextMenuCheckBox);

        var libraryRow = CreateToolbarRow();
        libraryRow.Controls.Add(new Label
        {
            Text = "Library:",
            AutoSize = true,
            Margin = new Padding(0, 6, 6, 0)
        });

        _libraryPathBox = new TextBox
        {
            Width = 340,
            ReadOnly = true,
            PlaceholderText = "Select or drop an .icl, .dll, .exe, .mun, or .ico file..."
        };
        libraryRow.Controls.Add(_libraryPathBox);

        var browseLibraryButton = new Button { Text = "Open...", AutoSize = true };
        browseLibraryButton.Click += (_, _) => BrowseIconLibrary();
        libraryRow.Controls.Add(browseLibraryButton);

        libraryRow.Controls.Add(new Label
        {
            Text = "Recent:",
            AutoSize = true,
            Margin = new Padding(12, 6, 4, 0)
        });

        _recentLibrariesBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 195
        };
        _recentLibrariesBox.SelectedIndexChanged += OnRecentLibrarySelected;
        libraryRow.Controls.Add(_recentLibrariesBox);

        libraryRow.Controls.Add(new Label
        {
            Text = "Presets:",
            AutoSize = true,
            Margin = new Padding(10, 6, 4, 0)
        });

        _presetLibrariesBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 165
        };
        PopulateSystemPresets();
        _presetLibrariesBox.SelectedIndexChanged += OnPresetSelected;
        libraryRow.Controls.Add(_presetLibrariesBox);

        var viewRow = CreateToolbarRow();
        viewRow.Controls.Add(new Label
        {
            Text = "Search / #Index:",
            AutoSize = true,
            Margin = new Padding(0, 6, 6, 0)
        });

        _filterBox = new TextBox
        {
            Width = 190,
            PlaceholderText = "tag, name, or #42"
        };
        _filterBox.TextChanged += (_, _) => ApplyFilter();
        viewRow.Controls.Add(_filterBox);

        _favoritesOnlyCheckBox = new CheckBox
        {
            Text = "★ Favorites",
            AutoSize = true,
            Margin = new Padding(10, 5, 0, 0)
        };
        _favoritesOnlyCheckBox.CheckedChanged += (_, _) => ApplyFilter();
        viewRow.Controls.Add(_favoritesOnlyCheckBox);

        _taggedOnlyCheckBox = new CheckBox
        {
            Text = "Tagged Only",
            AutoSize = true,
            Margin = new Padding(8, 5, 0, 0)
        };
        _taggedOnlyCheckBox.CheckedChanged += (_, _) => ApplyFilter();
        viewRow.Controls.Add(_taggedOnlyCheckBox);

        viewRow.Controls.Add(new Label
        {
            Text = "Size:",
            AutoSize = true,
            Margin = new Padding(14, 6, 4, 0)
        });

        _zoomTrackBar = new TrackBar
        {
            Minimum = 48,
            Maximum = 256,
            SmallChange = 16,
            LargeChange = 32,
            TickFrequency = 32,
            Value = 96,
            Width = 160,
            Height = 28,
            AutoSize = false
        };
        _zoomValueLabel = new Label
        {
            Text = "96 px",
            AutoSize = true,
            Margin = new Padding(4, 6, 0, 0)
        };
        _zoomTrackBar.ValueChanged += (_, _) =>
        {
            _iconGrid.IconSize = _zoomTrackBar.Value;
            _zoomValueLabel.Text = $"{_zoomTrackBar.Value} px";
            _settingsStore.Current.IconSize = _zoomTrackBar.Value;
        };
        viewRow.Controls.Add(_zoomTrackBar);
        viewRow.Controls.Add(_zoomValueLabel);

        viewRow.Controls.Add(new Label
        {
            Text = "Bg:",
            AutoSize = true,
            Margin = new Padding(12, 6, 4, 0)
        });

        _backgroundModeBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 115
        };
        _backgroundModeBox.Items.AddRange(["System", "Dark", "Light", "Checkerboard"]);
        _backgroundModeBox.SelectedIndex = 0;
        _backgroundModeBox.SelectedIndexChanged += (_, _) => UpdateBackgroundMode();
        viewRow.Controls.Add(_backgroundModeBox);

        topPanel.Controls.Add(folderRow, 0, 0);
        topPanel.Controls.Add(libraryRow, 0, 1);
        topPanel.Controls.Add(viewRow, 0, 2);

        var splitContainer = new SplitContainer
        {
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.Panel2,
            SplitterWidth = 6
        };

        _iconGrid.SelectedIconChanged += (_, index) => UpdatePreview(index);
        _iconGrid.IconDoubleClicked += (_, index) => OnApplyRequested(index);
        splitContainer.Panel1.Controls.Add(_iconGrid);

        var inspectorPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12)
        };

        _previewBox = new PictureBox
        {
            Dock = DockStyle.Top,
            Height = 204,
            SizeMode = PictureBoxSizeMode.Zoom,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(8)
        };

        _previewTitleLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 28,
            Font = new Font(Font.FontFamily, 11f, FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft,
            Text = "No icon selected"
        };

        _previewDetailsLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 84,
            Padding = new Padding(0, 6, 0, 0),
            Text = "Select an icon from the grid to inspect its preview and edit tags."
        };

        var tagEditorGroup = new GroupBox
        {
            Text = "Local Tags (tags.json)",
            Dock = DockStyle.Top,
            Height = 104,
            Padding = new Padding(8, 6, 8, 8)
        };

        var tagLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2
        };
        tagLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        tagLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
        tagLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));
        tagLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));

        _tagsInputBox = new TextBox
        {
            Dock = DockStyle.Fill,
            PlaceholderText = "Comma-separated: dev, folder, blue",
            Enabled = false
        };
        _tagsInputBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SaveCurrentIconTags();
            }
        };
        tagLayout.Controls.Add(_tagsInputBox, 0, 0);
        tagLayout.SetColumnSpan(_tagsInputBox, 2);

        _favoriteCheckBox = new CheckBox
        {
            Text = "★ Favorite",
            Dock = DockStyle.Fill,
            Enabled = false
        };
        _favoriteCheckBox.CheckedChanged += (_, _) =>
        {
            if (!_suppressTagEditorEvents)
                SaveCurrentIconTags();
        };
        tagLayout.Controls.Add(_favoriteCheckBox, 0, 1);

        _saveTagsButton = new Button
        {
            Text = "Save Tags",
            Dock = DockStyle.Fill,
            Enabled = false
        };
        _saveTagsButton.Click += (_, _) => SaveCurrentIconTags();
        tagLayout.Controls.Add(_saveTagsButton, 1, 1);

        tagEditorGroup.Controls.Add(tagLayout);

        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true
        };

        _applyButton = new Button
        {
            Text = "Apply Icon to Folder",
            Width = 264,
            Height = 38,
            Enabled = false
        };
        _applyButton.Click += (_, _) => OnApplyRequested(_iconGrid.SelectedIconIndex);

        _resetButton = new Button
        {
            Text = "Restore Default Folder Icon",
            Width = 264,
            Height = 34,
            Margin = new Padding(3, 8, 3, 0),
            Enabled = false
        };
        _resetButton.Click += (_, _) => OnResetRequested();

        actionPanel.Controls.Add(_applyButton);
        actionPanel.Controls.Add(_resetButton);

        // WinForms docks in reverse add order (last added docks closest to edge).
        inspectorPanel.Controls.Add(tagEditorGroup);
        inspectorPanel.Controls.Add(_previewDetailsLabel);
        inspectorPanel.Controls.Add(_previewTitleLabel);
        inspectorPanel.Controls.Add(_previewBox);
        inspectorPanel.Controls.Add(actionPanel);

        splitContainer.Panel2.Controls.Add(inspectorPanel);

        var statusStrip = new StatusStrip();
        _statusLabel = new ToolStripStatusLabel("Ready");
        statusStrip.Items.Add(_statusLabel);

        Controls.Add(splitContainer);
        Controls.Add(topPanel);
        Controls.Add(statusStrip);

        Load += (_, _) =>
        {
            splitContainer.SplitterDistance = Math.Max(640, ClientSize.Width - 310);

            _settingsStore.Load();
            _tagStore.Load();

            ApplyPersistedPreferences();
            RefreshRecentLibrariesDropdown();
            SyncContextMenuCheckboxState();

            if (!string.IsNullOrWhiteSpace(initialTargetFolder) && Directory.Exists(initialTargetFolder))
                SetTargetFromPath(initialTargetFolder);

            LoadInitialLibrary();
        };

        FormClosing += (_, _) => _settingsStore.Save();
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;
    }

    private static FlowLayoutPanel CreateToolbarRow() => new()
    {
        Dock = DockStyle.Fill,
        AutoSize = true,
        WrapContents = false,
        Margin = new Padding(0, 2, 0, 2)
    };

    private void PopulateSystemFolders()
    {
        _suppressSystemFolderEvent = true;
        try
        {
            _systemFoldersBox.Items.Clear();
            _systemFoldersBox.Items.Add("(Select system/user folder)");

            foreach (FolderTarget target in SystemFolders.GetAvailableTargets())
                _systemFoldersBox.Items.Add(target);

            _systemFoldersBox.SelectedIndex = 0;
        }
        finally
        {
            _suppressSystemFolderEvent = false;
        }
    }

    private void OnSystemFolderSelected(object? sender, EventArgs e)
    {
        if (_suppressSystemFolderEvent)
            return;

        if (_systemFoldersBox.SelectedItem is FolderTarget target)
            SetActiveTarget(target, syncDropdown: false);
    }

    private void SetTargetFromPath(string folderPath)
    {
        FolderTarget resolved = SystemFolders.ResolveFromPath(folderPath);
        SetActiveTarget(resolved, syncDropdown: true);
    }

    private void SetActiveTarget(FolderTarget target, bool syncDropdown)
    {
        _activeTarget = target;
        _folderPathBox.Text = target.DisplayLocation;

        if (syncDropdown)
        {
            _suppressSystemFolderEvent = true;
            try
            {
                int matchedIndex = 0;
                for (int i = 1; i < _systemFoldersBox.Items.Count; i++)
                {
                    if (_systemFoldersBox.Items[i] is FolderTarget item &&
                        string.Equals(item.DisplayName, target.DisplayName, StringComparison.OrdinalIgnoreCase))
                    {
                        matchedIndex = i;
                        break;
                    }
                }
                _systemFoldersBox.SelectedIndex = matchedIndex;
            }
            finally
            {
                _suppressSystemFolderEvent = false;
            }
        }

        UpdateActionButtonsState();

        if (target.Kind == FolderTargetKind.UserKnownFolder)
            _statusLabel.Text = $"Selected Known User Folder: {target.DisplayName} (desktop.ini + Shell CLSID).";
        else if (target.Kind == FolderTargetKind.SystemVirtualFolder)
            _statusLabel.Text = $"Selected System Folder: {target.DisplayName} (HKCU Shell CLSID).";
    }

    private void ApplyPersistedPreferences()
    {
        int savedSize = Math.Clamp(_settingsStore.Current.IconSize, _zoomTrackBar.Minimum, _zoomTrackBar.Maximum);
        _zoomTrackBar.Value = savedSize;
        _iconGrid.IconSize = savedSize;
        _zoomValueLabel.Text = $"{savedSize} px";

        int bgIndex = _backgroundModeBox.Items.IndexOf(_settingsStore.Current.BackgroundMode);
        _backgroundModeBox.SelectedIndex = bgIndex >= 0 ? bgIndex : 0;
        UpdateBackgroundMode();
    }

    private void RefreshRecentLibrariesDropdown()
    {
        _suppressRecentSelectionEvent = true;
        try
        {
            _recentLibrariesBox.Items.Clear();
            _recentLibrariesBox.Items.Add("(Recent libraries)");

            foreach (string path in _settingsStore.Current.RecentLibraries)
            {
                if (File.Exists(path))
                    _recentLibrariesBox.Items.Add(new LibraryPreset(Path.GetFileName(path), path));
            }

            _recentLibrariesBox.SelectedIndex = 0;
        }
        finally
        {
            _suppressRecentSelectionEvent = false;
        }
    }

    private void LoadInitialLibrary()
    {
        string? lastLib = _settingsStore.Current.LastLibraryPath;
        if (!string.IsNullOrWhiteSpace(lastLib) && File.Exists(lastLib))
        {
            LoadLibrary(lastLib);
            return;
        }

        if (_presetLibrariesBox.Items.Count > 1 && _presetLibrariesBox.Items[1] is LibraryPreset preset)
            LoadLibrary(preset.FullPath);
    }

    private void SyncContextMenuCheckboxState()
    {
        _suppressContextMenuEvent = true;
        try
        {
            _contextMenuCheckBox.Checked = ContextMenuRegistrar.IsRegistered();
        }
        finally
        {
            _suppressContextMenuEvent = false;
        }
    }

    private void OnContextMenuToggleChanged(object? sender, EventArgs e)
    {
        if (_suppressContextMenuEvent)
            return;

        try
        {
            if (_contextMenuCheckBox.Checked)
            {
                ContextMenuRegistrar.Register();
                _statusLabel.Text = "Explorer folder context menu registered (HKCU).";
            }
            else
            {
                ContextMenuRegistrar.Unregister();
                _statusLabel.Text = "Explorer folder context menu removed.";
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Failed to update Explorer context menu:\n{ex.Message}",
                "Registry Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);

            SyncContextMenuCheckboxState();
        }
    }

    private void PopulateSystemPresets()
    {
        _presetLibrariesBox.Items.Add("(System libraries)");

        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string[] candidates =
        [
            Path.Combine(winDir, "SystemResources", "imageres.dll.mun"),
            Path.Combine(winDir, "SystemResources", "shell32.dll.mun"),
            Path.Combine(winDir, "SystemResources", "ddores.dll.mun"),
            Path.Combine(winDir, "System32", "imageres.dll"),
            Path.Combine(winDir, "System32", "shell32.dll"),
            Path.Combine(winDir, "System32", "moricons.dll"),
            Path.Combine(winDir, "System32", "pifmgr.dll")
        ];

        foreach (string path in candidates)
        {
            if (File.Exists(path))
                _presetLibrariesBox.Items.Add(new LibraryPreset(Path.GetFileName(path), path));
        }

        _presetLibrariesBox.SelectedIndex = 0;
    }

    private void OnRecentLibrarySelected(object? sender, EventArgs e)
    {
        if (_suppressRecentSelectionEvent)
            return;

        if (_recentLibrariesBox.SelectedItem is LibraryPreset preset)
            LoadLibrary(preset.FullPath);
    }

    private void OnPresetSelected(object? sender, EventArgs e)
    {
        if (_presetLibrariesBox.SelectedItem is LibraryPreset preset)
            LoadLibrary(preset.FullPath);
    }

    private void BrowseTargetFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Select the target folder to customize",
            UseDescriptionForTitle = true
        };

        if (!string.IsNullOrEmpty(_activeTarget?.PhysicalPath) && Directory.Exists(_activeTarget.PhysicalPath))
            dialog.InitialDirectory = _activeTarget.PhysicalPath;

        if (dialog.ShowDialog(this) == DialogResult.OK)
            SetTargetFromPath(dialog.SelectedPath);
    }

    private void BrowseIconLibrary()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Open Icon Library",
            Filter = "Icon Libraries (*.icl;*.dll;*.exe;*.mun;*.ico;*.cpl;*.ocx)|*.icl;*.dll;*.exe;*.mun;*.ico;*.cpl;*.ocx|All Files (*.*)|*.*"
        };

        if (!string.IsNullOrEmpty(_currentLibrary))
            dialog.InitialDirectory = Path.GetDirectoryName(_currentLibrary);

        if (dialog.ShowDialog(this) == DialogResult.OK)
            LoadLibrary(dialog.FileName);
    }

    private void LoadLibrary(string filePath)
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            int total = IconExtractor.GetIconCount(filePath);
            if (total <= 0)
            {
                MessageBox.Show(
                    this,
                    "No icons were found in the selected file.",
                    "Empty Icon Library",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            List<string?> resourceNames = IconExtractor.TryReadResourceNames(filePath);
            string libraryKey = IconTagStore.ComputeLibraryKey(filePath);
            IReadOnlyDictionary<int, IconTagEntry> tagMap = _tagStore.GetLibraryTags(libraryKey);

            _currentLibrary = Path.GetFullPath(filePath);
            _currentLibraryKey = libraryKey;
            _libraryPathBox.Text = _currentLibrary;

            _filterBox.Clear();
            _favoritesOnlyCheckBox.Checked = false;
            _taggedOnlyCheckBox.Checked = false;

            _iconGrid.LoadLibrary(_currentLibrary, total, resourceNames, tagMap);

            _settingsStore.RecordLibraryOpened(_currentLibrary);
            RefreshRecentLibrariesDropdown();

            int taggedCount = tagMap.Count;
            _statusLabel.Text =
            $"Loaded {total} icons ({taggedCount} tagged/favorited) from {Path.GetFileName(_currentLibrary)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Failed to load icon library:\n{ex.Message}",
                "Load Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            Cursor = Cursors.Default;
            UpdateActionButtonsState();
        }
    }

    private void ApplyFilter()
    {
        _iconGrid.ApplyFilter(
            _filterBox.Text,
            _favoritesOnlyCheckBox.Checked,
            _taggedOnlyCheckBox.Checked);

        if (!string.IsNullOrEmpty(_currentLibrary))
        {
            _statusLabel.Text =
            $"Showing {_iconGrid.VisibleCount} of {_iconGrid.TotalIconCount} icons from {Path.GetFileName(_currentLibrary)}";
        }
    }

    private void UpdateBackgroundMode()
    {
        _iconGrid.BackgroundMode = _backgroundModeBox.SelectedIndex switch
        {
            1 => GridBackgroundMode.Dark,
            2 => GridBackgroundMode.Light,
            3 => GridBackgroundMode.Checkerboard,
            _ => GridBackgroundMode.System
        };

        _previewBox.BackColor = _iconGrid.BackgroundMode switch
        {
            GridBackgroundMode.Dark => Color.FromArgb(24, 24, 27),
            GridBackgroundMode.Light => Color.FromArgb(245, 245, 247),
            GridBackgroundMode.Checkerboard => Color.FromArgb(62, 62, 66),
            _ => SystemColors.Window
        };

        _settingsStore.Current.BackgroundMode = _iconGrid.BackgroundMode.ToString();
    }

    private void UpdatePreview(int iconIndex)
    {
        Image? previous = _previewBox.Image;
        _previewBox.Image = null;
        previous?.Dispose();

        if (iconIndex < 0 || string.IsNullOrEmpty(_currentLibrary) || string.IsNullOrEmpty(_currentLibraryKey))
        {
            _previewTitleLabel.Text = "No icon selected";
            _previewDetailsLabel.Text = "Select an icon from the grid to inspect its preview and edit tags.";
            LoadTagEditorState(null, enabled: false);
            UpdateActionButtonsState();
            return;
        }

        string? resourceName = _iconGrid.GetResourceName(iconIndex);
        using ExtractedIcon? icon = IconExtractor.ExtractSingle(_currentLibrary, iconIndex, 256, resourceName);

        if (icon is not null)
        {
            _previewBox.Image = (Bitmap)icon.Bitmap.Clone();
            _previewTitleLabel.Text = $"Icon #{iconIndex}";
            _previewDetailsLabel.Text =
            $"Library: {Path.GetFileName(_currentLibrary)}\n" +
            $"Index: {iconIndex}   |   Resource ID: {icon.ResourceId}\n" +
            $"Resource Name: {resourceName ?? "(Index only)"}\n" +
            $"Native Preview: {icon.Bitmap.Width} x {icon.Bitmap.Height} px";
        }

        IconTagEntry? entry = _tagStore.GetEntry(_currentLibraryKey, iconIndex);
        LoadTagEditorState(entry, enabled: true);
        UpdateActionButtonsState();
    }

    private void LoadTagEditorState(IconTagEntry? entry, bool enabled)
    {
        _suppressTagEditorEvents = true;
        try
        {
            _tagsInputBox.Enabled = enabled;
            _favoriteCheckBox.Enabled = enabled;
            _saveTagsButton.Enabled = enabled;

            _tagsInputBox.Text = entry is { Tags.Count: > 0 }
            ? string.Join(", ", entry.Tags)
            : string.Empty;
            _favoriteCheckBox.Checked = entry?.Favorite == true;
        }
        finally
        {
            _suppressTagEditorEvents = false;
        }
    }

    private void SaveCurrentIconTags()
    {
        int iconIndex = _iconGrid.SelectedIconIndex;
        if (iconIndex < 0 || string.IsNullOrEmpty(_currentLibrary) || string.IsNullOrEmpty(_currentLibraryKey))
            return;

        try
        {
            List<string> tags = IconTagStore.ParseTagsText(_tagsInputBox.Text);
            bool favorite = _favoriteCheckBox.Checked;

            _tagStore.SaveEntry(_currentLibraryKey, _currentLibrary, iconIndex, tags, favorite);
            _iconGrid.UpdateTagMap(_tagStore.GetLibraryTags(_currentLibraryKey));

            _tagsInputBox.Text = string.Join(", ", tags);
            _statusLabel.Text = $"Saved tags for icon #{iconIndex}.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Failed to save icon tags:\n{ex.Message}",
                "Tag Save Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void UpdateActionButtonsState()
    {
        bool hasTarget = _activeTarget is { IsValid: true };
        bool hasSelection = !string.IsNullOrEmpty(_currentLibrary) && _iconGrid.SelectedIconIndex >= 0;

        _applyButton.Enabled = hasTarget && hasSelection;
        _resetButton.Enabled = hasTarget;
    }

    private void OnApplyRequested(int iconIndex)
    {
        if (_activeTarget is not { IsValid: true } || string.IsNullOrEmpty(_currentLibrary) || iconIndex < 0)
            return;

            try
            {
                Cursor = Cursors.WaitCursor;
                FolderIconService.ApplyTarget(_activeTarget, _currentLibrary, iconIndex);
                _statusLabel.Text = $"Applied icon #{iconIndex} from {Path.GetFileName(_currentLibrary)} to '{_activeTarget.DisplayName}'.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    $"Failed to apply icon:\n{ex.Message}",
                    "Apply Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
    }

    private void OnResetRequested()
    {
        if (_activeTarget is not { IsValid: true })
            return;

            try
            {
                Cursor = Cursors.WaitCursor;
                FolderIconService.ResetTarget(_activeTarget);
                _statusLabel.Text = $"Restored default icon for '{_activeTarget.DisplayName}'.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    $"Failed to restore default icon:\n{ex.Message}",
                    "Reset Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
    }

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
            e.Effect = DragDropEffects.Copy;
    }

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] dropped || dropped.Length == 0)
            return;

        foreach (string path in dropped)
        {
            if (Directory.Exists(path))
            {
                SetTargetFromPath(path);
            }
            else if (File.Exists(path))
            {
                string ext = Path.GetExtension(path);
                if (IconExtractor.SupportedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
                    LoadLibrary(path);
            }
        }
    }

    private void LoadWindowIcon()
    {
        using Stream? stream = typeof(MainForm).Assembly.GetManifestResourceStream("HighResIconPicker.icon.ico");
        if (stream is not null)
        {
            _windowIcon = new Icon(stream);
            Icon = _windowIcon;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _previewBox.Image?.Dispose();
            _previewBox.Image = null;
            _windowIcon?.Dispose();
            _windowIcon = null;
        }
        base.Dispose(disposing);
    }

    private sealed record LibraryPreset(string DisplayName, string FullPath)
    {
        public override string ToString() => DisplayName;
    }
}
