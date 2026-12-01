using System.Text.Json;
using WaterRoute.Infrastructure;
using WaterRoute.Models;

namespace WaterRoute.Controls;

/// <summary>Оформление заказа: клиент (для диспетчера), адрес, оплата, корзина из каталога склада.</summary>
public sealed class OrderCartDialog : Form
{
    private readonly IRepository _repo;
    private readonly UserSession _session;
    private readonly bool _dispatcherMode;
    private readonly ComboBox _clientBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont() };
    private readonly ComboBox _addressBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont() };
    private readonly ComboBox _paymentBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Font = UITheme.BodyFont() };
    private readonly TextBox _commentBox = UITheme.CreateTextBox("Комментарий курьеру", false);
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill };
    private readonly Label _totalLabel = UITheme.CreateLabel("Итого: 0,00 ₽", 12F, FontStyle.Bold);
    private readonly Button _okButton = UITheme.CreateButton("Оформить заказ", true, 170);
    private int _loadedWarehouseId = -1;
    private bool _loadingLists;

    public int? CreatedOrderId { get; private set; }
    public string? CreatedOrderNumber { get; private set; }

    public OrderCartDialog(IRepository repo, UserSession session, bool dispatcherMode)
    {
        _repo = repo;
        _session = session;
        _dispatcherMode = dispatcherMode;

        Text = "Новый заказ";
        Font = UITheme.BodyFont();
        BackColor = UITheme.Canvas;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(860, 640);
        MinimumSize = new Size(760, 560);
        ShowInTaskbar = false;

        UITheme.StyleGrid(_grid);
        _grid.ReadOnly = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "sku", HeaderText = "Артикул", ReadOnly = true, FillWeight = 18 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Товар", ReadOnly = true, FillWeight = 46 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "price", HeaderText = "Цена", ReadOnly = true, FillWeight = 14 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "avail", HeaderText = "Доступно", ReadOnly = true, FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "qty", HeaderText = "Кол-во", FillWeight = 12 });
        _grid.CellEndEdit += (_, e) => { NormalizeQty(e.RowIndex); RecalcTotal(); };

        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(20, 14, 20, 0), BackColor = UITheme.Canvas
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Row(string caption, Control control)
        {
            var label = UITheme.CreateLabel(caption, 9.5F, FontStyle.Regular, UITheme.TextMuted);
            label.Anchor = AnchorStyles.Left;
            control.Dock = DockStyle.Fill;
            control.Margin = new Padding(0, 3, 0, 5);
            var r = form.RowCount++;
            form.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            form.Controls.Add(label, 0, r);
            form.Controls.Add(control, 1, r);
        }
        if (dispatcherMode) Row("Клиент *", _clientBox);
        Row("Адрес доставки *", _addressBox);
        Row("Способ оплаты *", _paymentBox);
        Row("Комментарий", _commentBox);

        var cancel = UITheme.CreateButton("Отмена", false, 110);
        cancel.DialogResult = DialogResult.Cancel;
        _okButton.Click += async (_, _) => await SubmitAsync();
        var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 64, ColumnCount = 3, Padding = new Padding(20, 10, 20, 0), BackColor = UITheme.Canvas };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _totalLabel.Anchor = AnchorStyles.Left;
        bottom.Controls.Add(_totalLabel, 0, 0);
        bottom.Controls.Add(_okButton, 1, 0);
        bottom.Controls.Add(cancel, 2, 0);
        CancelButton = cancel;

        var gridHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 8, 20, 4), BackColor = UITheme.Canvas };
        gridHost.Controls.Add(_grid);
        Controls.Add(gridHost);
        Controls.Add(bottom);
        Controls.Add(form);

        _clientBox.SelectedIndexChanged += async (_, _) => { if (!_loadingLists) await LoadAddressesAsync(); };
        _addressBox.SelectedIndexChanged += async (_, _) => { if (!_loadingLists) await LoadCatalogAsync(); };
        Shown += async (_, _) => await InitAsync();
    }

    private async Task InitAsync()
    {
        try
        {
            _loadingLists = true;
            var payments = await Db.RowsAsync(_repo, "sp_directories_get_active", new { type = "payment" });
            foreach (var p in payments) _paymentBox.Items.Add(new Option(Db.Str(p, "name"), Db.Str(p, "id")));
            if (_paymentBox.Items.Count > 0) _paymentBox.SelectedIndex = 0;

            if (_dispatcherMode)
            {
                var (clients, _) = await Db.PagedAsync(_repo, "sp_client_list", new { page = 1, limit = 500, search = "", active = (sbyte)1 });
                foreach (var c in clients)
                    _clientBox.Items.Add(new Option($"{Db.Str(c, "full_name")} · {Db.Str(c, "phone")}", Db.Str(c, "id")));
                if (_clientBox.Items.Count > 0) _clientBox.SelectedIndex = 0;
            }
            _loadingLists = false;
            await LoadAddressesAsync();
        }
        catch (Exception ex)
        {
            _loadingLists = false;
            UiErrors.Show(ex, this);
        }
    }

    private int? ClientId => _dispatcherMode
        ? (_clientBox.SelectedItem is Option o ? int.Parse(o.Value) : null)
        : _session.Id;

    private sealed record AddressItem(int Id, int WarehouseId, string Text)
    {
        public override string ToString() => Text;
    }

    private async Task LoadAddressesAsync()
    {
        _loadingLists = true;
        _addressBox.Items.Clear();
        _grid.Rows.Clear();
        _loadedWarehouseId = -1;
        _loadingLists = false;
        if (ClientId is not int clientId) return;
        try
        {
            var addresses = await Db.RowsAsync(_repo, "sp_client_address_list", new { client_id = clientId });
            _loadingLists = true;
            foreach (var a in addresses.Where(a => Convert.ToBoolean(a["active"])))
            {
                var text = $"{Db.Str(a, "city")}, {Db.Str(a, "street")}, {Db.Str(a, "building")}" +
                           (string.IsNullOrEmpty(Db.Str(a, "apartment")) ? "" : $", кв. {Db.Str(a, "apartment")}");
                _addressBox.Items.Add(new AddressItem(Db.Int(a, "id"), Db.Int(a, "warehouse_id"), text));
            }
            if (_addressBox.Items.Count > 0)
            {
                var def = addresses.FirstOrDefault(a => Convert.ToBoolean(a["is_default"]) && Convert.ToBoolean(a["active"]));
                var idx = def == null ? 0 : _addressBox.Items.Cast<AddressItem>().ToList().FindIndex(i => i.Id == Db.Int(def, "id"));
                _addressBox.SelectedIndex = Math.Max(0, idx);
            }
            _loadingLists = false;
            if (_addressBox.Items.Count == 0)
                UiErrors.Info("У клиента нет активных адресов. Добавьте адрес доставки (раздел «Профиль и адреса» или карточка клиента).", this);
            else
                await LoadCatalogAsync();
        }
        catch (Exception ex)
        {
            _loadingLists = false;
            UiErrors.Show(ex, this);
        }
    }

    private async Task LoadCatalogAsync()
    {
        if (_addressBox.SelectedItem is not AddressItem address) return;
        if (address.WarehouseId == _loadedWarehouseId) return;
        try
        {
            var (rows, _) = await Db.PagedAsync(_repo, "sp_catalog_get",
                new { warehouse_id = address.WarehouseId, page = 1, limit = 500, search = "", active_only = (sbyte)1 });
            _grid.Rows.Clear();
            foreach (var r in rows)
            {
                var index = _grid.Rows.Add(Db.Str(r, "sku"), Db.Str(r, "name"), Fmt.Rub(r["price_kopecks"]), Db.Str(r, "available_qty"), "0");
                _grid.Rows[index].Tag = r;
            }
            _loadedWarehouseId = address.WarehouseId;
            RecalcTotal();
        }
        catch (Exception ex)
        {
            UiErrors.Show(ex, this);
        }
    }

    private void NormalizeQty(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _grid.Rows.Count) return;
        var cell = _grid.Rows[rowIndex].Cells["qty"];
        cell.Value = int.TryParse(Convert.ToString(cell.Value), out var q) && q > 0 ? q.ToString() : "0";
    }

    private List<(int ProductId, int Qty, int Available, decimal Price)> CartLines()
    {
        var list = new List<(int, int, int, decimal)>();
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Tag is not IDictionary<string, object?> data) continue;
            if (!int.TryParse(Convert.ToString(row.Cells["qty"].Value), out var qty) || qty <= 0) continue;
            list.Add((Db.Int(data, "product_id"), qty, Db.Int(data, "available_qty"), Convert.ToDecimal(data["price_kopecks"]) / 100m));
        }
        return list;
    }

    private void RecalcTotal() =>
        _totalLabel.Text = $"Итого: {CartLines().Sum(l => l.Qty * l.Price):N2} ₽";

    private async Task SubmitAsync()
    {
        foreach (var i in Enumerable.Range(0, _grid.Rows.Count)) NormalizeQty(i);
        RecalcTotal();
        if (ClientId is not int clientId) { UiErrors.Warn("Выберите клиента.", this); return; }
        if (_addressBox.SelectedItem is not AddressItem address) { UiErrors.Warn("Выберите адрес доставки.", this); return; }
        if (_paymentBox.SelectedItem is not Option payment) { UiErrors.Warn("Выберите способ оплаты.", this); return; }

        var lines = CartLines();
        if (lines.Count == 0) { UiErrors.Warn("Добавьте в заказ хотя бы один товар (укажите количество).", this); return; }
        var over = lines.FirstOrDefault(l => l.Qty > l.Available);
        if (over.Qty > 0) { UiErrors.Warn("Количество одного из товаров больше доступного остатка на складе.", this); return; }

        var itemsJson = JsonSerializer.Serialize(lines.Select(l => new { product_id = l.ProductId, qty = l.Qty }));
        _okButton.Enabled = false;
        try
        {
            var proc = _dispatcherMode ? "sp_order_create_dispatcher" : "sp_order_create_client";
            var result = await _repo.ExecuteWithOutputsAsync(proc,
                new { client_id = clientId, address_id = address.Id, payment_method_id = int.Parse(payment.Value), comment = _commentBox.Text.Trim(), items_json = itemsJson },
                new[] { "p_order_id", "p_status" });
            CreatedOrderId = Convert.ToInt32(result["p_order_id"]);
            var sets = await Db.SetsAsync(_repo, "sp_order_get", new { order_id = CreatedOrderId });
            CreatedOrderNumber = sets.Count > 0 && sets[0].Count > 0 ? Convert.ToString(sets[0][0]["order_number"]) : null;
            var status = Fmt.OrderStatus.TryGetValue(Convert.ToString(result["p_status"]) ?? "", out var s) ? s : Convert.ToString(result["p_status"]);
            UiErrors.Info($"Заказ {CreatedOrderNumber} оформлен. Статус: {status}.", this);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UiErrors.Show(ex, this);
        }
        finally
        {
            _okButton.Enabled = true;
        }
    }
}
