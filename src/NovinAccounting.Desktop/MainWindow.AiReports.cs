using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Desktop.Dialogs;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop;

public partial class MainWindow
{
    private static readonly SolidColorBrush AiBlue = new(Color.FromRgb(0x17, 0x6F, 0x9F));
    private static readonly SolidColorBrush AiTeal = new(Color.FromRgb(0x0D, 0x94, 0x88));
    private static readonly SolidColorBrush AiTealSoft = new(Color.FromRgb(0xE6, 0xF7, 0xF5));
    private static readonly SolidColorBrush AiBg = new(Color.FromRgb(0xF3, 0xF6, 0xFA));
    private static readonly SolidColorBrush AiBorder = new(Color.FromRgb(0xD5, 0xDF, 0xE8));
    private static readonly SolidColorBrush AiMuted = new(Color.FromRgb(0x52, 0x63, 0x77));
    private static readonly SolidColorBrush AiGreenBg = new(Color.FromRgb(0xE8, 0xF7, 0xEE));
    private static readonly SolidColorBrush AiGreenFg = new(Color.FromRgb(0x14, 0x7A, 0x3D));
    private static readonly SolidColorBrush AiAmberBg = new(Color.FromRgb(0xFF, 0xF7, 0xE6));
    private static readonly SolidColorBrush AiAmberFg = new(Color.FromRgb(0x9A, 0x5B, 0x00));
    private static readonly SolidColorBrush AiRedBg = new(Color.FromRgb(0xFD, 0xEC, 0xEC));
    private static readonly SolidColorBrush AiRedFg = new(Color.FromRgb(0xB4, 0x23, 0x18));

    private AIReportingService? _aiReportingService;
    private AIReportingService AiService => _aiReportingService ??= new AIReportingService(App.DatabasePath);

    private bool _aiUiBuilt;
    private AiReportType _aiSelectedType = AiReportType.DailySmart;
    private AiDatePreset _aiSelectedPreset = AiDatePreset.Today;
    private AiGeneratedReport? _aiLastReport;

    private ComboBox? _aiFyCombo;
    private TextBlock? _aiLastGenText;
    private Border? _aiStatusBadge;
    private TextBlock? _aiStatusText;
    private UniformGrid? _aiCardsGrid;
    private WrapPanel? _aiPresetPanel;
    private StackPanel? _aiCustomDatePanel;
    private TextBox? _aiFromBox;
    private TextBox? _aiToBox;
    private Button? _aiGenerateBtn;
    private Button? _aiCancelBtn;
    private ProgressBar? _aiProgress;
    private TextBlock? _aiProgressLabel;
    private StackPanel? _aiOutputHost;
    private CancellationTokenSource? _aiRunCts;

    private async void OnTopNavAiReportsClick(object sender, RoutedEventArgs e)
    {
        EnsureAiReportsUiBuilt();
        await SwitchToTopNavAsync(
            TopNavSection.AiReports,
            "دستیار هوشمند گزارش‌های مالی نوین",
            PanelAiReports,
            LoadAiReportsPanelAsync);
    }

    private void UpdateAiReportsTopNavButton(bool isActive)
    {
        if (TopNavAiReports is null) return;
        TopNavAiReports.Background = isActive ? AiTeal : Brushes.Transparent;
        TopNavAiReports.Foreground = Brushes.White;
        TopNavAiReports.FontWeight = isActive ? FontWeights.Bold : FontWeights.SemiBold;
    }

    private void EnsureAiReportsUiBuilt()
    {
        if (_aiUiBuilt || PanelAiReports is null) return;
        _aiUiBuilt = true;

        PanelAiReports.Children.Clear();
        PanelAiReports.Background = AiBg;

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(16, 12, 16, 20),
        };
        var root = new StackPanel();

        // ─── Section 1: Header (Title, FY selector, Last report, AI status) ───
        var headerCard = new Border
        {
            Background = Brushes.White,
            BorderBrush = AiBorder,
            BorderThickness = new Thickness(1, 1, 4, 1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(16, 14, 16, 14),
            Margin = new Thickness(0, 0, 0, 12),
        };
        headerCard.BorderBrush = AiBlue;

        var hdrGrid = new Grid();
        hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        titleRow.Children.Add(new TextBlock
        {
            Text = "\uE9D9",
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 20,
            Foreground = AiTeal,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
        titleRow.Children.Add(new TextBlock
        {
            Text = "دستیار هوشمند گزارش‌های مالی نوین",
            FontSize = 17,
            FontWeight = FontWeights.Bold,
            Foreground = AiBlue,
            VerticalAlignment = VerticalAlignment.Center,
        });
        titleStack.Children.Add(titleRow);
        titleStack.Children.Add(new TextBlock
        {
            Text = "تولید گزارش‌های مدیریتی و مالی مستند از داده‌های واقعی SQLite (بدون چت آزاد، بدون تغییر یا نوشتن در دیتابیس حسابداری).",
            FontSize = 11.4,
            Foreground = AiMuted,
            Margin = new Thickness(0, 4, 0, 6),
        });

        var metaRow = new WrapPanel();
        _aiStatusBadge = new Border
        {
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 8, 0),
        };
        _aiStatusText = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold };
        _aiStatusBadge.Child = _aiStatusText;
        metaRow.Children.Add(_aiStatusBadge);

        _aiLastGenText = new TextBlock
        {
            FontSize = 11,
            Foreground = AiMuted,
            VerticalAlignment = VerticalAlignment.Center,
            Text = "آخرین گزارش: —",
        };
        metaRow.Children.Add(_aiLastGenText);
        titleStack.Children.Add(metaRow);
        Grid.SetColumn(titleStack, 0);
        hdrGrid.Children.Add(titleStack);

        var controlsStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        controlsStack.Children.Add(new TextBlock
        {
            Text = "سال مالی:",
            FontWeight = FontWeights.SemiBold,
            Foreground = AiMuted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
        });
        _aiFyCombo = new ComboBox
        {
            MinWidth = 170,
            MinHeight = 30,
            DisplayMemberPath = "Label",
            Margin = new Thickness(0, 0, 8, 0),
        };
        _aiFyCombo.SelectionChanged += (_, _) => RefreshAiLastReportTimestamp();
        controlsStack.Children.Add(_aiFyCombo);

        var histBtn = new Button
        {
            Content = "تاریخچه نسخه‌ها",
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(0, 0, 6, 0),
            Style = BankUiUtil.TryStyle("SecondaryButton"),
        };
        histBtn.Click += OnAiHistoryClick;
        controlsStack.Children.Add(histBtn);

        var cfgBtn = new Button
        {
            Content = "کاتالوگ ۲۲ تحلیل‌گر",
            Padding = new Thickness(12, 5, 12, 5),
            Style = BankUiUtil.TryStyle("SecondaryButton"),
        };
        cfgBtn.Click += OnAiSettingsClick;
        controlsStack.Children.Add(cfgBtn);

        Grid.SetColumn(controlsStack, 1);
        hdrGrid.Children.Add(controlsStack);
        headerCard.Child = hdrGrid;
        root.Children.Add(headerCard);

        // ─── Section 2: 8 Predefined Report Selection Cards (NO chat input!) ───
        root.Children.Add(new TextBlock
        {
            Text = "۱. انتخاب نوع گزارش هوشمند",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = AiBlue,
            Margin = new Thickness(2, 0, 2, 6),
        });

        _aiCardsGrid = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 12) };
        root.Children.Add(_aiCardsGrid);

        // ─── Section 3 & 4: Date Range Filter Bar + Generate Button ───
        var filterCard = new Border
        {
            Background = Brushes.White,
            BorderBrush = AiBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 12),
        };
        var fGrid = new Grid();
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var leftFilter = new StackPanel();
        leftFilter.Children.Add(new TextBlock
        {
            Text = "۲. بازه زمانی گزارش",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = AiBlue,
            Margin = new Thickness(0, 0, 0, 6),
        });
        _aiPresetPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        leftFilter.Children.Add(_aiPresetPanel);

        _aiCustomDatePanel = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0) };
        _aiCustomDatePanel.Children.Add(new TextBlock { Text = "از تاریخ (شمسی):", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), FontSize = 11.4 });
        _aiFromBox = new TextBox { Width = 115, MinHeight = 28, Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(0, 0, 14, 0) };
        _aiCustomDatePanel.Children.Add(_aiFromBox);
        _aiCustomDatePanel.Children.Add(new TextBlock { Text = "تا تاریخ (شمسی):", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), FontSize = 11.4 });
        _aiToBox = new TextBox { Width = 115, MinHeight = 28, Padding = new Thickness(6, 2, 6, 2) };
        _aiCustomDatePanel.Children.Add(_aiToBox);
        leftFilter.Children.Add(_aiCustomDatePanel);
        Grid.SetColumn(leftFilter, 0);
        fGrid.Children.Add(leftFilter);

        var genStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        _aiCancelBtn = new Button
        {
            Content = "لغو عملیات",
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 8, 0),
            Padding = new Thickness(14, 10, 14, 10),
            Style = BankUiUtil.TryStyle("SecondaryButton"),
        };
        _aiCancelBtn.Click += (_, _) => _aiRunCts?.Cancel();
        genStack.Children.Add(_aiCancelBtn);

        _aiGenerateBtn = new Button
        {
            Content = "تولید گزارش هوشمند",
            Background = AiTeal,
            Foreground = Brushes.White,
            FontWeight = FontWeights.Bold,
            FontSize = 13,
            Padding = new Thickness(24, 10, 24, 10),
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand,
        };
        _aiGenerateBtn.Click += OnAiGenerateReportClick;
        genStack.Children.Add(_aiGenerateBtn);
        Grid.SetColumn(genStack, 1);
        fGrid.Children.Add(genStack);
        filterCard.Child = fGrid;
        root.Children.Add(filterCard);

        var progStack = new StackPanel { Margin = new Thickness(0, -6, 0, 10) };
        _aiProgressLabel = new TextBlock
        {
            FontSize = 11.4,
            FontWeight = FontWeights.SemiBold,
            Foreground = AiTeal,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(2, 0, 2, 4),
        };
        progStack.Children.Add(_aiProgressLabel);
        _aiProgress = new ProgressBar
        {
            Height = 5,
            IsIndeterminate = false,
            Minimum = 0,
            Maximum = 1,
            Visibility = Visibility.Collapsed,
            Foreground = AiTeal,
            Background = AiBorder,
            BorderThickness = new Thickness(0),
        };
        progStack.Children.Add(_aiProgress);
        root.Children.Add(progStack);

        // ─── Section 5: Report Output Dashboard ───
        _aiOutputHost = new StackPanel();
        root.Children.Add(_aiOutputHost);

        scroll.Content = root;
        PanelAiReports.Children.Add(scroll);

        var todayInput = BankUiUtil.ToJalaliInput(DateTime.Now);
        _aiFromBox.Text = todayInput;
        _aiToBox.Text = todayInput;

        RenderAiReportCards();
        RenderAiDatePresets();
        RenderAiEmptyPlaceholder();
    }

    private async Task LoadAiReportsPanelAsync()
    {
        EnsureAiReportsUiBuilt();
        var years = await RunDbAsync(() => FyMgmtService.GetSummaries());
        if (years is not null && _aiFyCombo is not null)
        {
            var prevId = (_aiFyCombo.SelectedItem as FiscalYearHeaderOption)?.Id ?? _fiscalYear?.Id;
            var opts = years.Select(y => new FiscalYearHeaderOption
            {
                Id = y.Id,
                Title = y.Title,
                IsClosed = y.IsClosed,
                IsDefault = y.IsDefault,
                Label = $"{y.Title} ({y.StatusLabel})",
            }).ToList();
            _aiFyCombo.ItemsSource = opts;
            _aiFyCombo.SelectedItem = opts.FirstOrDefault(o => o.Id == prevId) ?? opts.FirstOrDefault();
        }

        RefreshAiConnectionBadge();
        RefreshAiLastReportTimestamp();
    }

    private void RefreshAiConnectionBadge()
    {
        if (_aiStatusBadge is null || _aiStatusText is null) return;
        _aiStatusBadge.Background = AiTealSoft;
        _aiStatusText.Foreground = AiTeal;
        _aiStatusText.Text = "● موتور تحلیل قانون‌محور داخلی آماده (۲۲ تحلیل‌گر — ۱۰۰٪ آفلاین، بدون LLM و بدون API)";
    }

    private void RefreshAiLastReportTimestamp()
    {
        if (_aiLastGenText is null) return;
        var fyId = (_aiFyCombo?.SelectedItem as FiscalYearHeaderOption)?.Id ?? _fiscalYear?.Id;
        var last = AiService.HistoryStore.GetLastGeneratedAtUtc(fyId);
        _aiLastGenText.Text = last.HasValue
            ? $"آخرین گزارش ذخیره‌شده: {FyUi.JalaliDateTime(last)}"
            : "آخرین گزارش ذخیره‌شده: هنوز گزارشی تولید نشده";
    }

    private void RenderAiReportCards()
    {
        if (_aiCardsGrid is null) return;
        _aiCardsGrid.Children.Clear();

        foreach (var entry in AiReportCatalog.Entries)
        {
            var isSelected = entry.Type == _aiSelectedType;
            var card = new Border
            {
                Background = isSelected ? AiTealSoft : Brushes.White,
                BorderBrush = isSelected ? AiTeal : AiBorder,
                BorderThickness = new Thickness(isSelected ? 2 : 1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 8, 8),
                Cursor = System.Windows.Input.Cursors.Hand,
                Tag = entry.Type,
            };

            var sp = new StackPanel();
            var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            top.Children.Add(new TextBlock
            {
                Text = entry.IconGlyph,
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 15,
                Foreground = isSelected ? AiTeal : AiBlue,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
            top.Children.Add(new TextBlock
            {
                Text = entry.Title,
                FontSize = 12.6,
                FontWeight = FontWeights.Bold,
                Foreground = isSelected ? AiTeal : AiBlue,
                VerticalAlignment = VerticalAlignment.Center,
            });
            sp.Children.Add(top);
            sp.Children.Add(new TextBlock
            {
                Text = entry.ShortDescription,
                FontSize = 10.6,
                Foreground = AiMuted,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 16,
            });
            card.Child = sp;
            card.MouseLeftButtonUp += (_, _) =>
            {
                _aiSelectedType = entry.Type;
                _aiSelectedPreset = entry.DefaultPreset;
                RenderAiReportCards();
                RenderAiDatePresets();
            };
            _aiCardsGrid.Children.Add(card);
        }
    }

    private void RenderAiDatePresets()
    {
        if (_aiPresetPanel is null || _aiCustomDatePanel is null) return;
        _aiPresetPanel.Children.Clear();
        var entry = AiReportCatalog.GetEntry(_aiSelectedType);
        if (!entry.AllowedPresets.Contains(_aiSelectedPreset))
            _aiSelectedPreset = entry.DefaultPreset;

        foreach (var preset in entry.AllowedPresets)
        {
            var active = preset == _aiSelectedPreset;
            var btn = new Button
            {
                Content = AiReportCatalog.GetPresetLabel(preset),
                Margin = new Thickness(0, 0, 6, 4),
                Padding = new Thickness(12, 5, 12, 5),
                Background = active ? AiBlue : AiBg,
                Foreground = active ? Brushes.White : AiMuted,
                BorderBrush = active ? AiBlue : AiBorder,
                BorderThickness = new Thickness(1),
                FontWeight = active ? FontWeights.Bold : FontWeights.Normal,
                Cursor = System.Windows.Input.Cursors.Hand,
            };
            btn.Click += (_, _) =>
            {
                _aiSelectedPreset = preset;
                RenderAiDatePresets();
            };
            _aiPresetPanel.Children.Add(btn);
        }

        _aiCustomDatePanel.Visibility = _aiSelectedPreset == AiDatePreset.CustomRange
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void RenderAiEmptyPlaceholder()
    {
        if (_aiOutputHost is null) return;
        _aiOutputHost.Children.Clear();
        _aiOutputHost.Children.Add(new Border
        {
            Background = Brushes.White,
            BorderBrush = AiBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(24),
            Child = new TextBlock
            {
                Text = "یک گزارش را از کارت‌های بالا انتخاب کنید، بازه زمانی و سال مالی را مشخص نمایید و روی «تولید گزارش هوشمند» کلیک کنید.",
                FontSize = 12.6,
                Foreground = AiMuted,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
            },
        });
    }

    private async void OnAiGenerateReportClick(object sender, RoutedEventArgs e)
    {
        var fyId = (_aiFyCombo?.SelectedItem as FiscalYearHeaderOption)?.Id ?? _fiscalYear?.Id ?? 0;
        if (fyId <= 0)
        {
            ShowError("ابتدا یک سال مالی معتبر انتخاب کنید.");
            return;
        }

        DateTime? customFrom = null;
        DateTime? customTo = null;
        if (_aiSelectedPreset == AiDatePreset.CustomRange)
        {
            customFrom = BankUiUtil.ParseJalaliDate(_aiFromBox?.Text);
            customTo = BankUiUtil.ParseJalaliDate(_aiToBox?.Text);
            if (!customFrom.HasValue || !customTo.HasValue)
            {
                ShowError("لطفاً تاریخ شروع و پایان شمسی معتبر وارد کنید (مثال: 1405/01/01).");
                return;
            }
        }

        if (_aiGenerateBtn is not null) _aiGenerateBtn.IsEnabled = false;
        if (_aiCancelBtn is not null) _aiCancelBtn.Visibility = Visibility.Visible;
        if (_aiProgress is not null)
        {
            _aiProgress.Visibility = Visibility.Visible;
            _aiProgress.Value = 0.08;
        }
        if (_aiProgressLabel is not null)
        {
            _aiProgressLabel.Visibility = Visibility.Visible;
            _aiProgressLabel.Foreground = AiTeal;
            _aiProgressLabel.Text = "در حال اجرای موتور تحلیل قانون‌محور...";
        }

        _aiRunCts?.Cancel();
        _aiRunCts = new CancellationTokenSource();

        var progress = new Progress<AiProgressReport>(s =>
        {
            if (_aiProgressLabel is not null)
            {
                _aiProgressLabel.Text = s.Message;
                _aiProgressLabel.Foreground = s.Stage == AiProgressStage.Completed ? AiGreenFg : AiTeal;
            }
            if (_aiProgress is not null)
                _aiProgress.Value = s.ProgressRatio;
        });

        try
        {
            var req = new AiReportRequest(
                ReportType: _aiSelectedType,
                FiscalYearId: fyId,
                DatePreset: _aiSelectedPreset,
                CustomFrom: customFrom,
                CustomTo: customTo,
                SaveToHistory: true,
                Username: App.CurrentUsername);

            var report = await AiService.GenerateReportAsync(req, DateTime.Now, progress, _aiRunCts.Token);
            _aiLastReport = report;
            RenderAiReportOutput(report);
            RefreshAiLastReportTimestamp();
            RefreshAiConnectionBadge();
        }
        catch (OperationCanceledException)
        {
            if (_aiProgressLabel is not null)
            {
                _aiProgressLabel.Foreground = AiAmberFg;
                _aiProgressLabel.Text = "عملیات تولید گزارش لغو شد.";
            }
        }
        catch (Exception ex)
        {
            ShowError($"خطا در تولید گزارش هوشمند: {ex.Message}");
        }
        finally
        {
            if (_aiGenerateBtn is not null) _aiGenerateBtn.IsEnabled = true;
            if (_aiCancelBtn is not null) _aiCancelBtn.Visibility = Visibility.Collapsed;
            if (_aiProgress is not null) _aiProgress.Visibility = Visibility.Collapsed;
            if (_aiProgressLabel is not null && _aiProgressLabel.Text == "گزارش آماده شد")
                _aiProgressLabel.Foreground = AiGreenFg;
            else if (_aiProgressLabel is not null && string.IsNullOrWhiteSpace(_aiProgressLabel.Text))
                _aiProgressLabel.Visibility = Visibility.Collapsed;
        }
    }

    private void RenderAiReportOutput(AiGeneratedReport report)
    {
        if (_aiOutputHost is null) return;
        _aiOutputHost.Children.Clear();
        var snap = report.Snapshot;

        // ── Incomplete / Insufficient Data Banner + Action Guides ──
        if (snap.DataCompleteness != AiDataCompleteness.Complete || snap.MissingData.Count > 0)
        {
            var isInsuff = snap.DataCompleteness == AiDataCompleteness.Insufficient;
            var missBorder = new Border
            {
                Background = isInsuff ? AiRedBg : AiAmberBg,
                BorderBrush = isInsuff ? AiRedFg : AiAmberFg,
                BorderThickness = new Thickness(1, 1, 4, 1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 12),
            };
            var msp = new StackPanel();
            msp.Children.Add(new TextBlock
            {
                Text = isInsuff
                    ? "اطلاعات کافی برای تکمیل گزارش وجود ندارد"
                    : "گزارش جزئی است — برخی دسته‌های اطلاعاتی ناقص هستند",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = isInsuff ? AiRedFg : AiAmberFg,
                Margin = new Thickness(0, 0, 0, 6),
            });
            foreach (var m in snap.MissingData)
            {
                msp.Children.Add(new TextBlock
                {
                    Text = $"• {m.Category}: {m.Message}",
                    FontSize = 11.8,
                    Foreground = isInsuff ? AiRedFg : AiAmberFg,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 2),
                });
            }

            if (snap.ActionGuides.Count > 0)
            {
                msp.Children.Add(new TextBlock
                {
                    Text = "برای تکمیل این گزارش چه کارهایی باید انجام دهید؟",
                    FontSize = 12.2,
                    FontWeight = FontWeights.Bold,
                    Foreground = AiBlue,
                    Margin = new Thickness(0, 10, 0, 6),
                });
                var guidesWrap = new WrapPanel();
                foreach (var g in snap.ActionGuides)
                {
                    var gCard = new Border
                    {
                        Background = Brushes.White,
                        BorderBrush = AiBorder,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(10, 8, 10, 8),
                        Margin = new Thickness(0, 0, 8, 6),
                        MaxWidth = 285,
                    };
                    var gsp = new StackPanel();
                    gsp.Children.Add(new TextBlock { Text = g.Title, FontWeight = FontWeights.Bold, FontSize = 11.6, Foreground = AiBlue });
                    gsp.Children.Add(new TextBlock { Text = g.Description, FontSize = 10.8, Foreground = AiMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 6) });
                    if (g.Target != AiNavigationTarget.None)
                    {
                        var navBtn = new Button
                        {
                            Content = g.ButtonLabel,
                            Padding = new Thickness(10, 4, 10, 4),
                            Background = AiTeal,
                            Foreground = Brushes.White,
                            BorderThickness = new Thickness(0),
                            HorizontalAlignment = HorizontalAlignment.Right,
                            Cursor = System.Windows.Input.Cursors.Hand,
                        };
                        var target = g.Target;
                        navBtn.Click += async (_, _) => await NavigateFromAiGuideAsync(target);
                        gsp.Children.Add(navBtn);
                    }
                    gCard.Child = gsp;
                    guidesWrap.Children.Add(gCard);
                }
                msp.Children.Add(guidesWrap);
            }

            missBorder.Child = msp;
            _aiOutputHost.Children.Add(missBorder);
        }

        // ── Executive Summary + Toolbar (Print / JSON / CSV) ──
        var sumCard = new Border
        {
            Background = Brushes.White,
            BorderBrush = AiBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(16, 14, 16, 14),
            Margin = new Thickness(0, 0, 0, 12),
        };
        var sumStack = new StackPanel();
        var sumTop = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        sumTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sumTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var sumTitleSp = new StackPanel();
        sumTitleSp.Children.Add(new TextBlock
        {
            Text = $"خلاصه مدیریتی — {snap.ReportTitle} ({snap.PeriodLabelJalali})",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = AiBlue,
        });
        sumTitleSp.Children.Add(new TextBlock
        {
            Text = $"{report.AnalysisModeLabel}   |   نسخه {PersianNumberHelper.ToPersianDigits(report.Version.ToString())}",
            FontSize = 10.8,
            Foreground = report.AnalysisMode == AiAnalysisMode.RuleBasedOffline ? AiGreenFg : AiTeal,
            Margin = new Thickness(0, 2, 0, 0),
        });
        Grid.SetColumn(sumTitleSp, 0);
        sumTop.Children.Add(sumTitleSp);

        var exportRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var printBtn = new Button { Content = "چاپ / PDF", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
        printBtn.Click += OnAiPrintClick;
        var csvBtn = new Button { Content = "خروجی CSV", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0), Style = BankUiUtil.TryStyle("SecondaryButton") };
        csvBtn.Click += (_, _) =>
        {
            var path = AiReportPrintHelper.ExportCsv(this, report);
            if (path is not null) ShowInfo($"فایل CSV با موفقیت ذخیره شد:\n{path}");
        };
        var jsonBtn = new Button { Content = "خروجی JSON", Padding = new Thickness(10, 4, 10, 4), Style = BankUiUtil.TryStyle("SecondaryButton") };
        jsonBtn.Click += (_, _) =>
        {
            var path = AiReportPrintHelper.ExportJson(this, report);
            if (path is not null) ShowInfo($"فایل JSON با موفقیت ذخیره شد:\n{path}");
        };
        exportRow.Children.Add(printBtn);
        exportRow.Children.Add(csvBtn);
        exportRow.Children.Add(jsonBtn);
        Grid.SetColumn(exportRow, 1);
        sumTop.Children.Add(exportRow);
        sumStack.Children.Add(sumTop);

        sumStack.Children.Add(new TextBlock
        {
            Text = report.ExecutiveSummary,
            FontSize = 12.6,
            LineHeight = 22,
            TextWrapping = TextWrapping.Wrap,
        });
        sumCard.Child = sumStack;
        _aiOutputHost.Children.Add(sumCard);

        // ── KPI Cards Grid ──
        if (snap.KpiCards.Count > 0)
        {
            var kpiGrid = new UniformGrid { Columns = Math.Min(4, snap.KpiCards.Count), Margin = new Thickness(0, 0, 0, 12) };
            foreach (var k in snap.KpiCards)
            {
                var accent = k.Tone switch
                {
                    "positive" => AiGreenFg,
                    "warning" => AiAmberFg,
                    "danger" => AiRedFg,
                    "primary" => AiTeal,
                    _ => AiBlue,
                };
                var kCard = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = AiBorder,
                    BorderThickness = new Thickness(1, 3, 1, 1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(12, 10, 12, 10),
                    Margin = new Thickness(0, 0, 8, 8),
                };
                kCard.BorderBrush = accent;
                var ksp = new StackPanel();
                ksp.Children.Add(new TextBlock { Text = k.Label, FontSize = 11.2, Foreground = AiMuted, Margin = new Thickness(0, 0, 0, 3) });
                ksp.Children.Add(new TextBlock { Text = k.ValueText, FontSize = 14.5, FontWeight = FontWeights.Bold, Foreground = accent, TextWrapping = TextWrapping.Wrap });
                if (!string.IsNullOrWhiteSpace(k.SubText))
                    ksp.Children.Add(new TextBlock { Text = k.SubText, FontSize = 10.4, Foreground = AiMuted, Margin = new Thickness(0, 2, 0, 0) });
                kCard.Child = ksp;
                kpiGrid.Children.Add(kCard);
            }
            _aiOutputHost.Children.Add(kpiGrid);
        }

        // ── Native Vector Charts ──
        foreach (var ch in snap.Charts)
        {
            if (ch.Points.Count == 0) continue;
            _aiOutputHost.Children.Add(BuildAiChartCard(ch));
        }

        // ── Narrative Insight Cards ──
        var insightsGrid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 12) };
        if (report.KeyHighlights.Count > 0) insightsGrid.Children.Add(BuildListCard("نکات کلیدی", report.KeyHighlights, AiBlue));
        if (report.PositivePoints.Count > 0) insightsGrid.Children.Add(BuildListCard("نکات مثبت", report.PositivePoints, AiGreenFg));
        if (report.Warnings.Count > 0) insightsGrid.Children.Add(BuildListCard("هشدارها", report.Warnings, AiAmberFg));
        if (report.UnusualActivities.Count > 0) insightsGrid.Children.Add(BuildListCard("موارد غیرعادی", report.UnusualActivities, AiRedFg));
        if (report.Recommendations.Count > 0) insightsGrid.Children.Add(BuildListCard("پیشنهادهای مدیریتی", report.Recommendations, AiTeal));
        if (insightsGrid.Children.Count > 0)
            _aiOutputHost.Children.Add(insightsGrid);

        // ── Rule-Based Analyzers Breakdown ──
        if (report.AnalyzerResults is { Count: > 0 })
        {
            _aiOutputHost.Children.Add(new TextBlock
            {
                Text = $"تحلیل‌گرهای اجراشده ({PersianNumberHelper.ToPersianDigits(report.AnalyzerResults.Count.ToString())} مورد)",
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = AiBlue,
                Margin = new Thickness(2, 4, 2, 6),
            });

            foreach (var ar in report.AnalyzerResults)
            {
                var (pillBg, pillFg) = ar.Status switch
                {
                    AnalyzerStatus.Complete => (AiGreenBg, AiGreenFg),
                    AnalyzerStatus.Partial => (AiAmberBg, AiAmberFg),
                    AnalyzerStatus.Insufficient => (AiRedBg, AiRedFg),
                    _ => (AiBg, AiMuted),
                };

                var aCard = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = AiBorder,
                    BorderThickness = new Thickness(1, 1, 3, 1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 0, 0, 8),
                };
                aCard.BorderBrush = pillFg;
                var asp = new StackPanel();
                var aHead = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
                aHead.Children.Add(new TextBlock
                {
                    Text = $"{ar.AnalyzerTitle} ({AnalyzerRegistry.GetKindLabel(ar.Kind)})",
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = AiBlue,
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                });
                aHead.Children.Add(new Border
                {
                    Background = pillBg,
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(7, 2, 7, 2),
                    Child = new TextBlock
                    {
                        Text = AnalyzerRegistry.GetStatusLabel(ar.Status),
                        FontSize = 10.2,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = pillFg,
                    },
                });
                asp.Children.Add(aHead);
                asp.Children.Add(new TextBlock { Text = ar.Summary, FontSize = 11.4, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 3) });
                if (!string.IsNullOrWhiteSpace(ar.UnavailableReason))
                    asp.Children.Add(new TextBlock { Text = $"دلیل عدم اجرا: {ar.UnavailableReason}", FontSize = 10.8, Foreground = AiMuted, TextWrapping = TextWrapping.Wrap });
                foreach (var d in ar.Details.Take(6))
                    asp.Children.Add(new TextBlock { Text = $"• {d}", FontSize = 10.8, Foreground = AiMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) });
                aCard.Child = asp;
                _aiOutputHost.Children.Add(aCard);
            }
        }

        // ── Sources & Audit Footer ──
        var srcCard = new Border
        {
            Background = Brushes.White,
            BorderBrush = AiBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 10, 14, 10),
        };
        var srcSp = new StackPanel();
        srcSp.Children.Add(new TextBlock { Text = "منابع گزارش و شناسه اعتبارسنجی", FontWeight = FontWeights.Bold, FontSize = 11.8, Foreground = AiBlue, Margin = new Thickness(0, 0, 0, 4) });
        srcSp.Children.Add(new TextBlock
        {
            Text =
                $"• سال مالی: {snap.FiscalYearTitle} {(snap.FiscalYearIsClosed ? "(بسته — فقط‌خواندنی)" : "(فعال/باز)")}   |   بازه: {snap.PeriodLabelJalali}\n" +
                $"• تاریخ تولید: {FyUi.JalaliDateTime(snap.GeneratedAtUtc)}   |   وضعیت داده: {AiReportCatalog.GetCompletenessLabel(snap.DataCompleteness)}\n" +
                $"• موتور: {report.EngineName} ({report.EngineVersion})   |   مدت اجرا: {PersianNumberHelper.ToPersianDigits(report.ExecutionDurationMs.ToString())} میلی‌ثانیه\n" +
                $"• شناسه Snapshot: {snap.SnapshotId}   |   تعداد Factهای مرجع: {PersianNumberHelper.ToPersianDigits(report.SourceFactIds.Count.ToString())}\n" +
                $"• سرویس‌ها و جداول استفاده‌شده: {string.Join("، ", snap.DataSourcesUsed)}" +
                (report.SavedToHistory ? $"\n• نسخه ذخیره‌شده در تاریخچه (بدون بازنویسی نسخه‌های قبلی): نسخه {PersianNumberHelper.ToPersianDigits(report.Version.ToString())}" : ""),
            FontSize = 10.8,
            Foreground = AiMuted,
            LineHeight = 18,
            TextWrapping = TextWrapping.Wrap,
        });
        srcCard.Child = srcSp;
        _aiOutputHost.Children.Add(srcCard);
    }

    private Border BuildAiChartCard(AiChartSeries series)
    {
        var card = new Border
        {
            Background = Brushes.White,
            BorderBrush = AiBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 12),
        };
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = series.Title,
            FontSize = 12.6,
            FontWeight = FontWeights.Bold,
            Foreground = AiBlue,
            Margin = new Thickness(0, 0, 0, 10),
        });

        var maxVal = series.Points.Select(p => Math.Abs(p.Value)).DefaultIfEmpty(1m).Max();
        if (maxVal <= 0m) maxVal = 1m;

        var palette = new[] { AiBlue, AiTeal, new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6)), new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)), new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)), new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)) };

        for (var i = 0; i < series.Points.Count; i++)
        {
            var pt = series.Points[i];
            var ratio = (double)(Math.Abs(pt.Value) / maxVal);

            var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });

            row.Children.Add(new TextBlock
            {
                Text = pt.Label,
                FontSize = 11.2,
                Foreground = AiMuted,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });

            var track = new Grid { Height = 18, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            track.Children.Add(new Border { Background = AiBg, CornerRadius = new CornerRadius(3) });
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.02, ratio), GridUnitType.Star) });
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, 1.0 - ratio), GridUnitType.Star) });
            var fill = new Border
            {
                Background = pt.Value < 0m ? AiRedFg : palette[i % palette.Length],
                CornerRadius = new CornerRadius(3),
                ToolTip = $"{pt.Label}: {pt.ValueText} {series.UnitLabel}",
            };
            Grid.SetColumn(fill, 0);
            track.Children.Add(fill);
            Grid.SetColumn(track, 1);
            row.Children.Add(track);

            var valTxt = new TextBlock
            {
                Text = pt.ValueText,
                FontSize = 11.2,
                FontWeight = FontWeights.SemiBold,
                Foreground = pt.Value < 0m ? AiRedFg : AiBlue,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            Grid.SetColumn(valTxt, 2);
            row.Children.Add(valTxt);
            sp.Children.Add(row);
        }

        card.Child = sp;
        return card;
    }

    private Border BuildListCard(string title, IReadOnlyList<string> items, Brush accent)
    {
        var card = new Border
        {
            Background = Brushes.White,
            BorderBrush = AiBorder,
            BorderThickness = new Thickness(1, 1, 3, 1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 8, 8),
        };
        card.BorderBrush = accent;
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = title, FontSize = 12.2, FontWeight = FontWeights.Bold, Foreground = accent, Margin = new Thickness(0, 0, 0, 6) });
        foreach (var item in items)
        {
            sp.Children.Add(new TextBlock
            {
                Text = $"• {item}",
                FontSize = 11.4,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 19,
                Margin = new Thickness(0, 0, 0, 3),
            });
        }
        card.Child = sp;
        return card;
    }

    private void OnAiPrintClick(object sender, RoutedEventArgs e)
    {
        if (_aiLastReport is null) return;
        var company = _companyService.GetCompany() ?? new Company { Name = "شرکت نوین" };
        AiReportPrintHelper.ShowPrintPreview(this, company, _aiLastReport);
    }

    private void OnAiSettingsClick(object sender, RoutedEventArgs e)
    {
        var dlg = new AiProviderSettingsDialog { Owner = this };
        dlg.ShowDialog();
        RefreshAiConnectionBadge();
    }

    private void OnAiHistoryClick(object sender, RoutedEventArgs e)
    {
        var fyId = (_aiFyCombo?.SelectedItem as FiscalYearHeaderOption)?.Id ?? _fiscalYear?.Id;
        var dlg = new AiReportHistoryDialog(AiService.HistoryStore, fyId) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.SelectedReport is not null)
        {
            _aiLastReport = dlg.SelectedReport;
            RenderAiReportOutput(dlg.SelectedReport);
        }
    }

    /// <summary>
    /// Routes every AI missing-data action guide strictly through the central ShowOnlyPage system.
    /// </summary>
    private async Task NavigateFromAiGuideAsync(AiNavigationTarget target)
    {
        switch (target)
        {
            case AiNavigationTarget.Sales:
                await NavigateToPageAsync(PanelSales, "فاکتورهای فروش", NavSales, TopNavSection.None, LoadActivePanelAsync);
                break;
            case AiNavigationTarget.SalesReturns:
                await SwitchToTopNavAsync(TopNavSection.SalesReturns, "برگشت از فروش", PanelSalesReturns, LoadSalesReturnsAsync);
                break;
            case AiNavigationTarget.Purchases:
                await NavigateToPageAsync(PanelPurchases, "فاکتورهای خرید", NavPurchases, TopNavSection.None, LoadActivePanelAsync);
                break;
            case AiNavigationTarget.PurchaseReturns:
                await SwitchToTopNavAsync(TopNavSection.PurchaseReturns, "برگشت از خرید", PanelPurchaseReturns, LoadPurchaseReturnsAsync);
                break;
            case AiNavigationTarget.ReceiptVouchers:
                await SwitchToTopNavAsync(TopNavSection.ReceiptVouchers, "رسید دریافت", PanelReceiptVouchers, LoadReceiptVouchersAsync);
                break;
            case AiNavigationTarget.PaymentVouchers:
                await SwitchToTopNavAsync(TopNavSection.PaymentVouchers, "رسید پرداخت", PanelPaymentVouchers, LoadPaymentVouchersAsync);
                break;
            case AiNavigationTarget.Treasury:
                await NavigateToPageAsync(PanelTreasury, "خزانه‌داری", NavTreasury, TopNavSection.None, LoadActivePanelAsync);
                break;
            case AiNavigationTarget.Banks:
                await SwitchToTopNavAsync(TopNavSection.Banks, "بانک و حساب‌های بانکی", PanelBanks, LoadBanksAsync);
                break;
            case AiNavigationTarget.Checks:
                await NavigateToPageAsync(PanelChecks, "مدیریت چک‌ها", NavChecks, TopNavSection.None, LoadActivePanelAsync);
                break;
            case AiNavigationTarget.CheckOperations:
                await SwitchToTopNavAsync(TopNavSection.CheckOperations, "عملیات چک", PanelCheckOperations, LoadCheckOperationsAsync);
                break;
            case AiNavigationTarget.Inventory:
                await NavigateToPageAsync(PanelInventory, "انبار و کالا", NavInventory, TopNavSection.None, LoadActivePanelAsync);
                break;
            case AiNavigationTarget.Parties:
                await SwitchToTopNavAsync(TopNavSection.Parties, "طرف حساب", PanelParties, LoadPartiesAsync);
                break;
            case AiNavigationTarget.Customers:
                await NavigateToPageAsync(PanelCustomers, "مشتریان", NavCustomers, TopNavSection.None, LoadActivePanelAsync);
                break;
            case AiNavigationTarget.Suppliers:
                await NavigateToPageAsync(PanelSuppliers, "تامین‌کنندگان", NavSuppliers, TopNavSection.None, LoadActivePanelAsync);
                break;
            case AiNavigationTarget.Expenses:
                await NavigateToPageAsync(PanelExpenses, "هزینه و درآمد", NavExpenses, TopNavSection.None, LoadActivePanelAsync);
                break;
            case AiNavigationTarget.ExpenseSheet:
                await SwitchToTopNavAsync(TopNavSection.ExpenseSheet, "صورت هزینه", PanelExpenseSheet, LoadExpenseSheetAsync);
                break;
            case AiNavigationTarget.Documents:
                await NavigateToPageAsync(PanelDocuments, "اسناد حسابداری", NavDocuments, TopNavSection.None, LoadActivePanelAsync);
                break;
            case AiNavigationTarget.Accounts:
                await NavigateToPageAsync(PanelAccounts, "کدینگ حساب‌ها", NavAccounts, TopNavSection.None, LoadActivePanelAsync);
                break;
            case AiNavigationTarget.Reports:
                ShowOnlyPage(PanelReports, "گزارش‌ها", NavReports, TopNavSection.None);
                break;
            case AiNavigationTarget.FiscalYears:
                await SwitchToTopNavAsync(TopNavSection.FiscalYears, "مدیریت سال‌های مالی", PanelFiscalYears, LoadFiscalYearsPanelAsync);
                break;
            case AiNavigationTarget.Dashboard:
            default:
                await NavigateToPageAsync(PanelDashboard, "داشبورد مالی", NavDashboard, TopNavSection.None, LoadActivePanelAsync);
                break;
        }
    }
}
