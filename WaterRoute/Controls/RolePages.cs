using System.Text;
using Microsoft.Extensions.DependencyInjection;
using WaterRoute.Forms;
using WaterRoute.Infrastructure;
using WaterRoute.Models;

namespace WaterRoute.Controls;

/// <summary>Страницы всех ролей, подключённые к хранимым процедурам БД.</summary>
public static partial class RolePages
{
    private sealed class Ctx
    {
        public required IRepository Repo { get; init; }
        public required UserSession Session { get; init; }
        public required IServiceProvider Services { get; init; }
        public UserRole Role => Session.Role;
        public int UserId => Session.Id;
        public bool IsClient => Role == UserRole.Client;
        public bool IsCourier => Role == UserRole.Courier;
        public bool IsDispatcher => Role == UserRole.Dispatcher;
        public bool IsAdmin => Role == UserRole.Admin;
        public bool IsStorekeeper => Role == UserRole.Storekeeper;
    }

    /// <summary>Возвращает страницу роли или null, если для раздела используется прежняя реализация.</summary>
    public static Control? Create(PageId id, UserSession session, IServiceProvider services)
    {
        var ctx = new Ctx { Repo = services.GetRequiredService<IRepository>(), Session = session, Services = services };
        return (id, session.Role) switch
        {
            (PageId.Users, UserRole.Admin) => UsersPage(ctx),
            (PageId.Orders, _) => OrdersPage(ctx),
            (PageId.Routes, UserRole.Courier) => CourierRoutesPage(ctx),
            (PageId.Routes, UserRole.Client) => ClientDeliveryPage(ctx),
            (PageId.Routes, _) => RoutesPage(ctx),
            (PageId.Clients, UserRole.Dispatcher) => ClientsPage(ctx),
            (PageId.Catalog, UserRole.Client) => CatalogPage(ctx),
            (PageId.Stock, _) => StockPage(ctx),
            (PageId.Containers, _) => ContainersPage(ctx),
            (PageId.Import, UserRole.Storekeeper) => ImportPage(ctx),
            (PageId.Problems, _) => ProblemsPage(ctx),
            (PageId.Reviews, UserRole.Client) => ClientReviewsPage(ctx),
            (PageId.Reviews, UserRole.Courier) => CourierReviewsPage(ctx),
            (PageId.Reviews, _) => RatingPage(ctx),
            (PageId.Chat, _) => new ChatPanel(ctx.Repo, session),
            (PageId.Reports, _) => ReportsPage(ctx),
            (PageId.Calendar, _) => CalendarPage(ctx),
            (PageId.Monitor, _) => MonitorPage(ctx),
            (PageId.Notifications, _) => NotificationsPage(ctx),
            (PageId.Profile, UserRole.Client) => ProfilePage(ctx),
            (PageId.Map, _) => new MapPage(ctx.Repo, session),
            _ => null
        };
    }

    // ===================================================================== общие помощники
    private static IReadOnlyList<Option> StatusFilter(IReadOnlyDictionary<string, string> map, string all = "Все") =>
        new[] { new Option(all, "") }.Concat(map.Select(kv => new Option(kv.Value, kv.Key))).ToList();

    private static Task<(IReadOnlyList<IDictionary<string, object?>> Rows, int Total)> Wrap(List<IDictionary<string, object?>> rows, int? total = null) =>
        Task.FromResult(((IReadOnlyList<IDictionary<string, object?>>)rows, total ?? rows.Count));

    private static async Task<List<Option>> OptionsAsync(IRepository repo, string proc, object? parameters,
        Func<IDictionary<string, object?>, string> text, string idKey = "id", bool paged = false)
    {
        var rows = paged ? (await Db.PagedAsync(repo, proc, parameters)).Rows : await Db.RowsAsync(repo, proc, parameters);
        return rows.Select(r => new Option(text(r), Db.Str(r, idKey))).ToList();
    }

    private static Task<List<Option>> CouriersAsync(Ctx c) =>
        OptionsAsync(c.Repo, "sp_user_list", new { page = 1, limit = 200, search = "", role_code = "courier", active = (sbyte)1 },
            r => Db.Str(r, "full_name"), paged: true);

    private static Task<List<Option>> VehiclesAsync(Ctx c) =>
        OptionsAsync(c.Repo, "sp_directories_get_active", new { type = "vehicle" },
            r => $"{Db.Str(r, "plate")} · {Db.Str(r, "model")} ({Db.Str(r, "capacity_units")})");

    private static Task<List<Option>> WarehousesAsync(Ctx c) =>
        OptionsAsync(c.Repo, "sp_directories_get_active", new { type = "warehouse" }, r => Db.Str(r, "name"));

    private static Task<List<Option>> ProductsAsync(Ctx c) =>
        OptionsAsync(c.Repo, "sp_directories_get_active", new { type = "product" }, r => $"{Db.Str(r, "sku")} · {Db.Str(r, "name")}");

    private static string OrderCard(Dictionary<string, object?> order, List<Dictionary<string, object?>> items,
        List<Dictionary<string, object?>>? history)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Заказ {order["order_number"]}");
        sb.AppendLine(new string('─', 60));
        sb.AppendLine($"Клиент:        {order["client_name"]}  {order["client_phone"]}");
        sb.AppendLine($"Адрес:         {order["delivery_address_snapshot"]}");
        sb.AppendLine($"Склад:         {order["warehouse_name"]}");
        sb.AppendLine($"Дата доставки: {Fmt.Default(order["delivery_date"])}");
        sb.AppendLine($"Статус:        {Fmt.Map(Fmt.OrderStatus)(order["status"])}");
        sb.AppendLine($"Оплата:        {order["payment_method"]}");
        if (!string.IsNullOrWhiteSpace(Convert.ToString(order["comment"])))
            sb.AppendLine($"Комментарий:   {order["comment"]}");
        sb.AppendLine();
        sb.AppendLine("Состав заказа:");
        decimal total = 0;
        foreach (var i in items)
        {
            var line = Convert.ToDecimal(i["total_kopecks"]) / 100m;
            total += line;
            sb.AppendLine($"  {Convert.ToString(i["sku"]),-10} {Convert.ToString(i["name"]),-32} {i["quantity"],3} × {Fmt.Rub(i["unit_price_kopecks"]),-12} = {line:N2} ₽");
        }
        sb.AppendLine($"\nИтого: {total:N2} ₽");
        if (history is { Count: > 0 })
        {
            sb.AppendLine("\nИстория статусов:");
            foreach (var h in history)
                sb.AppendLine($"  {Fmt.Default(h["changed_at"])}  {Fmt.Map(Fmt.OrderStatus)(h["old_status"])} → {Fmt.Map(Fmt.OrderStatus)(h["new_status"])}  {h["user_name"]}  {h["note"]}");
        }
        return sb.ToString();
    }

    // ===================================================================== Пользователи (админ)
    private static Control UsersPage(Ctx c)
    {
        var current = c.Services.GetRequiredService<ICurrentUser>();
        UserRowInfo ToInfo(IDictionary<string, object?> r)
        {
            _ = Enum.TryParse<UserRole>(Db.Str(r, "role_code"), true, out var role);
            return new UserRowInfo(Db.Int(r, "id"), Db.Str(r, "full_name"), Db.Str(r, "email"), Db.Str(r, "phone"), role, Convert.ToBoolean(r["active"]));
        }

        return new DataPage(new DataPageOptions
        {
            Title = "Пользователи",
            Subtitle = "Создание, редактирование, сброс пароля и деактивация учётных записей",
            SearchPlaceholder = "Поиск по ФИО, e-mail или телефону",
            FilterLabel = "Роль:",
            Filters = new[] { new Option("Все роли", "") }.Concat(Enum.GetValues<UserRole>().Select(r => new Option(RoleInfo.GetName(r), r.ToString().ToLowerInvariant()))).ToList(),
            Columns =
            [
                new("ФИО", "full_name"), new("E-mail", "email"), new("Телефон", "phone"),
                new("Роль", "role_code", v => Enum.TryParse<UserRole>(Convert.ToString(v), true, out var r) ? RoleInfo.GetName(r) : Convert.ToString(v) ?? ""),
                new("Активен", "active", Fmt.YesNo), new("Создан", "created_at")
            ],
            Loader = q => Db.PagedAsync(c.Repo, "sp_user_list", new { page = q.Page, limit = q.Limit, search = q.Search, role_code = q.Filter, active = (sbyte)-1 })
                .ContinueWith(t => ((IReadOnlyList<IDictionary<string, object?>>)t.Result.Rows, t.Result.Total)),
            RowColor = r => Convert.ToBoolean(r["active"]) ? null : UITheme.TextMuted,
            Actions =
            [
                new RowAction { Text = "Создать", Primary = true, NeedsRow = false, Handler = ctx => { using var f = new UserEditForm(c.Repo, current, null); f.ShowDialog(ctx.Page.Owner); return Task.CompletedTask; } },
                new RowAction { Text = "Изменить", Handler = ctx => { using var f = new UserEditForm(c.Repo, current, ToInfo(ctx.Row!)); f.ShowDialog(ctx.Page.Owner); return Task.CompletedTask; } },
                new RowAction { Text = "Сбросить пароль", Width = 150, Handler = ctx => { var u = ToInfo(ctx.Row!); using var f = new ResetPasswordForm(c.Repo, u.Id, u.FullName); f.ShowDialog(ctx.Page.Owner); return Task.CompletedTask; } },
                new RowAction
                {
                    Text = "Деактивировать", Width = 150,
                    TextFor = r => r != null && !Convert.ToBoolean(r["active"]) ? "Активировать" : "Деактивировать",
                    Handler = async ctx =>
                    {
                        var u = ToInfo(ctx.Row!);
                        var question = u.Active ? $"Деактивировать пользователя {u.FullName}?" : $"Активировать пользователя {u.FullName}?";
                        if (MessageBox.Show(ctx.Page.Owner, question, "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                        await c.Repo.ExecuteAsync("sp_user_set_active", new { user_id = u.Id, active = (sbyte)(u.Active ? 0 : 1), requestor_id = c.UserId });
                    }
                }
            ]
        });
    }

    // ===================================================================== Заказы
    private static Control OrdersPage(Ctx c)
    {
        async Task<Dictionary<string, object?>> OrderHeaderAsync(IDictionary<string, object?> row)
        {
            var sets = await Db.SetsAsync(c.Repo, "sp_order_get", new { order_id = Db.Int(row, "id") });
            return sets[0][0];
        }

        var actions = new List<RowAction>();
        if (c.IsClient || c.IsDispatcher)
            actions.Add(new RowAction
            {
                Text = "Новый заказ", Primary = true, NeedsRow = false,
                Handler = ctx => { using var d = new OrderCartDialog(c.Repo, c.Session, c.IsDispatcher); d.ShowDialog(ctx.Page.Owner); return Task.CompletedTask; }
            });

        actions.Add(new RowAction
        {
            Text = "Просмотр",
            Handler = async ctx =>
            {
                var id = Db.Int(ctx.Row!, "id");
                var sets = await Db.SetsAsync(c.Repo, "sp_order_get", new { order_id = id });
                var history = (await Db.SetsAsync(c.Repo, "sp_order_status_history", new { order_id = id }))[0];
                TextDialog.Show(ctx.Page.Owner, "Карточка заказа", OrderCard(sets[0][0], sets[1], history));
            }
        });

        if (c.IsClient || c.IsDispatcher)
            actions.Add(new RowAction
            {
                Text = "Повторить заказ", Width = 150,
                Handler = async ctx =>
                {
                    var header = await OrderHeaderAsync(ctx.Row!);
                    var clientId = Convert.ToInt32(header["client_id"]);
                    if (MessageBox.Show(ctx.Page.Owner, $"Создать копию заказа {header["order_number"]} по текущим ценам?", "Повтор заказа",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    var result = await c.Repo.ExecuteWithOutputsAsync("sp_order_repeat",
                        new { original_order_id = Db.Int(ctx.Row!, "id"), client_id = clientId }, new[] { "p_order_id", "p_status" });
                    var created = await OrderHeaderAsync(new Dictionary<string, object?> { ["id"] = result["p_order_id"] });
                    UiErrors.Info($"Создан заказ {created["order_number"]}. Статус: {Fmt.Map(Fmt.OrderStatus)(result["p_status"])}.", ctx.Page.Owner);
                }
            });

        if (c.IsDispatcher)
        {
            actions.Add(new RowAction
            {
                Text = "Назначить маршрут", Width = 160,
                Handler = async ctx =>
                {
                    var header = await OrderHeaderAsync(ctx.Row!);
                    if (Convert.ToString(header["status"]) is not ("new" or "planned" or "not_delivered"))
                    {
                        UiErrors.Info("Маршрут можно назначить только для нового, запланированного или недоставленного заказа.", ctx.Page.Owner);
                        return;
                    }
                    await CreateRouteAsync(c, ctx.Page.Owner, Convert.ToInt32(header["id"]), Convert.ToInt32(header["warehouse_id"]),
                        header["delivery_date"] is DateTime d ? d : DateTime.Today);
                }
            });
            actions.Add(new RowAction
            {
                Text = "Автоназначение", Width = 140,
                Handler = async ctx =>
                {
                    await c.Repo.ExecuteAsync("sp_auto_assign_attempt", new { order_id = Db.Int(ctx.Row!, "id") });
                    UiErrors.Info("Выполнена попытка автоматического назначения курьера и автомобиля. Статус заказа обновлён.", ctx.Page.Owner);
                }
            });
        }

        if (c.IsClient)
            actions.Add(new RowAction
            {
                Text = "Оставить отзыв", Width = 150,
                Handler = ctx => ReviewDialogAsync(c, ctx.Page.Owner, ctx.Row!)
            });

        if (c.IsClient || c.IsDispatcher || c.IsAdmin)
            actions.Add(new RowAction
            {
                Text = "Отменить заказ", Width = 150,
                EnabledFor = r => r != null && Db.Str(r, "status") is "new" or "planned" or "not_delivered",
                Handler = async ctx =>
                {
                    var answer = FieldsDialog.Ask(ctx.Page.Owner, "Отмена заказа",
                        [new FieldDef { Key = "reason", Label = "Причина", Kind = FieldKind.Multiline, Required = true }],
                        $"Заказ {Db.Str(ctx.Row!, "order_number")} будет отменён, резерв товара снимется.", okText: "Отменить заказ");
                    if (answer == null) return;
                    await c.Repo.ExecuteAsync("sp_order_cancel", new { order_id = Db.Int(ctx.Row!, "id"), reason = answer["reason"], user_id = c.UserId });
                }
            });

        var columns = new List<ColumnDef> { new("Заказ", "order_number") };
        if (!c.IsClient) columns.Add(new("Клиент", "client_name"));
        columns.AddRange([
            new("Адрес", "delivery_address_snapshot"), new("Склад", "warehouse_name"),
            new("Дата", "delivery_date"), new("Статус", "status", Fmt.Map(Fmt.OrderStatus)), new("Оплата", "payment_method")
        ]);

        return new DataPage(new DataPageOptions
        {
            Title = c.IsClient ? "Мои заказы" : "Заказы",
            Subtitle = c.IsClient
                ? "История заказов: просмотр, повтор, отзыв. Кнопка «Экспорт» формирует отчёт по заказам за выбранный период"
                : "Реестр заказов, назначение маршрутов, отмена",
            SearchPlaceholder = "Поиск по номеру заказа или клиенту",
            Filters = StatusFilter(Fmt.OrderStatus),
            ShowDateRange = true,
            Columns = columns,
            Actions = actions,
            Loader = async q =>
            {
                var (rows, total) = await Db.PagedAsync(c.Repo, "sp_order_list", new
                {
                    page = q.Page, limit = q.Limit, search = q.Search, status = q.Filter,
                    date_from = q.DateFrom, date_to = q.DateTo, warehouse_id = 0, courier_id = 0, client_id = c.IsClient ? c.UserId : 0
                });
                return (rows, total);
            },
            RowColor = r => Db.Str(r, "status") == "cancelled" ? UITheme.TextMuted : Db.Str(r, "status") == "not_delivered" ? UITheme.Danger : null
        });
    }

    private static async Task ReviewDialogAsync(Ctx c, IWin32Window owner, IDictionary<string, object?> orderRow)
    {
        if (Db.Str(orderRow, "status") != "delivered")
        {
            UiErrors.Info("Отзыв можно оставить только о доставленном заказе.", owner);
            return;
        }
        var ratings = Enumerable.Range(1, 5).Select(i => new Option($"{i} — {(i == 5 ? "отлично" : i == 4 ? "хорошо" : i == 3 ? "нормально" : i == 2 ? "плохо" : "ужасно")}", i.ToString())).ToList();
        var answer = FieldsDialog.Ask(owner, $"Отзыв о заказе {Db.Str(orderRow, "order_number")}",
        [
            new FieldDef { Key = "courier_rating", Label = "Оценка курьера", Kind = FieldKind.Combo, Options = ratings, Value = "5" },
            new FieldDef { Key = "courier_text", Label = "Отзыв о курьере", Kind = FieldKind.Multiline },
            new FieldDef { Key = "order_rating", Label = "Оценка заказа", Kind = FieldKind.Combo, Options = ratings, Value = "5" },
            new FieldDef { Key = "order_text", Label = "Отзыв о заказе", Kind = FieldKind.Multiline }
        ], "Оценки курьера и заказа независимы. Повторная отправка заменяет прежний отзыв.");
        if (answer == null) return;
        await c.Repo.ExecuteAsync("sp_review_upsert", new
        {
            order_id = Db.Int(orderRow, "id"), client_id = c.UserId,
            courier_rating = int.Parse((string)answer["courier_rating"]!), courier_text = answer["courier_text"] ?? "",
            order_rating = int.Parse((string)answer["order_rating"]!), order_text = answer["order_text"] ?? ""
        });
        UiErrors.Info("Спасибо! Отзыв сохранён.", owner);
    }

    // ===================================================================== Маршруты
    private static async Task CreateRouteAsync(Ctx c, IWin32Window owner, int orderId, int warehouseId, DateTime date)
    {
        var couriers = await CouriersAsync(c);
        var vehicles = await VehiclesAsync(c);
        if (couriers.Count == 0 || vehicles.Count == 0) { UiErrors.Warn("Нет активных курьеров или автомобилей.", owner); return; }
        var answer = FieldsDialog.Ask(owner, "Назначение маршрута",
        [
            new FieldDef { Key = "courier", Label = "Курьер", Kind = FieldKind.Combo, Options = couriers, Required = true },
            new FieldDef { Key = "vehicle", Label = "Автомобиль", Kind = FieldKind.Combo, Options = vehicles, Required = true },
            new FieldDef { Key = "date", Label = "Дата", Kind = FieldKind.Date, Value = date },
            new FieldDef { Key = "start", Label = "Окно с", Kind = FieldKind.Time, Value = new TimeSpan(9, 0, 0) },
            new FieldDef { Key = "end", Label = "Окно до", Kind = FieldKind.Time, Value = new TimeSpan(12, 0, 0) }
        ], "Один заказ — один маршрут — одна остановка. Курьер и автомобиль должны быть свободны на выбранную дату.",
        validate: v => (TimeSpan)v["end"]! <= (TimeSpan)v["start"]! ? "Окончание окна должно быть позже начала." : null);
        if (answer == null) return;
        await c.Repo.ExecuteWithOutputsAsync("sp_route_create", new
        {
            order_id = orderId, courier_id = int.Parse((string)answer["courier"]!), vehicle_id = int.Parse((string)answer["vehicle"]!),
            dispatcher_id = c.UserId, warehouse_id = warehouseId, route_date = (DateTime)answer["date"]!,
            time_start = (TimeSpan)answer["start"]!, time_end = (TimeSpan)answer["end"]!
        }, new[] { "p_route_id" });
        UiErrors.Info("Маршрут создан, заказ переведён в статус «Запланирован».", owner);
    }

    private static readonly IReadOnlyList<ColumnDef> RouteColumns =
    [
        new("Маршрут", "route_number"), new("Дата", "route_date"), new("Окно", "planned_time_start"),
        new("Склад", "warehouse_name"), new("Заказ", "order_number"), new("Клиент", "client_name"),
        new("Курьер", "courier_name"), new("Автомобиль", "vehicle_plate"), new("Статус", "status", Fmt.Map(Fmt.RouteStatus)),
        new("Точка", "stop_status", Fmt.Map(Fmt.StopStatus))
    ];

    private static Func<DataQuery, Task<(IReadOnlyList<IDictionary<string, object?>> Rows, int Total)>> RouteLoader(Ctx c, int courierId) =>
        async q =>
        {
            var (rows, total) = await Db.PagedAsync(c.Repo, "sp_route_list", new
            {
                page = q.Page, limit = q.Limit, status = q.Filter, date = q.DateFrom, courier_id = courierId, warehouse_id = 0, dispatcher_id = 0
            });
            foreach (var r in rows)
                r["planned_time_start"] = Fmt.Window(r["planned_time_start"], r["planned_time_end"]);
            return (rows, total);
        };

    private static Control RoutesPage(Ctx c)
    {
        var actions = new List<RowAction>();
        if (c.IsDispatcher)
        {
            actions.Add(new RowAction
            {
                Text = "Переназначить", Width = 140,
                Handler = async ctx =>
                {
                    var routeId = Db.Int(ctx.Row!, "id");
                    var couriers = await CouriersAsync(c);
                    var vehicles = await VehiclesAsync(c);
                    var answer = FieldsDialog.Ask(ctx.Page.Owner, $"Переназначение маршрута {Db.Str(ctx.Row!, "route_number")}",
                    [
                        new FieldDef { Key = "courier", Label = "Курьер", Kind = FieldKind.Combo, Options = couriers, Required = true },
                        new FieldDef { Key = "vehicle", Label = "Автомобиль", Kind = FieldKind.Combo, Options = vehicles, Required = true },
                        new FieldDef { Key = "start", Label = "Окно с", Kind = FieldKind.Time, Value = new TimeSpan(9, 0, 0) },
                        new FieldDef { Key = "end", Label = "Окно до", Kind = FieldKind.Time, Value = new TimeSpan(12, 0, 0) }
                    ], validate: v => (TimeSpan)v["end"]! <= (TimeSpan)v["start"]! ? "Окончание окна должно быть позже начала." : null);
                    if (answer == null) return;
                    await c.Repo.ExecuteAsync("sp_route_reassign", new
                    {
                        route_id = routeId, courier_id = int.Parse((string)answer["courier"]!), vehicle_id = int.Parse((string)answer["vehicle"]!),
                        dispatcher_id = c.UserId, time_start = (TimeSpan)answer["start"]!, time_end = (TimeSpan)answer["end"]!
                    });
                }
            });
            actions.Add(new RowAction
            {
                Text = "Отменить маршрут", Width = 160,
                Handler = async ctx =>
                {
                    var answer = FieldsDialog.Ask(ctx.Page.Owner, "Отмена маршрута",
                        [new FieldDef { Key = "reason", Label = "Причина", Kind = FieldKind.Multiline, Required = true }], okText: "Отменить маршрут");
                    if (answer == null) return;
                    await c.Repo.ExecuteAsync("sp_route_cancel", new { route_id = Db.Int(ctx.Row!, "id"), reason = answer["reason"], user_id = c.UserId });
                }
            });
        }
        actions.Add(new RowAction
        {
            Text = "Лист маршрута (PDF/CSV)", Width = 200,
            Handler = async ctx =>
            {
                var sets = await Db.SetsAsync(c.Repo, "sp_pdf_route_sheet", new { route_id = Db.Int(ctx.Row!, "id") });
                var head = sets[0][0];
                var rows = sets[1].Select(s => new[]
                {
                    Fmt.Default(s["stop_number"]), Fmt.Window(s["planned_time_start"], s["planned_time_end"]), Fmt.Default(s["order_number"]),
                    Fmt.Default(s["client_name"]), Fmt.Default(s["delivery_address_snapshot"]), Fmt.Map(Fmt.StopStatus)(s["stop_status"])
                }).ToList();
                ExportUi.Run(ctx.Page.Owner, $"Лист маршрута {head["route_number"]}",
                    ["№", "Окно", "Заказ", "Клиент", "Адрес", "Статус"], rows,
                    [$"Дата: {Fmt.Default(head["route_date"])}   Курьер: {head["courier_name"]}   Автомобиль: {head["vehicle_plate"]}",
                     $"Склад: {head["warehouse_name"]}   Диспетчер: {head["dispatcher_name"]}"]);
            }
        });

        return new DataPage(new DataPageOptions
        {
            Title = "Маршруты",
            Subtitle = "Один заказ — один маршрут — одна остановка. Фильтр по дате — в поле «Период с»",
            SearchPlaceholder = null,
            Filters = StatusFilter(Fmt.RouteStatus),
            ShowDateRange = true,
            Columns = RouteColumns,
            Actions = actions,
            Loader = RouteLoader(c, 0)
        });
    }

    // ----- Курьер -----
    private static Control CourierRoutesPage(Ctx c)
    {
        async Task<Dictionary<string, object?>> RouteAsync(IDictionary<string, object?> row) =>
            (await Db.SetsAsync(c.Repo, "sp_route_get", new { route_id = Db.Int(row, "id") }))[0][0];

        return new DataPage(new DataPageOptions
        {
            Title = "Мои маршруты",
            Subtitle = "Начните маршрут, отметьте прибытие, затем зафиксируйте доставку или причину недоставки",
            SearchPlaceholder = null,
            Filters = StatusFilter(Fmt.RouteStatus),
            ShowDateRange = true,
            Columns = RouteColumns,
            Loader = RouteLoader(c, c.UserId),
            Actions =
            [
                new RowAction
                {
                    Text = "Начать маршрут", Primary = true, Width = 150,
                    EnabledFor = r => Db.Str(r!, "status") == "planned",
                    Handler = async ctx =>
                    {
                        await c.Repo.ExecuteAsync("sp_route_start", new { route_id = Db.Int(ctx.Row!, "id"), courier_id = c.UserId });
                        UiErrors.Info("Маршрут начат. Отметьте прибытие на точку.", ctx.Page.Owner);
                    }
                },
                new RowAction
                {
                    Text = "Прибыл на точку", Width = 150,
                    EnabledFor = r => Db.Str(r!, "status") == "in_progress" && Db.Str(r!, "stop_status") == "pending",
                    Handler = async ctx =>
                    {
                        await c.Repo.ExecuteAsync("sp_route_arrive", new { route_id = Db.Int(ctx.Row!, "id"), courier_id = c.UserId });
                        UiErrors.Info("Прибытие отмечено. Теперь зафиксируйте результат доставки.", ctx.Page.Owner);
                    }
                },
                new RowAction
                {
                    Text = "Доставлено", Width = 130,
                    EnabledFor = r => Db.Str(r!, "status") == "in_progress" && Db.Str(r!, "stop_status") == "arrived",
                    Handler = async ctx =>
                    {
                        var route = await RouteAsync(ctx.Row!);
                        var order = await Db.SetsAsync(c.Repo, "sp_order_get", new { order_id = Convert.ToInt32(route["order_id"]) });
                        var items = order[1];
                        var catalog = (await Db.RowsAsync(c.Repo, "sp_directories_get_active", new { type = "product" }))
                            .ToDictionary(p => Db.Int(p, "id"), p => p);

                        var fields = items.Select(i => new FieldDef
                        {
                            Key = "item_" + i["id"],
                            Label = $"{i["name"]} (заказано {i["quantity"]})",
                            Kind = FieldKind.Integer, Min = 0, Max = Convert.ToDecimal(i["quantity"]), Value = i["quantity"]
                        }).ToList();

                        // Возвратная тара: отдельное поле на каждый тип тары в заказе,
                        // иначе возврат по второму типу терялся и долг считался неверно.
                        var returnableTypes = items
                            .Select(i => catalog.TryGetValue(Convert.ToInt32(i["product_id"]), out var p) && Convert.ToBoolean(p["returnable"]) ? p : null)
                            .Where(p => p != null)
                            .GroupBy(p => Db.Int(p!, "water_type_id"))
                            .Select(g => g.First()!)
                            .ToList();
                        foreach (var p in returnableTypes)
                            fields.Add(new FieldDef
                            {
                                Key = "ret_" + Db.Int(p, "id"),
                                Label = $"Возврат пустой тары: {Db.Str(p, "name")}",
                                Kind = FieldKind.Integer, Min = 0, Max = 500, Value = 0
                            });

                        fields.Add(new FieldDef { Key = "comment", Label = "Комментарий", Kind = FieldKind.Multiline });
                        var answer = FieldsDialog.Ask(ctx.Page.Owner, $"Доставка {Db.Str(ctx.Row!, "route_number")}", fields,
                            "Укажите фактически выданное количество по каждой позиции и сколько пустой тары принято у клиента.",
                            okText: "Завершить доставку", width: 640);
                        if (answer == null) return;

                        var delivered = items
                            .Select(i => new { order_item_id = Convert.ToInt32(i["id"]), qty_delivered = (int)answer["item_" + i["id"]]! })
                            .Where(i => i.qty_delivered > 0)
                            .ToList();
                        if (delivered.Count == 0)
                        {
                            UiErrors.Warn("Укажите выданное количество хотя бы по одной позиции или используйте «Не доставлено».", ctx.Page.Owner);
                            return;
                        }

                        var returned = returnableTypes
                            .Select(p => new { water_type_id = Db.Int(p, "water_type_id"), qty = (int)answer["ret_" + Db.Int(p, "id")]! })
                            .Where(r => r.qty > 0)
                            .ToList();
                        var returnedJson = returned.Count > 0 ? System.Text.Json.JsonSerializer.Serialize(returned) : "[]";

                        await c.Repo.ExecuteAsync("sp_delivery_complete", new
                        {
                            route_id = Db.Int(ctx.Row!, "id"), courier_id = c.UserId,
                            delivered_items_json = System.Text.Json.JsonSerializer.Serialize(delivered),
                            returned_containers_json = returnedJson, comment = answer["comment"] ?? ""
                        });
                        var summary = returned.Count > 0
                            ? $" Возврат тары: {string.Join(", ", returned.Select(r => $"{r.qty} шт. (тип {r.water_type_id})"))} — ожидает подтверждения кладовщиком."
                            : "";
                        UiErrors.Info($"Доставка зафиксирована.{summary}", ctx.Page.Owner);
                    }
                },
                new RowAction
                {
                    Text = "Не доставлено", Width = 140,
                    EnabledFor = r => Db.Str(r!, "status") == "in_progress" && Db.Str(r!, "stop_status") == "arrived",
                    Handler = async ctx =>
                    {
                        var answer = FieldsDialog.Ask(ctx.Page.Owner, "Причина недоставки",
                        [
                            new FieldDef { Key = "category", Label = "Причина", Kind = FieldKind.Combo, Options = Fmt.ProblemCategory.Select(kv => new Option(kv.Value, kv.Key)).ToList() },
                            new FieldDef { Key = "comment", Label = "Комментарий", Kind = FieldKind.Multiline, Required = true }
                        ], "Будет автоматически создана проблема, заказ вернётся в очередь на повторное назначение.", okText: "Подтвердить");
                        if (answer == null) return;
                        await c.Repo.ExecuteAsync("sp_delivery_fail", new
                        {
                            route_id = Db.Int(ctx.Row!, "id"), courier_id = c.UserId, reason_category = answer["category"],
                            comment = answer["comment"], returned_containers_json = "[]"
                        });
                    }
                }
            ]
        });
    }

    // ----- Клиент: доставка -----
    private static Control ClientDeliveryPage(Ctx c) => new DataPage(new DataPageOptions
    {
        Title = "Моя доставка",
        Subtitle = "Заказы, которые запланированы или уже в пути",
        SearchPlaceholder = null,
        ServerPaging = false,
        Columns =
        [
            new("Заказ", "order_number"), new("Адрес", "delivery_address_snapshot"), new("Склад", "warehouse_name"),
            new("Дата", "delivery_date"), new("Статус", "status", Fmt.Map(Fmt.OrderStatus))
        ],
        Loader = async q =>
        {
            var all = new List<IDictionary<string, object?>>();
            foreach (var status in new[] { "in_delivery", "planned", "new" })
                all.AddRange((await Db.PagedAsync(c.Repo, "sp_order_list", new
                {
                    page = 1, limit = 200, search = "", status, date_from = (DateTime?)null, date_to = (DateTime?)null,
                    warehouse_id = 0, courier_id = 0, client_id = c.UserId
                })).Rows);
            return (all, all.Count);
        },
        Actions =
        [
            new RowAction
            {
                Text = "Подробнее",
                Handler = async ctx =>
                {
                    var id = Db.Int(ctx.Row!, "id");
                    var sets = await Db.SetsAsync(c.Repo, "sp_order_get", new { order_id = id });
                    var history = (await Db.SetsAsync(c.Repo, "sp_order_status_history", new { order_id = id }))[0];
                    TextDialog.Show(ctx.Page.Owner, "Заказ", OrderCard(sets[0][0], sets[1], history));
                }
            }
        ]
    });
}
