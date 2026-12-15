using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace KadroTamam.Api;

public sealed record ProvinceLocation(int Id, string Name, IReadOnlyList<DistrictLocation> Districts);
public sealed record DistrictLocation(int Id, int ProvinceId, string Name);

public sealed class LocationCatalog
{
    private static readonly StringComparer TurkishNameComparer = StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), true);
    private readonly ProvinceLocation[] provinces;
    private readonly Dictionary<int, ProvinceLocation> byId;

    private LocationCatalog(ProvinceLocation[] provinces)
    {
        this.provinces = provinces.OrderBy(item => item.Name, StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), false)).ToArray();
        byId = this.provinces.ToDictionary(item => item.Id);
    }

    public IReadOnlyList<ProvinceLocation> Provinces => provinces;

    public static LocationCatalog LoadEmbedded()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("KadroTamam.Api.Data.turkiye-locations-2025.json")
            ?? throw new InvalidOperationException("Türkiye il/ilçe kataloğu derlemeye eklenmemiş.");
        var source = JsonSerializer.Deserialize<ProvinceData[]>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("Türkiye il/ilçe kataloğu okunamadı.");
        if (source.Length != 81 || source.Sum(item => item.Districts.Length) != 973)
            throw new InvalidOperationException("Türkiye il/ilçe kataloğunun kayıt sayısı beklenen 81 il ve 973 ilçeyle uyuşmuyor.");

        var provinces = source.Select(province => new ProvinceLocation(province.Id, province.Name,
            province.Districts.Select(district => new DistrictLocation(district.Id, province.Id, district.Name)).ToArray())).ToArray();
        return new LocationCatalog(provinces);
    }

    public bool TryGetProvince(int id, out ProvinceLocation province) => byId.TryGetValue(id, out province!);

    public bool TryGetProvince(string? name, out ProvinceLocation province)
    {
        province = provinces.FirstOrDefault(item => TurkishNameComparer.Equals(item.Name, name?.Trim()))!;
        return province is not null;
    }

    public IReadOnlyList<DistrictLocation> GetDistricts(int provinceId) =>
        byId.TryGetValue(provinceId, out var province) ? province.Districts : [];

    public bool TryResolve(string? city, string? district, out ProvinceLocation province, out DistrictLocation selectedDistrict)
    {
        province = null!;
        selectedDistrict = null!;
        if (string.IsNullOrWhiteSpace(city) || string.IsNullOrWhiteSpace(district)) return false;
        if (!TryGetProvince(city, out province)) return false;
        var districtMatch = province.Districts.FirstOrDefault(item => TurkishNameComparer.Equals(item.Name, district.Trim()));
        if (districtMatch is null) { province = null!; return false; }
        selectedDistrict = districtMatch;
        return true;
    }

    private sealed class ProvinceData
    {
        public int Id { get; init; }
        public string Name { get; init; } = "";
        public DistrictData[] Districts { get; init; } = [];
    }

    private sealed class DistrictData
    {
        public int Id { get; init; }
        public string Name { get; init; } = "";
    }
}
