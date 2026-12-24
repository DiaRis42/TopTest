using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace TopTestApi.Controllers;

[ApiController]
[Route("api")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly string _connString;
    private readonly IWebHostEnvironment _env;

    public AuthController(IConfiguration config, IWebHostEnvironment env)
    {
        _connString = config.GetConnectionString("DefaultConnection")!;
        _env = env;
    }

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

        await using var conn = new NpgsqlConnection(_connString);
        await conn.OpenAsync();

        await using (var checkCmd = new NpgsqlCommand("SELECT username, phone FROM users WHERE username = @u OR phone = @p", conn))
        {
            checkCmd.Parameters.AddWithValue("u", username);
            checkCmd.Parameters.AddWithValue("p", phone);
            await using var reader = await checkCmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                if (reader.GetString(0) == username)
                    return BadRequest(new ErrorDto { Code = 1, Message = $"Предоставленное имя пользователя \"{username}\" не является уникальным" });
                return BadRequest(new ErrorDto { Code = 2, Message = $"предоставленный телефон \"{phone}\" не является уникальным" });
            }
        }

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

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password)));
        int userId;
        string status;

        await using (var insertCmd = new NpgsqlCommand(
            @"INSERT INTO users (first_name, last_name, username, phone, birth_day, password_hash, avatar_url)
              VALUES (@fn, @ln, @u, @p, @bd, @ph, @av) RETURNING id, status", conn))
        {
            insertCmd.Parameters.AddWithValue("fn", firstName);
            insertCmd.Parameters.AddWithValue("ln", lastName);
            insertCmd.Parameters.AddWithValue("u", username);
            insertCmd.Parameters.AddWithValue("p", phone);
            insertCmd.Parameters.AddWithValue("bd", dob);
            insertCmd.Parameters.AddWithValue("ph", hash);
            insertCmd.Parameters.AddWithValue("av", (object?)avatarUrl ?? DBNull.Value);

            await using var resReader = await insertCmd.ExecuteReaderAsync();
            await resReader.ReadAsync();
            userId = resReader.GetInt32(0);
            status = resReader.GetString(1);
        }

        await using (var roleCmd = new NpgsqlCommand(
            @"INSERT INTO user_roles (user_id, role_id)
              SELECT @uid, id FROM roles WHERE name = 'R_USER'", conn))
        {
            roleCmd.Parameters.AddWithValue("uid", userId);
            await roleCmd.ExecuteNonQueryAsync();
        }

        return Ok(new { id = userId, username, status });
    }

    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Password))
            return BadRequest(new ErrorDto { Message = "Поле не может быть пустым" });

        await using var conn = new NpgsqlConnection(_connString);
        await conn.OpenAsync();

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dto.Password)));
        int userId;

        await using (var cmd = new NpgsqlCommand("SELECT id FROM users WHERE username = @u AND password_hash = @ph", conn))
        {
            cmd.Parameters.AddWithValue("u", dto.Username);
            cmd.Parameters.AddWithValue("ph", hash);
            var result = await cmd.ExecuteScalarAsync();
            if (result == null)
                return Unauthorized(new ErrorDto { Message = "Проверьте логин и пароль" });

            userId = (int)result;
        }

        var roles = new List<string>();
        await using (var rolesCmd = new NpgsqlCommand(
            @"SELECT r.name FROM roles r
              JOIN user_roles ur ON ur.role_id = r.id
              WHERE ur.user_id = @uid", conn))
        {
            rolesCmd.Parameters.AddWithValue("uid", userId);
            await using var rReader = await rolesCmd.ExecuteReaderAsync();
            while (await rReader.ReadAsync())
                roles.Add(rReader.GetString(0));
        }

        var token = Guid.NewGuid().ToString("N");
        await using (var tokenCmd = new NpgsqlCommand("INSERT INTO user_tokens (user_id, token) VALUES (@uid, @t)", conn))
        {
            tokenCmd.Parameters.AddWithValue("uid", userId);
            tokenCmd.Parameters.AddWithValue("t", token);
            await tokenCmd.ExecuteNonQueryAsync();
        }

        return Ok(new { id = userId, username = dto.Username, token, roles });
    }
}
