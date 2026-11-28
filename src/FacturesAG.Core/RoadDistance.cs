using System.Globalization;
using System.Text.Json;

namespace FacturesAG.Core;

/// <summary>
/// Distance routière en voiture entre le domicile et l'assemblée, aller et retour séparément, par OpenStreetMap :
/// Nominatim trouve les coordonnées de chaque adresse, puis OSRM calcule le trajet. Gratuit et sans compte ;
/// les deux adresses sont envoyées à ces services pour le calcul.
/// </summary>
public static class RoadDistance
{
    public const string Geocoder = "https://nominatim.openstreetmap.org/search";
    public const string Router = "https://router.project-osrm.org/route/v1/driving/";

    /// <summary>Client web identifié comme le demandent les règles d'utilisation de Nominatim.</summary>
    public static HttpClient CreateClient(string version)
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"FacturesAG/{version} (+https://github.com/EricGloutnez/FacturesAG)");
        return http;
    }

    /// <param name="pause">Attente entre deux recherches d'adresse (Nominatim : une requête par seconde au plus).</param>
    public static async Task<RouteKm> ComputeAsync(string home, string destination, HttpClient http, TimeSpan? pause = null, CancellationToken cancel = default)
    {
        var from = await GeocodeAsync(home, "de votre domicile", http, cancel);
        await Task.Delay(pause ?? TimeSpan.FromSeconds(1.1), cancel);
        var to = await GeocodeAsync(destination, "de l'assemblée", http, cancel);
        var outKm = await RouteAsync(from, to, http, cancel);
        var backKm = await RouteAsync(to, from, http, cancel);
        return new RouteKm(outKm, backKm);
    }

    private static async Task<(string Lat, string Lon)> GeocodeAsync(string address, string what, HttpClient http, CancellationToken cancel)
    {
        var url = $"{Geocoder}?format=jsonv2&limit=1&countrycodes=ca&q={Uri.EscapeDataString(address.Trim())}";
        using var doc = JsonDocument.Parse(await GetAsync(http, url, cancel));
        if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() == 0)
            throw new UserException($"Adresse {what} introuvable sur la carte : « {address.Trim()} ». Vérifiez-la ou entrez les km à la main.");
        var first = doc.RootElement[0];
        return (first.GetProperty("lat").GetString()!, first.GetProperty("lon").GetString()!);
    }

    private static async Task<decimal> RouteAsync((string Lat, string Lon) a, (string Lat, string Lon) b, HttpClient http, CancellationToken cancel)
    {
        using var doc = JsonDocument.Parse(await GetAsync(http, $"{Router}{a.Lon},{a.Lat};{b.Lon},{b.Lat}?overview=false", cancel));
        var root = doc.RootElement;
        if (root.GetProperty("code").GetString() != "Ok" || root.GetProperty("routes").GetArrayLength() == 0)
            throw new UserException("Aucun trajet en voiture trouvé entre ces deux adresses. Entrez les km à la main.");
        var meters = root.GetProperty("routes")[0].GetProperty("distance").GetDouble();
        return Math.Round((decimal)meters / 1000m, 1, MidpointRounding.AwayFromZero);
    }

    private static async Task<string> GetAsync(HttpClient http, string url, CancellationToken cancel)
    {
        try
        {
            using var response = await http.GetAsync(url, cancel);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync(cancel);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new UserException($"Calcul des km impossible (pas d'Internet ou service indisponible). Entrez les km à la main.\n\nDétail : {e.Message}");
        }
    }

    /// <summary>« 19.5 » (au dixième, point décimal).</summary>
    public static string FormatKm(decimal km) => km.ToString("0.#", CultureInfo.InvariantCulture);
}
