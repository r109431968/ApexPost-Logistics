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
        // VULNERABLE (SQL injection): the city is pasted into the SQL text, so it can end the string and add SQL of its own.
        // city = ' OR 1=1--  returns every shipment; city = x'; WAITFOR DELAY '0:0:5'--  makes the database wait.
        var parcels = await db.Parcels
            .FromSqlRaw($"SELECT * FROM Parcels WHERE RecipientCity = '{city}'")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return parcels.Select(parcel => parcel.TrackingNumber).ToList();
    }
}
