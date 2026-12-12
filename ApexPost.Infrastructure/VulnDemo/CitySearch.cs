using ApexPost.Infrastructure.Persistence.Sql;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.Infrastructure.VulnDemo;

/// <summary>
/// WEEK 6 VULNERABILITY DEMO (branch week6-vuln-demo, never merged; VULN-DEMO.md): tracking numbers of the shipments to one city.
/// </summary>
public sealed class CitySearch(ApexPostDbContext db)
{
    public async Task<IReadOnlyList<string>> TrackingNumbersInCityAsync(string city, CancellationToken cancellationToken)
    {
        // FIXED (was SQL injection): FromSql turns every {value} of the interpolated string into a DbParameter (@p0), so the city
        // is only ever compared as data. ' OR 1=1-- is now a city name that no shipment has. (LINQ .Where would be just as safe.)
        var parcels = await db.Parcels
            .FromSql($"SELECT * FROM Parcels WHERE RecipientCity = {city}")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return parcels.Select(parcel => parcel.TrackingNumber).ToList();
    }
}
