using ApexPost.Courier.Offline.Harness;
using ApexPost.Courier.Offline.Storage;
using ApexPost.Courier.Offline.Sync;

// Console harness for the courier offline store (Part A). It works with no network at all.
// All sample data is fictional.

var dataDirectory = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ApexPost", "courier-offline");

// using declarations are disposed in reverse order: the monitor stops listening first, then the database removes its listener token and closes.
using var database = new CourierDatabase(dataDirectory);
var repository = new CouchbaseScanRepository(database);
using var monitor = new PendingScanMonitor(database, repository, Console.Out);
var outbox = new OutboxService(repository, new FakeShipmentUploader(TimeSpan.FromMilliseconds(150)));

Console.WriteLine($"Database '{database.Name}' opened at {database.Path}");
Console.WriteLine($"Indexes: {string.Join(", ", database.IndexNames())}");

// Week 6 (A1, Sonar S3776): the menu loop and the menu actions moved to HarnessMenu, so no single piece is complex
// (the top-level file had a cognitive complexity of 20). The behaviour is the same.
await new HarnessMenu(repository, monitor, outbox).RunAsync();

Console.WriteLine("Closing the database.");
