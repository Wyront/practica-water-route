using WaterRoute.Infrastructure;

namespace WaterRoute.Forms;

public sealed partial class DirectoryManagementForm : BaseEditForm
{
    private readonly IRepository? _repo;
    private readonly Dictionary<string, DataGridView> _grids = new();

    public DirectoryManagementForm() : this(null) { }

    public DirectoryManagementForm(IRepository? repo)
        : base("Справочники", "Администрирование способов оплаты, типов воды, товаров, складов и автомобилей", 1100, 750)
    {
        _repo = repo;
        InitializeComponent();
        footerPanel.Visible = false; // справочник сохраняет изменения сразу, кнопки «Сохранить/Отмена» не нужны
        _tabs.SelectedIndexChanged += (_, _) => RefreshCurrentTab();
        Load += (_, _) => RefreshCurrentTab();
    }

    private string? CurrentType => _tabs.SelectedTab?.Tag as string;

    private DataGridView? GetCurrentGrid() =>
        CurrentType != null && _grids.TryGetValue(CurrentType, out var grid) ? grid : null;

    private IDictionary<string, object?>? SelectedData() =>
        GetCurrentGrid() is { SelectedRows.Count: > 0 } g ? g.SelectedRows[0].Tag as IDictionary<string, object?> : null;

    private Form? CreateEditForm(string type, IDictionary<string, object?>? data) => type switch
    {
        "payment" => new PaymentMethodEditForm(_repo, data),
        "water_type" => new WaterTypeEditForm(_repo, data),
        "product" => new ProductEditForm(_repo, data),
        "warehouse" => new WarehouseEditForm(_repo, data),
        "vehicle" => new VehicleEditForm(_repo, data),
        _ => null
    };

    private void createButton_Click(object? sender, EventArgs e)
    {
        if (CurrentType is not { } type) return;
        using var form = CreateEditForm(type, null);
        if (form != null && form.ShowDialog(this) == DialogResult.OK)
            RefreshCurrentTab();
    }

    private void editButton_Click(object? sender, EventArgs e)
    {
        if (CurrentType is not { } type) return;
        var data = SelectedData();
        if (data == null) { UiErrors.Info("Выберите запись в таблице.", this); return; }
        using var form = CreateEditForm(type, data);
        if (form != null && form.ShowDialog(this) == DialogResult.OK)
            RefreshCurrentTab();
    }

    /// <summary>Деактивирует выбранную запись, а если она уже неактивна — возвращает в работу.</summary>
    private async void deactivateButton_Click(object? sender, EventArgs e)
    {
        if (CurrentType is not { } type) return;
        var data = SelectedData();
        if (data == null) { UiErrors.Info("Выберите запись в таблице.", this); return; }
        if (_repo == null) { UiErrors.Info("Демо-режим: нет подключения к БД.", this); return; }

        var wasActive = Convert.ToBoolean(data["active"]);
        var question = wasActive ? "Деактивировать выбранную запись?" : "Активировать выбранную запись?";
        if (MessageBox.Show(this, question, "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            var active = (sbyte)(wasActive ? 0 : 1);
            var id = Convert.ToInt32(data["id"]);
            switch (type)
            {
                case "payment":
                    await _repo.ExecuteAsync("sp_payment_method_crud", new
                    {
                        action = "UPDATE", id, code = data["code"], name = data["name"], active
                    });
                    break;
                case "water_type":
                    await _repo.ExecuteAsync("sp_water_type_crud", new
                    {
                        action = "UPDATE", id, name = data["name"], volume_l = Convert.ToDecimal(data["volume_l"]), active
                    });
                    break;
                case "product":
                    await _repo.ExecuteAsync("sp_product_crud", new
                    {
                        action = "UPDATE", id, sku = data["sku"], name = data["name"],
                        water_type_id = Convert.ToInt32(data["water_type_id"]),
                        price_kopecks = Convert.ToInt32(data["price_kopecks"]),
                        returnable = (sbyte)(Convert.ToBoolean(data["returnable"]) ? 1 : 0),
                        capacity_units = Convert.ToInt32(data["capacity_units"]), active
                    });
                    break;
                case "warehouse":
                    await _repo.ExecuteAsync("sp_warehouse_crud", new
                    {
                        action = "UPDATE", id, name = data["name"], address = data["address"],
                        latitude = data["latitude"], longitude = data["longitude"], active
                    });
                    break;
                case "vehicle":
                    await _repo.ExecuteAsync("sp_vehicle_crud", new
                    {
                        action = "UPDATE", id, plate = data["plate"], model = data["model"],
                        capacity_units = Convert.ToInt32(data["capacity_units"]), active
                    });
                    break;
            }
            RefreshCurrentTab();
        }
        catch (Exception ex)
        {
            UiErrors.Show(ex, this);
        }
    }

    private void RefreshData() => RefreshCurrentTab();

    /// <summary>
    /// Импорт товаров из CSV: sku;name;water_type;price_rub;returnable;capacity_units.
    /// Существующий артикул обновляется, новый создаётся. Файл проверяется целиком до первой записи.
    /// </summary>
    private async Task ImportProductsAsync()
    {
        if (_repo == null) { UiErrors.Info("Демо-режим: нет подключения к БД.", this); return; }
        if (CurrentType != "product")
        {
            UiErrors.Info("Импорт CSV доступен на вкладке «Товары».", this);
            return;
        }

        using var dialog = new OpenFileDialog { Title = "CSV с товарами", Filter = "CSV (*.csv)|*.csv|Все файлы (*.*)|*.*" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var table = CsvTools.Read(dialog.FileName);
            if (table.Count > 0 && table[0].Length > 3 && !decimal.TryParse(table[0][3].Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out _))
                table.RemoveAt(0); // строка заголовка
            if (table.Count == 0) throw new InvalidOperationException("В файле нет данных.");

            var waterTypes = (await Db.RowsAsync(_repo, "sp_directory_list", new { type = "water_type" }))
                .ToDictionary(r => Db.Str(r, "name").Trim().ToLowerInvariant(), r => Db.Int(r, "id"));
            var existing = (await Db.RowsAsync(_repo, "sp_directory_list", new { type = "product" }))
                .ToDictionary(r => Db.Str(r, "sku").Trim().ToLowerInvariant(), r => r);

            var errors = new List<string>();
            var plan = new List<(string Sku, string Name, int Wt, int Price, bool Returnable, int Capacity)>();
            for (var i = 0; i < table.Count; i++)
            {
                var row = table[i];
                var n = i + 2;
                if (row.Length < 6) { errors.Add($"Строка {n}: нужно 6 столбцов (sku;name;water_type;price_rub;returnable;capacity_units)."); continue; }
                var ok = true;
                if (string.IsNullOrWhiteSpace(row[0]) || string.IsNullOrWhiteSpace(row[1])) { errors.Add($"Строка {n}: артикул и название обязательны."); ok = false; }
                if (!waterTypes.TryGetValue(row[2].Trim().ToLowerInvariant(), out var wt)) { errors.Add($"Строка {n}: тип воды «{row[2]}» не найден в справочнике."); ok = false; }
                if (!decimal.TryParse(row[3].Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var price) || price < 0)
                { errors.Add($"Строка {n}: цена «{row[3]}» некорректна."); ok = false; }
                var returnable = row[4].Trim().ToLowerInvariant() is "1" or "да" or "true" or "yes";
                if (!int.TryParse(row[5], out var capacity) || capacity < 1) { errors.Add($"Строка {n}: «мест» должно быть целым числом от 1."); ok = false; }
                if (ok) plan.Add((row[0].Trim(), row[1].Trim(), wt, (int)Math.Round(price * 100), returnable, capacity));
                if (errors.Count >= 15) { errors.Add("…и другие ошибки."); break; }
            }
            if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));

            int created = 0, updated = 0;
            foreach (var p in plan)
            {
                var found = existing.TryGetValue(p.Sku.ToLowerInvariant(), out var current);
                await _repo.ExecuteAsync("sp_product_crud", new
                {
                    action = found ? "UPDATE" : "CREATE",
                    id = found ? Db.Int(current!, "id") : 0,
                    sku = p.Sku, name = p.Name, water_type_id = p.Wt, price_kopecks = p.Price,
                    returnable = (sbyte)(p.Returnable ? 1 : 0), capacity_units = p.Capacity, active = (sbyte)1
                });
                if (found) updated++; else created++;
            }
            UiErrors.Info($"Импорт завершён: создано — {created}, обновлено — {updated}.", this);
            RefreshCurrentTab();
        }
        catch (Exception ex)
        {
            UiErrors.Warn($"Импорт отклонён, изменений в базе нет.\n\n{UiErrors.Describe(ex)}", this);
        }
    }

    private async void RefreshCurrentTab()
    {
        if (_repo == null || CurrentType is not { } type || GetCurrentGrid() is not { } grid) return;
        try
        {
            var rows = await _repo.QueryAsync<dynamic>("sp_directory_list", new { type });
            var selectedId = SelectedData() is { } cur ? Convert.ToInt32(cur["id"]) : (int?)null;

            grid.Rows.Clear();
            foreach (IDictionary<string, object?> r in rows)
            {
                var active = Convert.ToBoolean(r["active"]) ? "Да" : "Нет";
                string[] cells = type switch
                {
                    "payment" => [Str(r, "name"), active],
                    "water_type" => [Str(r, "name"), Convert.ToDecimal(r["volume_l"]).ToString("0.##"), active],
                    "product" => [Str(r, "sku"), Str(r, "name"), Str(r, "water_type_name"),
                                  (Convert.ToInt32(r["price_kopecks"]) / 100m).ToString("N2") + " ₽",
                                  Str(r, "capacity_units"),
                                  Convert.ToBoolean(r["returnable"]) ? "Возвратная" : "Нет", active],
                    "warehouse" => [Str(r, "name"), Str(r, "address"),
                                    r["latitude"] == null || r["longitude"] == null ? "—" : $"{Convert.ToDecimal(r["latitude"]):0.0000}, {Convert.ToDecimal(r["longitude"]):0.0000}",
                                    active],
                    "vehicle" => [Str(r, "plate"), Str(r, "model"), Str(r, "capacity_units"), active],
                    _ => []
                };
                var index = grid.Rows.Add(cells);
                grid.Rows[index].Tag = r;
                if (active == "Нет")
                    grid.Rows[index].DefaultCellStyle.ForeColor = UITheme.TextMuted;
                if (selectedId != null && Convert.ToInt32(r["id"]) == selectedId)
                    grid.Rows[index].Selected = true;
            }
        }
        catch (Exception ex)
        {
            UiErrors.Show(ex, this);
        }
    }

    private static string Str(IDictionary<string, object?> row, string key) => Convert.ToString(row[key]) ?? "";

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F5) { RefreshCurrentTab(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
