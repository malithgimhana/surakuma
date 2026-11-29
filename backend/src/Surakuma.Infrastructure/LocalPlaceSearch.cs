using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Surakuma.Infrastructure;

internal static class LocalPlaceSearch
{
    private sealed record Place(string Name, string Region, string Country, double Latitude, double Longitude,
        int Population, string SearchName, string[] Aliases);

    private static readonly Lazy<ILookup<string, Place>> Places = new(Load);

    public static object Search(string query, string country, CancellationToken ct)
    {
        var term = Normalize(query);
        var matches = new List<(Place Place, int Rank)>();
        if (term.Length >= 2)
        {
            foreach (var place in Places.Value[country])
            {
                ct.ThrowIfCancellationRequested();
                var rank = Rank(place, term);
                if (rank < 4) matches.Add((place, rank));
            }
        }
        var countryName = country switch { "LK" => "Sri Lanka", "IN" => "India", "NP" => "Nepal", _ => country };
        var features = matches.OrderBy(m => m.Rank).ThenByDescending(m => m.Place.Population)
            .ThenBy(m => m.Place.Name, StringComparer.Ordinal).Take(5).Select(m => new
            {
                type = "Feature",
                geometry = new { type = "Point", coordinates = new[] { m.Place.Longitude, m.Place.Latitude } },
                properties = new { label = string.Join(", ", new[] { m.Place.Name, m.Place.Region, countryName }
                    .Where(s => s.Length > 0).Distinct()), source = "GeoNames" }
            }).ToArray();
        return new { type = "FeatureCollection", features };
    }

    private static int Rank(Place place, string term)
    {
        if (place.SearchName == term) return 0;
        if (Array.IndexOf(place.Aliases, term) >= 0) return 1;
        if (place.SearchName.StartsWith(term, StringComparison.Ordinal)) return 2;
        return Array.Exists(place.Aliases, name => name.StartsWith(term, StringComparison.Ordinal)) ? 3 : 4;
    }

    private static string Normalize(string text)
    {
        var value = text.Trim().Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        return string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Replace("railroad station", "railway station", StringComparison.Ordinal);
    }

    private static ILookup<string, Place> Load()
    {
        using var data = typeof(LocalPlaceSearch).Assembly.GetManifestResourceStream("Surakuma.Places.tsv.gz")
            ?? throw new InvalidOperationException("The bundled GeoNames place data is missing.");
        using var gzip = new GZipStream(data, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        var places = new List<Place>();
        while (reader.ReadLine() is { } line)
        {
            var fields = line.Split('\t');
            places.Add(new Place(fields[1], fields[2], fields[0],
                double.Parse(fields[3], CultureInfo.InvariantCulture), double.Parse(fields[4], CultureInfo.InvariantCulture),
                int.Parse(fields[5], CultureInfo.InvariantCulture), Normalize(fields[1]),
                fields[6].Split('|', StringSplitOptions.RemoveEmptyEntries).Select(Normalize).ToArray()));
        }
        return places.ToLookup(place => place.Country, StringComparer.Ordinal);
    }
}
