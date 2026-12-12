using System.ComponentModel.DataAnnotations;
using ApexPost.Client;

namespace ApexPost.Admin.Services;

/// <summary>
/// The create/edit form. On purpose it only checks what a person must not forget (required fields, maximum lengths):
/// the formats and ranges (tracking number pattern, phone pattern, 0.1-70 kg) are the API's rules, and the API's
/// ValidationProblemDetails are shown next to the matching field. So the panel can never disagree with the API (ADMIN-PANEL.md).
/// </summary>
public sealed class ShipmentFormModel
{
    [Required(ErrorMessage = "Enter the tracking number.")]
    [StringLength(12)]
    public string TrackingNumber { get; set; } = "";

    public double WeightKg { get; set; } = 1.0;

    [Required(ErrorMessage = "Enter the recipient's name.")]
    [StringLength(100)]
    public string RecipientName { get; set; } = "";

    [Required(ErrorMessage = "Enter the recipient's phone number.")]
    [StringLength(30)]
    public string RecipientPhone { get; set; } = "";

    [Required(ErrorMessage = "Enter the delivery address.")]
    [StringLength(200)]
    public string RecipientAddress { get; set; } = "";

    [Required(ErrorMessage = "Enter the city.")]
    [StringLength(80)]
    public string RecipientCity { get; set; } = "";

    private static readonly string[] PropertyNames =
        [nameof(TrackingNumber), nameof(WeightKg), nameof(RecipientName), nameof(RecipientPhone), nameof(RecipientAddress), nameof(RecipientCity)];

    public static ShipmentFormModel From(ShipmentResponseV2 shipment) => new()
    {
        TrackingNumber = shipment.TrackingNumber,
        WeightKg = shipment.WeightKg,
        RecipientName = shipment.Recipient?.Name ?? "",
        RecipientPhone = shipment.Recipient?.Phone ?? "",
        RecipientAddress = shipment.Recipient?.Address ?? "",
        RecipientCity = shipment.Recipient?.City ?? ""
    };

    public CreateShipmentRequest ToCreateRequest() => new()
    {
        TrackingNumber = TrackingNumber.Trim().ToUpperInvariant(),
        WeightKg = WeightKg,
        RecipientName = RecipientName.Trim(),
        RecipientPhone = RecipientPhone.Trim(),
        RecipientAddress = RecipientAddress.Trim(),
        RecipientCity = RecipientCity.Trim()
    };

    public UpdateShipmentRequest ToUpdateRequest() => new()
    {
        WeightKg = WeightKg,
        RecipientName = RecipientName.Trim(),
        RecipientPhone = RecipientPhone.Trim(),
        RecipientAddress = RecipientAddress.Trim(),
        RecipientCity = RecipientCity.Trim()
    };

    /// <summary>
    /// Finds the form property for a field name in a ValidationProblemDetails: "RecipientPhone", "recipientPhone",
    /// "$.recipientPhone" or "request.RecipientPhone" all give RecipientPhone. Null when the error belongs to the whole form.
    /// </summary>
    public static string? PropertyFor(string? serverField)
    {
        if (string.IsNullOrWhiteSpace(serverField))
            return null;

        var name = serverField.Trim();
        if (name.StartsWith("$.", StringComparison.Ordinal))
            name = name[2..];
        var lastDot = name.LastIndexOf('.');
        if (lastDot >= 0)
            name = name[(lastDot + 1)..];

        return PropertyNames.FirstOrDefault(property => string.Equals(property, name, StringComparison.OrdinalIgnoreCase));
    }
}
