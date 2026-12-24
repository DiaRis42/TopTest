using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using TopTestApi.Controllers;
using TopTestApi.Models;
using Xunit;

namespace TopTestApi.Tests;

public class ApiControllersTests : IDisposable
{
    private readonly AuthController _authController;
    private readonly PostsController _postsController;

    public ApiControllersTests()
    {
        InMemoryStore.Users.Clear();
        InMemoryStore.Tokens.Clear();
        InMemoryStore.Posts.Clear();
        InMemoryStore.NextUserId = 1;
        InMemoryStore.NextPostId = 1;
        InMemoryStore.NextImageId = 1;

        var env = new TestWebHostEnvironment();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Port=5432;Database=toptest;Username=postgres;Password=postgres"
            })
            .Build();

        _authController = new AuthController(config, env);
        _postsController = new PostsController(config, env)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
    }

    public void Dispose()
    {
        InMemoryStore.Users.Clear();
        InMemoryStore.Tokens.Clear();
        InMemoryStore.Posts.Clear();
    }

    [Fact]
    public async Task Register_EmptyFields_Returns400()
    {
        var result = await _authController.Register("", "Иванов", "ivan", "+79991234567", "2000-01-01", "Pass123!", null);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Theory]
    [InlineData("Ян", "Иванов", "ivanov1")]
    [InlineData("ОченьДлинноеИмяБольшеДвадцатиСимволов", "Иванов", "ivanov1")]
    [InlineData("Иван", "Ли", "ivanov1")]
    [InlineData("Иван", "Иванов", "ab")]
    public async Task Register_InvalidNameOrUsernameLength_Returns400(string fn, string ln, string un)
    {
        var result = await _authController.Register(fn, ln, un, "+79991234567", "2000-01-01", "Pass123!", null);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Register_AgeUnder18OrOver100_Returns400()
    {
        var young = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-17)).ToString("yyyy-MM-dd");
        var old = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-105)).ToString("yyyy-MM-dd");

        var resYoung = await _authController.Register("Иван", "Иванов", "young1", "+79991111111", young, "Pass123!", null);
        var resOld = await _authController.Register("Иван", "Иванов", "old123", "+79992222222", old, "Pass123!", null);
        var resInvalidDate = await _authController.Register("Иван", "Иванов", "badate", "+79993333333", "not-a-date", "Pass123!", null);

        Assert.IsType<BadRequestObjectResult>(resYoung);
        Assert.IsType<BadRequestObjectResult>(resOld);
        Assert.IsType<BadRequestObjectResult>(resInvalidDate);
    }

    [Theory]
    [InlineData("89991234567")]
    [InlineData("+799912345")]
    [InlineData("+799912345678")]
    public async Task Register_InvalidPhone_Returns400(string badPhone)
    {
        var result = await _authController.Register("Иван", "Иванов", "phoneuser", badPhone, "2000-01-01", "Pass123!", null);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Theory]
    [InlineData("Pass1!")]
    [InlineData("Password12345!")]
    [InlineData("password1!")]
    [InlineData("PASSWORD1!")]
    [InlineData("Password!!")]
    [InlineData("Password12")]
    public async Task Register_InvalidPassword_Returns400(string badPassword)
    {
        var result = await _authController.Register("Иван", "Иванов", "passuser", "+79991234567", "2000-01-01", badPassword, null);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Login_EmptyCredentials_Returns400()
    {
        var emptyRes = await _authController.Login(new AuthController.LoginDto { Username = "", Password = "" });
        Assert.IsType<BadRequestObjectResult>(emptyRes);
    }

    [Fact]
    public async Task PostsEndpoints_WithoutToken_Returns403()
    {
        var createRes = await _postsController.CreatePost("Заголовок", "Описание", "Текст", null);
        var listRes = await _postsController.GetPosts();
        var itemRes = await _postsController.GetPostById(1);

        Assert.Equal(403, Assert.IsType<ObjectResult>(createRes).StatusCode);
        Assert.Equal(403, Assert.IsType<ObjectResult>(listRes).StatusCode);
        Assert.Equal(403, Assert.IsType<ObjectResult>(itemRes).StatusCode);
    }

    private class TestWebHostEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = Path.GetTempPath();
        public string ApplicationName { get; set; } = "TopTestApi";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Development";
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = null!;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
