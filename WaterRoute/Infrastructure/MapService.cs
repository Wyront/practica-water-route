using Mapsui;
using Mapsui.Layers;
using Mapsui.Nts;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling;
using NetTopologySuite.Geometries;
using Brush = Mapsui.Styles.Brush;

namespace WaterRoute.Infrastructure;

public enum MapPointKind { Warehouse, Pending, Active, Done, Failed }

public sealed record MapLeg(double WarehouseLat, double WarehouseLon, double DestLat, double DestLon, MapPointKind DestKind);

/// <summary>Карта OpenStreetMap: склады, точки доставки и линии «склад → клиент».</summary>
public sealed class MapService : IDisposable
{
    // OpenStreetMap блокирует запросы без осмысленного User-Agent — из-за этого карта оставалась пустой.
    // ВАЖНО: заголовок должен быть ASCII; кириллица в User-Agent вызывает
    // HttpRequestException «Request headers must contain only ASCII characters» и плитки не загружаются.
    public const string UserAgent = "WaterRoute/1.0 (training project; admin@water.test)";

    private readonly Map _map;
    private MemoryLayer? _routeLayer;
    private MemoryLayer? _markersLayer;
    private bool _disposed;

    public MapService()
    {
        _map = new Map();
        _map.Layers.Add(OpenStreetMap.CreateTileLayer(UserAgent));
    }

    public Map Map => _map;

    /// <summary>Центр карты и масштаб в «уровнях» OSM (11 — город, 15 — район).</summary>
    public void SetCenter(double latitude, double longitude, int zoomLevel = 11)
    {
        var center = SphericalMercator.FromLonLat(longitude, latitude);
        _map.Navigator.CenterOn(center.x, center.y);
        // Navigator.ZoomTo принимает разрешение (метров на пиксель), а не уровень масштаба
        _map.Navigator.ZoomTo(156543.03392 / Math.Pow(2, zoomLevel));
    }

    public void Clear() => Show([]);

    /// <summary>Показывает один маршрут «склад → адрес клиента» (используется RouteMapControl).</summary>
    public void SetRoute(double warehouseLat, double warehouseLon, double destLat, double destLon,
        MapPointKind kind = MapPointKind.Pending) =>
        Show([new MapLeg(warehouseLat, warehouseLon, destLat, destLon, kind)]);

    /// <summary>Показывает только точки (без линий), например адреса клиента.</summary>
    public void ShowPoints(IEnumerable<(double Lat, double Lon, MapPointKind Kind)> points)
    {
        if (_routeLayer != null) { _map.Layers.Remove(_routeLayer); _routeLayer = null; }
        if (_markersLayer != null) { _map.Layers.Remove(_markersLayer); _markersLayer = null; }

        var markers = new List<IFeature>();
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var p in points)
        {
            var c = SphericalMercator.FromLonLat(p.Lon, p.Lat);
            minX = Math.Min(minX, c.x); maxX = Math.Max(maxX, c.x);
            minY = Math.Min(minY, c.y); maxY = Math.Max(maxY, c.y);
            markers.Add(Marker(c.x, c.y, KindColor(p.Kind), 16));
        }

        _markersLayer = new MemoryLayer { Name = "Markers", Features = markers };
        _map.Layers.Add(_markersLayer);

        if (markers.Count == 0) return;
        var pad = Math.Max(1500, Math.Max(maxX - minX, maxY - minY) * 0.18);
        _map.Navigator.ZoomToBox(new MRect(minX - pad, minY - pad, maxX + pad, maxY + pad));
        Refresh();
    }

    /// <summary>Перерисовка после изменения слоёв — иначе WinForms-контрол показывает старый кадр.</summary>
    public void Refresh() => _map.Refresh(Mapsui.ChangeType.Discrete);

    /// <summary>Показывает набор маршрутов и подгоняет масштаб так, чтобы все точки были видны.</summary>
    public void Show(IReadOnlyList<MapLeg> legs)
    {
        if (_routeLayer != null) _map.Layers.Remove(_routeLayer);
        if (_markersLayer != null) _map.Layers.Remove(_markersLayer);

        var lines = new List<IFeature>();
        var markers = new List<IFeature>();
        var seenWarehouses = new HashSet<(double, double)>();
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;

        void Extend((double x, double y) p)
        {
            minX = Math.Min(minX, p.x); maxX = Math.Max(maxX, p.x);
            minY = Math.Min(minY, p.y); maxY = Math.Max(maxY, p.y);
        }

        foreach (var leg in legs)
        {
            var wh = SphericalMercator.FromLonLat(leg.WarehouseLon, leg.WarehouseLat);
            var dest = SphericalMercator.FromLonLat(leg.DestLon, leg.DestLat);
            Extend((wh.x, wh.y));
            Extend((dest.x, dest.y));

            var line = new GeometryFeature(new LineString([new Coordinate(wh.x, wh.y), new Coordinate(dest.x, dest.y)]));
            line.Styles.Add(new VectorStyle { Line = new Mapsui.Styles.Pen(ToColor(UITheme.Primary), 3) });
            lines.Add(line);

            if (seenWarehouses.Add((leg.WarehouseLat, leg.WarehouseLon)))
                markers.Add(Marker(wh.x, wh.y, UITheme.Primary, 20));
            markers.Add(Marker(dest.x, dest.y, KindColor(leg.DestKind), 16));
        }

        _routeLayer = new MemoryLayer { Name = "Routes", Features = lines };
        _markersLayer = new MemoryLayer { Name = "Markers", Features = markers };
        _map.Layers.Add(_routeLayer);
        _map.Layers.Add(_markersLayer);

        if (legs.Count == 0) return;
        var pad = Math.Max(1500, Math.Max(maxX - minX, maxY - minY) * 0.18);
        _map.Navigator.ZoomToBox(new MRect(minX - pad, minY - pad, maxX + pad, maxY + pad));
        Refresh();
    }

    private static GeometryFeature Marker(double x, double y, System.Drawing.Color fill, double size)
    {
        var feature = new GeometryFeature(new NetTopologySuite.Geometries.Point(x, y));
        feature.Styles.Add(new SymbolStyle
        {
            SymbolType = SymbolType.Ellipse,
            SymbolScale = size / 20.0,
            Fill = new Brush(ToColor(fill)),
            Outline = new Mapsui.Styles.Pen(ToColor(UITheme.Surface), 3)
        });
        return feature;
    }

    public static System.Drawing.Color KindColor(MapPointKind kind) => kind switch
    {
        MapPointKind.Done => System.Drawing.Color.FromArgb(22, 163, 74),
        MapPointKind.Active => System.Drawing.Color.FromArgb(245, 158, 11),
        MapPointKind.Failed => System.Drawing.Color.FromArgb(107, 114, 128),
        MapPointKind.Pending => UITheme.Danger,
        _ => UITheme.Primary
    };

    private static Mapsui.Styles.Color ToColor(System.Drawing.Color color) => new(color.R, color.G, color.B, color.A);

    public void Dispose()
    {
        if (_disposed) return;
        _map.Layers.Clear();
        _disposed = true;
    }
}
