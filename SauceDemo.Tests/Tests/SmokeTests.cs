using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;

namespace SauceDemo.Tests.Tests;

// Practice tests for saucedemo.com.
// Each test shows a different Playwright / NUnit technique (see the comment above it).
// The private helper LoginAsync is temporary: moving it into a LoginPage class is your Week 1 task.
[Parallelizable(ParallelScope.Self)]
public class PracticeTests : PageTest
{
    public override BrowserNewContextOptions ContextOptions() => new()
    {
        BaseURL = Environment.GetEnvironmentVariable("BASE_URL") ?? "https://www.saucedemo.com"
    };

    private ILocator ErrorMessage => Page.Locator("[data-test='error']");
    private ILocator CartBadge => Page.Locator("[data-test='shopping-cart-badge']");

    private async Task LoginAsync(string username, string password = "secret_sauce")
    {
        await Page.GotoAsync("/");
        await Page.GetByPlaceholder("Username").FillAsync(username);
        await Page.GetByPlaceholder("Password").FillAsync(password);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Login" }).ClickAsync();
    }

    // Technique: negative test + partial text assertion.
    [Test]
    public async Task Login_WithWrongPassword_ShowsError()
    {
        await LoginAsync("standard_user", "wrong_password");

        await Expect(ErrorMessage).ToContainTextAsync("do not match");
    }

    // Technique: data-driven tests with [TestCase] - one method, several runs.
    [TestCase("", "secret_sauce", "Username is required")]
    [TestCase("standard_user", "", "Password is required")]
    public async Task Login_WithMissingField_ShowsRequiredError(string user, string pass, string expected)
    {
        await LoginAsync(user, pass);

        await Expect(ErrorMessage).ToContainTextAsync(expected);
    }

    // Technique: URL assertion with a regex (works with any BASE_URL).
    [Test]
    public async Task Login_WithValidUser_OpensInventoryUrl()
    {
        await LoginAsync("standard_user");

        await Expect(Page).ToHaveURLAsync(new Regex("/inventory\\.html$"));
    }

    // Technique: counting elements - ToHaveCountAsync waits and retries.
    [Test]
    public async Task Inventory_ShowsSixProducts()
    {
        await LoginAsync("standard_user");

        await Expect(Page.Locator("[data-test='inventory-item']")).ToHaveCountAsync(6);
    }

    // Technique: <select> dropdown + reading many values + NUnit ordering constraint.
    [Test]
    public async Task Sort_ByPriceLowToHigh_SortsAscending()
    {
        await LoginAsync("standard_user");

        await Page.Locator("[data-test='product-sort-container']").SelectOptionAsync("lohi");

        var priceLocator = Page.Locator("[data-test='inventory-item-price']");
        await Expect(priceLocator).ToHaveCountAsync(6); // make sure the list is rendered before reading

        var prices = (await priceLocator.AllTextContentsAsync())
            .Select(p => decimal.Parse(p.Trim().TrimStart('$'), CultureInfo.InvariantCulture))
            .ToList();

        Assert.That(prices, Is.Ordered.Ascending);
    }

    // Technique: state change both ways - element appears, then disappears.
    [Test]
    public async Task Cart_AddThenRemoveItem_BadgeDisappears()
    {
        await LoginAsync("standard_user");

        await Page.Locator("[data-test='add-to-cart-sauce-labs-backpack']").ClickAsync();
        await Expect(CartBadge).ToHaveTextAsync("1");

        await Page.Locator("[data-test='remove-sauce-labs-backpack']").ClickAsync();
        await Expect(CartBadge).ToBeHiddenAsync();
    }

    // Technique: multi-page flow + form validation.
    [Test]
    public async Task Checkout_WithoutFirstName_ShowsError()
    {
        await LoginAsync("standard_user");
        await Page.Locator("[data-test='add-to-cart-sauce-labs-backpack']").ClickAsync();
        await Page.Locator("[data-test='shopping-cart-link']").ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Checkout" }).ClickAsync();

        await Page.GetByPlaceholder("Last Name").FillAsync("Smith");
        await Page.GetByPlaceholder("Zip/Postal Code").FillAsync("SW1A 1AA");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).ClickAsync();

        await Expect(ErrorMessage).ToContainTextAsync("First Name is required");
    }

    // Technique: full happy path, asserting the final outcome only.
    [Test]
    public async Task Checkout_WithValidDetails_CompletesOrder()
    {
        await LoginAsync("standard_user");
        await Page.Locator("[data-test='add-to-cart-sauce-labs-backpack']").ClickAsync();
        await Page.Locator("[data-test='shopping-cart-link']").ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Checkout" }).ClickAsync();

        await Page.GetByPlaceholder("First Name").FillAsync("John");
        await Page.GetByPlaceholder("Last Name").FillAsync("Smith");
        await Page.GetByPlaceholder("Zip/Postal Code").FillAsync("SW1A 1AA");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Finish" }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Thank you for your order!" }))
            .ToBeVisibleAsync();
    }

    // Technique: menu interaction + asserting you are back at the start.
    [Test]
    public async Task Logout_FromMenu_ReturnsToLoginPage()
    {
        await LoginAsync("standard_user");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Open Menu" }).ClickAsync();
        await Page.GetByRole(AriaRole.Link, new() { Name = "Logout" }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Login" })).ToBeVisibleAsync();
    }
}