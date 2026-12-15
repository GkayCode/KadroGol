using KadroTamam.Api;
using Xunit;

namespace KadroTamam.Tests;

public sealed class LocationCatalogTests
{
    private readonly LocationCatalog catalog = LocationCatalog.LoadEmbedded();

    [Fact]
    public void CatalogContainsEveryProvinceAndDistrictIncludingKocaeli()
    {
        Assert.Equal(81, catalog.Provinces.Count);
        Assert.Equal(973, catalog.Provinces.Sum(province => province.Districts.Count));
        Assert.Contains(catalog.Provinces, province => province.Name == "Kocaeli");
    }

    [Fact]
    public void DistrictMustBelongToSelectedProvinceAndNamesAreTurkishCaseInsensitive()
    {
        Assert.True(catalog.TryResolve("İSTANBUL", "kadıköy", out var province, out var district));
        Assert.Equal("İstanbul", province.Name);
        Assert.Equal("Kadıköy", district.Name);
        Assert.False(catalog.TryResolve("Kocaeli", "Kadıköy", out _, out _));
    }
}
