using Allure.Xunit.Attributes;
using Microsoft.Playwright;
using Xunit;

namespace TopTestApi.Tests;

[AllureSuite("E2E Тестирование TopTest (Playwright)")]
public class E2ETests
{
    private const string BaseUrl = "http://localhost:8000";

    private static async Task<(IPlaywright pw, IBrowser browser, IPage page)> StartBrowserAsync()
    {
        var pw = await Playwright.CreateAsync();
        var browser = await pw.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = false,
            SlowMo = 200
        });
        var page = await browser.NewPageAsync();
        return (pw, browser, page);
    }

    private static async Task<string> RegisterNewUserAsync(IPage page)
    {
        var suffix = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()[^7..];
        var username = $"u{suffix}";
        var phone = $"+7999{suffix}";

        await page.GotoAsync($"{BaseUrl}/registration.html");
        await page.FillAsync("#firstName", "Иван");
        await page.FillAsync("#lastName", "Тестов");
        await page.FillAsync("#username", username);
        await page.FillAsync("#phone", phone);
        await page.EvaluateAsync("document.getElementById('birthDay').value = '2000-05-15'");
        await page.FillAsync("#password", "Pass123!");
        await page.ClickAsync("button[type='submit']");
        await page.WaitForURLAsync("**/login.html");

        return username;
    }

    [Fact(DisplayName = "1. Сценарий регистрации нового пользователя")]
    public async Task Test1_Registration_Success()
    {
        var (pw, browser, page) = await StartBrowserAsync();
        try
        {
            var username = await RegisterNewUserAsync(page);
            Assert.Contains("login.html", page.Url);
            Assert.False(string.IsNullOrEmpty(username));
        }
        finally
        {
            await browser.CloseAsync();
            pw.Dispose();
        }
    }

    [Fact(DisplayName = "2. Сценарий авторизации и получения токена")]
    public async Task Test2_Login_Success()
    {
        var (pw, browser, page) = await StartBrowserAsync();
        try
        {
            var username = await RegisterNewUserAsync(page);

            await page.FillAsync("#username", username);
            await page.FillAsync("#password", "Pass123!");
            await page.ClickAsync("button[type='submit']");
            await page.WaitForURLAsync("**/blog.html");

            var token = await page.EvaluateAsync<string>("localStorage.getItem('token')");
            Assert.False(string.IsNullOrEmpty(token));
        }
        finally
        {
            await browser.CloseAsync();
            pw.Dispose();
        }
    }

    [Fact(DisplayName = "3. Сценарий создания нового поста")]
    public async Task Test3_CreatePost_Success()
    {
        var (pw, browser, page) = await StartBrowserAsync();
        try
        {
            var username = await RegisterNewUserAsync(page);
            await page.FillAsync("#username", username);
            await page.FillAsync("#password", "Pass123!");
            await page.ClickAsync("button[type='submit']");
            await page.WaitForURLAsync("**/blog.html");

            await page.ClickAsync("a.plus-icon");
            await page.WaitForURLAsync("**/create-post.html");

            await page.FillAsync("#title", "Пост из Playwright");
            await page.FillAsync("#description", "Описание E2E теста");
            await page.FillAsync("#content", "Основной текст поста, созданного автотестом.");
            await page.ClickAsync("button[type='submit']");

            await page.WaitForURLAsync("**/post.html?id=*");
            Assert.Contains("post.html?id=", page.Url);
        }
        finally
        {
            await browser.CloseAsync();
            pw.Dispose();
        }
    }

    [Fact(DisplayName = "4. Сценарий просмотра ленты постов Блога")]
    public async Task Test4_PostsFeed_DisplaysCreatedPost()
    {
        var (pw, browser, page) = await StartBrowserAsync();
        try
        {
            var username = await RegisterNewUserAsync(page);
            await page.FillAsync("#username", username);
            await page.FillAsync("#password", "Pass123!");
            await page.ClickAsync("button[type='submit']");
            await page.WaitForURLAsync("**/blog.html");

            await page.ClickAsync("a.plus-icon");
            await page.FillAsync("#title", "Пост для ленты");
            await page.FillAsync("#description", "Проверка ленты");
            await page.FillAsync("#content", "Контент поста для ленты");
            await page.ClickAsync("button[type='submit']");
            await page.WaitForURLAsync("**/post.html?id=*");

            await page.ClickAsync("a.logo-two-line");
            await page.WaitForURLAsync("**/blog.html");

            var cardTitle = await page.TextContentAsync(".post-card .post-caption");
            Assert.Equal("Пост для ленты", cardTitle?.Trim());
        }
        finally
        {
            await browser.CloseAsync();
            pw.Dispose();
        }
    }

    [Fact(DisplayName = "5. Сценарий открытия детальной страницы поста")]
    public async Task Test5_SinglePostPage_DisplaysDetails()
    {
        var (pw, browser, page) = await StartBrowserAsync();
        try
        {
            var username = await RegisterNewUserAsync(page);
            await page.FillAsync("#username", username);
            await page.FillAsync("#password", "Pass123!");
            await page.ClickAsync("button[type='submit']");
            await page.WaitForURLAsync("**/blog.html");

            await page.ClickAsync("a.plus-icon");
            await page.FillAsync("#title", "Детальный пост");
            await page.FillAsync("#description", "Описание");
            await page.FillAsync("#content", "Уникальный полный текст на странице поста");
            await page.ClickAsync("button[type='submit']");
            await page.WaitForURLAsync("**/post.html?id=*");

            var title = await page.TextContentAsync(".post-detail-title");
            var content = await page.TextContentAsync(".post-right-col");

            Assert.Equal("Детальный пост", title?.Trim());
            Assert.Equal("Уникальный полный текст на странице поста", content?.Trim());
        }
        finally
        {
            await browser.CloseAsync();
            pw.Dispose();
        }
    }
}
