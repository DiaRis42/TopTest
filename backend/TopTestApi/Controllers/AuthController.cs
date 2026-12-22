using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using TopTestApi.Models;

namespace TopTestApi.Controllers;

[ApiController]
[Route("api")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly IWebHostEnvironment _env;

    public AuthController(IWebHostEnvironment env) => _env = env;

    public class LoginDto
    {
        public string? Username { get; set; }
        public string? Password { get; set; }
    }

    public class ErrorDto
    {
        public int? Code { get; set; }
        public string Message { get; set; } = "";
    }

    [HttpPost("registration")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(
        [FromForm] string? firstName,
        [FromForm] string? lastName,
        [FromForm] string? username,
        [FromForm] string? phone,
        [FromForm] string? birthDay,
        [FromForm] string? password,
        IFormFile? avatar)
    {
        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName) ||
            string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(phone) ||
            string.IsNullOrWhiteSpace(birthDay) || string.IsNullOrWhiteSpace(password))
            return BadRequest(new ErrorDto { Code = 3, Message = "Это значение не должно быть пустым" });

        if (firstName.Length is < 3 or > 20 || lastName.Length is < 3 or > 20 || username.Length is < 3 or > 20)
            return BadRequest(new ErrorDto { Code = 3, Message = "Значение не должно быть менее 3 и более 20 символов" });

        if (!DateOnly.TryParse(birthDay, out var dob))
            return BadRequest(new ErrorDto { Code = 3, Message = "Укажите верную дату рождения" });

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - dob.Year - (today < dob.AddYears(today.Year - dob.Year) ? 1 : 0);
        if (age is < 18 or > 100)
            return BadRequest(new ErrorDto { Code = 3, Message = "Укажите верную дату рождения" });

        if (!Regex.IsMatch(phone, @"^\+\d{11}$"))
            return BadRequest(new ErrorDto { Code = 3, Message = "Укажите верный номер телефона" });

        if (password.Length is < 8 or > 12 ||
            !Regex.IsMatch(password, @"[a-z]") || !Regex.IsMatch(password, @"[A-Z]") ||
            !Regex.IsMatch(password, @"\d") || !Regex.IsMatch(password, @"[^a-zA-Z0-9]"))
            return BadRequest(new ErrorDto { Code = 3, Message = "Пароль от 8 до 12 символов, обязательно буква латиницы, цифра, спецсимвол, буквы в разном регистре" });

        if (InMemoryStore.Users.Any(u => u.Username == username))
            return BadRequest(new ErrorDto { Code = 1, Message = $"Предоставленное имя пользователя \"{username}\" не является уникальным" });

        if (InMemoryStore.Users.Any(u => u.Phone == phone))
            return BadRequest(new ErrorDto { Code = 2, Message = $"предоставленный телефон \"{phone}\" не является уникальным" });

        string? avatarUrl = null;
        if (avatar != null && avatar.Length > 0)
        {
            var ext = Path.GetExtension(avatar.FileName).ToLower();
            if (ext is not (".jpg" or ".jpeg" or ".png"))
                return BadRequest(new ErrorDto { Code = 3, Message = "Допустимые форматы аватара: jpg, jpeg, png" });

            var uploadsDir = Path.Combine(_env.WebRootPath ?? "wwwroot", "uploads");
            Directory.CreateDirectory(uploadsDir);
            var fileName = $"{Guid.NewGuid()}{ext}";
            await using var stream = new FileStream(Path.Combine(uploadsDir, fileName), FileMode.Create);
            await avatar.CopyToAsync(stream);
            avatarUrl = $"http://localhost:8000/uploads/{fileName}";
        }

        var user = new UserEntity
        {
            Id = InMemoryStore.NextUserId++,
            FirstName = firstName,
            LastName = lastName,
            Username = username,
            Phone = phone,
            BirthDay = dob,
            Password = password,
            AvatarUrl = avatarUrl
        };
        InMemoryStore.Users.Add(user);

        return Ok(new { id = user.Id, username = user.Username, status = user.Status });
    }

    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status401Unauthorized)]
    public IActionResult Login([FromBody] LoginDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Password))
            return BadRequest(new ErrorDto { Message = "Поле не может быть пустым" });

        var user = InMemoryStore.Users.FirstOrDefault(u => u.Username == dto.Username && u.Password == dto.Password);
        if (user == null)
            return Unauthorized(new ErrorDto { Message = "Проверьте логин и пароль" });

        var token = Guid.NewGuid().ToString("N");
        InMemoryStore.Tokens[token] = user.Id;

        return Ok(new { id = user.Id, username = user.Username, token, roles = new[] { "R_USER" } });
    }
}
