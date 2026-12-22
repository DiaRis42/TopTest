using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
        _authController = new AuthController(env);
        _postsController = new PostsController(env)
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

    // --- 1. ТЕСТЫ РЕГИСТРАЦИИ И ФЛК ---

    [Fact]
    public async Task Register_ValidData_Returns200()
    {
        var result = await _authController.Register(
            "Иван", "Иванов", "ivanov1", "+79991234567", "2000-05-15", "Pass123!", null);

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(200, okResult.StatusCode);
        Assert.Single(InMemoryStore.Users);
    }

    [Fact]
    public async Task Register_EmptyFields_Returns400()
    {
        var result = await _authController.Register("", "Иванов", "ivan", "+79991234567", "2000-01-01", "Pass123!", null);
        var badResult = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(400, badResult.StatusCode);
    }

    [Theory]
    [InlineData("Ян", "Иванов", "ivanov1")] // Имя < 3
    [InlineData("ОченьДлинноеИмяБольшеДвадцатиСимволов", "Иванов", "ivanov1")] // Имя > 20
    [InlineData("Иван", "Ли", "ivanov1")] // Фамилия < 3
    [InlineData("Иван", "Иванов", "ab")] // Логин < 3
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
    [InlineData("89991234567")]   // Нет +
    [InlineData("+799912345")]    // Меньше 12 символов
    [InlineData("+799912345678")] // Больше 12 символов
    public async Task Register_InvalidPhone_Returns400(string badPhone)
    {
        var result = await _authController.Register("Иван", "Иванов", "phoneuser", badPhone, "2000-01-01", "Pass123!", null);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Theory]
    [InlineData("Pass1!")]           // < 8 символов
    [InlineData("Password12345!")]   // > 12 символов
    [InlineData("password1!")]       // Нет заглавной буквы
    [InlineData("PASSWORD1!")]       // Нет строчной буквы
    [InlineData("Password!!")]       // Нет цифры
    [InlineData("Password12")]       // Нет спецсимвола
    public async Task Register_InvalidPassword_Returns400(string badPassword)
    {
        var result = await _authController.Register("Иван", "Иванов", "passuser", "+79991234567", "2000-01-01", badPassword, null);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Register_DuplicateUsernameAndPhone_Returns400()
    {
        await _authController.Register("Иван", "Иванов", "uniqueuser", "+79991111111", "2000-01-01", "Pass123!", null);

        var dupUser = await _authController.Register("Петр", "Петров", "uniqueuser", "+79992222222", "2000-01-01", "Pass123!", null);
        var dupPhone = await _authController.Register("Петр", "Петров", "otheruser", "+79991111111", "2000-01-01", "Pass123!", null);

        Assert.IsType<BadRequestObjectResult>(dupUser);
        Assert.IsType<BadRequestObjectResult>(dupPhone);
    }

    // --- 2. ТЕСТЫ АВТОРИЗАЦИИ И ОШИБОК 400/401 ---

    [Fact]
    public async Task Login_ValidCredentials_Returns200AndToken()
    {
        await _authController.Register("Иван", "Иванов", "loginuser", "+79993333333", "2000-01-01", "Pass123!", null);
        var result = _authController.Login(new AuthController.LoginDto { Username = "loginuser", Password = "Pass123!" });

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(200, okResult.StatusCode);
        Assert.Single(InMemoryStore.Tokens);
    }

    [Fact]
    public void Login_EmptyOrWrongCredentials_Returns400And401()
    {
        var emptyRes = _authController.Login(new AuthController.LoginDto { Username = "", Password = "" });
        var wrongRes = _authController.Login(new AuthController.LoginDto { Username = "unknown", Password = "Wrong1!" });

        Assert.IsType<BadRequestObjectResult>(emptyRes);
        var unauth = Assert.IsType<UnauthorizedObjectResult>(wrongRes);
        Assert.Equal(401, unauth.StatusCode);
    }

    // --- 3. ТЕСТЫ ПОСТОВ, ТОКЕНА (403) И ОШИБОК (400/404) ---

    [Fact]
    public async Task PostsEndpoints_WithoutToken_Returns403()
    {
        var createRes = await _postsController.CreatePost("Заголовок", "Описание", "Текст", null);
        var listRes = _postsController.GetPosts();
        var itemRes = _postsController.GetPostById(1);

        Assert.Equal(403, Assert.IsType<ObjectResult>(createRes).StatusCode);
        Assert.Equal(403, Assert.IsType<ObjectResult>(listRes).StatusCode);
        Assert.Equal(403, Assert.IsType<ObjectResult>(itemRes).StatusCode);
    }

    [Fact]
    public async Task CreatePost_ValidWithAndWithoutImage_Returns200()
    {
        InMemoryStore.Tokens["valid-token"] = 1;
        _postsController.HttpContext.Request.Headers["X-Auth-Token"] = "valid-token";

        // Пост без картинки
        var res1 = await _postsController.CreatePost("Пост 1", "Описание 1", "Контент 1", null);
        Assert.IsType<OkObjectResult>(res1);

        // Пост с картинкой
        var bytes = Encoding.UTF8.GetBytes("fake-image-content");
        var file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "image", "fox.jpg");
        var res2 = await _postsController.CreatePost("Пост 2", "Описание 2", "Контент 2", file);

        Assert.IsType<OkObjectResult>(res2);
        Assert.Equal(2, InMemoryStore.Posts.Count);
        Assert.NotNull(InMemoryStore.Posts[1].MainImage);
    }

    [Fact]
    public async Task CreatePost_InvalidFieldsOrLargeFile_Returns400()
    {
        InMemoryStore.Tokens["valid-token"] = 1;
        _postsController.HttpContext.Request.Headers["X-Auth-Token"] = "valid-token";

        var emptyRes = await _postsController.CreatePost("", "Описание", "Текст", null);
        var longTitleRes = await _postsController.CreatePost(new string('A', 41), "Описание", "Текст", null);

        // Файл > 2 МБ
        var bigBytes = new byte[2 * 1024 * 1024 + 10];
        var bigFile = new FormFile(new MemoryStream(bigBytes), 0, bigBytes.Length, "image", "big.png");
        var bigFileRes = await _postsController.CreatePost("Заголовок", "Описание", "Текст", bigFile);

        Assert.IsType<BadRequestObjectResult>(emptyRes);
        Assert.IsType<BadRequestObjectResult>(longTitleRes);
        Assert.IsType<BadRequestObjectResult>(bigFileRes);
    }

    [Fact]
    public void GetPostsAndGetPostById_SuccessAnd404()
    {
        InMemoryStore.Tokens["valid-token"] = 1;
        _postsController.HttpContext.Request.Headers["X-Auth-Token"] = "valid-token";

        InMemoryStore.Posts.Add(new PostEntity { Id = 1, Title = "Старый", CreatedAt = DateTime.UtcNow.AddHours(-1) });
        InMemoryStore.Posts.Add(new PostEntity { Id = 2, Title = "Новый", CreatedAt = DateTime.UtcNow });

        // Проверка сортировки ленты
        var listOk = Assert.IsType<OkObjectResult>(_postsController.GetPosts());
        var list = Assert.IsAssignableFrom<List<PostEntity>>(listOk.Value);
        Assert.Equal("Новый", list[0].Title);

        // Получение существующего поста (200)
        var itemOk = Assert.IsType<OkObjectResult>(_postsController.GetPostById(1));
        Assert.Equal(200, itemOk.StatusCode);

        // Получение несуществующего поста (404)
        var notFound = Assert.IsType<NotFoundObjectResult>(_postsController.GetPostById(999));
        Assert.Equal(404, notFound.StatusCode);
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
