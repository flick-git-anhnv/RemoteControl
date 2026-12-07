using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using IPGS.RemoteControl.CcuClient;
using IPGS.RemoteControl.CcuUI.ViewModels;
using KztekComponentAvalonia.Controls;

namespace IPGS.RemoteControl.CcuUI.Views;

/// <summary>
/// Cửa sổ Multi-Remote Dashboard cho phép theo dõi và điều khiển đồng thời nhiều máy tính ZCU
/// ở chế độ Lưới (Tự động hoặc tùy chỉnh Hàng x Cột) hoặc Thẻ Tab (Multi-Tab), kèm Sidebar danh sách máy.
/// </summary>
public partial class MultiRemoteWindow : Window
{
    internal enum SidebarFilter
    {
        All,
        Active,
        Idle
    }

    private sealed class RemoteSessionItem
    {
        public string Host { get; set; } = "";
        public int Port { get; set; }
        public string Token { get; set; } = "";
        public string? Name { get; set; }
        public string Title { get; set; } = "";
        public string? ExpectedFingerprint { get; set; }
        public RemoteScreenViewModel ViewModel { get; set; } = null!;
        public RemoteScreenControl Control { get; set; } = null!;
        public Border ContainerCell { get; set; } = null!;
        public Button ZoomButton { get; set; } = null!;
        public TabItem? TabItem { get; set; }
        public PropertyChangedEventHandler? PropertyChangedHandler { get; set; }
        public bool IsDisposed { get; set; }
        public bool IsReconnecting { get; set; }
    }

    private sealed class SidebarMachineEntry
    {
        public string Host { get; init; } = "";
        public int Port { get; init; }
        public string Token { get; init; } = "";
        public string? Name { get; init; }
        public string DisplayName { get; init; } = "";
        public string? TlsCertFingerprint { get; init; }
        public RemoteSessionItem? ActiveSession { get; init; }
    }

    private static readonly IBrush FocusedBorderBrush = SolidColorBrush.Parse("#F97316");
    private static readonly IBrush UnfocusedBorderBrush = SolidColorBrush.Parse("#313244");
    private static readonly Thickness FocusedBorderThickness = new(2);
    private static readonly Thickness UnfocusedBorderThickness = new(1);

    private readonly List<RemoteSessionItem> _sessions = new();
    private RemoteSessionItem? _focusedSession;

    private int _gridRows = 1;
    private int _gridColumns = 1;
    private bool _isAutoGridMode = true; // mặc định Tự động; chỉ thành thủ công khi người dùng bấm 2×2 / 3×3 / Áp dụng
    private int _slotColumns; // số cột của _gridSlots lần dựng trước — đổi số cột thì xếp lại ô để máy giữ đúng hàng/cột
    private bool _isTabViewMode = false;
    private bool _isSidebarVisible = true;
    private bool _isFullscreen = false;
    private bool _isClosed = false;
    private bool _suppressTabSelectionChanged = false;
    private int _sidebarRefreshQueued = 0;
    private SidebarFilter _sidebarFilter = SidebarFilter.All;

    // ── Lưới theo ô cố định + kéo thả (chế độ Lưới) ──
    // _gridSlots[i] = máy đang nằm ở ô i (null = ô trống). Luôn đủ Hàng × Cột ô để kéo máy vào.
    private readonly List<RemoteSessionItem?> _gridSlots = new();
    private readonly List<Border> _gridSlotCells = new();
    private const double CellDragThreshold = 6;
    private static readonly IBrush DropTargetBorderBrush = SolidColorBrush.Parse("#22D3EE");
    private static readonly IBrush EmptySlotBorderBrush = SolidColorBrush.Parse("#2A2A3E");
    private RemoteSessionItem? _dragSession;      // đang kéo khung có sẵn (thanh tiêu đề)
    private SidebarMachineEntry? _dragEntry;      // đang kéo máy từ danh sách bên phải
    private Point _dragStartPoint;
    private bool _isCellDragging;
    private int _dragTargetSlot = -1;

    public MultiRemoteWindow()
    {
        InitializeComponent();

        // Kéo thả xử lý ở cấp cửa sổ (Tunnel) và giữ chuột (capture) vào cửa sổ khi đã bắt đầu kéo:
        // thẻ máy bên phải bị dựng lại khi bấm (RefreshSidebar), và khung remote bên dưới không được nhận chuột lúc kéo.
        AddHandler(PointerMovedEvent, OnDragPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, OnDragPointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
        PointerCaptureLost += (_, _) => { if (_isCellDragging) EndCellDrag(); };

        if (this.FindControl<KzButton>("PART_BtnGridAuto") is { } btnAuto)
            btnAuto.Click += (_, _) => SetAutoGridMode();

        if (this.FindControl<KzButton>("PART_BtnGrid2x2") is { } btn2x2)
            btn2x2.Click += (_, _) => SetViewMode(isTab: false, isAuto: false, rows: 2, cols: 2);

        if (this.FindControl<KzButton>("PART_BtnGrid3x3") is { } btn3x3)
            btn3x3.Click += (_, _) => SetViewMode(isTab: false, isAuto: false, rows: 3, cols: 3);

        if (this.FindControl<KzButton>("PART_BtnApplyCustomGrid") is { } btnApplyCustom)
            btnApplyCustom.Click += (_, _) => ApplyCustomGridDimensions();

        if (this.FindControl<KzTextBox>("PART_RowsInput") is { } rowsInput)
            rowsInput.KeyDown += OnCustomGridInputKeyDown;

        if (this.FindControl<KzTextBox>("PART_ColsInput") is { } colsInput)
            colsInput.KeyDown += OnCustomGridInputKeyDown;

        if (this.FindControl<KzButton>("PART_BtnTabView") is { } btnTab)
            btnTab.Click += (_, _) => SetViewMode(isTab: true, isAuto: _isAutoGridMode, rows: _gridRows, cols: _gridColumns);

        if (this.FindControl<KzButton>("PART_BtnToggleSidebar") is { } btnSidebar)
            btnSidebar.Click += (_, _) => ToggleSidebar();

        if (this.FindControl<KzButton>("PART_BtnFullscreen") is { } btnFullscreen)
            btnFullscreen.Click += (_, _) => ToggleFullscreen();

        if (this.FindControl<Button>("PART_BtnExitFullscreen") is { } btnExitFullscreen)
            btnExitFullscreen.Click += (_, _) => { if (_isFullscreen) ToggleFullscreen(); };

        if (this.FindControl<KzButton>("PART_BtnAddSession") is { } btnAdd)
            btnAdd.Click += OnAddSessionClick;

        if (this.FindControl<KzButton>("PART_BtnCloseAll") is { } btnCloseAll)
            btnCloseAll.Click += (_, _) => CloseAllSessions();

        if (this.FindControl<KzTextBox>("PART_SidebarSearch") is { } searchBox)
            searchBox.TextChanged += (_, _) => RefreshSidebar();

        if (this.FindControl<KzButton>("PART_FilterAll") is { } btnFilterAll)
            btnFilterAll.Click += (_, _) => SetSidebarFilter(SidebarFilter.All);

        if (this.FindControl<KzButton>("PART_FilterActive") is { } btnFilterActive)
            btnFilterActive.Click += (_, _) => SetSidebarFilter(SidebarFilter.Active);

        if (this.FindControl<KzButton>("PART_FilterIdle") is { } btnFilterIdle)
            btnFilterIdle.Click += (_, _) => SetSidebarFilter(SidebarFilter.Idle);

        // Q19: tab ẩn không cần decode JPEG full-rate — cập nhật cờ pause mỗi khi đổi tab.
        if (this.FindControl<TabControl>("PART_TabControl") is { } tabCtl)
        {
            tabCtl.SelectionChanged += (_, _) =>
            {
                if (_suppressTabSelectionChanged) return;
                UpdateRenderPauseStates();
                if (_isTabViewMode && tabCtl.SelectedItem is TabItem selectedTab)
                {
                    var match = _sessions.FirstOrDefault(s => ReferenceEquals(s.TabItem, selectedTab));
                    if (match != null)
                        SetFocusedSession(match);
                    FocusActiveRemoteControl();
                }
            };
        }

        // Tunnel handler để F11 / Ctrl+B / Esc hoạt động ngay cả khi RemoteScreenControl đang giữ focus.
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);

        Activated += OnWindowActivated;
        Closed += OnWindowClosed;
        RefreshSidebar();
    }

    public void AddSessions(IEnumerable<ComputerProfile> profiles)
    {
        bool addedAny = false;
        foreach (var profile in profiles)
        {
            if (AddSessionCore(profile.Host, profile.Port, profile.Token, profile.Name, profile.TlsCertFingerprint, refresh: false))
                addedAny = true;
        }

        if (addedAny)
        {
            RefreshLayout();
            RefreshSidebar();
        }
    }

    public void AddSession(string host, int port, string token, string? name, string? expectedFingerprint = null)
    {
        AddSessionCore(host, port, token, name, expectedFingerprint, refresh: true);
    }

    private bool AddSessionCore(string host, int port, string token, string? name, string? expectedFingerprint, bool refresh)
    {
        if (_isClosed || string.IsNullOrWhiteSpace(host))
            return false;

        // Tránh mở trùng 2 cell cho cùng 1 máy (Host + Port).
        var existing = _sessions.FirstOrDefault(s =>
            s.Host.Equals(host, StringComparison.OrdinalIgnoreCase) && s.Port == port);
        if (existing != null)
        {
            FocusSession(existing);
            if (existing.ViewModel.IsFaulted)
                ReconnectSession(existing);
            return false;
        }

        string displayTitle = !string.IsNullOrWhiteSpace(name) ? $"{name} ({host})" : host;

        var vm = new RemoteScreenViewModel
        {
            DisplayMode = RemoteDisplayMode.Uniform
        };

        var control = new RemoteScreenControl
        {
            DataContext = vm,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };

        // Q19: chấm trạng thái bind vào trạng thái kết nối THẬT của session.
        var statusDot = new TextBlock
        {
            Text = "●",
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center
        };
        statusDot.Bind(TextBlock.ForegroundProperty,
            new Avalonia.Data.Binding(nameof(RemoteScreenViewModel.StatusBrush)) { Source = vm });
        statusDot.Bind(ToolTip.TipProperty,
            new Avalonia.Data.Binding(nameof(RemoteScreenViewModel.StatusText)) { Source = vm });

        var titleText = new TextBlock
        {
            Text = displayTitle,
            Foreground = Brushes.White,
            FontSize = 12,
            FontWeight = FontWeight.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        var leftHeader = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            VerticalAlignment = VerticalAlignment.Center
        };
        statusDot.Margin = new Thickness(0, 0, 6, 0);
        Grid.SetColumn(statusDot, 0);
        Grid.SetColumn(titleText, 1);
        leftHeader.Children.Add(statusDot);
        leftHeader.Children.Add(titleText);

        var hudText = new TextBlock
        {
            Foreground = SolidColorBrush.Parse("#A6ADC8"),
            FontSize = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 4, 0)
        };
        hudText.Bind(TextBlock.TextProperty,
            new Avalonia.Data.Binding(nameof(RemoteScreenViewModel.NetworkHudText)) { Source = vm });

        var zoomButton = new Button
        {
            Content = "⛶",
            Padding = new Thickness(6, 2),
            FontSize = 12,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Center
        };
        zoomButton.Classes.Add("cell-btn");
        zoomButton.Classes.Add("cell-zoom");
        ToolTip.SetTip(zoomButton, "Phóng to máy này sang Thẻ Tab");

        var reconnectButton = new Button
        {
            Content = "↻",
            Padding = new Thickness(6, 2),
            FontSize = 12,
            FontWeight = FontWeight.Bold,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Center
        };
        reconnectButton.Classes.Add("cell-btn");
        reconnectButton.Classes.Add("cell-retry");
        ToolTip.SetTip(reconnectButton, "Kết nối lại máy này");

        var closeButton = new Button
        {
            Content = "✕",
            Padding = new Thickness(6, 2),
            FontSize = 11,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Center
        };
        closeButton.Classes.Add("cell-btn");
        closeButton.Classes.Add("cell-close");
        ToolTip.SetTip(closeButton, "Đóng phiên remote này");

        var rightActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { hudText, zoomButton, reconnectButton, closeButton }
        };
        Grid.SetColumn(rightActions, 1);

        var headerGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Children = { leftHeader, rightActions }
        };

        var cellHeader = new Border
        {
            Background = SolidColorBrush.Parse("#2B2B3D"),
            Padding = new Thickness(8, 5),
            Child = headerGrid
        };

        var cellBorder = new Border
        {
            Background = SolidColorBrush.Parse("#11111B"),
            BorderBrush = UnfocusedBorderBrush,
            BorderThickness = UnfocusedBorderThickness,
            CornerRadius = new CornerRadius(6),
            Margin = new Thickness(4),
            ClipToBounds = true,
            Child = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,*"),
                Children =
                {
                    cellHeader,
                    new Border
                    {
                        [Grid.RowProperty] = 1,
                        Background = Brushes.Black,
                        Child = control
                    }
                }
            }
        };

        var session = new RemoteSessionItem
        {
            Host = host,
            Port = port,
            Token = token,
            Name = name,
            Title = displayTitle,
            ExpectedFingerprint = expectedFingerprint,
            ViewModel = vm,
            Control = control,
            ContainerCell = cellBorder,
            ZoomButton = zoomButton
        };

        PropertyChangedEventHandler propHandler = (_, e) =>
        {
            if (e.PropertyName is nameof(RemoteScreenViewModel.IsStreaming)
                or nameof(RemoteScreenViewModel.IsFaulted)
                or nameof(RemoteScreenViewModel.StatusText)
                or nameof(RemoteScreenViewModel.StatusBrush))
            {
                ScheduleSidebarRefresh();
            }
        };
        session.PropertyChangedHandler = propHandler;
        vm.PropertyChanged += propHandler;

        zoomButton.Click += (_, _) => ZoomSessionToTab(session);
        reconnectButton.Click += (_, _) => ReconnectSession(session);
        closeButton.Click += (_, _) => RemoveSession(session);

        cellBorder.AddHandler(PointerPressedEvent, (_, _) => SetFocusedSession(session),
            RoutingStrategies.Tunnel, handledEventsToo: true);
        control.GotFocus += (_, _) => SetFocusedSession(session);
        AttachCellDrag(session, cellHeader);

        _sessions.Add(session);
        _focusedSession ??= session;

        // Start Remote Connection
        _ = vm.ConnectAsync(host, port, token, expectedFingerprint);

        if (refresh)
        {
            RefreshLayout();
            RefreshSidebar();
        }
        return true;
    }

    private void ScheduleSidebarRefresh()
    {
        if (_isClosed) return;
        if (Interlocked.CompareExchange(ref _sidebarRefreshQueued, 1, 0) != 0)
            return;

        Dispatcher.UIThread.Post(() =>
        {
            Interlocked.Exchange(ref _sidebarRefreshQueued, 0);
            if (!_isClosed)
                RefreshSidebar();
        });
    }

    private void RemoveSession(RemoteSessionItem session)
    {
        session.IsDisposed = true;
        if (session.PropertyChangedHandler != null)
        {
            session.ViewModel.PropertyChanged -= session.PropertyChangedHandler;
            session.PropertyChangedHandler = null;
        }
        session.ViewModel.Dispose();
        _sessions.Remove(session);
        if (ReferenceEquals(_focusedSession, session))
            _focusedSession = _sessions.FirstOrDefault();

        RefreshLayout();
        RefreshSidebar();
    }

    private void CloseAllSessions()
    {
        foreach (var s in _sessions.ToList())
        {
            s.IsDisposed = true;
            if (s.PropertyChangedHandler != null)
            {
                s.ViewModel.PropertyChanged -= s.PropertyChangedHandler;
                s.PropertyChangedHandler = null;
            }
            s.ViewModel.Dispose();
        }
        _sessions.Clear();
        _focusedSession = null;
        RefreshLayout();
        if (!_isClosed)
            RefreshSidebar();
    }

    private async void ReconnectSession(RemoteSessionItem session)
    {
        if (_isClosed || session.IsDisposed || session.IsReconnecting)
            return;

        session.IsReconnecting = true;
        try
        {
            try
            {
                await session.ViewModel.DisconnectAsync();
            }
            catch
            {
                // Bỏ qua lỗi khi ngắt phiên cũ trước khi thử kết nối lại.
            }

            if (_isClosed || session.IsDisposed || !_sessions.Contains(session))
                return;

            try
            {
                _ = session.ViewModel.ConnectAsync(session.Host, session.Port, session.Token, session.ExpectedFingerprint);
            }
            catch
            {
                // Tránh crash ứng dụng trong async void nếu state/client chuyển trạng thái đồng thời.
            }
        }
        finally
        {
            session.IsReconnecting = false;
            if (!_isClosed)
                RefreshSidebar();
        }
    }

    private void ZoomSessionToTab(RemoteSessionItem session)
    {
        _focusedSession = session;
        SetViewMode(isTab: true, isAuto: _isAutoGridMode, rows: _gridRows, cols: _gridColumns);
        if (this.FindControl<TabControl>("PART_TabControl") is { } tabControl && session.TabItem != null)
        {
            tabControl.SelectedItem = session.TabItem;
        }
    }

    private void FocusSession(RemoteSessionItem session)
    {
        SetFocusedSession(session);
        if (_isTabViewMode)
        {
            if (this.FindControl<TabControl>("PART_TabControl") is { } tabControl && session.TabItem != null)
            {
                tabControl.SelectedItem = session.TabItem;
            }
        }
        else
        {
            session.ContainerCell.BringIntoView();
        }
        FocusActiveRemoteControl();
    }

    private void OnWindowActivated(object? sender, EventArgs e) => FocusActiveRemoteControl();

    internal static bool ShouldAutoFocusRemoteControl(
        bool isClosed,
        bool isWindowActive,
        bool hasTarget,
        bool isTargetDisposed,
        bool isTextInputFocused)
        => !isClosed && isWindowActive && hasTarget && !isTargetDisposed && !isTextInputFocused;

    private bool IsActiveTextInputFocused()
        => FocusManager?.GetFocusedElement() is TextBox { IsEffectivelyVisible: true };

    private void FocusActiveRemoteControl()
    {
        RemoteSessionItem? target = _isTabViewMode
            ? _sessions.FirstOrDefault(s =>
                this.FindControl<TabControl>("PART_TabControl")?.SelectedItem is TabItem tab &&
                ReferenceEquals(s.TabItem, tab))
            : (_focusedSession ?? _sessions.FirstOrDefault());

        if (!ShouldAutoFocusRemoteControl(
                _isClosed,
                IsActive,
                target != null,
                target?.IsDisposed ?? true,
                IsActiveTextInputFocused()))
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (!ShouldAutoFocusRemoteControl(
                    _isClosed,
                    IsActive,
                    target != null && _sessions.Contains(target),
                    target?.IsDisposed ?? true,
                    IsActiveTextInputFocused()))
            {
                return;
            }
            if (target!.Control.IsEffectivelyVisible)
                target.Control.Focus();
        }, DispatcherPriority.Loaded);
    }

    private void SetFocusedSession(RemoteSessionItem session)
    {
        if (ReferenceEquals(_focusedSession, session))
            return;

        _focusedSession = session;
        UpdateFocusedCellBorders();
        RefreshSidebar();
    }

    /// <summary>
    /// Kéo thanh tiêu đề của một khung sang ô khác: ô trống → chuyển khung sang đó, ô có máy → đổi chỗ 2 khung.
    /// Chỉ thanh tiêu đề là chỗ kéo — vùng hình remote vẫn dùng để điều khiển chuột máy đích như cũ.
    /// </summary>
    private void AttachCellDrag(RemoteSessionItem session, Border header)
    {
        header.Cursor = new Cursor(StandardCursorType.SizeAll);
        ToolTip.SetTip(header, "Kéo thanh tiêu đề sang ô khác để đổi chỗ");
        header.PointerPressed += (_, e) => BeginPendingDrag(session, null, e);
    }

    /// <summary>Ghi nhận nhấn chuột trái — chỉ thành kéo thả khi chuột di chuyển quá ngưỡng (xem <see cref="OnDragPointerMoved"/>).</summary>
    private void BeginPendingDrag(RemoteSessionItem? session, SidebarMachineEntry? entry, PointerPressedEventArgs e)
    {
        if (_isTabViewMode || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _dragSession = session;
        _dragEntry = entry;
        _dragStartPoint = e.GetPosition(this);
        _isCellDragging = false;
        _dragTargetSlot = -1;
    }

    private void OnDragPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragSession is null && _dragEntry is null) return;
        var p = e.GetPosition(this);
        if (!_isCellDragging)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { EndCellDrag(); return; }
            if (Math.Abs(p.X - _dragStartPoint.X) < CellDragThreshold &&
                Math.Abs(p.Y - _dragStartPoint.Y) < CellDragThreshold) return;
            _isCellDragging = true;
            e.Pointer.Capture(this);
            Cursor = new Cursor(StandardCursorType.DragMove);
            if (_dragSession is not null) _dragSession.ContainerCell.Opacity = 0.55;
        }
        SetDropSlot(FindValidDropSlot(p));
        e.Handled = true;
    }

    private void OnDragPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragSession is null && _dragEntry is null) return;
        bool wasDragging = _isCellDragging;
        int slot = _dragTargetSlot;
        var session = _dragSession;
        var entry = _dragEntry;
        EndCellDrag();
        if (!wasDragging) return; // chỉ là bấm (chọn khung / chọn máy) — không kéo

        e.Pointer.Capture(null);
        e.Handled = true;
        if (slot >= 0) CompleteDrop(session, entry, slot);
    }

    /// <summary>
    /// Ô thả hợp lệ dưới con trỏ: máy đã remote → mọi ô trừ ô của chính nó; máy chưa remote → chỉ ô trống,
    /// hoặc mọi ô khi lưới đã đầy (thả vào sẽ mở rộng lưới, xem <see cref="CompleteDrop"/>).
    /// </summary>
    private int FindValidDropSlot(Point windowPoint)
    {
        int slot = -1;
        for (int i = 0; i < _gridSlotCells.Count; i++)
        {
            var cell = _gridSlotCells[i];
            if (cell.TranslatePoint(new Point(0, 0), this) is { } origin &&
                new Rect(origin, cell.Bounds.Size).Contains(windowPoint)) { slot = i; break; }
        }
        if (slot < 0 || slot >= _gridSlots.Count) return -1;

        var occupant = _gridSlots[slot];
        var moving = _dragSession ?? _dragEntry?.ActiveSession;
        if (moving is not null) return ReferenceEquals(occupant, moving) ? -1 : slot;
        return occupant is null || !_gridSlots.Contains(null) ? slot : -1;
    }

    private void SetDropSlot(int slot)
    {
        if (slot == _dragTargetSlot) return;
        _dragTargetSlot = slot;
        ResetSlotBorders();
        if (slot >= 0 && slot < _gridSlotCells.Count)
        {
            _gridSlotCells[slot].BorderBrush = DropTargetBorderBrush;
            _gridSlotCells[slot].BorderThickness = FocusedBorderThickness;
        }
    }

    private void EndCellDrag()
    {
        if (_dragSession is not null) _dragSession.ContainerCell.Opacity = 1;
        if (_isCellDragging) ClearValue(CursorProperty);
        _dragSession = null;
        _dragEntry = null;
        _isCellDragging = false;
        _dragTargetSlot = -1;
        ResetSlotBorders();
    }

    private void CompleteDrop(RemoteSessionItem? session, SidebarMachineEntry? entry, int slot)
    {
        if (slot >= _gridSlots.Count) return;
        var moving = session ?? entry?.ActiveSession;
        if (moving is not null)
        {
            if (MoveSlot(_gridSlots, moving, slot)) RefreshLayout();
            return;
        }

        if (entry is null) return;
        if (_gridSlots[slot] is null)
        {
            // Máy chưa remote kéo từ danh sách vào ô trống → mở phiên mới ngay tại ô đó.
            if (AddSessionCore(entry.Host, entry.Port, entry.Token, entry.Name, entry.TlsCertFingerprint, refresh: false))
            {
                _gridSlots[slot] = _sessions[^1];
                RefreshLayout();
                RefreshSidebar();
            }
            return;
        }
        if (_gridSlots.Contains(null)) return; // còn ô trống → phải thả vào ô trống

        // Lưới đã đầy → mở rộng thêm (ưu tiên lưới vuông), máy mới vào ô trống đầu tiên.
        // Giữ nguyên chế độ: Tự động vẫn là Tự động; chỉ lưới thủ công mới đổi số Hàng × Cột.
        if (GrowGridForDrop(_sessions.Count, _isAutoGridMode, _gridRows, _gridColumns) is not { } grown) return; // đã tối đa
        if (!AddSessionCore(entry.Host, entry.Port, entry.Token, entry.Name, entry.TlsCertFingerprint, refresh: false)) return;
        if (!_isAutoGridMode) (_gridRows, _gridColumns) = grown;
        RefreshLayout(); // xếp lại ô theo số cột mới (máy cũ giữ hàng/cột), máy mới vào ô trống đầu tiên
        RefreshSidebar();
    }

    /// <summary>
    /// Kích thước lưới sau khi thả thêm 1 máy vào lưới đã đầy: Tự động → lưới tự động cho (số máy + 1);
    /// thủ công → mở rộng 1 bậc bằng <see cref="ExpandGrid"/>. Trả null nếu không mở rộng được (tối đa 10 × 10).
    /// </summary>
    internal static (int Rows, int Cols)? GrowGridForDrop(int sessionCount, bool isAuto, int customRows, int customCols)
    {
        var (rows, cols, _) = ComputeGridDimensions(sessionCount, isAuto, customRows, customCols);
        var (newRows, newCols) = isAuto ? ComputeAutoGrid(sessionCount + 1) : ExpandGrid(rows, cols);
        return newRows * newCols > rows * cols ? (newRows, newCols) : null;
    }

    /// <summary>
    /// Kích thước lưới sau khi mở rộng 1 bậc: ưu tiên thành lưới vuông (thêm vào chiều nhỏ hơn);
    /// đã vuông thì thêm 1 cột (mở theo hàng): 2×2 → 2×3 → 3×3 → 3×4 → 4×4... Tối đa 10 × 10.
    /// </summary>
    internal static (int Rows, int Cols) ExpandGrid(int rows, int cols)
    {
        const int max = 10;
        if (rows < cols && rows < max) return (rows + 1, cols);
        if (cols < max) return (rows, cols + 1);
        if (rows < max) return (rows + 1, cols);
        return (rows, cols);
    }

    /// <summary>Đổi số ô sang lưới <paramref name="newRows"/> × <paramref name="newCols"/>, giữ nguyên vị trí hàng/cột của từng máy.</summary>
    internal static void RemapSlots<T>(List<T?> slots, int oldCols, int newRows, int newCols) where T : class
    {
        var old = slots.ToList();
        slots.Clear();
        for (int i = 0; i < newRows * newCols; i++) slots.Add(null);
        for (int i = 0; i < old.Count; i++)
        {
            int r = i / oldCols, c = i % oldCols;
            if (r < newRows && c < newCols) slots[r * newCols + c] = old[i];
        }
    }

    private void ResetSlotBorders()
    {
        UpdateFocusedCellBorders();
        for (int i = 0; i < _gridSlotCells.Count && i < _gridSlots.Count; i++)
        {
            if (_gridSlots[i] is not null) continue;
            _gridSlotCells[i].BorderBrush = EmptySlotBorderBrush;
            _gridSlotCells[i].BorderThickness = UnfocusedBorderThickness;
        }
    }

    private static Border CreateEmptySlotCell() => new()
    {
        Background = SolidColorBrush.Parse("#0D0D16"),
        BorderBrush = EmptySlotBorderBrush,
        BorderThickness = UnfocusedBorderThickness,
        CornerRadius = new CornerRadius(6),
        Margin = new Thickness(4),
        Child = new TextBlock
        {
            Text = "Ô trống\nKéo máy từ danh sách bên phải vào đây",
            Foreground = SolidColorBrush.Parse("#585B70"),
            FontSize = 12,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8),
        }
    };

    /// <summary>
    /// Đồng bộ danh sách ô với các phiên đang mở: bỏ phiên đã đóng (ô thành trống), đủ <paramref name="capacity"/> ô,
    /// phiên nằm ngoài lưới (lưới vừa thu nhỏ) hoặc phiên mới → xếp vào ô trống đầu tiên. Giữ nguyên vị trí các phiên còn lại.
    /// </summary>
    internal static void SyncSlots<T>(List<T?> slots, IReadOnlyList<T> sessions, int capacity) where T : class
    {
        for (int i = 0; i < slots.Count; i++)
            if (slots[i] is { } s && !sessions.Contains(s)) slots[i] = null;

        var pending = new List<T>();
        for (int i = capacity; i < slots.Count; i++)
            if (slots[i] is { } s) pending.Add(s);
        if (slots.Count > capacity) slots.RemoveRange(capacity, slots.Count - capacity);
        while (slots.Count < capacity) slots.Add(null);

        foreach (var s in sessions)
            if (!slots.Contains(s) && !pending.Contains(s)) pending.Add(s);
        foreach (var s in pending)
        {
            int free = slots.IndexOf(null);
            if (free < 0) slots.Add(s); else slots[free] = s;
        }
    }

    /// <summary>Đưa <paramref name="item"/> sang ô <paramref name="slot"/>: ô trống → chuyển sang, ô có máy → đổi chỗ.</summary>
    internal static bool MoveSlot<T>(List<T?> slots, T item, int slot) where T : class
    {
        int from = slots.IndexOf(item);
        if (from < 0 || slot < 0 || slot >= slots.Count || from == slot) return false;
        (slots[from], slots[slot]) = (slots[slot], slots[from]);
        return true;
    }

    private void UpdateFocusedCellBorders()
    {
        foreach (var s in _sessions)
        {
            bool focused = ReferenceEquals(s, _focusedSession);
            s.ContainerCell.BorderBrush = focused ? FocusedBorderBrush : UnfocusedBorderBrush;
            s.ContainerCell.BorderThickness = focused ? FocusedBorderThickness : UnfocusedBorderThickness;
        }
    }

    private void SetAutoGridMode()
    {
        SetViewMode(isTab: false, isAuto: true, rows: _gridRows, cols: _gridColumns);
    }

    private void ApplyCustomGridDimensions()
    {
        string? rText = this.FindControl<KzTextBox>("PART_RowsInput")?.Text;
        string? cText = this.FindControl<KzTextBox>("PART_ColsInput")?.Text;

        int rows = ParseGridDimension(rText, fallback: 2);
        int cols = ParseGridDimension(cText, fallback: 2);

        SetViewMode(isTab: false, isAuto: false, rows: rows, cols: cols);
    }

    internal static int ParseGridDimension(string? text, int fallback = 2)
    {
        return int.TryParse(text?.Trim(), out int value) && value > 0
            ? Math.Clamp(value, 1, 10)
            : fallback;
    }

    private void OnCustomGridInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyCustomGridDimensions();
            e.Handled = true;
        }
    }

    private void SetViewMode(bool isTab, bool isAuto, int rows, int cols)
    {
        _isTabViewMode = isTab;
        _isAutoGridMode = isAuto;
        _gridRows = rows;
        _gridColumns = cols;

        RefreshLayout();
    }

    /// <summary>
    /// Lưới Tự động: lưới nhỏ nhất đủ chỗ cho <paramref name="count"/> máy, mở rộng dần theo <see cref="ExpandGrid"/>
    /// (1×1 → 1×2 → 2×2 → 2×3 → 3×3 → 3×4 → 4×4 ...). Quá 10 × 10 máy thì thêm hàng (cuộn dọc).
    /// </summary>
    internal static (int Rows, int Cols) ComputeAutoGrid(int count)
    {
        int rows = 1, cols = 1;
        while (rows * cols < count)
        {
            var (r, c) = ExpandGrid(rows, cols);
            if (r * c <= rows * cols) return ((count + cols - 1) / cols, cols);
            (rows, cols) = (r, c);
        }
        return (rows, cols);
    }

    internal static (int Rows, int Cols, bool AllowScroll) ComputeGridDimensions(
        int sessionCount, bool isAuto, int customRows, int customCols)
    {
        int rows, cols;
        if (isAuto)
        {
            (rows, cols) = ComputeAutoGrid(sessionCount);
        }
        else
        {
            cols = Math.Max(1, customCols);
            rows = Math.Max(Math.Max(1, customRows), (sessionCount + cols - 1) / cols);
        }

        return (rows, cols, rows > 3);
    }

    private void UpdateModeButtonStates(int effectiveRows, int effectiveCols)
    {
        if (this.FindControl<KzTextBox>("PART_RowsInput") is { } rBox)
            rBox.Text = effectiveRows.ToString();

        if (this.FindControl<KzTextBox>("PART_ColsInput") is { } cBox)
            cBox.Text = effectiveCols.ToString();

        if (this.FindControl<KzButton>("PART_BtnGridAuto") is { } btnAuto)
            btnAuto.Classes.Set("kz-primary", !_isTabViewMode && _isAutoGridMode);

        if (this.FindControl<KzButton>("PART_BtnGrid2x2") is { } btn2x2)
            btn2x2.Classes.Set("kz-primary", !_isTabViewMode && !_isAutoGridMode && _gridRows == 2 && _gridColumns == 2);

        if (this.FindControl<KzButton>("PART_BtnGrid3x3") is { } btn3x3)
            btn3x3.Classes.Set("kz-primary", !_isTabViewMode && !_isAutoGridMode && _gridRows == 3 && _gridColumns == 3);

        if (this.FindControl<KzButton>("PART_BtnTabView") is { } btnTab)
            btnTab.Classes.Set("kz-primary", _isTabViewMode);
    }

    private void ToggleSidebar()
    {
        _isSidebarVisible = !_isSidebarVisible;
        if (this.FindControl<Border>("PART_MachineSidebar") is { } sidebar)
            sidebar.IsVisible = _isSidebarVisible;
        if (this.FindControl<KzButton>("PART_BtnToggleSidebar") is { } btn)
            btn.Classes.Set("kz-primary", _isSidebarVisible);
        FocusActiveRemoteControl();
    }

    private void ToggleFullscreen()
    {
        _isFullscreen = !_isFullscreen;
        if (this.FindControl<Border>("PART_TopToolbar") is { } toolbar)
            toolbar.IsVisible = !_isFullscreen;
        if (this.FindControl<Border>("PART_FullscreenHint") is { } hint)
            hint.IsVisible = _isFullscreen;
        if (this.FindControl<KzButton>("PART_BtnFullscreen") is { } btnFullscreen)
            btnFullscreen.Classes.Set("kz-primary", _isFullscreen);

        WindowState = _isFullscreen ? WindowState.FullScreen : WindowState.Maximized;
        FocusActiveRemoteControl();
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11 && e.KeyModifiers == KeyModifiers.None)
        {
            ToggleFullscreen();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && _isFullscreen)
        {
            ToggleFullscreen();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.B && e.KeyModifiers == KeyModifiers.Control)
        {
            ToggleSidebar();
            e.Handled = true;
        }
    }

    private static void DetachControl(Control control)
    {
        if (control.Parent is Panel panel)
        {
            panel.Children.Remove(control);
        }
        else if (control.Parent is ContentControl cc)
        {
            cc.Content = null;
        }
        else if (control.Parent is ContentPresenter cp)
        {
            cp.Content = null;
        }
    }

    private void RefreshLayout()
    {
        if (this.FindControl<TextBlock>("PART_SessionCountText") is { } countText)
        {
            countText.Text = $"{_sessions.Count} máy";
        }

        if (this.FindControl<StackPanel>("PART_EmptyState") is { } emptyState)
        {
            emptyState.IsVisible = _sessions.Count == 0 && _isTabViewMode; // chế độ Lưới luôn hiện ô trống để kéo máy vào
        }

        var gridScroll = this.FindControl<ScrollViewer>("PART_GridScrollViewer");
        var tabControl = this.FindControl<TabControl>("PART_TabControl");
        var uniformGrid = this.FindControl<UniformGrid>("PART_UniformGrid");

        // Step 1: Detach all controls cleanly from previous containers (TabControl or UniformGrid)
        _suppressTabSelectionChanged = true;
        try
        {
            if (tabControl != null)
            {
                foreach (var item in tabControl.Items.OfType<TabItem>())
                {
                    item.Header = null;
                    item.Content = null;
                }
                tabControl.Items.Clear();
            }

            if (uniformGrid != null)
            {
                uniformGrid.Children.Clear();
            }

            foreach (var session in _sessions)
            {
                DetachControl(session.ContainerCell);
                session.TabItem = null;
                session.ZoomButton.IsVisible = !_isTabViewMode;
            }

            // Step 2: Show appropriate container
            if (gridScroll != null) gridScroll.IsVisible = !_isTabViewMode;
            if (tabControl != null) tabControl.IsVisible = _isTabViewMode && _sessions.Count > 0;

            int effectiveRows = _gridRows;
            int effectiveCols = _gridColumns;

            // Step 3: Populate Grid or Tab view
            if (!_isTabViewMode && uniformGrid != null)
            {
                bool allowScroll;
                (effectiveRows, effectiveCols, allowScroll) = ComputeGridDimensions(
                    _sessions.Count, _isAutoGridMode, _gridRows, _gridColumns);

                uniformGrid.Rows = effectiveRows;
                uniformGrid.Columns = effectiveCols;

                // Khi số hàng <= 3, tắt scroll dọc để UniformGrid co giãn khớp 100% viewport (không bị lệch nửa màn hình).
                if (gridScroll != null)
                {
                    gridScroll.VerticalScrollBarVisibility = allowScroll
                        ? ScrollBarVisibility.Auto
                        : ScrollBarVisibility.Disabled;
                }

                // Đủ Hàng × Cột ô; ô chưa có máy hiện ô trống để kéo máy vào.
                // Đổi số cột (VD Tự động 2×2 → 2×3) → xếp lại để từng máy giữ đúng hàng/cột thay vì bị dồn chỗ.
                if (_slotColumns > 0 && _slotColumns != effectiveCols)
                    RemapSlots(_gridSlots, _slotColumns, effectiveRows, effectiveCols);
                _slotColumns = effectiveCols;
                SyncSlots(_gridSlots, _sessions, effectiveRows * effectiveCols);
                _sessions.Sort((x, y) => _gridSlots.IndexOf(x).CompareTo(_gridSlots.IndexOf(y))); // Thẻ Tab theo đúng thứ tự ô
                _gridSlotCells.Clear();
                foreach (var slotSession in _gridSlots)
                {
                    var cell = slotSession?.ContainerCell ?? CreateEmptySlotCell();
                    cell.MinHeight = allowScroll ? 260 : 0;
                    uniformGrid.Children.Add(cell);
                    _gridSlotCells.Add(cell);
                }
            }
            else if (_isTabViewMode && tabControl != null)
            {
                foreach (var session in _sessions)
                {
                    var tabDot = new TextBlock
                    {
                        Text = "●",
                        FontSize = 10,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    tabDot.Bind(TextBlock.ForegroundProperty,
                        new Avalonia.Data.Binding(nameof(RemoteScreenViewModel.StatusBrush)) { Source = session.ViewModel });
                    tabDot.Bind(ToolTip.TipProperty,
                        new Avalonia.Data.Binding(nameof(RemoteScreenViewModel.StatusText)) { Source = session.ViewModel });

                    var tabTitle = new TextBlock
                    {
                        Text = session.Title,
                        FontSize = 12,
                        VerticalAlignment = VerticalAlignment.Center
                    };

                    var tabClose = new Button
                    {
                        Content = "✕",
                        Padding = new Thickness(4, 0),
                        FontSize = 11,
                        Cursor = new Cursor(StandardCursorType.Hand),
                        Focusable = false,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    tabClose.Classes.Add("cell-btn");
                    tabClose.Classes.Add("cell-close");
                    ToolTip.SetTip(tabClose, "Đóng thẻ này");
                    tabClose.Click += (_, e) =>
                    {
                        e.Handled = true;
                        RemoveSession(session);
                    };

                    var tabHeader = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 6,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children = { tabDot, tabTitle, tabClose }
                    };

                    var tabItem = new TabItem
                    {
                        Header = tabHeader,
                        Content = session.ContainerCell
                    };
                    session.TabItem = tabItem;
                    tabControl.Items.Add(tabItem);
                }

                if (_focusedSession?.TabItem != null)
                {
                    tabControl.SelectedItem = _focusedSession.TabItem;
                }
                else if (tabControl.Items.Count > 0)
                {
                    tabControl.SelectedIndex = 0;
                }
            }

            UpdateModeButtonStates(effectiveRows, effectiveCols);
            UpdateFocusedCellBorders();
            UpdateRenderPauseStates();
        }
        finally
        {
            _suppressTabSelectionChanged = false;
        }

        if (_sessions.Count > 0)
            FocusActiveRemoteControl();
    }

    private void SetSidebarFilter(SidebarFilter filter)
    {
        _sidebarFilter = filter;
        if (this.FindControl<KzButton>("PART_FilterAll") is { } btnAll)
            btnAll.Classes.Set("kz-primary", filter == SidebarFilter.All);
        if (this.FindControl<KzButton>("PART_FilterActive") is { } btnActive)
            btnActive.Classes.Set("kz-primary", filter == SidebarFilter.Active);
        if (this.FindControl<KzButton>("PART_FilterIdle") is { } btnIdle)
            btnIdle.Classes.Set("kz-primary", filter == SidebarFilter.Idle);

        RefreshSidebar();
        FocusActiveRemoteControl();
    }

    internal static bool MatchesSidebarFilter(
        string displayName, string host, bool isActive, SidebarFilter filter, string? query)
    {
        if (filter == SidebarFilter.Active && !isActive) return false;
        if (filter == SidebarFilter.Idle && isActive) return false;

        string trimmed = query?.Trim() ?? "";
        if (!string.IsNullOrEmpty(trimmed))
        {
            bool matchName = displayName.Contains(trimmed, StringComparison.OrdinalIgnoreCase);
            bool matchHost = host.Contains(trimmed, StringComparison.OrdinalIgnoreCase);
            if (!matchName && !matchHost) return false;
        }
        return true;
    }

    private void RefreshSidebar()
    {
        if (_isClosed) return;
        var listPanel = this.FindControl<StackPanel>("PART_SidebarList");
        if (listPanel == null) return;

        string query = this.FindControl<KzTextBox>("PART_SidebarSearch")?.Text?.Trim() ?? "";
        var storedProfiles = ComputerProfileStore.Instance.GetAll()
            .Where(p => !string.IsNullOrWhiteSpace(p.Host))
            .OrderBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var entries = new List<SidebarMachineEntry>();
        var matchedSessions = new HashSet<RemoteSessionItem>();

        foreach (var profile in storedProfiles)
        {
            var active = _sessions.FirstOrDefault(s =>
                s.Host.Equals(profile.Host, StringComparison.OrdinalIgnoreCase) && s.Port == profile.Port);

            if (active != null)
                matchedSessions.Add(active);

            entries.Add(new SidebarMachineEntry
            {
                Host = profile.Host,
                Port = profile.Port,
                Token = profile.Token,
                Name = profile.Name,
                DisplayName = profile.DisplayName,
                TlsCertFingerprint = profile.TlsCertFingerprint,
                ActiveSession = active
            });
        }

        // Bổ sung các session ad-hoc (không lưu trong ComputerProfileStore) nếu có.
        foreach (var session in _sessions)
        {
            if (matchedSessions.Contains(session)) continue;
            entries.Add(new SidebarMachineEntry
            {
                Host = session.Host,
                Port = session.Port,
                Token = session.Token,
                Name = session.Name,
                DisplayName = !string.IsNullOrWhiteSpace(session.Name) ? session.Name! : session.Host,
                TlsCertFingerprint = session.ExpectedFingerprint,
                ActiveSession = session
            });
        }

        if (this.FindControl<TextBlock>("PART_SidebarCountText") is { } sidebarCount)
        {
            sidebarCount.Text = $"{_sessions.Count}/{entries.Count} máy";
        }

        var filtered = entries.Where(entry =>
            MatchesSidebarFilter(entry.DisplayName, entry.Host, entry.ActiveSession != null, _sidebarFilter, query))
            .ToList();

        listPanel.Children.Clear();

        if (filtered.Count == 0)
        {
            listPanel.Children.Add(new TextBlock
            {
                Text = "Không có máy phù hợp bộ lọc.",
                Foreground = SolidColorBrush.Parse("#7F849C"),
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 20, 0, 0)
            });
            return;
        }

        foreach (var entry in filtered)
        {
            listPanel.Children.Add(BuildSidebarCard(entry));
        }
    }

    private Control BuildSidebarCard(SidebarMachineEntry entry)
    {
        var session = entry.ActiveSession;
        bool isFocused = session != null && ReferenceEquals(session, _focusedSession);

        string badgeText;
        string dotHex;
        string badgeBgHex;
        string badgeFgHex;

        if (session == null)
        {
            badgeText = "Chưa remote";
            dotHex = "#64748B";
            badgeBgHex = "#1E293B";
            badgeFgHex = "#94A3B8";
        }
        else if (session.ViewModel.IsStreaming)
        {
            badgeText = "Đang remote";
            dotHex = "#10B981";
            badgeBgHex = "#064E3B";
            badgeFgHex = "#6EE7B7";
        }
        else if (session.ViewModel.IsFaulted)
        {
            badgeText = "Mất kết nối";
            dotHex = "#EF4444";
            badgeBgHex = "#7F1D1D";
            badgeFgHex = "#FCA5A5";
        }
        else
        {
            badgeText = "Đang kết nối";
            dotHex = "#F59E0B";
            badgeBgHex = "#78350F";
            badgeFgHex = "#FDE68A";
        }

        var dot = new TextBlock
        {
            Text = "●",
            FontSize = 10,
            Foreground = SolidColorBrush.Parse(dotHex),
            VerticalAlignment = VerticalAlignment.Center
        };

        var nameText = new TextBlock
        {
            Text = entry.DisplayName,
            Foreground = Brushes.White,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        var hostText = new TextBlock
        {
            Text = $"{entry.Host}:{entry.Port}",
            Foreground = SolidColorBrush.Parse("#94A3B8"),
            FontSize = 11,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var badge = new Border
        {
            Background = SolidColorBrush.Parse(badgeBgHex),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(7, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = badgeText,
                Foreground = SolidColorBrush.Parse(badgeFgHex),
                FontSize = 10,
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            }
        };

        var actionBtn = new Button
        {
            Padding = new Thickness(8, 3),
            CornerRadius = new CornerRadius(5),
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Cursor = new Cursor(StandardCursorType.Hand),
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Center
        };
        actionBtn.Classes.Add("sidebar-action");

        if (session == null)
        {
            actionBtn.Content = "▶ Remote";
            actionBtn.Classes.Add("sidebar-btn-connect");
            ToolTip.SetTip(actionBtn, "Mở phiên điều khiển máy này");
            actionBtn.Click += (_, e) =>
            {
                e.Handled = true;
                AddSession(entry.Host, entry.Port, entry.Token, entry.Name, entry.TlsCertFingerprint);
            };
        }
        else if (session.ViewModel.IsFaulted)
        {
            actionBtn.Content = "↻ Thử lại";
            actionBtn.Classes.Add("sidebar-btn-retry");
            ToolTip.SetTip(actionBtn, "Kết nối lại máy này");
            actionBtn.Click += (_, e) =>
            {
                e.Handled = true;
                ReconnectSession(session);
            };
        }
        else
        {
            actionBtn.Content = "■ Ngắt";
            actionBtn.Classes.Add("sidebar-btn-stop");
            ToolTip.SetTip(actionBtn, "Đóng phiên remote máy này");
            actionBtn.Click += (_, e) =>
            {
                e.Handled = true;
                RemoveSession(session);
            };
        }

        var topRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*")
        };
        dot.Margin = new Thickness(0, 0, 6, 0);
        Grid.SetColumn(dot, 0);
        Grid.SetColumn(nameText, 1);
        topRow.Children.Add(dot);
        topRow.Children.Add(nameText);

        var bottomRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(0, 6, 0, 0)
        };
        badge.HorizontalAlignment = HorizontalAlignment.Left;
        Grid.SetColumn(badge, 0);
        Grid.SetColumn(actionBtn, 1);
        bottomRow.Children.Add(badge);
        bottomRow.Children.Add(actionBtn);

        var card = new Border
        {
            Background = SolidColorBrush.Parse(isFocused ? "#24243A" : "#1E1E2E"),
            BorderBrush = isFocused ? FocusedBorderBrush : SolidColorBrush.Parse("#313244"),
            BorderThickness = new Thickness(isFocused ? 1.5 : 1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8),
            Cursor = session != null ? new Cursor(StandardCursorType.Hand) : Cursor.Default,
            Child = new StackPanel
            {
                Spacing = 2,
                Children = { topRow, hostText, bottomRow }
            }
        };

        if (session != null)
        {
            card.PointerPressed += (_, _) => FocusSession(session);
        }
        // Kéo thẻ vào ô trên lưới: máy chưa remote → mở tại ô đó; máy đang remote → chuyển khung sang ô đó.
        card.PointerPressed += (_, e) => BeginPendingDrag(null, entry, e);
        ToolTip.SetTip(card, session != null ? "Kéo vào ô khác trên lưới để chuyển chỗ" : "Kéo vào ô trống trên lưới để remote");

        return card;
    }

    /// <summary>
    /// Q19: session ở tab ẩn vẫn nhận frame TCP nhưng KHÔNG decode JPEG + alloc
    /// WriteableBitmap (SkiaSharp decode full-rate × N session rất tốn CPU/GC).
    /// Grid mode: mọi cell đều hiển thị → không pause session nào.
    /// </summary>
    private void UpdateRenderPauseStates()
    {
        var tabControl = this.FindControl<TabControl>("PART_TabControl");
        var selected = tabControl?.SelectedItem as TabItem;

        foreach (var session in _sessions)
        {
            session.ViewModel.IsRenderPaused =
                _isTabViewMode && selected != null && !ReferenceEquals(session.TabItem, selected);
        }
    }

    private async void OnAddSessionClick(object? sender, RoutedEventArgs e)
    {
        // A6: KHÔNG mở ConnectionEntryWindow bằng ShowDialog — dùng SessionPickerWindow chuyên dụng.
        var picker = new SessionPickerWindow(_sessions.Select(s => s.Host));
        var picked = await picker.ShowDialog<List<ComputerProfile>?>(this);
        if (picked is { Count: > 0 })
        {
            AddSessions(picked);
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _isClosed = true;
        Activated -= OnWindowActivated;
        CloseAllSessions();
    }
}
