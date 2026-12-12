namespace ApexPost.Infrastructure.VulnDemo;

/// <summary>
/// WEEK 6 VULNERABILITY DEMO (branch week6-vuln-demo, never merged; VULN-DEMO.md): connection settings for a reporting database.
/// </summary>
public static class ReportingDefaults
{
    // VULNERABLE (hard-coded credentials): a database user and its password in the source code, so they are in every clone and in
    // the Git history for good. (Fictional server, user and password.)
    public const string ConnectionString =
        "Server=(localdb)\\MSSQLLocalDB;Database=ApexPostReports;User Id=apexpost_reports;Password=Rep0rts!Demo2026;TrustServerCertificate=True";
}
