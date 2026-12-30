using System.Security.Claims;
using KadroGol.Api;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
public sealed class LocationsController : ControllerBase
{
    [HttpGet("/api/locations/provinces")]
    [AllowAnonymous]
    public IResult GetLocationsProvinces([FromServices] LocationCatalog locations)
    => Results.Ok(locations.Provinces.Select(province => new { province.Id, province.Name }));

    [HttpGet("/api/locations/provinces/{provinceId:int}/districts")]
    [AllowAnonymous]
    public IResult GetLocationsProvincesDistrictsById(int provinceId, [FromServices] LocationCatalog locations)
    => locations.TryGetProvince(provinceId, out var province)
            ? Results.Ok(province.Districts.Select(district => new { district.Id, district.Name, district.ProvinceId }))
            : Results.NotFound(new { success = false, message = "İl bulunamadı." });
}
