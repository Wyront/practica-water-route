using Mapsui;
using Mapsui.Layers;
using Mapsui.Styles;
using Mapsui.UI.WindowsForms;
using NetTopologySuite.Geometries;
using WaterRoute.Infrastructure;

namespace WaterRoute.Controls;

/// <summary>Контрол карты: обёртка над MapService, которую используют старые страницы-макеты.</summary>
public sealed class RouteMapControl : MapControl
{
    private readonly MapService _mapService;
    private readonly string _mbTilesPath;

    public RouteMapControl()
    {
        _mbTilesPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Maps", "saint-petersburg.mbtiles");
        _mapService = new MapService();
        // Без присвоения Map контрол не знает, что рисовать, и остаётся пустым.
        Map = _mapService.Map;
        Dock = DockStyle.Fill;
        BackColor = System.Drawing.Color.FromArgb(232, 241, 238);
        _mapService.SetCenter(59.9343, 30.3351, 11);
    }

    /// <summary>Рисует маршрут «склад → клиент» и подгоняет масштаб под две точки.</summary>
    public void SetRoute(double warehouseLat, double warehouseLon, double destLat, double destLon,
        MapPointKind kind = MapPointKind.Pending)
    {
        _mapService.SetRoute(warehouseLat, warehouseLon, destLat, destLon, kind);
        Refresh();
    }

    public void SetRoute(NetTopologySuite.Geometries.Point warehouse, NetTopologySuite.Geometries.Point delivery, string? routeNumber = null) =>
        SetRoute(warehouse.Y, warehouse.X, delivery.Y, delivery.X);

    public void ClearRoute() => _mapService.Clear();
    public MapService Service => _mapService;
}
