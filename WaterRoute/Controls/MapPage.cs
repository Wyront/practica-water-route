using Mapsui.UI.WindowsForms;
using WaterRoute.Infrastructure;
using WaterRoute.Models;

namespace WaterRoute.Controls;

/// <summary>Карта: активные маршруты из БД (склад → адрес клиента). Курьер видит свои, клиент — свои заказы.</summary>
public sealed class MapPage : UserControl
{
    private readonly IRepository _repo;
    private readonly UserSession _session;
    private readonly MapService _service = new();
    private readonly MapControl _mapControl = new() { Dock = DockStyle.Fill };
    private readonly ComboBox _routeBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 420, Margin = new Padding(0, 6, 12, 8) };
    private readonly Label _info = UITheme.CreateLabel("", 9.5F, FontStyle.Regular, UITheme.TextMuted);
    private List<IDictionary<string, object?>> _rows = new();
    private bool _updating;

    public MapPage(IRepository repo, UserSession session)
    {
        _repo = repo;
        _session = session;
        Dock = DockStyle.Fill;
        BackColor = UITheme.Canvas;
        Font = UITheme.BodyFont();

        var title = UITheme.CreateLabel("Карта доставки", 20F, FontStyle.Bold);
        var subtitle = UITheme.CreateLabel("Синяя точка — склад, цветные точки — адреса: красная — ожидает, жёлтая — курьер на месте, зелёная — доставлено. Нужен доступ в интернет для плиток карты", 9.5F, FontStyle.Regular, UITheme.TextMuted);
        subtitle.MaximumSize = new Size(1100, 0);
        var header = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = UITheme.Surface, Padding = new Padding(24, 12, 24, 10) };
        header.Controls.Add(title);
        header.Controls.Add(subtitle);

        var refresh = UITheme.CreateButton("Обновить", true, 110);
        refresh.Click += async (_, _) => await LoadAsync();
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Padding = new Padding(20, 10, 20, 0), BackColor = UITheme.Canvas };
        var caption = UITheme.CreateLabel("Маршрут:", 9.5F, FontStyle.Regular, UITheme.TextMuted);
        caption.Margin = new Padding(0, 12, 8, 8);
        toolbar.Controls.Add(caption);
        toolbar.Controls.Add(_routeBox);
        toolbar.Controls.Add(refresh);
        _routeBox.SelectedIndexChanged += (_, _) => { if (!_updating) Draw(); };

        var mapHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 6, 20, 0), BackColor = UITheme.Canvas };
        mapHost.Controls.Add(_mapControl);
        _info.Dock = DockStyle.Fill;
        _info.AutoSize = true;
        _info.MaximumSize = new Size(1200, 0);
        _info.Padding = new Padding(22, 6, 22, 10);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(toolbar, 0, 1);
        layout.Controls.Add(mapHost, 0, 2);
        layout.Controls.Add(_info, 0, 3);
        Controls.Add(layout);

        _mapControl.Map = _service.Map;
        _service.SetCenter(59.9343, 30.3351, 11);
        HandleCreated += async (_, _) => await LoadAsync();
    }

    private sealed record RouteItem(int Id, string Text)
    {
        public override string ToString() => Text;
    }

    private async Task LoadAsync()
    {
        try
        {
            _rows = await Db.RowsAsync(_repo, "sp_route_map_list", new
            {
                route_id = 0,
                courier_id = _session.Role == UserRole.Courier ? _session.Id : 0,
                client_id = _session.Role == UserRole.Client ? _session.Id : 0
            });
            _updating = true;
            _routeBox.Items.Clear();
            _routeBox.Items.Add(new RouteItem(0, $"Все активные маршруты ({_rows.Count})"));
            foreach (var r in _rows.GroupBy(r => Db.Int(r, "route_id")).Select(g => g.First()))
                _routeBox.Items.Add(new RouteItem(Db.Int(r, "route_id"), $"{Db.Str(r, "route_number")} · {Fmt.Default(r["route_date"])} · {Db.Str(r, "client_name")}"));
            _routeBox.SelectedIndex = 0;
            _updating = false;
            Draw();
        }
        catch (Exception ex)
        {
            _updating = false;
            UiErrors.Show(ex, FindForm());
        }
    }

    private void Draw()
    {
        var selected = (_routeBox.SelectedItem as RouteItem)?.Id ?? 0;
        var rows = _rows.Where(r => selected == 0 || Db.Int(r, "route_id") == selected).ToList();
        var legs = new List<MapLeg>();
        var lines = new List<string>();
        foreach (var r in rows)
        {
            var stop = Db.Str(r, "stop_status");
            var kind = stop switch
            {
                "delivered" => MapPointKind.Done, "arrived" => MapPointKind.Active, "not_delivered" => MapPointKind.Failed, _ => MapPointKind.Pending
            };
            if (r["dest_lat"] != null && r["dest_lon"] != null && r["wh_lat"] != null && r["wh_lon"] != null)
                legs.Add(new MapLeg(Convert.ToDouble(r["wh_lat"]), Convert.ToDouble(r["wh_lon"]), Convert.ToDouble(r["dest_lat"]), Convert.ToDouble(r["dest_lon"]), kind));
            lines.Add($"{Db.Str(r, "route_number")} · {Db.Str(r, "order_number")} · {Db.Str(r, "client_name")} · {Db.Str(r, "delivery_address_snapshot")} · {Fmt.Window(r["planned_time_start"], r["planned_time_end"])} · {Fmt.Map(Fmt.StopStatus)(stop)}");
        }
        _service.Show(legs);
        _service.Refresh();
        _mapControl.Refresh();
        _info.Text = rows.Count == 0
            ? "Нет активных маршрутов для отображения."
            : string.Join("\n", lines.Take(6)) + (lines.Count > 6 ? $"\n… и ещё {lines.Count - 6}" : "");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _service.Dispose();
        base.Dispose(disposing);
    }
}
