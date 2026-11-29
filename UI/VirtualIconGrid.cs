using System.ComponentModel;
using System.Drawing.Drawing2D;
using HighResIconPicker.Core;

namespace HighResIconPicker.UI;

public enum GridBackgroundMode
{
    System,
    Dark,
    Light,
    Checkerboard
}

public sealed class VirtualIconGrid : Control
{
    private const int CellPadding = 12;
    private const int LabelHeight = 22;
    private const int CellGap = 8;
    private const int MaxCachedBitmaps = 240;
    private const int ExtractionSize = 256;

    private readonly VScrollBar _scrollBar;
    private readonly Dictionary<int, Bitmap> _cache = [];
    private readonly LinkedList<int> _lruOrder = [];
    private readonly Dictionary<int, LinkedListNode<int>> _lruNodes = [];
    private readonly HashSet<int> _pendingIndices = [];

    private readonly List<int> _visibleIndices = [];
    private IReadOnlyList<string?> _resourceNames = [];
    private IReadOnlyDictionary<int, IconTagEntry> _tagMap = new Dictionary<int, IconTagEntry>();

    private string? _libraryPath;
    private int _totalIconCount;

    private string _activeQuery = string.Empty;
    private bool _favoritesOnly;
    private bool _taggedOnly;

    private int _iconSize = 96;
    private int _selectedSlot = -1;
    private int _hoveredSlot = -1;
    private int _loadGeneration;
    private GridBackgroundMode _backgroundMode = GridBackgroundMode.System;

    private CancellationTokenSource? _loadCts;
    private Bitmap? _checkerTile;
    private TextureBrush? _checkerBrush;
    private readonly Font _badgeFont;

    public event EventHandler<int>? SelectedIconChanged;
    public event EventHandler<int>? IconDoubleClicked;

    public VirtualIconGrid()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        TabStop = true;

        _badgeFont = new Font(Font.FontFamily, 9.5f, FontStyle.Bold);

        _scrollBar = new VScrollBar
        {
            Dock = DockStyle.Right,
            Visible = false
        };
        _scrollBar.ValueChanged += (_, _) => Invalidate();
        Controls.Add(_scrollBar);

        CreateCheckerResources();
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int IconSize
    {
        get => _iconSize;
        set
        {
            int clamped = Math.Clamp(value, 48, 256);
            if (_iconSize == clamped)
                return;

            _iconSize = clamped;
            UpdateScrollBar();
            Invalidate();
        }
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public GridBackgroundMode BackgroundMode
    {
        get => _backgroundMode;
        set
        {
            if (_backgroundMode == value)
                return;

            _backgroundMode = value;
            Invalidate();
        }
    }

    public int SelectedIconIndex =>
    _selectedSlot >= 0 && _selectedSlot < _visibleIndices.Count
    ? _visibleIndices[_selectedSlot]
    : -1;

    public int VisibleCount => _visibleIndices.Count;
    public int TotalIconCount => _totalIconCount;

    private int ViewportWidth => Math.Max(1, ClientSize.Width - (_scrollBar.Visible ? _scrollBar.Width : 0));
    private int CellWidth => _iconSize + (CellPadding * 2);
    private int CellHeight => _iconSize + (CellPadding * 2) + LabelHeight;
    private int Columns => Math.Max(1, (ViewportWidth - CellGap) / (CellWidth + CellGap));

    public void LoadLibrary(
        string filePath,
        int totalCount,
        IReadOnlyList<string?> resourceNames,
        IReadOnlyDictionary<int, IconTagEntry>? tagMap = null)
    {
        CancelPendingLoads();
        ClearCache();

        _libraryPath = filePath;
        _totalIconCount = totalCount;
        _resourceNames = resourceNames;
        _tagMap = tagMap ?? new Dictionary<int, IconTagEntry>();
        _selectedSlot = -1;
        _hoveredSlot = -1;

        RebuildFilter(preserveSelection: false);
    }

    public void UpdateTagMap(IReadOnlyDictionary<int, IconTagEntry> tagMap)
    {
        _tagMap = tagMap;

        bool filterDependsOnTags =
        _favoritesOnly || _taggedOnly || !string.IsNullOrWhiteSpace(_activeQuery);

        if (filterDependsOnTags)
            RebuildFilter(preserveSelection: true);
        else
            Invalidate();
    }

    public void ApplyFilter(string? query, bool favoritesOnly = false, bool taggedOnly = false)
    {
        _activeQuery = query?.Trim() ?? string.Empty;
        _favoritesOnly = favoritesOnly;
        _taggedOnly = taggedOnly;
        RebuildFilter(preserveSelection: true);
    }

    public string? GetResourceName(int iconIndex) =>
    iconIndex >= 0 && iconIndex < _resourceNames.Count
    ? _resourceNames[iconIndex]
    : null;

    private void RebuildFilter(bool preserveSelection)
    {
        int previousSelectedIcon = preserveSelection ? SelectedIconIndex : -1;

        _visibleIndices.Clear();

        bool strictIndexQuery =
        _activeQuery.StartsWith('#') &&
        int.TryParse(_activeQuery.AsSpan(1), out int strictIndex) &&
        strictIndex >= 0;

        string[] tokens = strictIndexQuery || string.IsNullOrEmpty(_activeQuery)
        ? []
        : _activeQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        for (int i = 0; i < _totalIconCount; i++)
        {
            _tagMap.TryGetValue(i, out IconTagEntry? entry);

            if (_favoritesOnly && entry?.Favorite != true)
                continue;

            if (_taggedOnly && (entry is null || entry.Tags.Count == 0))
                continue;

            if (strictIndexQuery)
            {
                if (i == int.Parse(_activeQuery.AsSpan(1)))
                    _visibleIndices.Add(i);
                continue;
            }

            if (tokens.Length == 0 || MatchesAllTokens(i, entry, tokens))
                _visibleIndices.Add(i);
        }

        if (previousSelectedIcon >= 0)
        {
            int preservedSlot = _visibleIndices.IndexOf(previousSelectedIcon);
            _selectedSlot = preservedSlot >= 0
            ? preservedSlot
            : (_visibleIndices.Count > 0 ? 0 : -1);
        }
        else
        {
            _selectedSlot = _visibleIndices.Count > 0 ? 0 : -1;
            _scrollBar.Value = 0;
        }

        _hoveredSlot = -1;
        UpdateScrollBar();
        Invalidate();
        SelectedIconChanged?.Invoke(this, SelectedIconIndex);
    }

    private bool MatchesAllTokens(int iconIndex, IconTagEntry? entry, string[] tokens)
    {
        string indexText = iconIndex.ToString();
        string? resName = iconIndex < _resourceNames.Count ? _resourceNames[iconIndex] : null;

        foreach (string token in tokens)
        {
            bool matched =
            indexText.Contains(token, StringComparison.OrdinalIgnoreCase) ||
            (resName is not null && resName.Contains(token, StringComparison.OrdinalIgnoreCase)) ||
            (entry is not null && entry.Tags.Any(t => t.Contains(token, StringComparison.OrdinalIgnoreCase)));

            if (!matched)
                return false;
        }

        return true;
    }

    private void UpdateScrollBar()
    {
        int cols = Columns;
        int rows = (_visibleIndices.Count + cols - 1) / cols;
        int totalHeight = CellGap + (rows * (CellHeight + CellGap));
        int viewportHeight = Math.Max(1, ClientSize.Height);

        if (totalHeight <= viewportHeight)
        {
            _scrollBar.Visible = false;
            _scrollBar.Value = 0;
            return;
        }

        int maxOffset = totalHeight - viewportHeight;
        _scrollBar.Visible = true;
        _scrollBar.Minimum = 0;
        _scrollBar.LargeChange = viewportHeight;
        _scrollBar.SmallChange = Math.Max(24, (CellHeight + CellGap) / 2);
        _scrollBar.Maximum = maxOffset + _scrollBar.LargeChange - 1;

        if (_scrollBar.Value > maxOffset)
            _scrollBar.Value = maxOffset;
    }

    private int MaxScrollOffset =>
    _scrollBar.Visible
    ? Math.Max(0, _scrollBar.Maximum - _scrollBar.LargeChange + 1)
    : 0;

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateScrollBar();
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        DrawGridBackground(g);

        if (_visibleIndices.Count == 0)
        {
            DrawEmptyMessage(g);
            return;
        }

        int cols = Columns;
        int rowStride = CellHeight + CellGap;
        int colStride = CellWidth + CellGap;
        int scrollY = _scrollBar.Visible ? _scrollBar.Value : 0;

        int firstRow = Math.Max(0, (scrollY - CellGap) / rowStride);
        int lastRow = Math.Min(
            (_visibleIndices.Count - 1) / cols,
                               (scrollY + ClientSize.Height) / rowStride + 1);

        List<int>? missingIndices = null;
        Color textColor = ResolveForegroundColor();
        Color borderColor = ResolveSubtleBorderColor();

        for (int row = firstRow; row <= lastRow; row++)
        {
            int y = CellGap + (row * rowStride) - scrollY;

            for (int col = 0; col < cols; col++)
            {
                int slot = (row * cols) + col;
                if (slot >= _visibleIndices.Count)
                    break;

                int x = CellGap + (col * colStride);
                var cellRect = new Rectangle(x, y, CellWidth, CellHeight);
                int iconIndex = _visibleIndices[slot];

                DrawCell(g, cellRect, slot, iconIndex, textColor, borderColor, ref missingIndices);
            }
        }

        if (missingIndices is { Count: > 0 })
            RequestMissingIcons(missingIndices);
    }

    private void DrawGridBackground(Graphics g)
    {
        Rectangle area = new(0, 0, ViewportWidth, ClientSize.Height);

        switch (_backgroundMode)
        {
            case GridBackgroundMode.Dark:
                using (var brush = new SolidBrush(Color.FromArgb(24, 24, 27)))
                g.FillRectangle(brush, area);
                break;

            case GridBackgroundMode.Light:
                using (var brush = new SolidBrush(Color.FromArgb(245, 245, 247)))
                g.FillRectangle(brush, area);
                break;

            case GridBackgroundMode.Checkerboard when _checkerBrush is not null:
                g.FillRectangle(_checkerBrush, area);
                break;

            default:
                using (var brush = new SolidBrush(SystemColors.Window))
                g.FillRectangle(brush, area);
                break;
        }
    }

    private void DrawCell(
        Graphics g,
        Rectangle cellRect,
        int slot,
        int iconIndex,
        Color textColor,
        Color borderColor,
        ref List<int>? missingIndices)
    {
        bool isSelected = slot == _selectedSlot;
        bool isHovered = slot == _hoveredSlot;

        if (isSelected)
        {
            using var fill = new SolidBrush(Color.FromArgb(65, 0, 120, 215));
            using var pen = new Pen(Color.FromArgb(0, 120, 215), 2f);
            g.FillRectangle(fill, cellRect);
            g.DrawRectangle(pen, cellRect.X + 1, cellRect.Y + 1, cellRect.Width - 2, cellRect.Height - 2);
        }
        else if (isHovered)
        {
            using var fill = new SolidBrush(Color.FromArgb(30, 128, 128, 128));
            using var pen = new Pen(borderColor, 1f);
            g.FillRectangle(fill, cellRect);
            g.DrawRectangle(pen, cellRect);
        }

        var iconRect = new Rectangle(
            cellRect.X + CellPadding,
            cellRect.Y + CellPadding,
            _iconSize,
            _iconSize);

        if (_cache.TryGetValue(iconIndex, out Bitmap? bmp))
        {
            TouchLru(iconIndex);
            g.DrawImage(bmp, iconRect);
        }
        else
        {
            using var placeholderPen = new Pen(borderColor) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(placeholderPen, iconRect);

            if (!_pendingIndices.Contains(iconIndex))
            {
                missingIndices ??= [];
                missingIndices.Add(iconIndex);
            }
        }

        _tagMap.TryGetValue(iconIndex, out IconTagEntry? tagEntry);

        if (tagEntry?.Favorite == true)
        {
            var starRect = new Rectangle(cellRect.Right - 20, cellRect.Y + 2, 18, 18);
            TextRenderer.DrawText(
                g,
                "★",
                _badgeFont,
                starRect,
                Color.Goldenrod,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        if (tagEntry is { Tags.Count: > 0 })
        {
            using var tagBrush = new SolidBrush(Color.FromArgb(0, 148, 255));
            g.FillEllipse(tagBrush, cellRect.X + 5, cellRect.Y + 5, 7, 7);
        }

        var labelRect = new Rectangle(
            cellRect.X + 4,
            cellRect.Bottom - LabelHeight - 2,
            cellRect.Width - 8,
            LabelHeight);

        string labelText = BuildCellLabel(iconIndex, tagEntry);

        TextRenderer.DrawText(
            g,
            labelText,
            Font,
            labelRect,
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private string BuildCellLabel(int iconIndex, IconTagEntry? tagEntry)
    {
        if (tagEntry is { Tags.Count: > 0 })
            return $"#{iconIndex} · {string.Join(", ", tagEntry.Tags)}";

            string? resName = GetResourceName(iconIndex);
            return string.IsNullOrEmpty(resName)
            ? $"#{iconIndex}"
            : $"#{iconIndex} {resName}";
    }

    private void DrawEmptyMessage(Graphics g)
    {
        string message = string.IsNullOrEmpty(_libraryPath)
        ? "Open an icon library (.icl, .dll, .exe, .mun) or drag and drop a file here."
        : "No icons match the current filter.";

        TextRenderer.DrawText(
            g,
            message,
            Font,
            new Rectangle(16, 16, ViewportWidth - 32, ClientSize.Height - 32),
                              ResolveForegroundColor(),
                              TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    private void RequestMissingIcons(List<int> indices)
    {
        if (string.IsNullOrEmpty(_libraryPath))
            return;

        indices.Sort();
        var batches = new List<(int Start, int Count)>();

        int batchStart = indices[0];
        int batchCount = 1;
        _pendingIndices.Add(batchStart);

        for (int i = 1; i < indices.Count; i++)
        {
            int current = indices[i];
            _pendingIndices.Add(current);

            if (current == batchStart + batchCount && batchCount < 32)
            {
                batchCount++;
            }
            else
            {
                batches.Add((batchStart, batchCount));
                batchStart = current;
                batchCount = 1;
            }
        }
        batches.Add((batchStart, batchCount));

        string filePath = _libraryPath;
        int generation = _loadGeneration;
        _loadCts ??= new CancellationTokenSource();
        CancellationToken token = _loadCts.Token;

        _ = Task.Run(() =>
        {
            foreach (var (start, count) in batches)
            {
                if (token.IsCancellationRequested)
                    return;

                List<ExtractedIcon> extracted;
                try
                {
                    extracted = IconExtractor.ExtractRange(filePath, start, count, ExtractionSize);
                }
                catch
                {
                    continue;
                }

                if (token.IsCancellationRequested)
                {
                    foreach (var item in extracted)
                        item.Dispose();
                    return;
                }

                try
                {
                    BeginInvoke(() =>
                    {
                        if (IsDisposed || generation != _loadGeneration)
                        {
                            foreach (var item in extracted)
                                item.Dispose();
                            return;
                        }

                        for (int idx = start; idx < start + count; idx++)
                            _pendingIndices.Remove(idx);

                        foreach (var item in extracted)
                            AddToCache(item.Index, item.Bitmap);

                        Invalidate();
                    });
                }
                catch (ObjectDisposedException)
                {
                    foreach (var item in extracted)
                        item.Dispose();
                    return;
                }
            }
        }, token);
    }

    private void AddToCache(int iconIndex, Bitmap bitmap)
    {
        if (_cache.TryGetValue(iconIndex, out Bitmap? existing))
        {
            existing.Dispose();
            _cache[iconIndex] = bitmap;
            TouchLru(iconIndex);
            return;
        }

        _cache[iconIndex] = bitmap;
        var node = _lruOrder.AddFirst(iconIndex);
        _lruNodes[iconIndex] = node;

        while (_cache.Count > MaxCachedBitmaps && _lruOrder.Last is { } oldest)
        {
            int evictIndex = oldest.Value;
            _lruOrder.RemoveLast();
            _lruNodes.Remove(evictIndex);

            if (_cache.Remove(evictIndex, out Bitmap? oldBmp))
                oldBmp.Dispose();
        }
    }

    private void TouchLru(int iconIndex)
    {
        if (_lruNodes.TryGetValue(iconIndex, out var node) && node != _lruOrder.First)
        {
            _lruOrder.Remove(node);
            _lruOrder.AddFirst(node);
        }
    }

    private void CancelPendingLoads()
    {
        _loadGeneration++;
        _pendingIndices.Clear();

        if (_loadCts is not null)
        {
            _loadCts.Cancel();
            _loadCts.Dispose();
            _loadCts = null;
        }
    }

    private void ClearCache()
    {
        foreach (Bitmap bmp in _cache.Values)
            bmp.Dispose();

        _cache.Clear();
        _lruOrder.Clear();
        _lruNodes.Clear();
    }

    private int HitTestSlot(Point location)
    {
        if (location.X >= ViewportWidth || _visibleIndices.Count == 0)
            return -1;

        int scrollY = _scrollBar.Visible ? _scrollBar.Value : 0;
        int contentY = location.Y + scrollY - CellGap;
        int contentX = location.X - CellGap;

        if (contentX < 0 || contentY < 0)
            return -1;

        int colStride = CellWidth + CellGap;
        int rowStride = CellHeight + CellGap;

        int col = contentX / colStride;
        int row = contentY / rowStride;

        if (col >= Columns)
            return -1;

        if ((contentX % colStride) > CellWidth || (contentY % rowStride) > CellHeight)
            return -1;

        int slot = (row * Columns) + col;
        return slot >= 0 && slot < _visibleIndices.Count ? slot : -1;
    }

    private void SelectSlot(int slot, bool ensureVisible)
    {
        if (slot < 0 || slot >= _visibleIndices.Count)
            return;

        if (_selectedSlot != slot)
        {
            _selectedSlot = slot;
            SelectedIconChanged?.Invoke(this, SelectedIconIndex);
        }

        if (ensureVisible && _scrollBar.Visible)
        {
            int row = slot / Columns;
            int rowStride = CellHeight + CellGap;
            int top = CellGap + (row * rowStride);
            int bottom = top + CellHeight + CellGap;

            if (top < _scrollBar.Value)
                _scrollBar.Value = Math.Clamp(top - CellGap, 0, MaxScrollOffset);
            else if (bottom > _scrollBar.Value + ClientSize.Height)
                _scrollBar.Value = Math.Clamp(bottom - ClientSize.Height, 0, MaxScrollOffset);
        }

        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int hit = HitTestSlot(e.Location);
        if (hit != _hoveredSlot)
        {
            _hoveredSlot = hit;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoveredSlot != -1)
        {
            _hoveredSlot = -1;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();

        int hit = HitTestSlot(e.Location);
        if (hit >= 0)
            SelectSlot(hit, ensureVisible: false);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        int hit = HitTestSlot(e.Location);
        if (hit >= 0)
        {
            SelectSlot(hit, ensureVisible: false);
            IconDoubleClicked?.Invoke(this, _visibleIndices[hit]);
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!_scrollBar.Visible)
            return;

        int delta = -(e.Delta / SystemInformation.MouseWheelScrollDelta) * _scrollBar.SmallChange * 2;
        _scrollBar.Value = Math.Clamp(_scrollBar.Value + delta, 0, MaxScrollOffset);
    }

    protected override bool IsInputKey(Keys keyData) =>
    keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown
    || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_visibleIndices.Count == 0)
            return;

        int current = Math.Max(0, _selectedSlot);
        int next = e.KeyCode switch
        {
            Keys.Left => Math.Max(0, current - 1),
            Keys.Right => Math.Min(_visibleIndices.Count - 1, current + 1),
            Keys.Up => Math.Max(0, current - Columns),
            Keys.Down => Math.Min(_visibleIndices.Count - 1, current + Columns),
            Keys.Home => 0,
            Keys.End => _visibleIndices.Count - 1,
            Keys.PageUp => Math.Max(0, current - (Columns * 3)),
            Keys.PageDown => Math.Min(_visibleIndices.Count - 1, current + (Columns * 3)),
            _ => -1
        };

        if (next >= 0)
        {
            SelectSlot(next, ensureVisible: true);
            e.Handled = true;
        }
    }

    private Color ResolveForegroundColor() => _backgroundMode switch
    {
        GridBackgroundMode.Dark => Color.Gainsboro,
        GridBackgroundMode.Light => Color.FromArgb(30, 30, 30),
        GridBackgroundMode.Checkerboard => Color.White,
        _ => SystemColors.WindowText
    };

    private Color ResolveSubtleBorderColor() => _backgroundMode switch
    {
        GridBackgroundMode.Dark => Color.FromArgb(70, 70, 75),
        GridBackgroundMode.Light => Color.FromArgb(200, 200, 205),
        _ => Color.FromArgb(110, 128, 128, 128)
    };

    private void CreateCheckerResources()
    {
        _checkerTile = new Bitmap(16, 16);
        using (Graphics g = Graphics.FromImage(_checkerTile))
        using (var c1 = new SolidBrush(Color.FromArgb(72, 72, 76)))
        using (var c2 = new SolidBrush(Color.FromArgb(52, 52, 56)))
        {
            g.FillRectangle(c1, 0, 0, 8, 8);
            g.FillRectangle(c2, 8, 0, 8, 8);
            g.FillRectangle(c2, 0, 8, 8, 8);
            g.FillRectangle(c1, 8, 8, 8, 8);
        }
        _checkerBrush = new TextureBrush(_checkerTile);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            CancelPendingLoads();
            ClearCache();
            _checkerBrush?.Dispose();
            _checkerTile?.Dispose();
            _badgeFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
