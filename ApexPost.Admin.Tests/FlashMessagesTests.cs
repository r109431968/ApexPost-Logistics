using ApexPost.Admin.Services;

namespace ApexPost.Admin.Tests;

/// <summary>
/// "Shipment ... was created / saved / deleted" must appear on the page the action goes to. The first version removed it on that
/// very navigation (found by the Playwright run: b-09, b-10, b-13).
/// </summary>
public class FlashMessagesTests
{
    [Fact]
    public void A_message_from_an_action_that_navigates_is_on_the_next_page_and_gone_after_that()
    {
        var flash = new FlashMessages();
        flash.Success("Shipment APX-30000001 was created.");

        flash.Navigated();   // the create page goes to the details page

        Assert.Equal("Shipment APX-30000001 was created.", Assert.Single(flash.Current).Text);

        flash.Navigated();   // the user moves on

        Assert.Empty(flash.Current);
    }

    [Fact]
    public void A_message_about_the_current_page_goes_with_the_next_navigation()
    {
        var flash = new FlashMessages();
        flash.SuccessHere("Status changed to PickedUp.");

        Assert.Single(flash.Current);

        flash.Navigated();

        Assert.Empty(flash.Current);
    }

    [Fact]
    public void Changed_is_raised_when_a_message_comes_and_when_it_goes()
    {
        var flash = new FlashMessages();
        var changes = 0;
        flash.Changed += () => changes++;

        flash.Success("Shipment APX-30000001 was saved.");
        flash.Navigated();
        flash.Navigated();

        Assert.Equal(2, changes);
    }

    [Fact]
    public void Dismiss_removes_the_message_at_once()
    {
        var flash = new FlashMessages();
        flash.Success("Shipment APX-30000001 was deleted.");

        flash.Dismiss(flash.Current[0]);

        Assert.Empty(flash.Current);
    }
}
