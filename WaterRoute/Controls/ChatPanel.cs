using WaterRoute.Infrastructure;
using WaterRoute.Models;

namespace WaterRoute.Controls;

/// <summary>Чат по маршруту: курьер ↔ диспетчер. Сообщения обновляются каждые 10 секунд.</summary>
public sealed class ChatPanel : UserControl
{
    private readonly IRepository _repo;
    private readonly UserSession _session;
    private readonly ComboBox _routeBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 460, Margin = new Padding(0, 6, 12, 8) };
    private readonly RichTextBox _messages = new() { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = UITheme.Surface, Font = UITheme.BodyFont(10F) };
    private readonly TextBox _input = UITheme.CreateTextBox("Введите сообщение и нажмите Enter");
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 10_000 };
    private bool _loading;

    public ChatPanel(IRepository repo, UserSession session)
    {
        _repo = repo;
        _session = session;
        Dock = DockStyle.Fill;
        BackColor = UITheme.Canvas;
        Font = UITheme.BodyFont();

        var title = UITheme.CreateLabel("Чаты по маршрутам", 20F, FontStyle.Bold);
        var subtitle = UITheme.CreateLabel("Выберите маршрут и общайтесь с диспетчером или курьером", 9.5F, FontStyle.Regular, UITheme.TextMuted);
        var header = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = UITheme.Surface, Padding = new Padding(24, 12, 24, 10) };
        header.Controls.Add(title);
        header.Controls.Add(subtitle);

        var caption = UITheme.CreateLabel("Маршрут:", 9.5F, FontStyle.Regular, UITheme.TextMuted);
        caption.Margin = new Padding(0, 12, 8, 8);
        var refresh = UITheme.CreateButton("Обновить", false, 110);
        refresh.Click += async (_, _) => await LoadMessagesAsync();
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Padding = new Padding(20, 10, 20, 0), BackColor = UITheme.Canvas };
        toolbar.Controls.Add(caption);
        toolbar.Controls.Add(_routeBox);
        toolbar.Controls.Add(refresh);
        _routeBox.SelectedIndexChanged += async (_, _) => await LoadMessagesAsync();

        var messagesHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 6, 20, 0), BackColor = UITheme.Canvas };
        messagesHost.Controls.Add(_messages);

        var send = UITheme.CreateButton("Отправить", true, 120);
        send.Click += async (_, _) => await SendAsync();
        _input.Dock = DockStyle.Fill;
        _input.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await SendAsync();
        };
        var inputRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Padding = new Padding(20, 8, 20, 12), BackColor = UITheme.Canvas };
        inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        inputRow.Controls.Add(_input, 0, 0);
        inputRow.Controls.Add(send, 1, 0);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(toolbar, 0, 1);
        layout.Controls.Add(messagesHost, 0, 2);
        layout.Controls.Add(inputRow, 0, 3);
        Controls.Add(layout);

        _timer.Tick += async (_, _) => await LoadMessagesAsync(keepScroll: true);
        HandleCreated += async (_, _) => { await LoadRoutesAsync(); _timer.Start(); };
    }

    private int? RouteId => (_routeBox.SelectedItem as Option) is { } o ? int.Parse(o.Value) : null;

    private async Task LoadRoutesAsync()
    {
        try
        {
            var (rows, _) = await Db.PagedAsync(_repo, "sp_route_list", new
            {
                page = 1, limit = 200, status = "", date = (DateTime?)null,
                courier_id = _session.Role == UserRole.Courier ? _session.Id : 0, warehouse_id = 0, dispatcher_id = 0
            });
            _routeBox.Items.Clear();
            foreach (var r in rows.GroupBy(r => Db.Int(r, "id")).Select(g => g.First()))
                _routeBox.Items.Add(new Option($"{Db.Str(r, "route_number")} · {Fmt.Default(r["route_date"])} · {Db.Str(r, "courier_name")} · {Fmt.Map(Fmt.RouteStatus)(r["status"])}", Db.Str(r, "id")));
            if (_routeBox.Items.Count > 0) _routeBox.SelectedIndex = 0;
            else _messages.Text = "Нет маршрутов, по которым можно общаться.";
        }
        catch (Exception ex) { UiErrors.Show(ex, FindForm()); }
    }

    private async Task LoadMessagesAsync(bool keepScroll = false)
    {
        if (_loading || RouteId is not int routeId) return;
        _loading = true;
        try
        {
            var rows = await Db.RowsAsync(_repo, "sp_chat_get", new { route_id = routeId, page = 1, limit = 200 });
            _messages.Clear();
            foreach (var m in rows.OrderBy(r => Convert.ToDateTime(r["created_at"])))
            {
                var mine = Db.Int(m, "author_id") == _session.Id;
                _messages.SelectionColor = mine ? UITheme.Primary : UITheme.Text;
                _messages.SelectionFont = new Font(Font, FontStyle.Bold);
                _messages.AppendText($"{Convert.ToDateTime(m["created_at"]):dd.MM HH:mm}  {(mine ? "Вы" : Db.Str(m, "author_name"))}\n");
                _messages.SelectionColor = UITheme.Text;
                _messages.SelectionFont = Font;
                _messages.AppendText($"{Db.Str(m, "message")}\n\n");
            }
            if (!keepScroll || rows.Count > 0) { _messages.SelectionStart = _messages.TextLength; _messages.ScrollToCaret(); }
            await _repo.ExecuteAsync("sp_chat_mark_read", new { route_id = routeId, user_id = _session.Id });
        }
        catch (Exception ex) { if (!keepScroll) UiErrors.Show(ex, FindForm()); }
        finally { _loading = false; }
    }

    private async Task SendAsync()
    {
        var text = _input.Text.Trim();
        if (text.Length == 0 || RouteId is not int routeId) return;
        try
        {
            await _repo.ExecuteAsync("sp_chat_send", new { route_id = routeId, author_id = _session.Id, message = text });
            _input.Clear();
            await LoadMessagesAsync();
        }
        catch (Exception ex) { UiErrors.Show(ex, FindForm()); }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
