using System.Text.Json;
using System.Text.Json.Serialization;
using ApexPost.Courier.Models;

namespace ApexPost.Courier.Services;

/// <summary>
/// System.Text.Json source generation for deliveries.json (replaces Newtonsoft.Json). Generated code needs no reflection, so the
/// Android Release build can trim the app safely. Web defaults: camelCase names, case-insensitive reading.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(List<Delivery>))]
internal sealed partial class DeliveryJsonContext : JsonSerializerContext;
