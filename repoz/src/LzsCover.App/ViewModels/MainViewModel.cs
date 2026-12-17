namespace LzsCover.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Windows.Threading;
using LzsCover.App.Models;
using LzsCover.App.Services;
using LzsCover.Core.Algorithms;
using LzsCover.Core.Domain;
using LzsCover.Core.IO;
using LzsCover.Core.SelfTest;
using LzsCover.Core.Validation;

/// <summary>Solver selection shown by the segmented control.</summary>
public enum SolverMode
{
    Greedy,
    Exact,
    Compare,
}

/// <summary>Which of the two computed solutions the matrix currently explains.</summary>
public enum SolutionView
{
    Greedy,
    Exact,
}

/// <summary>Visual tone of the result block.</summary>
public enum ResultTone
{
    Neutral,
    Optimal,
    Feasible,
    Problem,
}

/// <summary>Ready-to-bind comparison of the two solvers.</summary>
public sealed record ComparisonSummary(
    string GreedySize,
    string GreedyStatus,
    string ExactSize,
    string ExactStatus,
    string Delta,
    bool ExactBetter);

/// <summary>One item of an enum-backed combo box.</summary>
public sealed record Choice<T>(T Value, string Label);

/// <summary>Main screen state and commands.</summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly GreedyCoverSolver _greedy = new();
    private readonly ExactCoverSolver _exact = new();
    private readonly DialogService _dialogs;

    private CoverageResult? _result;
    private CoverageResult? _greedyResult;
    private CoverageResult? _exactResult;
    private CoverageMatrix? _snapshot;
    private SolutionView _activeSolution = SolutionView.Exact;
    private string _traceHint = "Трассировка появится после расчёта.";
    private CancellationTokenSource? _cancellation;
    private bool _isBusy;
    private bool _isDarkTheme;
    private bool _suppressInvalidate;
    private bool _updatingTrace;
    private int _traceIndex;
    private string? _errorText;
    private string _footerText = "Готово";
    private SolverMode _mode = SolverMode.Exact;
    
    private int _timeLimitSeconds = 5;
    private int _nodeLimit;
    private double _densityPercent = 35;
    private string _statusHeadline = "Нет результата";
    private string _statusDetail = "Выполните поиск, чтобы увидеть покрытие.";
    private ResultTone _tone = ResultTone.Neutral;
    private string _selectedRowsText = "—";
    private string _validationText = string.Empty;
    private bool _validationOk;
    private ulong _selectedRowsMask;
    private ulong _coveredColumnsMask;
    private ComparisonSummary? _comparison;
    private string? _emptyColumnsText;
    private SearchTreeModel? _searchTree;

    private readonly DispatcherTimer _demoTimer;
    private readonly DispatcherTimer _exactTimer;
    private readonly DispatcherTimer _revealTimer;
    private readonly Queue<int> _revealQueue = new();
    private bool _revealColumns;
    private bool _isDemoActive;
    private bool _isExactPlaying;
    private int _exactIndex = -1;
    private int _visibleTreeNodes;
    private int _highlightedNodeId = -1;
    private List<ExactTraceEvent> _exactEvents = new();
    private Dictionary<int, int> _nodeParents = new();
    private Dictionary<int, int> _nodeRows = new();
    private int _demoStep;
    private bool _demoRowPhase;
    private bool _isDemoPlaying;
    private double _demoSpeed = 1;
    private string _demoCaption = string.Empty;
    private int _activeColumn = -1;
    private ulong _candidateRowsMask;
    private ulong _flashColumnsMask;

    public MainViewModel()
        : this(new DialogService())
    {
    }

    public MainViewModel(DialogService dialogs)
    {
        _dialogs = dialogs;
        MatrixModel = new MatrixModel(5, 7);
        MatrixModel.Changed += OnMatrixChanged;

        RunCommand = new AsyncRelayCommand(RunAsync, () => !IsBusy);
        CancelCommand = new RelayCommand(Cancel, () => IsBusy);
        GenerateCommand = new RelayCommand(Generate);
        ClearCommand = new RelayCommand(() => MutateMatrix("Матрица очищена", () => MatrixModel.Clear()));
        ImportCommand = new RelayCommand(Import);
        PasteCommand = new RelayCommand(Paste);
        ExportTxtCommand = new RelayCommand(ExportTxt);
        ExportCsvCommand = new RelayCommand(ExportCsv);

        StepBackCommand = new RelayCommand(() => ShowTraceAt(_traceIndex - 1), () => _traceIndex > 0);
        StepForwardCommand = new RelayCommand(() => ShowTraceAt(_traceIndex + 1), () => _traceIndex < TraceRows.Count);
        SetModeCommand = new RelayCommand(parameter => SetMode(parameter));
        SetActiveSolutionCommand = new RelayCommand(parameter => SetActiveSolution(parameter));
        ClearErrorCommand = new RelayCommand(() => SetError(null));
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        ToggleDemoCommand = new RelayCommand(ToggleDemo, () => HasStory);
        DemoRestartCommand = new RelayCommand(StartDemo, () => HasStory);
        DemoNextCommand = new RelayCommand(() => StepDemo(+1), () => HasStory);
        DemoPrevCommand = new RelayCommand(() => StepDemo(-1), () => HasStory);
        CycleDemoSpeedCommand = new RelayCommand(CycleDemoSpeed);

        _demoTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(PhaseMilliseconds),
        };
        _demoTimer.Tick += (_, _) => AdvanceDemo();

        _exactTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(PhaseMilliseconds),
        };
        _exactTimer.Tick += (_, _) => AdvanceExact();

        _revealTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(80),
        };
        _revealTimer.Tick += (_, _) => RevealNext();

        _suppressInvalidate = true;
        MatrixModel.Load(SelfTestRunner.Counterexample5x7);
        _suppressInvalidate = false;
        RefreshEmptyColumns();
        FooterText = "Загружен контрольный пример 5 × 7 из ТЗ — нажмите «Выполнить».";
    }

    public MatrixModel MatrixModel { get; }

    public string MatrixSummary => $"{Rows} × {Columns}";

    public int Rows
    {
        get => MatrixModel.Rows;
        set
        {
            if (value == MatrixModel.Rows)
            {
                OnPropertyChanged();
                return;
            }

            if (value is < 1 or > CoverageMatrix.MaxRows)
            {
                SetError($"Число строк должно быть от 1 до {CoverageMatrix.MaxRows}.");
                OnPropertyChanged();
                return;
            }

            MatrixModel.Resize(value, MatrixModel.Columns);
            OnPropertyChanged();
            OnPropertyChanged(nameof(MatrixSummary));
        }
    }

    public int Columns
    {
        get => MatrixModel.Columns;
        set
        {
            if (value == MatrixModel.Columns)
            {
                OnPropertyChanged();
                return;
            }

            if (value is < 1 or > CoverageMatrix.MaxColumns)
            {
                SetError($"Число столбцов должно быть от 1 до {CoverageMatrix.MaxColumns}.");
                OnPropertyChanged();
                return;
            }

            MatrixModel.Resize(MatrixModel.Rows, value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(MatrixSummary));
        }
    }

    public double DensityPercent
    {
        get => _densityPercent;
        set
        {
            if (SetProperty(ref _densityPercent, Math.Clamp(value, 5, 95)))
            {
                OnPropertyChanged(nameof(DensityText));
            }
        }
    }

    public string DensityText => $"{DensityPercent:0}%";

    public SolverMode Mode
    {
        get => _mode;
        set
        {
            if (SetProperty(ref _mode, value))
            {
                ResetResult($"Режим: {ModeLabel(value)}. Выполните поиск.");
                OnPropertyChanged(nameof(IsCompareMode));
                OnPropertyChanged(nameof(ModeHint));
            }
        }
    }

    public bool IsCompareMode => Mode == SolverMode.Compare;

    public string ModeHint => Mode switch
    {
        SolverMode.Greedy => "Вариант 1: быстро, но без гарантии минимума.",
        SolverMode.Exact => "Вариант 2: доказывает минимум, если поиск завершён.",
        _ => "Сравнение двух вариантов на одной матрице.",
    };


    public int TimeLimitSeconds
    {
        get => _timeLimitSeconds;
        set
        {
            if (SetProperty(ref _timeLimitSeconds, Math.Clamp(value, 0, 600)))
            {
                OnPropertyChanged(nameof(TimeLimitText));
            }
        }
    }

    public string TimeLimitText => TimeLimitSeconds == 0 ? "без лимита" : $"{TimeLimitSeconds} с";

    public int NodeLimit
    {
        get => _nodeLimit;
        set => SetProperty(ref _nodeLimit, Math.Max(value, 0));
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RunCommand.RaiseCanExecuteChanged();
                CancelCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(RunButtonText));
            }
        }
    }

    public string RunButtonText => IsBusy ? "Идёт поиск…" : "Выполнить";

    public string? ErrorText
    {
        get => _errorText;
        private set
        {
            if (SetProperty(ref _errorText, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorText);

    public string FooterText
    {
        get => _footerText;
        set => SetProperty(ref _footerText, value);
    }

    public string StatusHeadline
    {
        get => _statusHeadline;
        private set => SetProperty(ref _statusHeadline, value);
    }

    public string StatusDetail
    {
        get => _statusDetail;
        private set => SetProperty(ref _statusDetail, value);
    }

    public ResultTone Tone
    {
        get => _tone;
        private set => SetProperty(ref _tone, value);
    }

    public string SizeText => _result is null ? "—" : _result.SolutionSize.ToString(CultureInfo.CurrentCulture);

    public string CoverageText => _result is null
        ? "—"
        : $"{_result.CoveredColumns.Count} / {Columns}";

    public string ElapsedText => _result is null ? "—" : $"{_result.ElapsedMilliseconds} мс";


    public string SelectedRowsText
    {
        get => _selectedRowsText;
        private set => SetProperty(ref _selectedRowsText, value);
    }

    public bool HasSelection => _selectedRowsMask != 0;

    public string SelectedRowsSortedText { get; private set; } = string.Empty;

    public string ValidationText
    {
        get => _validationText;
        private set => SetProperty(ref _validationText, value);
    }

    public bool ValidationOk
    {
        get => _validationOk;
        private set => SetProperty(ref _validationOk, value);
    }

    public ulong SelectedRowsMask
    {
        get => _selectedRowsMask;
        private set
        {
            if (SetProperty(ref _selectedRowsMask, value))
            {
                OnPropertyChanged(nameof(HasSelection));
            }
        }
    }

    public ulong CoveredColumnsMask
    {
        get => _coveredColumnsMask;
        private set => SetProperty(ref _coveredColumnsMask, value);
    }

    public string? EmptyColumnsText
    {
        get => _emptyColumnsText;
        private set
        {
            if (SetProperty(ref _emptyColumnsText, value))
            {
                OnPropertyChanged(nameof(HasEmptyColumns));
            }
        }
    }

    public bool HasEmptyColumns => EmptyColumnsText is not null;

    public ComparisonSummary? Comparison
    {
        get => _comparison;
        private set
        {
            if (SetProperty(ref _comparison, value))
            {
                OnPropertyChanged(nameof(HasComparison));
            }
        }
    }

    public bool HasComparison => Comparison is not null;

    public SearchTreeModel? SearchTree
    {
        get => _searchTree;
        private set
        {
            if (SetProperty(ref _searchTree, value))
            {
                OnPropertyChanged(nameof(IsExactTrace));
                OnPropertyChanged(nameof(HasStory));
                OnPropertyChanged(nameof(StoryTitle));
                OnPropertyChanged(nameof(ShowTraceEmpty));
            }
        }
    }

    public bool IsExactTrace => _searchTree is { Nodes.Count: > 0 };

    public bool HasStory => HasDemo || IsExactTrace;

    public string StoryTitle => IsExactTrace ? "Дерево поиска" : "Трассировка";

    public bool ShowTraceEmpty => !HasTrace && !IsExactTrace;

    public SolutionView ActiveSolution
    {
        get => _activeSolution;
        private set
        {
            if (SetProperty(ref _activeSolution, value))
            {
                OnPropertyChanged(nameof(IsGreedyActive));
                OnPropertyChanged(nameof(IsExactActive));
                OnPropertyChanged(nameof(ActiveSolutionLabel));
            }
        }
    }

    public bool IsGreedyActive => _activeSolution == SolutionView.Greedy;

    public bool IsExactActive => _activeSolution == SolutionView.Exact;

    public string ActiveSolutionLabel => _activeSolution == SolutionView.Greedy
        ? "Вариант 1"
        : "Вариант 2";

    public bool HasSolutionToggle => Mode == SolverMode.Compare && _greedyResult is not null && _exactResult is not null;

    public string TraceHint
    {
        get => _traceHint;
        private set => SetProperty(ref _traceHint, value);
    }

    public string TraceEmptyText => HasSolutionToggle
        ? "Дерево поиска пока пусто."
        : "После запуска здесь появится дерево поиска.";

    public bool HasDemo => _greedyResult is { Steps.Count: > 0 };

    public bool IsDemoPlaying
    {
        get => _isDemoPlaying;
        private set
        {
            if (SetProperty(ref _isDemoPlaying, value))
            {
                OnPropertyChanged(nameof(DemoPlayGlyph));
            }
        }
    }

    public bool IsExactPlaying
    {
        get => _isExactPlaying;
        private set
        {
            if (SetProperty(ref _isExactPlaying, value))
            {
                OnPropertyChanged(nameof(DemoPlayGlyph));
            }
        }
    }

    public bool IsPlaying => IsDemoPlaying || IsExactPlaying;

    public int VisibleTreeNodes
    {
        get => _visibleTreeNodes;
        private set => SetProperty(ref _visibleTreeNodes, value);
    }

    public int HighlightedNodeId
    {
        get => _highlightedNodeId;
        private set => SetProperty(ref _highlightedNodeId, value);
    }

    /// <summary>Render helpers can disable auto-play so a static screenshot shows the full tree.</summary>
    public bool AutoPlay { get; set; } = true;

    public bool IsDemoActive
    {
        get => _isDemoActive;
        private set => SetProperty(ref _isDemoActive, value);
    }

    public string DemoPlayGlyph => IsPlaying ? "⏸" : "▶";

    public string DemoCaption
    {
        get => _demoCaption;
        private set => SetProperty(ref _demoCaption, value);
    }

    public string DemoPositionText => IsExactView
        ? $"событие {Math.Max(0, _exactIndex + 1)} / {_exactEvents.Count}"
        : _result is { Steps.Count: > 0 }
            ? $"шаг {Math.Min(_demoStep + 1, _result.Steps.Count)} / {_result.Steps.Count}"
            : string.Empty;

    public bool IsExactView => _result?.Kind == SolverKind.Exact && _exactEvents.Count > 0;

    public int ActiveColumn
    {
        get => _activeColumn;
        private set => SetProperty(ref _activeColumn, value);
    }

    public ulong CandidateRowsMask
    {
        get => _candidateRowsMask;
        private set => SetProperty(ref _candidateRowsMask, value);
    }

    public ulong FlashColumnsMask
    {
        get => _flashColumnsMask;
        private set => SetProperty(ref _flashColumnsMask, value);
    }

    public double DemoSpeed
    {
        get => _demoSpeed;
        set
        {
            double clamped = value is 0.5 or 1 or 2 ? value : 1;
            if (SetProperty(ref _demoSpeed, clamped))
            {
                _demoTimer.Interval = TimeSpan.FromMilliseconds(PhaseMilliseconds);
                OnPropertyChanged(nameof(DemoSpeedLabel));
            }
        }
    }

    public string DemoSpeedLabel => DemoSpeed switch
    {
        0.5 => "0,5×",
        2 => "2×",
        _ => "1×",
    };

    private int PhaseMilliseconds => (int)(2000 / _demoSpeed);

    public string RowsLabel => _result is null ? "строк" : PluralWord(_result.SolutionSize, "строка", "строки", "строк");


    public ObservableCollection<TraceRow> TraceRows { get; } = new();

    public bool HasTrace => TraceRows.Count > 0;

    public int TraceSelectedIndex
    {
        get => _traceIndex - 1;
        set
        {
            if (_updatingTrace || value < 0)
            {
                return;
            }

            ShowTraceAt(value + 1);
        }
    }

    public string TracePosition => $"{_traceIndex} / {TraceRows.Count}";

    public bool HasResult => _result is not null;

    public AsyncRelayCommand RunCommand { get; }

    public RelayCommand CancelCommand { get; }

    public RelayCommand GenerateCommand { get; }

    public RelayCommand ClearCommand { get; }

    public RelayCommand ImportCommand { get; }

    public RelayCommand PasteCommand { get; }

    public RelayCommand ExportTxtCommand { get; }

    public RelayCommand ExportCsvCommand { get; }



    public RelayCommand StepBackCommand { get; }

    public RelayCommand StepForwardCommand { get; }

    public RelayCommand SetModeCommand { get; }

    public RelayCommand SetActiveSolutionCommand { get; }

    public RelayCommand ClearErrorCommand { get; }

    public RelayCommand ToggleThemeCommand { get; }

    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        private set
        {
            if (SetProperty(ref _isDarkTheme, value))
            {
                OnPropertyChanged(nameof(ThemeGlyph));
                OnPropertyChanged(nameof(ThemeLabel));
            }
        }
    }

    public string ThemeGlyph => IsDarkTheme ? "☀" : "☾";

    public string ThemeLabel => IsDarkTheme ? "Светлая" : "Тёмная";

    private void ToggleTheme() => ApplyTheme(!IsDarkTheme);

    public void ApplyTheme(bool dark)
    {
        IsDarkTheme = dark;
        App.SetTheme(dark);
    }

    public RelayCommand ToggleDemoCommand { get; }

    public RelayCommand DemoRestartCommand { get; }

    public RelayCommand DemoNextCommand { get; }

    public RelayCommand DemoPrevCommand { get; }

    public RelayCommand CycleDemoSpeedCommand { get; }

    public static string ModeLabel(SolverMode mode) => mode switch
    {
        SolverMode.Greedy => "Вариант 1",
        SolverMode.Exact => "Вариант 2",
        _ => "сравнить",
    };

    public void ToggleCell(int row, int column)
    {
        if (row < 0 || row >= Rows || column < 0 || column >= Columns)
        {
            return;
        }

        MatrixModel.Toggle(row, column);
    }

    public void ShowTraceAt(int index)
    {
        if (_result is null)
        {
            return;
        }

        int clamped = Math.Clamp(index, 0, TraceRows.Count);
        _traceIndex = clamped;

        IReadOnlyList<int> rows = clamped switch
        {
            0 => Array.Empty<int>(),
            _ when clamped == TraceRows.Count => _result.SelectedRows,
            _ => TraceRows[clamped - 1].Step.SelectedRows,
        };

        SetHighlight(rows);
        OnPropertyChanged(nameof(TraceSelectedIndex));
        OnPropertyChanged(nameof(TracePosition));
        StepBackCommand.RaiseCanExecuteChanged();
        StepForwardCommand.RaiseCanExecuteChanged();
    }

    /// <summary>Jumps to an absolute demonstration phase (0 = step 1 column, 1 = step 1 row, ...).</summary>
    public void ShowDemoPhase(int phaseIndex)
    {
        if (!EnsureGreedyDisplayed())
        {
            return;
        }

        PauseDemo();
        int phases = _result!.Steps.Count * 2;
        int clamped = Math.Clamp(phaseIndex, 0, phases - 1);
        _demoStep = clamped / 2;
        _demoRowPhase = (clamped % 2) == 1;
        ApplyDemoPhase();
        CompleteReveal();
    }

    private void CompleteReveal()
    {
        while (_revealQueue.Count > 0)
        {
            RevealNext();
        }

        _revealTimer.Stop();
    }

    private bool EnsureGreedyDisplayed()
    {
        if (_greedyResult is not { Steps.Count: > 0 })
        {
            return false;
        }

        if (_result is null || _result.Steps.Count == 0)
        {
            ShowSolution(SolutionView.Greedy);
        }

        return _result is { Steps.Count: > 0 };
    }

    private void ToggleDemo()
    {
        if (IsExactView)
        {
            ToggleExact();
            return;
        }

        if (!EnsureGreedyDisplayed())
        {
            return;
        }

        if (IsDemoPlaying)
        {
            PauseDemo();
            return;
        }

        if (_demoStep >= _result!.Steps.Count - 1 && _demoRowPhase)
        {
            StartDemo();
            return;
        }

        IsDemoPlaying = true;
        _demoTimer.Start();
    }

    private void StartDemo()
    {
        if (IsExactView)
        {
            StartExact();
            return;
        }

        if (!EnsureGreedyDisplayed())
        {
            return;
        }

        _demoTimer.Stop();
        _demoStep = 0;
        _demoRowPhase = false;
        ApplyDemoPhase();
        IsDemoPlaying = true;
        _demoTimer.Start();
    }

    private void PauseDemo()
    {
        _demoTimer.Stop();
        IsDemoPlaying = false;
    }

    private void AdvanceDemo()
    {
        if (!HasDemo)
        {
            PauseDemo();
            return;
        }

        if (!_demoRowPhase)
        {
            _demoRowPhase = true;
            ApplyDemoPhase();
            return;
        }

        if (_demoStep + 1 >= _result!.Steps.Count)
        {
            FinishDemo();
            return;
        }

        _demoStep++;
        _demoRowPhase = false;
        ApplyDemoPhase();
    }

    private void FinishDemo()
    {
        _demoTimer.Stop();
        IsDemoPlaying = false;
        if (_result is null)
        {
            return;
        }

        _demoStep = _result.Steps.Count - 1;
        _demoRowPhase = true;
        SetHighlight(_result.SelectedRows, showSorted: false);
        ActiveColumn = -1;
        CandidateRowsMask = 0;
        FlashColumnsMask = 0;
        DemoCaption = $"Готово: {Plural(_result.SolutionSize, "строка", "строки", "строк")} покрывают {Columns} столбцов.";
        SyncTraceToDemo();
    }

    private void StepDemo(int delta)
    {
        if (IsExactView)
        {
            PauseExact();
            ShowExactEvent(_exactIndex + delta);
            return;
        }

        if (!EnsureGreedyDisplayed())
        {
            return;
        }

        PauseDemo();
        int phase = (_demoStep * 2) + (_demoRowPhase ? 1 : 0) + delta;
        ShowDemoPhase(phase);
    }

    private void CycleDemoSpeed() => DemoSpeed = DemoSpeed switch
    {
        0.5 => 1,
        1 => 2,
        _ => 0.5,
    };

    private void ApplyDemoPhase()
    {
        if (_result is null || _snapshot is null || _result.Steps.Count == 0)
        {
            return;
        }

        var steps = _result.Steps;
        _demoStep = Math.Clamp(_demoStep, 0, steps.Count - 1);
        CoverageStep step = steps[_demoStep];
        CoverageMatrix matrix = _snapshot;

        IReadOnlyList<int> pending = step.SelectedRows.Take(Math.Max(0, step.SelectedRows.Count - 1)).ToArray();
        SetHighlight(_demoRowPhase ? step.SelectedRows : pending, showSorted: false);
        ActiveColumn = step.Column;
        IsDemoActive = true;
        StopReveal();

        List<int> candidates = CandidateRows(matrix, step);
        if (_demoRowPhase)
        {
            CandidateRowsMask = MaskOf(candidates);
            FlashColumnsMask = 0;
            _revealColumns = true;
            foreach (int column in step.NewlyCoveredColumns)
            {
                _revealQueue.Enqueue(column);
            }

            DemoCaption = DescribeRowPhase(step, matrix);
        }
        else
        {
            CandidateRowsMask = 0;
            FlashColumnsMask = 0;
            _revealColumns = false;
            foreach (int row in candidates)
            {
                _revealQueue.Enqueue(row);
            }

            DemoCaption = DescribeColumnPhase(step, matrix);
        }

        if (_revealQueue.Count > 0)
        {
            _revealTimer.Start();
        }

        SyncTraceToDemo();
    }

    private void RevealNext()
    {
        if (_revealQueue.Count == 0)
        {
            _revealTimer.Stop();
            return;
        }

        int item = _revealQueue.Dequeue();
        if (_revealColumns)
        {
            FlashColumnsMask |= 1UL << item;
        }
        else
        {
            CandidateRowsMask |= 1UL << item;
        }

        if (_revealQueue.Count == 0)
        {
            _revealTimer.Stop();
        }
    }

    private void StopReveal()
    {
        _revealTimer.Stop();
        _revealQueue.Clear();
    }

    private string DescribeColumnPhase(CoverageStep step, CoverageMatrix matrix)
    {
        int ones = matrix.CountOnesPerColumn()[step.Column];
        ulong remaining = RemainingBefore(matrix, step);
        var candidates = new List<string>();
        foreach (int row in CandidateRows(matrix, step))
        {
            int gain = BitOperations.PopCount(matrix.RowMask(row) & remaining);
            candidates.Add($"{row + 1} (число новых единиц {gain})");
            if (candidates.Count == 4)
            {
                candidates.Add("…");
                break;
            }
        }

        string list = candidates.Count == 0 ? "нет" : string.Join(", ", candidates);
        return $"Шаг {step.Index}: столбец {step.Column + 1} — {ones} {PluralWord(ones, "единица", "единицы", "единиц")} (минимум). Кандидаты: {list}.";
    }

    private static string DescribeRowPhase(CoverageStep step, CoverageMatrix matrix) =>
        $"Строка {step.Row + 1} в решении: число новых единиц {step.Gain}, покрыто {step.CoveredColumns.Count} из {matrix.Columns}, осталось {step.RemainingColumns}.";

    private static List<int> CandidateRows(CoverageMatrix matrix, CoverageStep step)
    {
        ulong remaining = RemainingBefore(matrix, step);
        var rows = new List<int>();
        for (int row = 0; row < matrix.Rows; row++)
        {
            if (matrix[row, step.Column] && (matrix.RowMask(row) & remaining) != 0)
            {
                rows.Add(row);
            }
        }

        return rows;
    }

    private static ulong RemainingBefore(CoverageMatrix matrix, CoverageStep step)
    {
        ulong after = MaskOf(step.CoveredColumns);
        ulong fresh = MaskOf(step.NewlyCoveredColumns);
        return matrix.FullMask & ~(after & ~fresh);
    }

    private void SyncTraceToDemo()
    {
        _updatingTrace = true;
        _traceIndex = _demoStep + (_demoRowPhase ? 1 : 0);
        _updatingTrace = false;
        OnPropertyChanged(nameof(TraceSelectedIndex));
        OnPropertyChanged(nameof(TracePosition));
        OnPropertyChanged(nameof(DemoPositionText));
    }

    private void ResetDemo()
    {
        _demoTimer.Stop();
        _exactTimer.Stop();
        StopReveal();
        IsDemoActive = false;
        IsDemoPlaying = false;
        IsExactPlaying = false;
        _exactIndex = -1;
        _exactEvents.Clear();
        _nodeParents.Clear();
        _nodeRows.Clear();
        VisibleTreeNodes = 0;
        HighlightedNodeId = -1;
        _demoStep = 0;
        _demoRowPhase = false;
        ActiveColumn = -1;
        CandidateRowsMask = 0;
        FlashColumnsMask = 0;
        DemoCaption = string.Empty;
        OnPropertyChanged(nameof(DemoPositionText));
        OnPropertyChanged(nameof(IsExactView));
    }

    private void ToggleExact()
    {
        if (IsExactPlaying)
        {
            PauseExact();
            return;
        }

        if (_exactIndex + 1 >= _exactEvents.Count)
        {
            StartExact();
            return;
        }

        IsExactPlaying = true;
        _exactTimer.Start();
    }

    private void StartExact()
    {
        if (_exactEvents.Count == 0)
        {
            return;
        }

        _exactTimer.Stop();
        _exactIndex = -1;
        VisibleTreeNodes = 0;
        HighlightedNodeId = -1;
        IsExactPlaying = true;
        AdvanceExact();
        if (IsExactPlaying)
        {
            _exactTimer.Start();
        }
    }

    private void PauseExact()
    {
        _exactTimer.Stop();
        IsExactPlaying = false;
    }

    private void AdvanceExact()
    {
        if (_exactIndex + 1 >= _exactEvents.Count)
        {
            FinishExact();
            return;
        }

        _exactIndex++;
        ApplyExactEvent(_exactIndex);
        if (_exactIndex + 1 >= _exactEvents.Count)
        {
            FinishExact();
        }
    }

    private void FinishExact()
    {
        _exactTimer.Stop();
        IsExactPlaying = false;
        VisibleTreeNodes = SearchTree?.Nodes.Count ?? 0;
        HighlightedNodeId = -1;
        ActiveColumn = -1;
        CandidateRowsMask = 0;
        if (_result != null) SetHighlight(_result.GetSortedRows(), false);
        DemoCaption = StatusHeadline;
        OnPropertyChanged(nameof(DemoPositionText));
    }

    /// <summary>Render/testing hook: jump to an exact-search event (0-based).</summary>
    public void ShowExactEventAt(int index)
    {
        PauseExact();
        ShowExactEvent(index);
    }

    private void ShowExactEvent(int index)    {
        if (_exactEvents.Count == 0)
        {
            return;
        }

        _exactIndex = Math.Clamp(index, 0, _exactEvents.Count - 1);
        ApplyExactEvent(_exactIndex);
        OnPropertyChanged(nameof(DemoPositionText));
    }

    private void ApplyExactEvent(int index)
    {
        ExactTraceEvent item = _exactEvents[index];
        int visible = 0;
        for (int i = 0; i <= index; i++)
        {
            if (_exactEvents[i].Kind == ExactEventKind.Enter)
            {
                visible++;
            }
        }

        VisibleTreeNodes = visible;
        HighlightedNodeId = item.NodeId;

        switch (item.Kind)
        {
            case ExactEventKind.Enter:
                ActiveColumn = item.Column;
                CandidateRowsMask = item.Column >= 0 ? RowsCovering(item.Column) : 0;
                SetHighlight(PathRows(item.NodeId), showSorted: false);
                string branch = item.Column >= 0 ? $", ветвление по столбцу {item.Column + 1}" : string.Empty;
                DemoCaption = item.ParentId < 0
                    ? $"Старт: непокрыто {item.Uncovered}, нижняя оценка {item.LowerBound}{branch}."
                    : $"Строка {item.Row + 1}: непокрыто {item.Uncovered}, нижняя оценка {item.LowerBound}{branch}.";
                break;

            case ExactEventKind.Prune:
                ActiveColumn = -1;
                CandidateRowsMask = 0;
                SetHighlight(PathRows(item.NodeId), showSorted: false);
                DemoCaption = item.Reason == "лист"
                    ? "Лист: все столбцы покрыты."
                    : $"Отсечено: выбрано строк {item.Depth}, нужно ещё минимум {item.LowerBound}, " +
                      $"итого {item.Depth + item.LowerBound} — не меньше лучшего {item.BestSize}.";
                break;

            case ExactEventKind.Best:
                ActiveColumn = -1;
                CandidateRowsMask = 0;
                DemoCaption = $"Новое лучшее: {Plural(item.BestSize, "строка", "строки", "строк")}.";
                if (item.BestRows is not null)
                {
                    SetHighlight(item.BestRows, showSorted: false);
                }

                break;
        }

        OnPropertyChanged(nameof(DemoPositionText));
    }

    private ulong RowsCovering(int column)
    {
        if (_snapshot is null || column < 0)
        {
            return 0;
        }

        ulong mask = 0;
        for (int row = 0; row < _snapshot.Rows; row++)
        {
            if (_snapshot[row, column])
            {
                mask |= 1UL << row;
            }
        }

        return mask;
    }

    private IReadOnlyList<int> PathRows(int nodeId)
    {
        var rows = new List<int>();
        int current = nodeId;
        int guard = 0;
        while (_nodeParents.TryGetValue(current, out int parent) && guard++ < 64)
        {
            if (_nodeRows.TryGetValue(current, out int row) && row >= 0)
            {
                rows.Add(row);
            }

            if (parent < 0)
            {
                break;
            }

            current = parent;
        }

        rows.Reverse();
        return rows;
    }

    public async Task RunAsync(){
        if (IsBusy)
        {
            return;
        }

        SetError(null);
        CoverageMatrix matrix = MatrixModel.ToMatrix();
        SolverOptions options = BuildOptions();

        IsBusy = true;
        FooterText = "Идёт поиск…";
        _cancellation = new CancellationTokenSource();
        try
        {
            _exactResult = await Task.Run(
                () => _exact.Solve(matrix, options, _cancellation.Token), _cancellation.Token);
            _snapshot = matrix;
            ActiveSolution = SolutionView.Exact;
            ApplyResult(matrix, _exactResult);

            OnPropertyChanged(nameof(HasSolutionToggle));
            OnPropertyChanged(nameof(TraceEmptyText));
            FooterText = _result is null
                ? "Готово"
                : $"покрыто {CoverageText} · {Plural(_result.SolutionSize, "строка", "строки", "строк")} · {ElapsedText}";

            if (AutoPlay)
            {
                if (Mode == SolverMode.Greedy && _greedyResult is { Steps.Count: > 0 })
                {
                    StartDemo();
                }
                else if (_result?.Kind == SolverKind.Exact && IsExactTrace)
                {
                    StartExact();
                }
            }
        }
        catch (OperationCanceledException)
        {
            FooterText = "Поиск отменён.";
        }
        catch (Exception error)
        {
            SetError(error.Message);
            FooterText = "Ошибка выполнения.";
        }
        finally
        {
            _cancellation?.Dispose();
            _cancellation = null;
            IsBusy = false;
        }
    }

    private SolverOptions BuildOptions() => new()
    {
        TieBreak = EqualityTieBreak.FirstIndex,
        TimeLimitMs = TimeLimitSeconds > 0 ? TimeLimitSeconds * 1000 : null,
        NodeLimit = NodeLimit > 0 ? NodeLimit : null,
        UsePreprocessing = false,
        CollectTrace = true,
    };

    private void ApplyResult(CoverageMatrix matrix, CoverageResult result)
    {
        _result = result;
        ResetDemo();
        IReadOnlyList<int> displayRows = result.Kind == SolverKind.Greedy
            ? result.SelectedRows
            : result.GetSortedRows();
        SetHighlight(displayRows, showSorted: result.Kind == SolverKind.Greedy);

        _updatingTrace = true;
        TraceRows.Clear();
        foreach (CoverageStep step in result.Steps)
        {
            TraceRows.Add(new TraceRow(step, matrix));
        }

        _traceIndex = TraceRows.Count;
        _updatingTrace = false;

        SearchTree = result.Kind == SolverKind.Exact ? SearchTreeModel.Build(result.ExactTrace) : null;

        _exactEvents = result.ExactTrace.ToList();
        _nodeParents.Clear();
        _nodeRows.Clear();
        foreach (ExactTraceEvent item in _exactEvents)
        {
            if (item.Kind == ExactEventKind.Enter)
            {
                _nodeParents[item.NodeId] = item.ParentId;
                _nodeRows[item.NodeId] = item.Row;
            }
        }

        _exactIndex = -1;
        _exactTimer.Stop();
        IsExactPlaying = false;
        VisibleTreeNodes = SearchTree?.Nodes.Count ?? 0;
        HighlightedNodeId = -1;
        OnPropertyChanged(nameof(IsExactView));
        OnPropertyChanged(nameof(DemoPositionText));

        OnPropertyChanged(nameof(HasResult));
        OnPropertyChanged(nameof(SizeText));
        OnPropertyChanged(nameof(CoverageText));
        OnPropertyChanged(nameof(ElapsedText));
        OnPropertyChanged(nameof(RowsLabel));
        OnPropertyChanged(nameof(HasTrace));
        OnPropertyChanged(nameof(HasSolutionToggle));
        OnPropertyChanged(nameof(TraceEmptyText));
        OnPropertyChanged(nameof(HasDemo));
        OnPropertyChanged(nameof(HasStory));
        OnPropertyChanged(nameof(ShowTraceEmpty));
        OnPropertyChanged(nameof(StoryTitle));
        OnPropertyChanged(nameof(IsExactTrace));
        ToggleDemoCommand.RaiseCanExecuteChanged();
        DemoRestartCommand.RaiseCanExecuteChanged();
        DemoNextCommand.RaiseCanExecuteChanged();
        DemoPrevCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(TraceSelectedIndex));
        OnPropertyChanged(nameof(TracePosition));
        StepBackCommand.RaiseCanExecuteChanged();
        StepForwardCommand.RaiseCanExecuteChanged();

        ApplyStatus(result);
        ApplyValidation(matrix, result);

        TraceHint = result.Steps.Count > 0
            ? "Кандидаты — номер строки (количество единиц в активных столбцах). Покрывает — сколько новых столбцов закрывает выбранная строка."
            : "Трассировка поиска";

        if (result.Kind == SolverKind.Exact && SearchTree is not null)
        {
            DemoCaption =
                $"Отсечено ветвей {SearchTree.PrunedCount}, лучшее — {result.SolutionSize}."
                + (result.TraceTruncated ? " Трассировка сокращена." : string.Empty);
        }
        else if (result.Steps.Count > 0)
        {
            DemoCaption = $"Демонстрация: {result.Steps.Count} {PluralWord(result.Steps.Count, "шаг", "шага", "шагов")}. Нажмите ▶.";
        }
        else if (_greedyResult is { Steps.Count: > 0 } greedyTrace)
        {
            DemoCaption = $"Вариант 1: {greedyTrace.Steps.Count} {PluralWord(greedyTrace.Steps.Count, "шаг", "шага", "шагов")}. ▶ покажет её на матрице.";
        }

        OnPropertyChanged(nameof(HasDemo));
        ToggleDemoCommand.RaiseCanExecuteChanged();
        DemoRestartCommand.RaiseCanExecuteChanged();
        DemoNextCommand.RaiseCanExecuteChanged();
        DemoPrevCommand.RaiseCanExecuteChanged();
    }

    private void ApplyStatus(CoverageResult result)
    {
        (Tone, StatusHeadline, StatusDetail) = result.Status switch
        {
            CoverageStatus.ProvenOptimal => (
                ResultTone.Optimal,
                "Покрытие найдено",
                $"{Plural(result.SolutionSize, "строка", "строки", "строк")} · поиск завершён полностью"),
            CoverageStatus.Feasible => (
                ResultTone.Feasible,
                "Допустимое покрытие",
                $"{Plural(result.SolutionSize, "строка", "строки", "строк")} · промежуточный результат"),
            CoverageStatus.NoCoverage => (
                ResultTone.Problem,
                "Покрытия нет",
                "есть обязательные столбцы без единиц"),
            CoverageStatus.Cancelled => (
                ResultTone.Feasible,
                "Поиск отменён",
                $"{Plural(result.SolutionSize, "строка", "строки", "строк")} · лучшее найденное покрытие"),
            _ => (
                ResultTone.Feasible,
                "Лимит поиска",
                $"{Plural(result.SolutionSize, "строка", "строки", "строк")} · промежуточный результат"),
        };
    }

    private void ApplyValidation(CoverageMatrix matrix, CoverageResult result)
    {
        if (result.Status == CoverageStatus.NoCoverage)
        {
            ValidationOk = false;
            ValidationText = "покрытие невозможно: столбцы без единиц";
            return;
        }

        CoverageValidationResult validation = CoverageValidator.Validate(matrix, result.SelectedRows);
        ValidationOk = validation.IsValid;
        ValidationText = validation.IsValid
            ? "независимая проверка: покрытие корректно"
            : $"независимая проверка: не покрыто {validation.UncoveredColumns.Count}";
    }

    private void SetHighlight(IReadOnlyList<int> rows, bool showSorted = true)
    {
        ulong rowMask = 0;
        foreach (int row in rows)
        {
            rowMask |= 1UL << row;
        }

        SelectedRowsMask = rowMask;
        CoveredColumnsMask = rowMask == 0
            ? 0
            : MaskOf(MatrixModel.ToMatrix().CoveredColumns(rows));

        SelectedRowsText = rows.Count == 0
            ? "—"
            : string.Join(", ", rows.Select(row => row + 1));
        OnPropertyChanged(nameof(ImplicantsText));
        ShowSortedRows = showSorted && rows.Count > 1;
        SelectedRowsSortedText = ShowSortedRows
            ? "по возрастанию: " + string.Join(", ", rows.Order().Select(row => row + 1))
            : string.Empty;
        OnPropertyChanged(nameof(SelectedRowsSortedText));
    }

    public string ImplicantsText => _result is { SelectedRows.Count: > 0 } ? string.Join(", ", _result.GetSortedRows().Select(r => r + 1)) : "—";

    public bool ShowSortedRows { get; private set; }

    private static ulong MaskOf(IReadOnlyList<int> columns)
    {
        ulong mask = 0;
        foreach (int column in columns)
        {
            mask |= 1UL << column;
        }

        return mask;
    }

    private ComparisonSummary BuildComparison(CoverageResult greedy, CoverageResult exact)
    {
        int delta = greedy.SolutionSize - exact.SolutionSize;
        string deltaText = delta > 0
            ? $"Вариант 2 короче на {Plural(delta, "строку", "строки", "строк")}"
            : "размеры решений совпали";

        return new ComparisonSummary(
            GreedySize: greedy.SolutionSize.ToString(CultureInfo.CurrentCulture),
            GreedyStatus: CoverageTextOf(greedy),
            ExactSize: exact.SolutionSize.ToString(CultureInfo.CurrentCulture),
            ExactStatus: CoverageTextOf(exact),
            Delta: deltaText,
            ExactBetter: delta > 0);
    }

    private static string CoverageTextOf(CoverageResult result) => result.Status switch
    {
        CoverageStatus.ProvenOptimal => "поиск завершён",
        CoverageStatus.Feasible => "поиск прерван",
        CoverageStatus.NoCoverage => "покрытия нет",
        _ => "поиск прерван",
    };

    private void SetMode(object? parameter)
    {
        if (parameter is SolverMode mode)
        {
            Mode = mode;
            return;
        }

        if (parameter is string text && Enum.TryParse(text, out SolverMode parsed))
        {
            Mode = parsed;
        }
    }

    private void SetActiveSolution(object? parameter)
    {
        if (parameter is SolutionView view)
        {
            ShowSolution(view);
            return;
        }

        if (parameter is string text && Enum.TryParse(text, out SolutionView parsed))
        {
            ShowSolution(parsed);
        }
    }

    private void ShowSolution(SolutionView view)
    {
        CoverageResult? result = view == SolutionView.Greedy ? _greedyResult : _exactResult;
        if (_snapshot is null || result is null)
        {
            return;
        }

        ActiveSolution = view;
        ApplyResult(_snapshot, result);
        OnPropertyChanged(nameof(TraceEmptyText));
        FooterText = $"покрыто {CoverageText} · {Plural(result.SolutionSize, "строка", "строки", "строк")} · {ElapsedText}";
    }

    private void Generate()
    {
        try
        {
            CoverageMatrix matrix = MatrixGenerator.GenerateRandom(
                Rows,
                Columns,
                DensityPercent / 100.0,
                MatrixGenerator.CreateSeed());
            LoadMatrix(matrix, $"Сгенерирована матрица {Rows} × {Columns}: случайное заполнение.");
        }
        catch (Exception error)
        {
            SetError(error.Message);
        }
    }

    private void MutateMatrix(string footer, Action mutate)
    {
        _suppressInvalidate = true;
        try
        {
            mutate();
        }
        finally
        {
            _suppressInvalidate = false;
        }

        ResetResult(footer);
        RefreshEmptyColumns();
    }

    private void Import()
    {
        string? path = _dialogs.OpenMatrixFile();
        if (path is null)
        {
            return;
        }

        try
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            MatrixParseResult parsed = MatrixTextParser.Parse(text);
            if (!parsed.Success)
            {
                SetError(
                    $"Импорт не выполнен. Строка {parsed.Error!.Line}, символ {parsed.Error.Column}: {parsed.Error.Message}");
                FooterText = "Импорт отклонён.";
                return;
            }

            SetError(null);
            LoadMatrix(parsed.Matrix!, $"Импортировано: {Path.GetFileName(path)}");
        }
        catch (Exception error)
        {
            SetError($"Не удалось прочитать файл: {error.Message}");
        }
    }

    private void Paste()
    {
        string? text = _dialogs.GetClipboardText();
        if (string.IsNullOrWhiteSpace(text))
        {
            SetError("В буфере обмена нет текста с матрицей.");
            return;
        }

        MatrixParseResult parsed = MatrixTextParser.Parse(text);
        if (!parsed.Success)
        {
            SetError(
                $"Вставка не выполнена. Строка {parsed.Error!.Line}, символ {parsed.Error.Column}: {parsed.Error.Message}");
            return;
        }

        SetError(null);
        LoadMatrix(parsed.Matrix!, $"Матрица вставлена из буфера обмена ({parsed.Matrix!.Rows} × {parsed.Matrix.Columns}).");
    }

    private void ExportTxt()
    {
        string? path = _dialogs.SaveFile("lzscover-report.txt", "Текстовый отчёт (*.txt)|*.txt|Все файлы (*.*)|*.*");
        if (path is null)
        {
            return;
        }

        try
        {
            CoverageMatrix matrix = MatrixModel.ToMatrix();
            string content = _result is null
                ? "LzsCover — матрица\n\n" + MatrixTextWriter.WriteMatrix(matrix)
                : MatrixTextWriter.WriteReport(matrix, _result);
            File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            FooterText = $"Отчёт сохранён: {Path.GetFileName(path)}";
        }
        catch (Exception error)
        {
            SetError($"Не удалось сохранить отчёт: {error.Message}");
        }
    }

    private void ExportCsv()
    {
        string? path = _dialogs.SaveFile("lzscover-trace.csv", "CSV (*.csv)|*.csv|Все файлы (*.*)|*.*");
        if (path is null)
        {
            return;
        }

        try
        {
            CoverageMatrix matrix = MatrixModel.ToMatrix();
            string content = _result is null
                ? MatrixTextWriter.WriteCsv(matrix, new CoverageResult
                {
                    Kind = SolverKind.Greedy,
                    Status = CoverageStatus.Feasible,
                })
                : MatrixTextWriter.WriteCsv(matrix, _result);
            File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            FooterText = $"CSV сохранён: {Path.GetFileName(path)}";
        }
        catch (Exception error)
        {
            SetError($"Не удалось сохранить CSV: {error.Message}");
        }
    }


    private void Cancel()
    {
        _cancellation?.Cancel();
        FooterText = "Отмена…";
    }

    private void LoadMatrix(CoverageMatrix matrix, string footer)
    {
        _suppressInvalidate = true;
        try
        {
            MatrixModel.Load(matrix);
        }
        finally
        {
            _suppressInvalidate = false;
        }

        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(Columns));
        OnPropertyChanged(nameof(MatrixSummary));
        ResetResult(footer);
        RefreshEmptyColumns();
    }

    private void ResetResult(string footer)
    {
        _result = null;
        _greedyResult = null;
        _exactResult = null;
        _snapshot = null;
        SearchTree = null;
        ResetDemo();
        SetHighlight(Array.Empty<int>());
        _updatingTrace = true;
        TraceRows.Clear();
        _updatingTrace = false;
        _traceIndex = 0;
        Comparison = null;
        Tone = ResultTone.Neutral;
        OnPropertyChanged(nameof(ImplicantsText));
        StatusHeadline = "Нет результата";
        StatusDetail = "Выполните поиск, чтобы увидеть покрытие.";
        ValidationOk = false;
        ValidationText = string.Empty;
        OnPropertyChanged(nameof(HasResult));
        OnPropertyChanged(nameof(SizeText));
        OnPropertyChanged(nameof(CoverageText));
        OnPropertyChanged(nameof(ElapsedText));
        OnPropertyChanged(nameof(RowsLabel));
        OnPropertyChanged(nameof(HasTrace));
        OnPropertyChanged(nameof(HasSolutionToggle));
        OnPropertyChanged(nameof(TraceEmptyText));
        OnPropertyChanged(nameof(HasDemo));
        OnPropertyChanged(nameof(HasStory));
        OnPropertyChanged(nameof(ShowTraceEmpty));
        OnPropertyChanged(nameof(StoryTitle));
        OnPropertyChanged(nameof(IsExactTrace));
        ToggleDemoCommand.RaiseCanExecuteChanged();
        DemoRestartCommand.RaiseCanExecuteChanged();
        DemoNextCommand.RaiseCanExecuteChanged();
        DemoPrevCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(TraceSelectedIndex));
        OnPropertyChanged(nameof(TracePosition));
        StepBackCommand.RaiseCanExecuteChanged();
        StepForwardCommand.RaiseCanExecuteChanged();
        FooterText = footer;
    }

    private void OnMatrixChanged(object? sender, EventArgs e)
    {
        if (_suppressInvalidate)
        {
            return;
        }

        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(Columns));
        OnPropertyChanged(nameof(MatrixSummary));
        ResetResult("Матрица изменена — выполните поиск заново.");
        RefreshEmptyColumns();
    }

    private void RefreshEmptyColumns()
    {
        IReadOnlyList<int> empty = MatrixModel.ToMatrix().FindEmptyColumns();
        EmptyColumnsText = empty.Count == 0
            ? null
            : "Столбцы без единиц: " + string.Join(", ", empty.Select(column => column + 1));
    }

    private void SetError(string? message) => ErrorText = message;

    private static string Plural(int count, string one, string few, string many) =>
        $"{count} {PluralWord(count, one, few, many)}";

    private static string PluralWord(int count, string one, string few, string many)
    {
        int mod100 = Math.Abs(count) % 100;
        int mod10 = mod100 % 10;
        return mod100 is >= 11 and <= 14
            ? many
            : mod10 switch
            {
                1 => one,
                2 or 3 or 4 => few,
                _ => many,
            };
    }
}
