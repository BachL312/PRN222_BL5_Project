using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using System.Text.RegularExpressions;
using SportBooking.Models;

namespace SportBooking.DAL;

public sealed class DatabaseSetup(AppDbContext context)
{
    public async Task InitializeAsync()
    {
        // Import the supplied SQL only into an empty database. Existing tables/data stay intact.
        var creator = context.GetService<IRelationalDatabaseCreator>();
        if (!await creator.ExistsAsync())
        {
            await creator.CreateAsync();
        }

        if (!await creator.HasTablesAsync())
        {
            var script = Script();
            // The supplied header targets SportsBookingDB; initialization uses the configured
            // connection, including uniquely named test databases, and executes the table body.
            var body = script[script.IndexOf("CREATE TABLE dbo.Roles", StringComparison.Ordinal)..];
            var batches = Regex.Split(body, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            foreach (var batch in batches.Where(sql => !string.IsNullOrWhiteSpace(sql)))
            {
                await context.Database.ExecuteSqlRawAsync(batch);
            }
        }
        await context.Database.ExecuteSqlRawAsync(ReadScript("SportBooking.DAL.OvernightHours.sql"));
        foreach (var statement in SchemaScripts.Statements)
        {
            await context.Database.ExecuteSqlRawAsync(statement);
        }
    }

    public static string Script() => ReadScript("SportBooking.DAL.OriginalSchema.sql");

    private static string ReadScript(string resource)
    {
        using var stream = typeof(DatabaseSetup).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing embedded database script: {resource}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
