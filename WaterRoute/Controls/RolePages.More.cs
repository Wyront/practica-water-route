using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using System.Text;
using WaterRoute.Infrastructure;
using WaterRoute.Models;

namespace WaterRoute.Controls;

public static partial class RolePages
{
    private static readonly IReadOnlyList<Option> ActiveFilter =
        [new("Все", ""), new("Активные", "1"), new("Неактивные", "0")];

    private static void ShowDataDialog(IWin32Window owner, string title, DataPage page, Size? size = null)
    {
        using var form = new Form
        {
            Text = title, Size = size ?? new Size(1050, 640), StartPosition = FormStartPosition.CenterParent,
            Font = UITheme.BodyFont(), BackColor = UITheme.Canvas, ShowInTaskbar = false, MinimizeBox = false
        };
        form.Controls.Add(page);
        form.ShowDialog(owner);
    }

    private static string TempPassword()
    {
        const string alphabet = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var chars = new char[10];
        for (var i = 0; i < chars.Length; i++) chars[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        return new string(chars);
    }

    // ===================================================================== Клиенты (диспетчер)
    private static Control ClientsPage(Ctx c) => new DataPage(new DataPageOptions
    {
        Title = "Клиенты",
        Subtitle = "Карточки клиентов, адреса доставки и долг по возвратной таре",
        SearchPlaceholder = "Поиск по ФИО, телефону или e-mail",
        FilterLabel = "Активность:",
        Filters = ActiveFilter,
        Columns =
        [
            new("Клиент", "full_name"), new("E-mail", "email"), new("Телефон", "phone"),
            new("Адресов", "addresses_count"), new("Заказов", "orders_count"), new("Активен", "active", Fmt.YesNo)
        ],
        Loader = async q =>
        {
            var (rows, total) = await Db.PagedAsync(c.Repo, "sp_client_list",
                new { page = q.Page, limit = q.Limit, search = q.Search, active = (sbyte)(q.Filter == "" ? -1 : int.Parse(q.Filter)) });
            return (rows, total);
        },
        RowColor = r => Convert.ToBoolean(r["active"]) ? null : UITheme.TextMuted,
        Actions =
        [
            new RowAction
            {
                Text = "Создать клиента", Primary = true, NeedsRow = false, Width = 160,
                Handler = async ctx =>
                {
                    var a = FieldsDialog.Ask(ctx.Page.Owner, "Новый клиент",
                    [
                        new FieldDef { Key = "name", Label = "ФИО / организация", Required = true },
                        new FieldDef { Key = "phone", Label = "Телефон", Required = true, Placeholder = "+7 900 000-00-00" },
                        new FieldDef { Key = "email", Label = "E-mail (логин)", Required = true }
                    ], "Для клиента создаётся учётная запись с временным паролем — его нужно передать клиенту.",
                    validate: v => !UiErrors.IsValidEmail((string?)v["email"]) ? "Введите корректный e-mail." :
                                   !UiErrors.IsValidPhone((string?)v["phone"]) ? "Телефон указан в неверном формате." : null);
                    if (a == null) return;
                    var password = TempPassword();
                    await c.Repo.ExecuteWithOutputsAsync("sp_user_create_client_by_dispatcher",
                        new { full_name = a["name"], email = a["email"], phone = a["phone"], password_plain = BCrypt.Net.BCrypt.HashPassword(password) },
                        new[] { "p_user_id" });
                    TextDialog.Show(ctx.Page.Owner, "Клиент создан", $"Клиент: {a["name"]}\nЛогин: {a["email"]}\nВременный пароль: {password}\n\nПередайте пароль клиенту. Он сможет изменить его в разделе «Профиль».");
                }
            },
            new RowAction
            {
                Text = "Изменить",
                Handler = async ctx =>
                {
                    var r = ctx.Row!;
                    var a = FieldsDialog.Ask(ctx.Page.Owner, "Редактирование клиента",
                    [
                        new FieldDef { Key = "name", Label = "ФИО / организация", Required = true, Value = Db.Str(r, "full_name") },
                        new FieldDef { Key = "phone", Label = "Телефон", Required = true, Value = Db.Str(r, "phone") },
                        new FieldDef { Key = "email", Label = "E-mail", Required = true, Value = Db.Str(r, "email") },
                        new FieldDef { Key = "active", Label = "Активен", Kind = FieldKind.Check, Value = Convert.ToBoolean(r["active"]), Placeholder = "Клиент может оформлять заказы" }
                    ], validate: v => !UiErrors.IsValidEmail((string?)v["email"]) ? "Введите корректный e-mail." :
                                      !UiErrors.IsValidPhone((string?)v["phone"]) ? "Телефон указан в неверном формате." : null);
                    if (a == null) return;
                    await c.Repo.ExecuteAsync("sp_client_update", new
                    {
                        client_id = Db.Int(r, "id"), full_name = a["name"], phone = a["phone"], email = a["email"], note = "",
                        active = (sbyte)((bool)a["active"]! ? 1 : 0)
                    });
                }
            },
            new RowAction
            {
                Text = "Адреса",
                Handler = ctx =>
                {
                    ShowDataDialog(ctx.Page.Owner, $"Адреса: {Db.Str(ctx.Row!, "full_name")}", AddressPage(c, Db.Int(ctx.Row!, "id"), "Адреса доставки", false));
                    return Task.CompletedTask;
                }
            },
            new RowAction { Text = "Долг по таре", Width = 130, Handler = ctx => ShowDebtAsync(c, ctx.Page.Owner, Db.Int(ctx.Row!, "id"), Db.Str(ctx.Row!, "full_name")) },
            new RowAction
            {
                Text = "Деактивировать", Width = 150,
                TextFor = r => r != null && !Convert.ToBoolean(r["active"]) ? "Активировать" : "Деактивировать",
                Handler = async ctx =>
                {
                    var r = ctx.Row!;
                    var active = Convert.ToBoolean(r["active"]);
                    await c.Repo.ExecuteAsync("sp_client_update", new
                    {
                        client_id = Db.Int(r, "id"), full_name = Db.Str(r, "full_name"), phone = Db.Str(r, "phone"), email = Db.Str(r, "email"),
                        note = "", active = (sbyte)(active ? 0 : 1)
                    });
                }
            }
        ]
    });

    private static async Task ShowDebtAsync(Ctx c, IWin32Window owner, int clientId, string name)
    {
        var rows = await Db.RowsAsync(c.Repo, "sp_container_debt_get", new { client_id = clientId });
        var sb = new StringBuilder($"Долг по возвратной таре: {name}\n{new string('─', 50)}\n");
        if (rows.Count == 0) sb.AppendLine("Долгов нет.");
        foreach (var r in rows)
            sb.AppendLine($"{Db.Str(r, "water_type_name"),-20} выдано {r["issued_qty"],3}, возвращено {r["confirmed_returned_qty"],3}, ожидает {r["pending_returned_qty"],3}, долг {r["current_debt"],3}");
        TextDialog.Show(owner, "Долг по таре", sb.ToString());
    }

    // ----- адреса клиента (диспетчер и сам клиент) -----
    private static DataPage AddressPage(Ctx c, int clientId, string title, bool selfService, IReadOnlyList<RowAction>? extra = null)
    {
        async Task<bool> EditAsync(IWin32Window owner, IDictionary<string, object?>? row)
        {
            var warehouses = await WarehousesAsync(c);
            var a = FieldsDialog.Ask(owner, row == null ? "Новый адрес" : "Редактирование адреса",
            [
                new FieldDef { Key = "warehouse", Label = "Обслуживающий склад", Kind = FieldKind.Combo, Options = warehouses, Required = true, Value = row == null ? null : Db.Str(row, "warehouse_id") },
                new FieldDef { Key = "city", Label = "Город", Required = true, Value = row == null ? "Санкт-Петербург" : Db.Str(row, "city") },
                new FieldDef { Key = "street", Label = "Улица", Required = true, Value = row == null ? "" : Db.Str(row, "street") },
                new FieldDef { Key = "building", Label = "Дом", Required = true, Value = row == null ? "" : Db.Str(row, "building") },
                new FieldDef { Key = "apartment", Label = "Квартира / офис", Value = row == null ? "" : Db.Str(row, "apartment") },
                new FieldDef { Key = "lat", Label = "Широта", Kind = FieldKind.Decimal, Min = -90, Max = 90, DecimalPlaces = 6, Value = row == null ? 59.9343m : row["latitude"] ?? 59.9343m },
                new FieldDef { Key = "lon", Label = "Долгота", Kind = FieldKind.Decimal, Min = -180, Max = 180, DecimalPlaces = 6, Value = row == null ? 30.3351m : row["longitude"] ?? 30.3351m },
                new FieldDef { Key = "default", Label = "По умолчанию", Kind = FieldKind.Check, Placeholder = "Основной адрес доставки", Value = row != null && Convert.ToBoolean(row["is_default"]) },
                new FieldDef { Key = "active", Label = "Активен", Kind = FieldKind.Check, Placeholder = "Доступен для заказов", Value = row == null || Convert.ToBoolean(row["active"]) }
            ], "Координаты нужны для показа точки на карте.");
            if (a == null) return false;
            var isDefault = (sbyte)((bool)a["default"]! ? 1 : 0);
            if (row == null)
                await c.Repo.ExecuteWithOutputsAsync("sp_client_address_add", new
                {
                    client_id = clientId, warehouse_id = int.Parse((string)a["warehouse"]!), city = a["city"], street = a["street"], building = a["building"],
                    apartment = a["apartment"] ?? "", latitude = (decimal)a["lat"]!, longitude = (decimal)a["lon"]!, is_default = isDefault
                }, new[] { "p_address_id" });
            else
                await c.Repo.ExecuteAsync("sp_client_address_update", new
                {
                    address_id = Db.Int(row, "id"), warehouse_id = int.Parse((string)a["warehouse"]!), city = a["city"], street = a["street"], building = a["building"],
                    apartment = a["apartment"] ?? "", latitude = (decimal)a["lat"]!, longitude = (decimal)a["lon"]!, is_default = isDefault,
                    active = (sbyte)((bool)a["active"]! ? 1 : 0)
                });
            return true;
        }

        var actions = new List<RowAction>
        {
            new() { Text = "Добавить адрес", Primary = true, NeedsRow = false, Width = 150, Handler = ctx => EditAsync(ctx.Page.Owner, null) },
            new() { Text = "Изменить", Handler = ctx => EditAsync(ctx.Page.Owner, ctx.Row) },
            new() { Text = "Сделать основным", Width = 160, Handler = ctx => c.Repo.ExecuteAsync("sp_client_address_set_default", new { client_id = clientId, address_id = Db.Int(ctx.Row!, "id") }) }
        };
        if (extra != null) actions.AddRange(extra);

        return new DataPage(new DataPageOptions
        {
            Title = title,
            Subtitle = selfService ? "Адреса доставки, профиль и пароль" : "",
            SearchPlaceholder = null,
            ServerPaging = false,
            Columns =
            [
                new("Город", "city"), new("Улица", "street"), new("Дом", "building"), new("Кв.", "apartment"),
                new("Склад", "warehouse_name"), new("Основной", "is_default", Fmt.YesNo), new("Активен", "active", Fmt.YesNo)
            ],
            Loader = async _ => { var rows = await Db.RowsAsync(c.Repo, "sp_client_address_list", new { client_id = clientId }); return (rows, rows.Count); },
            Actions = actions,
            RowColor = r => Convert.ToBoolean(r["active"]) ? null : UITheme.TextMuted
        });
    }

    // ===================================================================== Профиль клиента
    private static Control ProfilePage(Ctx c) => AddressPage(c, c.UserId, "Профиль и адреса", true,
    [
        new RowAction { Text = "Мои данные", NeedsRow = false, Handler = ctx => EditProfileAsync(c.Repo, c.Session, ctx.Page.Owner, c.Services.GetService<ICurrentUser>()) },
        new RowAction { Text = "Сменить пароль", NeedsRow = false, Width = 150, Handler = ctx => ChangePasswordAsync(c.Repo, c.Session, ctx.Page.Owner) },
        new RowAction { Text = "Долг по таре", NeedsRow = false, Width = 130, Handler = ctx => ShowDebtAsync(c, ctx.Page.Owner, c.UserId, c.Session.FullName) }
    ]);

    /// <summary>Редактирование своих данных (доступно любой роли). Возвращает обновлённую сессию или null.</summary>
    public static async Task<UserSession?> EditProfileAsync(IRepository repo, UserSession session, IWin32Window owner, ICurrentUser? current)
    {
        var rows = await Db.RowsAsync(repo, "sp_user_get_profile", new { user_id = session.Id });
        var profile = rows.FirstOrDefault();
        var a = FieldsDialog.Ask(owner, "Мои данные",
        [
            new FieldDef { Key = "name", Label = "ФИО", Required = true, Value = profile == null ? session.FullName : Db.Str(profile, "full_name") },
            new FieldDef { Key = "phone", Label = "Телефон", Value = profile == null ? "" : Db.Str(profile, "phone") },
            new FieldDef { Key = "email", Label = "E-mail (логин)", Required = true, Value = profile == null ? session.Email : Db.Str(profile, "email") }
        ], validate: v => !UiErrors.IsValidEmail((string?)v["email"]) ? "Введите корректный e-mail." :
                          !UiErrors.IsValidPhone((string?)v["phone"]) ? "Телефон указан в неверном формате." : null);
        if (a == null) return null;
        await repo.ExecuteAsync("sp_client_update", new
        {
            client_id = session.Id, full_name = a["name"], phone = a["phone"], email = a["email"], note = "", active = (sbyte)1
        });
        var updated = session with { FullName = (string)a["name"]!, Email = (string)a["email"]! };
        current?.SetSession(updated);
        UiErrors.Info("Данные сохранены.", owner);
        return updated;
    }

    public static async Task ChangePasswordAsync(IRepository repo, UserSession session, IWin32Window owner)
    {
        var a = FieldsDialog.Ask(owner, "Смена пароля",
        [
            new FieldDef { Key = "old", Label = "Текущий пароль", Kind = FieldKind.Password, Required = true },
            new FieldDef { Key = "new", Label = "Новый пароль", Kind = FieldKind.Password, Required = true, Placeholder = "Не короче 8 символов" },
            new FieldDef { Key = "confirm", Label = "Подтверждение", Kind = FieldKind.Password, Required = true }
        ], validate: v => ((string)v["new"]!).Length < UiErrors.MinPasswordLength ? $"Новый пароль должен быть не короче {UiErrors.MinPasswordLength} символов." :
                          (string)v["new"]! != (string)v["confirm"]! ? "Пароль и подтверждение не совпадают." : null);
        if (a == null) return;

        // Старый пароль проверяем так же, как при входе: сравнение bcrypt-хеша в приложении
        var auth = (await Db.RowsAsync(repo, "sp_auth_login", new { email = session.Email, password_plain = string.Empty })).FirstOrDefault();
        if (auth == null || !BCrypt.Net.BCrypt.Verify((string)a["old"]!, Db.Str(auth, "password_hash")))
        {
            UiErrors.Warn("Текущий пароль указан неверно.", owner);
            return;
        }
        await repo.ExecuteAsync("sp_user_change_password",
            new { user_id = session.Id, old_password = "-", new_password_plain = BCrypt.Net.BCrypt.HashPassword((string)a["new"]!) });
        UiErrors.Info("Пароль изменён.", owner);
    }

    // ===================================================================== Каталог (клиент)
    private static Control CatalogPage(Ctx c) => new DataPage(new DataPageOptions
    {
        Title = "Каталог",
        Subtitle = "Товары склада, обслуживающего ваш основной адрес",
        SearchPlaceholder = "Поиск по названию или артикулу",
        Columns =
        [
            new("Артикул", "sku"), new("Товар", "name"), new("Цена", "price_kopecks", Fmt.Rub),
            new("Доступно", "available_qty"), new("Возвратная тара", "returnable", Fmt.YesNo)
        ],
        Loader = async q =>
        {
            var addresses = await Db.RowsAsync(c.Repo, "sp_client_address_list", new { client_id = c.UserId });
            var address = addresses.FirstOrDefault(a => Convert.ToBoolean(a["active"]) && Convert.ToBoolean(a["is_default"]))
                          ?? addresses.FirstOrDefault(a => Convert.ToBoolean(a["active"]));
            if (address == null)
            {
                UiErrors.Info("Добавьте адрес доставки в разделе «Профиль и адреса», чтобы увидеть каталог.");
                return (new List<IDictionary<string, object?>>(), 0);
            }
            var (rows, total) = await Db.PagedAsync(c.Repo, "sp_catalog_get",
                new { warehouse_id = Db.Int(address, "warehouse_id"), page = q.Page, limit = q.Limit, search = q.Search, active_only = (sbyte)1 });
            return (rows, total);
        },
        Actions =
        [
            new RowAction
            {
                Text = "Оформить заказ", Primary = true, NeedsRow = false, Width = 160,
                Handler = ctx => { using var d = new OrderCartDialog(c.Repo, c.Session, false); d.ShowDialog(ctx.Page.Owner); return Task.CompletedTask; }
            }
        ]
    });

    // ===================================================================== Склад
    private static Control StockPage(Ctx c)
    {
        var actions = new List<RowAction>();
        if (c.IsStorekeeper)
        {
            actions.Add(new RowAction
            {
                Text = "Приход", Primary = true, NeedsRow = false,
                Handler = async ctx =>
                {
                    var a = FieldsDialog.Ask(ctx.Page.Owner, "Приход товара",
                    [
                        new FieldDef { Key = "wh", Label = "Склад", Kind = FieldKind.Combo, Options = await WarehousesAsync(c), Required = true },
                        new FieldDef { Key = "product", Label = "Товар", Kind = FieldKind.Combo, Options = await ProductsAsync(c), Required = true },
                        new FieldDef { Key = "qty", Label = "Количество", Kind = FieldKind.Integer, Min = 1, Max = 100000, Value = 1 },
                        new FieldDef { Key = "comment", Label = "Комментарий", Kind = FieldKind.Multiline }
                    ]);
                    if (a == null) return;
                    await c.Repo.ExecuteAsync("sp_stock_receipt", new
                    {
                        warehouse_id = int.Parse((string)a["wh"]!), product_id = int.Parse((string)a["product"]!), qty = (int)a["qty"]!, comment = a["comment"] ?? "Приход"
                    });
                }
            });
            actions.Add(new RowAction
            {
                Text = "Корректировка", Width = 140,
                Handler = async ctx =>
                {
                    var r = ctx.Row!;
                    var a = FieldsDialog.Ask(ctx.Page.Owner, $"Корректировка: {Db.Str(r, "name")}",
                    [
                        new FieldDef { Key = "qty", Label = "Новый физический остаток", Kind = FieldKind.Integer, Min = 0, Max = 1000000, Value = r["physical_qty"] },
                        new FieldDef { Key = "reason", Label = "Причина", Kind = FieldKind.Multiline, Required = true }
                    ], $"Склад: {Db.Str(r, "warehouse_name")}. Остаток не может быть меньше резерва ({Db.Str(r, "reserved_quantity")}).");
                    if (a == null) return;
                    await c.Repo.ExecuteAsync("sp_stock_adjust", new
                    {
                        warehouse_id = Db.Int(r, "warehouse_id"), product_id = Db.Int(r, "product_id"), new_physical_qty = (int)a["qty"]!, reason = a["reason"]
                    });
                }
            });
        }
        actions.Add(new RowAction
        {
            Text = "Журнал движений", Width = 160,
            Handler = ctx =>
            {
                var r = ctx.Row!;
                ShowDataDialog(ctx.Page.Owner, $"Движения: {Db.Str(r, "name")}, {Db.Str(r, "warehouse_name")}", MovementsPage(c, Db.Int(r, "warehouse_id"), Db.Int(r, "product_id"), $"Движения: {Db.Str(r, "name")}"));
                return Task.CompletedTask;
            }
        });

        return new DataPage(new DataPageOptions
        {
            Title = "Склад",
            Subtitle = "Физический остаток, резерв и доступное количество по складам",
            SearchPlaceholder = null,
            FilterLabel = "Показать:",
            Filters = [new("Все позиции", ""), new("Только с низким остатком", "1")],
            Columns =
            [
                new("Артикул", "sku"), new("Товар", "name"), new("Склад", "warehouse_name"), new("Физически", "physical_qty"),
                new("Резерв", "reserved_quantity"), new("Доступно", "available_qty"), new("Минимум", "min_quantity"), new("Статус", "status")
            ],
            Actions = actions,
            Loader = async q =>
            {
                var (rows, total) = await Db.PagedAsync(c.Repo, "sp_stock_list",
                    new { page = q.Page, limit = q.Limit, warehouse_id = 0, product_id = 0, low_only = (sbyte)(q.Filter == "1" ? 1 : 0) });
                return (rows, total);
            },
            RowColor = r => Convert.ToInt32(r["available_qty"]) <= Convert.ToInt32(r["min_quantity"]) ? UITheme.Danger : null
        });
    }

    private static DataPage MovementsPage(Ctx c, int warehouseId, int productId, string title) => new(new DataPageOptions
    {
        Title = title,
        SearchPlaceholder = null,
        FilterLabel = "Вид:",
        Filters = StatusFilter(Fmt.MovementKind, "Все движения"),
        ShowDateRange = true,
        Columns =
        [
            new("Дата", "occurred_at"), new("Склад", "warehouse"), new("Артикул", "sku"), new("Товар", "product"),
            new("Вид", "kind", Fmt.Map(Fmt.MovementKind)), new("Кол-во", "quantity"), new("Комментарий", "comment")
        ],
        Loader = async q =>
        {
            var (rows, total) = await Db.PagedAsync(c.Repo, "sp_stock_movement_list", new
            {
                page = q.Page, limit = q.Limit, warehouse_id = warehouseId, product_id = productId, kind = q.Filter, date_from = q.DateFrom, date_to = q.DateTo
            });
            return (rows, total);
        }
    });

    // ===================================================================== Тара
    private static Control ContainersPage(Ctx c)
    {
        var actions = new List<RowAction>();
        if (c.IsStorekeeper)
            actions.Add(new RowAction
            {
                Text = "Подтвердить приём", Primary = true, Width = 170,
                EnabledFor = r => r != null && Db.Str(r, "kind") == "returned" && Db.Str(r, "confirmation_status") == "pending",
                Handler = async ctx =>
                {
                    var r = ctx.Row!;
                    var a = FieldsDialog.Ask(ctx.Page.Owner, "Приём возвратной тары",
                        [new FieldDef { Key = "qty", Label = "Принято бутылей", Kind = FieldKind.Integer, Min = 0, Max = Convert.ToDecimal(r["quantity"]), Value = r["quantity"] }],
                        $"Курьер заявил возврат: {Db.Str(r, "quantity")} шт. ({Db.Str(r, "water_type")}), клиент {Db.Str(r, "client_name")}. Укажите фактически принятое количество.",
                        okText: "Подтвердить");
                    if (a == null) return;
                    await c.Repo.ExecuteAsync("sp_container_movement_confirm", new { movement_id = Db.Int(r, "id"), confirmed_qty = (int)a["qty"]!, storekeeper_id = c.UserId });
                    UiErrors.Info("Приём тары подтверждён.", ctx.Page.Owner);
                }
            });
        actions.Add(new RowAction { Text = "Долг клиента", Width = 140, Handler = ctx => ShowDebtAsync(c, ctx.Page.Owner, Db.Int(ctx.Row!, "client_id"), Db.Str(ctx.Row!, "client_name")) });

        return new DataPage(new DataPageOptions
        {
            Title = "Возвратная тара",
            Subtitle = "Выдача и возврат бутылей по всем маршрутам. Кладовщик подтверждает фактически принятое количество",
            SearchPlaceholder = null,
            FilterLabel = "Статус:",
            Filters = [new("Все движения", ""), new("Ожидают приёмки", "pending"), new("Подтверждённые", "confirmed")],
            Columns =
            [
                new("Дата", "occurred_at"), new("Склад", "warehouse"), new("Клиент", "client_name"),
                new("Тип тары", "water_type"), new("Вид", "kind", Fmt.Map(Fmt.ContainerKind)),
                new("Кол-во", "quantity"),
                new("Статус приёмки", "status_code", Fmt.Map(Fmt.ContainerStatus)),
                new("Подтвердил", "confirmed_by_name")
            ],
            Actions = actions,
            Loader = async q =>
            {
                var (rows, total) = await Db.PagedAsync(c.Repo, "sp_container_movement_list",
                    new { page = q.Page, limit = q.Limit, status = q.Filter, warehouse_id = 0 });
                return (rows, total);
            },
            RowColor = r => Db.Str(r, "confirmation_status") == "pending" ? UITheme.Warning : null
        });
    }

    // ===================================================================== Импорт CSV (кладовщик)
    private static Control ImportPage(Ctx c) => new DataPage(new DataPageOptions
    {
        Title = "Импорт CSV",
        Subtitle = "Массовое оприходование товаров. Формат файла: склад;артикул;количество;комментарий (первая строка — заголовок). При любой ошибке файл отклоняется целиком",
        SearchPlaceholder = null,
        FilterLabel = "Вид:",
        Columns =
        [
            new("Дата", "occurred_at"), new("Склад", "warehouse"), new("Артикул", "sku"), new("Товар", "product"),
            new("Кол-во", "quantity"), new("Комментарий", "comment")
        ],
        Loader = async q =>
        {
            var (rows, total) = await Db.PagedAsync(c.Repo, "sp_stock_movement_list",
                new { page = q.Page, limit = q.Limit, warehouse_id = 0, product_id = 0, kind = "receipt", date_from = (DateTime?)null, date_to = (DateTime?)null });
            return (rows, total);
        },
        ImportText = "Загрузить CSV прихода",
        ImportHandler = path => ImportReceiptsAsync(c, path),
        Actions =
        [
            new RowAction
            {
                Text = "Скачать шаблон", NeedsRow = false, Width = 150,
                Handler = ctx =>
                {
                    using var dialog = new SaveFileDialog { FileName = "stock_receipts_template.csv", Filter = "CSV|*.csv" };
                    if (dialog.ShowDialog(ctx.Page.Owner) == DialogResult.OK)
                        CsvTools.Write(dialog.FileName, ["warehouse", "sku", "quantity", "comment"],
                            [["Центральный склад", "WT-019", "50", "Поставка №1"], ["Северный склад", "WT-005", "120", "Поставка №2"]]);
                    return Task.CompletedTask;
                }
            }
        ]
    });

    private static async Task<string> ImportReceiptsAsync(Ctx c, string path)
    {
        var table = CsvTools.Read(path);
        if (table.Count == 0) throw new InvalidOperationException("Файл пуст.");
        if (table[0].Length > 2 && !int.TryParse(table[0][2], out _)) table.RemoveAt(0); // заголовок

        var warehouses = (await Db.RowsAsync(c.Repo, "sp_directories_get_active", new { type = "warehouse" }))
            .ToDictionary(r => Db.Str(r, "name").Trim().ToLowerInvariant(), r => Db.Int(r, "id"));
        var products = (await Db.RowsAsync(c.Repo, "sp_directories_get_active", new { type = "product" }))
            .ToDictionary(r => Db.Str(r, "sku").Trim().ToLowerInvariant(), r => Db.Int(r, "id"));

        var errors = new List<string>();
        var lines = new List<(int Wh, int Product, int Qty, string Comment)>();
        for (var i = 0; i < table.Count; i++)
        {
            var row = table[i];
            var n = i + 2; // номер строки в файле с учётом заголовка
            if (row.Length < 3) { errors.Add($"Строка {n}: ожидается минимум 3 столбца."); continue; }
            if (!warehouses.TryGetValue(row[0].Trim().ToLowerInvariant(), out var wh)) errors.Add($"Строка {n}: склад «{row[0]}» не найден.");
            if (!products.TryGetValue(row[1].Trim().ToLowerInvariant(), out var product)) errors.Add($"Строка {n}: артикул «{row[1]}» не найден.");
            if (!int.TryParse(row[2], out var qty) || qty <= 0) errors.Add($"Строка {n}: количество должно быть целым числом больше нуля.");
            if (errors.Count == 0 || errors.Count == 0) lines.Add((wh, product, qty, row.Length > 3 ? row[3] : "Импорт CSV"));
            if (errors.Count >= 15) { errors.Add("…и другие ошибки."); break; }
        }
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
        if (lines.Count == 0) throw new InvalidOperationException("В файле нет строк для импорта.");

        foreach (var l in lines)
            await c.Repo.ExecuteAsync("sp_stock_receipt", new { warehouse_id = l.Wh, product_id = l.Product, qty = l.Qty, comment = l.Comment });
        return $"Импорт выполнен: оприходовано позиций — {lines.Count}, всего единиц — {lines.Sum(l => l.Qty)}.";
    }

    // ===================================================================== Проблемы
    private static Control ProblemsPage(Ctx c)
    {
        var actions = new List<RowAction>
        {
            new()
            {
                Text = "Сообщить о проблеме", Primary = true, NeedsRow = false, Width = 180,
                Handler = async ctx =>
                {
                    var (routes, _) = await Db.PagedAsync(c.Repo, "sp_route_list",
                        new { page = 1, limit = 100, status = "", date = (DateTime?)null, courier_id = c.IsCourier ? c.UserId : 0, warehouse_id = 0, dispatcher_id = 0 });
                    var options = routes.GroupBy(r => Db.Int(r, "id")).Select(g => g.First())
                        .Select(r => new Option($"{Db.Str(r, "route_number")} · {Fmt.Default(r["route_date"])} · {Db.Str(r, "client_name")}", Db.Str(r, "id"))).ToList();
                    if (options.Count == 0) { UiErrors.Info("Нет маршрутов, к которым можно привязать проблему.", ctx.Page.Owner); return; }
                    var a = FieldsDialog.Ask(ctx.Page.Owner, "Новая проблема",
                    [
                        new FieldDef { Key = "route", Label = "Маршрут", Kind = FieldKind.Combo, Options = options, Required = true },
                        new FieldDef { Key = "category", Label = "Категория", Kind = FieldKind.Combo, Options = Fmt.ProblemCategory.Select(kv => new Option(kv.Value, kv.Key)).ToList() },
                        new FieldDef { Key = "message", Label = "Описание", Kind = FieldKind.Multiline, Required = true }
                    ]);
                    if (a == null) return;
                    await c.Repo.ExecuteAsync("sp_problem_create", new
                    {
                        author_id = c.UserId, target_type = "route", target_id = int.Parse((string)a["route"]!), category = a["category"], description = a["message"]
                    });
                }
            }
        };
        if (c.IsDispatcher || c.IsAdmin)
            actions.Add(new RowAction
            {
                Text = "Изменить статус", Width = 150,
                Handler = async ctx =>
                {
                    var r = ctx.Row!;
                    var a = FieldsDialog.Ask(ctx.Page.Owner, "Статус проблемы",
                    [
                        new FieldDef { Key = "status", Label = "Статус", Kind = FieldKind.Combo, Options = Fmt.ProblemStatus.Select(kv => new Option(kv.Value, kv.Key)).ToList(), Value = Db.Str(r, "problem_status") },
                        new FieldDef { Key = "comment", Label = "Комментарий к решению", Kind = FieldKind.Multiline, Value = Db.Str(r, "resolution_comment") }
                    ], validate: v => (string?)v["status"] == "resolved" && string.IsNullOrWhiteSpace((string?)v["comment"]) ? "Для решённой проблемы укажите комментарий." : null);
                    if (a == null) return;
                    await c.Repo.ExecuteAsync("sp_problem_update_status", new
                    {
                        problem_id = Db.Int(r, "id"), status = a["status"], resolution_comment = a["comment"] ?? "", resolver_id = c.UserId
                    });
                }
            });

        return new DataPage(new DataPageOptions
        {
            Title = "Проблемы",
            Subtitle = c.IsCourier ? "Ваши обращения по маршрутам" : "Проблемы по доставке: недоставки, отсутствие клиента, повреждения",
            SearchPlaceholder = null,
            FilterLabel = "Статус:",
            Filters = StatusFilter(Fmt.ProblemStatus),
            ShowDateRange = true,
            Columns =
            [
                new("Создана", "created_at"), new("Категория", "category", Fmt.Map(Fmt.ProblemCategory)), new("Автор", "author_name"),
                new("Статус", "problem_status", Fmt.Map(Fmt.ProblemStatus)), new("Описание", "message"), new("Решение", "resolution_comment")
            ],
            Actions = actions,
            Loader = async q =>
            {
                var (rows, total) = await Db.PagedAsync(c.Repo, "sp_problem_list",
                    new { page = q.Page, limit = c.IsCourier ? 500 : q.Limit, status = q.Filter, category = "", date_from = q.DateFrom, date_to = q.DateTo });
                if (c.IsCourier)
                {
                    rows = rows.Where(r => Db.Int(r, "author_id") == c.UserId).ToList();
                    return (rows, rows.Count);
                }
                return (rows, total);
            },
            RowColor = r => Db.Str(r, "problem_status") == "resolved" ? UITheme.TextMuted : Db.Str(r, "problem_status") == "open" ? UITheme.Danger : null
        });
    }

    // ===================================================================== Отзывы
    private static Control ClientReviewsPage(Ctx c) => new DataPage(new DataPageOptions
    {
        Title = "Отзывы",
        Subtitle = "Доставленные заказы: оцените курьера и заказ",
        SearchPlaceholder = null,
        Columns = [new("Заказ", "order_number"), new("Адрес", "delivery_address_snapshot"), new("Дата", "delivery_date"), new("Статус", "status", Fmt.Map(Fmt.OrderStatus))],
        Loader = async q =>
        {
            var (rows, total) = await Db.PagedAsync(c.Repo, "sp_order_list", new
            {
                page = q.Page, limit = q.Limit, search = "", status = "delivered", date_from = (DateTime?)null, date_to = (DateTime?)null,
                warehouse_id = 0, courier_id = 0, client_id = c.UserId
            });
            return (rows, total);
        },
        Actions = [new RowAction { Text = "Оставить отзыв", Primary = true, Width = 160, Handler = ctx => ReviewDialogAsync(c, ctx.Page.Owner, ctx.Row!) }]
    });

    private static Control CourierReviewsPage(Ctx c) => new DataPage(new DataPageOptions
    {
        Title = "Мои отзывы",
        Subtitle = "Оценки и комментарии клиентов о вашей работе",
        SearchPlaceholder = null,
        ServerPaging = false,
        Columns =
        [
            new("Дата", "created_at"), new("Заказ", "order_number"), new("Клиент", "client_name"),
            new("Оценка курьера", "courier_rating"), new("Отзыв о курьере", "courier_text"), new("Оценка заказа", "order_rating"), new("Отзыв о заказе", "order_text")
        ],
        Loader = async _ => { var rows = await Db.RowsAsync(c.Repo, "sp_review_get_courier", new { courier_id = c.UserId }); return (rows, rows.Count); }
    });

    private static Control RatingPage(Ctx c) => new DataPage(new DataPageOptions
    {
        Title = "Рейтинг курьеров",
        Subtitle = "Средняя оценка и число доставок",
        SearchPlaceholder = null,
        ServerPaging = false,
        Columns =
        [
            new("Курьер", "courier_name"), new("Доставок", "total_deliveries"),
            new("Средняя оценка", "avg_rating", v => v == null ? "—" : Convert.ToDecimal(v).ToString("0.00")), new("Отзывов", "total_reviews")
        ],
        Loader = async _ => { var rows = await Db.RowsAsync(c.Repo, "sp_review_top_couriers", new { limit = 50 }); return (rows, rows.Count); },
        Actions =
        [
            new RowAction
            {
                Text = "Отзывы курьера", Width = 150,
                Handler = ctx =>
                {
                    var courierId = Db.Int(ctx.Row!, "courier_id");
                    var page = new DataPage(new DataPageOptions
                    {
                        Title = $"Отзывы: {Db.Str(ctx.Row!, "courier_name")}", SearchPlaceholder = null, ServerPaging = false,
                        Columns = [new("Дата", "created_at"), new("Заказ", "order_number"), new("Клиент", "client_name"), new("Оценка", "courier_rating"), new("Отзыв", "courier_text")],
                        Loader = async _ => { var rows = await Db.RowsAsync(c.Repo, "sp_review_get_courier", new { courier_id = courierId }); return (rows, rows.Count); }
                    });
                    ShowDataDialog(ctx.Page.Owner, "Отзывы курьера", page);
                    return Task.CompletedTask;
                }
            }
        ]
    });

    // ===================================================================== Отчёты
    private static Control ReportsPage(Ctx c)
    {
        var all = new[]
        {
            (Key: "orders_revenue", Text: "Заказы и выручка", Roles: new[] { UserRole.Admin, UserRole.Dispatcher }),
            (Key: "routes_deliveries", Text: "Маршруты и доставки по курьерам", Roles: new[] { UserRole.Admin, UserRole.Dispatcher, UserRole.Courier }),
            (Key: "stock_movements", Text: "Движение товара на складе", Roles: new[] { UserRole.Admin, UserRole.Storekeeper }),
            (Key: "container_turnover", Text: "Оборот возвратной тары", Roles: new[] { UserRole.Admin, UserRole.Storekeeper }),
            (Key: "problems", Text: "Проблемы доставки", Roles: new[] { UserRole.Admin, UserRole.Dispatcher }),
            (Key: "my_orders", Text: "Мои заказы и суммы", Roles: new[] { UserRole.Client })
        };
        var allowed = all.Where(r => r.Roles.Contains(c.Role)).Select(r => new Option(r.Text, r.Key)).ToList();
        if (allowed.Count == 0) allowed.Add(new Option("Мои заказы и суммы", "my_orders"));

        return new DataPage(new DataPageOptions
        {
            Title = "Отчёты",
            Subtitle = "Выберите отчёт и период. «Экспорт CSV/PDF» сохраняет текущий отчёт в файл",
            SearchPlaceholder = null,
            FilterLabel = "Отчёт:",
            Filters = allowed,
            ShowDateRange = true,
            DefaultDateFrom = DateTime.Today.AddMonths(-1),
            DefaultDateTo = DateTime.Today,
            ServerPaging = false,
            Loader = async q =>
            {
                var from = q.DateFrom ?? new DateTime(2000, 1, 1);
                var to = q.DateTo ?? DateTime.Today.AddYears(5);
                List<IDictionary<string, object?>> rows;
                switch (q.Filter)
                {
                    case "routes_deliveries":
                        rows = await Db.RowsAsync(c.Repo, "sp_report_routes_deliveries", new { date_from = from, date_to = to, courier_id = c.IsCourier ? c.UserId : 0 });
                        foreach (var r in rows) r["status"] = Fmt.Map(Fmt.RouteStatus)(r["status"]);
                        break;
                    case "my_orders":
                        rows = await Db.RowsAsync(c.Repo, "sp_report_client_orders", new { client_id = c.UserId, date_from = from, date_to = to });
                        foreach (var r in rows) r["status"] = Fmt.Map(Fmt.OrderStatus)(r["status"]);
                        break;
                    case "stock_movements":
                        rows = await Db.RowsAsync(c.Repo, "sp_report_stock_movements", new { date_from = from, date_to = to, warehouse_id = 0 });
                        foreach (var r in rows.Where(r => r.ContainsKey("kind"))) r["kind"] = Fmt.Map(Fmt.MovementKind)(r["kind"]);
                        break;
                    case "container_turnover":
                        rows = await Db.RowsAsync(c.Repo, "sp_report_container_turnover", new { date_from = from, date_to = to });
                        break;
                    case "problems":
                        rows = await Db.RowsAsync(c.Repo, "sp_report_problems", new { date_from = from, date_to = to, status = "" });
                        foreach (var r in rows)
                        {
                            if (r.ContainsKey("category")) r["category"] = Fmt.Map(Fmt.ProblemCategory)(r["category"]);
                            if (r.ContainsKey("problem_status")) r["problem_status"] = Fmt.Map(Fmt.ProblemStatus)(r["problem_status"]);
                        }
                        break;
                    default:
                        rows = await Db.RowsAsync(c.Repo, "sp_report_orders_revenue", new { date_from = from, date_to = to, warehouse_id = 0, status = "" });
                        foreach (var r in rows) r["status"] = Fmt.Map(Fmt.OrderStatus)(r["status"]);
                        break;
                }
                return (rows, rows.Count);
            }
        });
    }

    // ===================================================================== Календарь
    private static Control CalendarPage(Ctx c) => new DataPage(new DataPageOptions
    {
        Title = "Календарь доставок",
        Subtitle = "Заказы по датам доставки с окном времени и курьером",
        SearchPlaceholder = null,
        ShowDateRange = true,
        DefaultDateFrom = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1),
        DefaultDateTo = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1).AddDays(-1),
        ServerPaging = false,
        Columns =
        [
            new("Дата", "delivery_date"), new("Окно", "planned_time_start"), new("Заказ", "order_number"), new("Клиент", "client_name"),
            new("Маршрут", "route_number"), new("Курьер", "courier_name"), new("Точка", "stop_status", Fmt.Map(Fmt.StopStatus))
        ],
        Loader = async q =>
        {
            var rows = await Db.RowsAsync(c.Repo, "sp_calendar_get", new { date_from = q.DateFrom ?? DateTime.Today.AddDays(-30), date_to = q.DateTo ?? DateTime.Today.AddDays(60) });
            foreach (var r in rows) r["planned_time_start"] = Fmt.Window(r["planned_time_start"], r["planned_time_end"]);
            return (rows, rows.Count);
        }
    });

    // ===================================================================== Монитор
    private static Control MonitorPage(Ctx c) => new DataPage(new DataPageOptions
    {
        Title = "Монитор маршрутов",
        Subtitle = "Активные маршруты. Данные обновляются автоматически каждые 30 секунд",
        SearchPlaceholder = null,
        ServerPaging = false,
        AutoRefreshSeconds = 30,
        Columns =
        [
            new("Маршрут", "route_number"), new("Дата", "route_date"), new("Курьер", "courier_name"), new("Автомобиль", "vehicle_plate"),
            new("Заказ", "order_number"), new("Клиент", "client_name"), new("Окно", "planned_time_start"),
            new("Прибытие", "actual_arrival_time"), new("Маршрут", "status", Fmt.Map(Fmt.RouteStatus)), new("Точка", "stop_status", Fmt.Map(Fmt.StopStatus))
        ],
        Loader = async _ =>
        {
            var rows = await Db.RowsAsync(c.Repo, "sp_monitor_get");
            foreach (var r in rows) r["planned_time_start"] = Fmt.Window(r["planned_time_start"], r["planned_time_end"]);
            return (rows, rows.Count);
        }
    });

    // ===================================================================== Уведомления
    private static Control NotificationsPage(Ctx c) => new DataPage(new DataPageOptions
    {
        Title = "Уведомления",
        Subtitle = "Сообщения системы, чата и проблем",
        SearchPlaceholder = null,
        FilterLabel = "Показать:",
        Filters = [new("Все", ""), new("Только новые", "1")],
        Columns =
        [
            new("Дата", "created_at"), new("Тип", "type", Fmt.Map(Fmt.NotificationType)), new("Заголовок", "title"),
            new("Сообщение", "message"), new("Новое", "is_read", v => Convert.ToBoolean(v) ? "" : "●")
        ],
        Loader = async q =>
        {
            var (rows, total) = await Db.PagedAsync(c.Repo, "sp_notification_list",
                new { user_id = c.UserId, page = q.Page, limit = q.Limit, unread_only = (sbyte)(q.Filter == "1" ? 1 : 0) });
            return (rows, total);
        },
        RowColor = r => Convert.ToBoolean(r["is_read"]) ? UITheme.TextMuted : null,
        Actions =
        [
            new RowAction { Text = "Прочитано", Handler = ctx => c.Repo.ExecuteAsync("sp_notification_mark_read", new { notification_id = Db.Int(ctx.Row!, "id"), user_id = c.UserId }) },
            new RowAction
            {
                Text = "Прочитать все", NeedsRow = false, Width = 140,
                Handler = async ctx =>
                {
                    var (rows, _) = await Db.PagedAsync(c.Repo, "sp_notification_list", new { user_id = c.UserId, page = 1, limit = 500, unread_only = (sbyte)1 });
                    foreach (var r in rows)
                        await c.Repo.ExecuteAsync("sp_notification_mark_read", new { notification_id = Db.Int(r, "id"), user_id = c.UserId });
                }
            }
        ]
    });
}
