using ApexPost.Admin.Services;
using ApexPost.Client;

namespace ApexPost.Admin.Tests;

/// <summary>Server validation errors land next to the right input, and the form sends clean values.</summary>
public class ShipmentFormModelTests
{
    [Theory]
    [InlineData("RecipientPhone", "RecipientPhone")]
    [InlineData("recipientPhone", "RecipientPhone")]
    [InlineData("$.weightKg", "WeightKg")]
    [InlineData("request.RecipientCity", "RecipientCity")]
    [InlineData("request", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void PropertyFor_MapsServerFieldNames(string? serverField, string? expected)
    {
        Assert.Equal(expected, ShipmentFormModel.PropertyFor(serverField));
    }

    [Fact]
    public void ToCreateRequest_TrimsAndUppercasesTheTrackingNumber()
    {
        var model = new ShipmentFormModel
        {
            TrackingNumber = "  apx-10000099 ",
            WeightKg = 2.5,
            RecipientName = " Asha Verma ",
            RecipientPhone = "+44 7700 900123",
            RecipientAddress = "1 High Street",
            RecipientCity = "Brightport"
        };

        var request = model.ToCreateRequest();

        Assert.Equal("APX-10000099", request.TrackingNumber);
        Assert.Equal("Asha Verma", request.RecipientName);
        Assert.Equal(2.5, request.WeightKg);
    }

    [Fact]
    public void From_CopiesTheShipmentIntoTheForm()
    {
        var shipment = new ShipmentResponseV2
        {
            TrackingNumber = "APX-10000001",
            WeightKg = 1.2,
            Recipient = new RecipientResponse { Name = "Asha Verma", Phone = "+44 7700 900123", Address = "1 High Street", City = "Brightport" }
        };

        var model = ShipmentFormModel.From(shipment);

        Assert.Equal("APX-10000001", model.TrackingNumber);
        Assert.Equal("Brightport", model.RecipientCity);
    }
}
