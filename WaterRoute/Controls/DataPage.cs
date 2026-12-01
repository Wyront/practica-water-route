using WaterRoute.Infrastructure;

namespace WaterRoute.Controls;

public sealed record ColumnDef(string Header, string Key, Func<object?, string>? Format = null);

public sealed class DataQuery
{
    public int Page { get; init; } = 1;
    public int Limit { get; init; } = 20;
    public string Search { get; init; } = "";
    public string Filter { get; init; } = "";
    public DateTime? DateFrom { get; init; }
    public DateTime? DateTo { get; init; }
}

public sealed record ActionContext(IDictionary<string, object?>? Row, DataPage Page);

public sealed class RowAction
{
    public required string Text { get; init; }
    public bool Primary { get; init; }
    public bool NeedsRow { get; init; } = true;
    public int Width { get; init; } = 0;
    public required Func<ActionContext, Task> Handler { get; init; }
    /// <summary>Подпись кнопки может зависеть от выбранной строки (например «Деактивировать»/«Активировать»).</summary>
    public Func<IDictionary<string, object?>?, string>? TextFor { get; init; }
    /// <summary>Доступность действия для выбранной строки (например «Начать маршрут» — только для запланированного).</summary>
    public Func<IDictionary<string, object?>?, bool>? EnabledFor { get; init; }
}

public sealed class DataPageOptions
{
    public required string Title { get; init; }
    public string Subtitle { get; init; } = "";
    /// <summary>Пусто — столбцы строятся автоматически по первой строке результата (отчёты).</summary>
    public IReadOnlyList<ColumnDef> Columns { get; init; } = [];
    public required Func<DataQuery, Task<(IReadOnlyList<IDictionary<string, object?>> Rows, int Total)>> Loader { get; init; }
    public IReadOnlyList<RowAction> Actions { get; init; } = [];
    public IReadOnlyList<Option>? Filters { get; init; }
    public string FilterLabel { get; init; } = "Статус:";
    public string? SearchPlaceholder { get; init; } = "Поиск";
    public bool ShowDateRange { get; init; }
    public DateTime? DefaultDateFrom { get; init; }
    public DateTime? DefaultDateTo { get; init; }
    /// <summary>true — процедура сама делит на страницы; false — все строки загружаются разом и листаются на клиенте.</summary>
    public bool ServerPaging { get; init; } = true;
    public int PageSize { get; init; } = 20;
    public Func<string, Task<string>>? ImportHandler { get; init; }
    public string ImportText { get; init; } = "Импорт CSV";
    public int AutoRefreshSeconds { get; init; }
    public Func<IDictionary<string, object?>, Color?>? RowColor { get; init; }
    public IReadOnlyList<string>? ExportInfo { get; init; }
}

/// <summary>
/// Универсальная страница-таблица: данные из хранимой процедуры, поиск, фильтр, период, страницы,
/// произвольные действия, экспорт в CSV/PDF и импорт CSV. Элементы управления расположены в адаптивных
/// контейнерах (FlowLayoutPanel/TableLayoutPanel), поэтому не накладываются друг на друга.
/// </summary>
public sealed class DataPage : UserControl
{
    private readonly DataPageOptions _options;
    private readonly Label _title;
    private readonly Label _subtitle;
    private readonly FlowLayoutPanel _toolbar;
    private readonly TextBox _search;
    private readonly ComboBox? _filter;
    private readonly DateTimePicker? _from;
    private readonly DateTimePicker? _to;
    private readonly DataGridView _grid;
    private readonly Label _count;
    private readonly Label _pageLabel;
    private readonly Button _prev;
    private readonly Button _next;
    private readonly List<(RowAction Action, Button Button)> _actionButtons = new();
    private readonly System.Windows.Forms.Timer _searchTimer = new() { Interval = 450 };
    private System.Windows.Forms.Timer? _refreshTimer;
    private int _page = 1;
    private int _total;
    private bool _loading;
    private bool _columnsBuilt;
    private List<IDictionary<string, object?>> _clientRows = new();

    public DataPage(DataPageOptions options)
    {
        _options = options;
        Dock = DockStyle.Fill;
        BackColor = UITheme.Canvas;
        Font = UITheme.BodyFont();

        // ----- заголовок -----
        _title = UITheme.CreateLabel(options.Title, 20F, FontStyle.Bold);
        _subtitle = UITheme.CreateLabel(options.Subtitle, 9.5F, FontStyle.Regular, UITheme.TextMuted);
        _subtitle.MaximumSize = new Size(1100, 0);
        var header = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.Surface, Padding = new Padding(24, 12, 24, 10), AutoSize = true };
        var headerFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true };
        headerFlow.Controls.Add(_title);
        if (!string.IsNullOrWhiteSpace(options.Subtitle)) headerFlow.Controls.Add(_subtitle);
        header.Controls.Add(headerFlow);

        // ----- панель инструментов -----
        _toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(20, 12, 20, 2), BackColor = UITheme.Canvas
        };

        _search = UITheme.CreateTextBox(options.SearchPlaceholder ?? "");
        _search.Width = 260;
        _search.Margin = new Padding(0, 4, 12, 8);
        if (options.SearchPlaceholder != null) _toolbar.Controls.Add(_search);
        _search.TextChanged += (_, _) => { _searchTimer.Stop(); _searchTimer.Start(); };
        _searchTimer.Tick += async (_, _) => { _searchTimer.Stop(); _page = 1; await ReloadAsync(); };

        if (options.Filters is { Count: > 0 })
        {
            _toolbar.Controls.Add(Caption(options.FilterLabel));
            _filter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190, Margin = new Padding(0, 6, 12, 8) };
            foreach (var f in options.Filters) _filter.Items.Add(f);
            _filter.SelectedIndex = 0;
            _filter.SelectedIndexChanged += async (_, _) => { _page = 1; await ReloadAsync(); };
            _toolbar.Controls.Add(_filter);
        }

        if (options.ShowDateRange)
        {
            _toolbar.Controls.Add(Caption("Период с"));
            _from = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 118, Margin = new Padding(0, 6, 8, 8), ShowCheckBox = true };
            _to = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 118, Margin = new Padding(0, 6, 12, 8), ShowCheckBox = true };
            _from.Value = options.DefaultDateFrom ?? DateTime.Today.AddDays(-30);
            _to.Value = options.DefaultDateTo ?? DateTime.Today;
            _from.Checked = options.DefaultDateFrom != null;
            _to.Checked = options.DefaultDateTo != null;
            _from.ValueChanged += async (_, _) => { _page = 1; await ReloadAsync(); };
            _to.ValueChanged += async (_, _) => { _page = 1; await ReloadAsync(); };
            _toolbar.Controls.Add(_from);
            _toolbar.Controls.Add(Caption("по"));
            _toolbar.Controls.Add(_to);
        }

        foreach (var action in options.Actions)
        {
            var button = UITheme.CreateButton(action.Text, action.Primary, action.Width > 0 ? action.Width : Math.Max(110, action.Text.Length * 9 + 30));
            button.Click += async (_, _) => await RunActionAsync(action);
            _toolbar.Controls.Add(button);
            _actionButtons.Add((action, button));
        }

        var refresh = UITheme.CreateButton("Обновить", false, 100);
        refresh.Click += async (_, _) => await ReloadAsync();
        _toolbar.Controls.Add(refresh);

        var export = UITheme.CreateButton("Экспорт CSV/PDF", false, 150);
        export.Click += async (_, _) => await ExportAsync();
        _toolbar.Controls.Add(export);

        if (options.ImportHandler != null)
        {
            var import = UITheme.CreateButton(options.ImportText, false, 140);
            import.Click += async (_, _) => await ImportAsync();
            _toolbar.Controls.Add(import);
        }

        // ----- таблица -----
        _grid = new DataGridView { Dock = DockStyle.Fill };
        UITheme.StyleGrid(_grid);
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.SelectionChanged += (_, _) => UpdateActionButtons();
        _grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex < 0) return;
            var first = options.Actions.FirstOrDefault(a => a.NeedsRow);
            if (first != null) await RunActionAsync(first);
        };
        var gridHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 6, 20, 0), BackColor = UITheme.Canvas };
        gridHost.Controls.Add(_grid);

        // ----- подвал -----
        _count = UITheme.CreateLabel("", 9.5F, FontStyle.Regular, UITheme.TextMuted);
        _pageLabel = UITheme.CreateLabel("", 9.5F, FontStyle.Regular, UITheme.TextMuted);
        _prev = UITheme.CreateButton("‹ Назад", false, 90);
        _next = UITheme.CreateButton("Вперёд ›", false, 90);
        _prev.Click += async (_, _) => { _page = Math.Max(1, _page - 1); await ReloadAsync(); };
        _next.Click += async (_, _) => { _page++; await ReloadAsync(); };
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, Padding = new Padding(20, 4, 20, 8), BackColor = UITheme.Canvas
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _count.Anchor = AnchorStyles.Left;
        _pageLabel.Anchor = AnchorStyles.Right;
        footer.Controls.Add(_count, 0, 0);
        footer.Controls.Add(_prev, 1, 0);
        footer.Controls.Add(_pageLabel, 2, 0);
        footer.Controls.Add(_next, 3, 0);

        // ----- общая раскладка -----
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(_toolbar, 0, 1);
        layout.Controls.Add(gridHost, 0, 2);
        layout.Controls.Add(footer, 0, 3);
        Controls.Add(layout);

        if (options.Columns.Count > 0) BuildColumns(options.Columns);

        if (options.AutoRefreshSeconds > 0)
        {
            _refreshTimer = new System.Windows.Forms.Timer { Interval = options.AutoRefreshSeconds * 1000 };
            _refreshTimer.Tick += async (_, _) => await ReloadAsync();
        }

        HandleCreated += async (_, _) =>
        {
            _refreshTimer?.Start();
            await ReloadAsync();
        };
        UpdateActionButtons();
    }

    private static Label Caption(string text)
    {
        var label = UITheme.CreateLabel(text, 9.5F, FontStyle.Regular, UITheme.TextMuted);
        label.Margin = new Padding(0, 10, 6, 8);
        return label;
    }

    public IWin32Window Owner => FindForm() ?? (IWin32Window)this;
    public IDictionary<string, object?>? SelectedRow => _grid.CurrentRow?.Tag as IDictionary<string, object?>;

    private void BuildColumns(IEnumerable<ColumnDef> columns)
    {
        _grid.Columns.Clear();
        foreach (var column in columns)
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = column.Header, Name = column.Key, SortMode = DataGridViewColumnSortMode.Automatic });
        _columnsBuilt = true;
    }

    private IReadOnlyList<ColumnDef> ActiveColumns => _options.Columns;

    private DataQuery BuildQuery(int page, int limit) => new()
    {
        Page = page,
        Limit = limit,
        Search = _search.Text.Trim(),
        Filter = (_filter?.SelectedItem as Option)?.Value ?? "",
        DateFrom = _from is { Checked: true } ? _from.Value.Date : null,
        DateTo = _to is { Checked: true } ? _to.Value.Date : null
    };

    public async Task ReloadAsync()
    {
        if (_loading || IsDisposed) return;
        _loading = true;
        try
        {
            IReadOnlyList<IDictionary<string, object?>> rows;
            if (_options.ServerPaging)
            {
                var (loaded, total) = await _options.Loader(BuildQuery(_page, _options.PageSize));
                rows = loaded;
                _total = total;
                var pages = Math.Max(1, (int)Math.Ceiling(_total / (double)_options.PageSize));
                if (_page > pages && _page > 1) { _page = pages; _loading = false; await ReloadAsync(); return; }
            }
            else
            {
                var (loaded, _) = await _options.Loader(BuildQuery(1, 100_000));
                _clientRows = loaded.ToList();
                _total = _clientRows.Count;
                var pages = Math.Max(1, (int)Math.Ceiling(_total / (double)_options.PageSize));
                _page = Math.Clamp(_page, 1, pages);
                rows = _clientRows.Skip((_page - 1) * _options.PageSize).Take(_options.PageSize).ToList();
            }
            Render(rows);
        }
        catch (Exception ex)
        {
            if (!IsDisposed) UiErrors.Show(ex, Owner);
        }
        finally
        {
            _loading = false;
        }
    }

    private void Render(IReadOnlyList<IDictionary<string, object?>> rows)
    {
        if (!_columnsBuilt && rows.Count > 0)
            BuildColumns(rows[0].Keys.Select(k => new ColumnDef(HumanHeader(k), k)));

        var selectedKey = SelectedRow is { } cur && cur.TryGetValue("id", out var id) ? id : null;
        var columns = _options.Columns.Count > 0
            ? _options.Columns
            : _grid.Columns.Cast<DataGridViewColumn>().Select(c => new ColumnDef(c.HeaderText, c.Name)).ToList();

        _grid.SuspendLayout();
        _grid.Rows.Clear();
        foreach (var row in rows)
        {
            var cells = columns.Select(c =>
            {
                row.TryGetValue(c.Key, out var value);
                return (object)(c.Format != null ? c.Format(value) : Fmt.Default(value));
            }).ToArray();
            var index = _grid.Rows.Add(cells);
            _grid.Rows[index].Tag = row;
            if (_options.RowColor?.Invoke(row) is { } color)
                _grid.Rows[index].DefaultCellStyle.ForeColor = color;
            if (selectedKey != null && row.TryGetValue("id", out var rid) && Equals(rid, selectedKey))
                _grid.Rows[index].Selected = true;
        }
        _grid.ResumeLayout();

        var pageCount = Math.Max(1, (int)Math.Ceiling(_total / (double)_options.PageSize));
        _count.Text = $"Найдено: {_total}";
        _pageLabel.Text = $"Страница {_page} из {pageCount}";
        _prev.Enabled = _page > 1;
        _next.Enabled = _page < pageCount;
        UpdateActionButtons();
    }

    private static string HumanHeader(string key) => key switch
    {
        "id" => "№", "order_number" => "Заказ", "client_name" => "Клиент", "delivery_date" => "Дата",
        "status" => "Статус", "warehouse_name" => "Склад", "payment_method" => "Оплата", "total_rub" => "Сумма, ₽",
        "route_number" => "Маршрут", "route_date" => "Дата", "courier_name" => "Курьер", "vehicle_plate" => "Автомобиль",
        "address" => "Адрес", "confirmed_by_name" => "Подтвердил", "status_code" => "Статус",
        "stops_total" => "Точек", "delivered" => "Доставлено", "not_delivered" => "Не доставлено", "pending" => "Ожидает",
        "water_type" => "Тип тары", "water_type_name" => "Тип тары", "product" => "Товар", "kind" => "Тип", "quantity" => "Кол-во",
        "comment" => "Комментарий", "occurred_at" => "Дата и время", "sku" => "Артикул", "warehouse" => "Склад",
        "category" => "Категория", "problem_status" => "Статус", "message" => "Описание", "created_at" => "Создано",
        "issued" => "Выдано", "returned" => "Возвращено", "confirmed" => "Подтверждено",
        _ => key.Replace('_', ' ')
    };

    private void UpdateActionButtons()
    {
        var row = SelectedRow;
        foreach (var (action, button) in _actionButtons)
        {
            var enabled = !action.NeedsRow || row != null;
            if (enabled && action.EnabledFor != null)
                enabled = action.EnabledFor(row);
            button.Enabled = enabled;
            if (action.TextFor != null) button.Text = action.TextFor(row);
        }
    }

    private async Task RunActionAsync(RowAction action)
    {
        var row = SelectedRow;
        if (action.NeedsRow && row == null)
        {
            UiErrors.Info("Сначала выберите строку в таблице.", Owner);
            return;
        }
        try
        {
            await action.Handler(new ActionContext(row, this));
        }
        catch (Exception ex)
        {
            UiErrors.Show(ex, Owner);
        }
        await ReloadAsync();
    }

    private async Task ExportAsync()
    {
        try
        {
            IReadOnlyList<IDictionary<string, object?>> all;
            if (_options.ServerPaging)
                all = (await _options.Loader(BuildQuery(1, 100_000))).Rows;
            else
                all = _clientRows;

            var columns = _options.Columns.Count > 0
                ? _options.Columns
                : _grid.Columns.Cast<DataGridViewColumn>().Select(c => new ColumnDef(c.HeaderText, c.Name)).ToList();
            var rows = all.Select(r => columns.Select(c =>
            {
                r.TryGetValue(c.Key, out var v);
                return c.Format != null ? c.Format(v) : Fmt.Default(v);
            }).ToArray()).ToList();
            ExportUi.Run(Owner, _options.Title, columns.Select(c => c.Header).ToList(), rows, _options.ExportInfo);
        }
        catch (Exception ex)
        {
            UiErrors.Show(ex, Owner);
        }
    }

    private async Task ImportAsync()
    {
        using var dialog = new OpenFileDialog { Title = "Выберите CSV-файл", Filter = "CSV-файлы (*.csv)|*.csv|Все файлы (*.*)|*.*" };
        if (dialog.ShowDialog(Owner) != DialogResult.OK) return;
        try
        {
            var summary = await _options.ImportHandler!(dialog.FileName);
            UiErrors.Info(summary, Owner);
        }
        catch (Exception ex)
        {
            UiErrors.Warn($"Импорт отклонён, изменений в базе нет.\n\n{UiErrors.Describe(ex)}", Owner);
        }
        await ReloadAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _refreshTimer?.Dispose();
            _searchTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
