using Microsoft.AspNetCore.Mvc;
using Npgsql;
using TopTestApi.Models;

namespace TopTestApi.Controllers;

[ApiController]
[Route("api")]
[Produces("application/json")]
public class PostsController : ControllerBase
{
    private readonly string _connString;
    private readonly IWebHostEnvironment _env;

    public PostsController(IConfiguration config, IWebHostEnvironment env)
    {
        _connString = config.GetConnectionString("DefaultConnection")!;
        _env = env;
    }

    public class MessageDto
    {
        public string Message { get; set; } = "";
    }

    private async Task<int?> GetUserIdByTokenAsync(NpgsqlConnection conn)
    {
        if (!Request.Headers.TryGetValue("X-Auth-Token", out var tokenHeader) || string.IsNullOrWhiteSpace(tokenHeader))
            return null;

        await using var cmd = new NpgsqlCommand("SELECT user_id FROM user_tokens WHERE token = @t", conn);
        cmd.Parameters.AddWithValue("t", tokenHeader.ToString());
        var res = await cmd.ExecuteScalarAsync();
        return res as int?;
    }

    [HttpPost("createPost")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(MessageDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageDto), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreatePost(
        [FromForm] string? title,
        [FromForm] string? description,
        [FromForm] string? content,
        IFormFile? image)
    {
        await using var conn = new NpgsqlConnection(_connString);
        await conn.OpenAsync();

        var userId = await GetUserIdByTokenAsync(conn);
        if (userId == null)
            return StatusCode(403, new MessageDto { Message = "Доступ запрещен: отсутствует или невалиден X-Auth-Token" });

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(description) || string.IsNullOrWhiteSpace(content))
            return BadRequest(new MessageDto { Message = "Заполните обязательные поля" });

        if (title.Length > 40 || description.Length > 100 || content.Length > 1000)
            return BadRequest(new MessageDto { Message = "Превышена максимальная длина текста (40 / 100 / 1000)" });

        string? cdnUrl = null;
        if (image != null && image.Length > 0)
        {
            if (image.Length > 2 * 1024 * 1024)
                return BadRequest(new MessageDto { Message = "Размер файла не должен превышать 2 МБ" });

            var ext = Path.GetExtension(image.FileName).ToLower();
            if (ext is not (".jpg" or ".jpeg" or ".png"))
                return BadRequest(new MessageDto { Message = "Допустимые форматы: jpg, jpeg, png" });

            var uploadsDir = Path.Combine(_env.WebRootPath ?? "wwwroot", "uploads");
            Directory.CreateDirectory(uploadsDir);
            var fileName = $"{Guid.NewGuid()}{ext}";
            await using var stream = new FileStream(Path.Combine(uploadsDir, fileName), FileMode.Create);
            await image.CopyToAsync(stream);
            cdnUrl = $"http://localhost:8000/uploads/{fileName}";
        }

        int postId;
        DateTime createdAt, updatedAt;

        await using (var postCmd = new NpgsqlCommand(
            @"INSERT INTO posts (user_id, title, description, content)
              VALUES (@uid, @t, @d, @c) RETURNING id, created_at, updated_at", conn))
        {
            postCmd.Parameters.AddWithValue("uid", userId.Value);
            postCmd.Parameters.AddWithValue("t", title);
            postCmd.Parameters.AddWithValue("d", description);
            postCmd.Parameters.AddWithValue("c", content);
            await using var reader = await postCmd.ExecuteReaderAsync();
            await reader.ReadAsync();
            postId = reader.GetInt32(0);
            createdAt = reader.GetDateTime(1);
            updatedAt = reader.GetDateTime(2);
        }

        PostImageDto? mainImage = null;
        if (cdnUrl != null)
        {
            await using var imgCmd = new NpgsqlCommand(
                "INSERT INTO post_images (post_id, cdn_url) VALUES (@pid, @url) RETURNING id", conn);
            imgCmd.Parameters.AddWithValue("pid", postId);
            imgCmd.Parameters.AddWithValue("url", cdnUrl);
            var imgId = (int)(await imgCmd.ExecuteScalarAsync())!;
            mainImage = new PostImageDto { Id = imgId, CdnUrl = cdnUrl };
        }

        return Ok(new
        {
            item = new PostEntity
            {
                Id = postId,
                UserId = userId.Value,
                Title = title,
                Description = description,
                Content = content,
                CreatedAt = createdAt,
                UpdatedAt = updatedAt,
                MainImage = mainImage
            }
        });
    }

    [HttpGet("posts")]
    [ProducesResponseType(typeof(List<PostEntity>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(MessageDto), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetPosts()
    {
        await using var conn = new NpgsqlConnection(_connString);
        await conn.OpenAsync();

        if (await GetUserIdByTokenAsync(conn) == null)
            return StatusCode(403, new MessageDto { Message = "Доступ запрещен" });

        var list = new List<PostEntity>();
        await using var cmd = new NpgsqlCommand(
            @"SELECT p.id, p.user_id, p.title, p.description, p.content, p.created_at, p.updated_at, i.id, i.cdn_url
              FROM posts p
              LEFT JOIN post_images i ON i.post_id = p.id
              ORDER BY p.created_at DESC", conn);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var img = r.IsDBNull(7) ? null : new PostImageDto { Id = r.GetInt32(7), CdnUrl = r.GetString(8) };
            list.Add(new PostEntity
            {
                Id = r.GetInt32(0),
                UserId = r.GetInt32(1),
                Title = r.GetString(2),
                Description = r.GetString(3),
                Content = r.GetString(4),
                CreatedAt = r.GetDateTime(5),
                UpdatedAt = r.GetDateTime(6),
                MainImage = img
            });
        }

        return Ok(list);
    }

    [HttpGet("posts/{post_id:int}")]
    [ProducesResponseType(typeof(PostEntity), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(MessageDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(MessageDto), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPostById(int post_id)
    {
        await using var conn = new NpgsqlConnection(_connString);
        await conn.OpenAsync();

        if (await GetUserIdByTokenAsync(conn) == null)
            return StatusCode(403, new MessageDto { Message = "Доступ запрещен" });

        await using var cmd = new NpgsqlCommand(
            @"SELECT p.id, p.user_id, p.title, p.description, p.content, p.created_at, p.updated_at, i.id, i.cdn_url
              FROM posts p
              LEFT JOIN post_images i ON i.post_id = p.id
              WHERE p.id = @id", conn);
        cmd.Parameters.AddWithValue("id", post_id);

        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync())
            return NotFound(new MessageDto { Message = "Такого поста не существует" });

        var img = r.IsDBNull(7) ? null : new PostImageDto { Id = r.GetInt32(7), CdnUrl = r.GetString(8) };
        return Ok(new PostEntity
        {
            Id = r.GetInt32(0),
            UserId = r.GetInt32(1),
            Title = r.GetString(2),
            Description = r.GetString(3),
            Content = r.GetString(4),
            CreatedAt = r.GetDateTime(5),
            UpdatedAt = r.GetDateTime(6),
            MainImage = img
        });
    }
}
