using Microsoft.AspNetCore.Mvc;
using TopTestApi.Models;

namespace TopTestApi.Controllers;

[ApiController]
[Route("api")]
[Produces("application/json")]
public class PostsController : ControllerBase
{
    private readonly IWebHostEnvironment _env;

    public PostsController(IWebHostEnvironment env) => _env = env;

    public class MessageDto
    {
        public string Message { get; set; } = "";
    }

    private int? GetCurrentUserId()
    {
        if (!Request.Headers.TryGetValue("X-Auth-Token", out var token) || string.IsNullOrWhiteSpace(token))
            return null;
        return InMemoryStore.Tokens.TryGetValue(token.ToString(), out var userId) ? userId : null;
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
        var userId = GetCurrentUserId();
        if (userId == null)
            return StatusCode(403, new MessageDto { Message = "Доступ запрещен: отсутствует или невалиден X-Auth-Token" });

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(description) || string.IsNullOrWhiteSpace(content))
            return BadRequest(new MessageDto { Message = "Заполните обязательные поля" });

        if (title.Length > 40 || description.Length > 100 || content.Length > 1000)
            return BadRequest(new MessageDto { Message = "Превышена максимальная длина текста (40 / 100 / 1000)" });

        PostImageDto? mainImage = null;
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

            mainImage = new PostImageDto
            {
                Id = InMemoryStore.NextImageId++,
                CdnUrl = $"http://localhost:8000/uploads/{fileName}"
            };
        }

        var now = DateTime.UtcNow;
        var post = new PostEntity
        {
            Id = InMemoryStore.NextPostId++,
            UserId = userId.Value,
            Title = title,
            Description = description,
            Content = content,
            CreatedAt = now,
            UpdatedAt = now,
            MainImage = mainImage
        };
        InMemoryStore.Posts.Add(post);

        return Ok(new { item = post });
    }

    [HttpGet("posts")]
    [ProducesResponseType(typeof(List<PostEntity>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(MessageDto), StatusCodes.Status403Forbidden)]
    public IActionResult GetPosts()
    {
        if (GetCurrentUserId() == null)
            return StatusCode(403, new MessageDto { Message = "Доступ запрещен" });

        var ordered = InMemoryStore.Posts.OrderByDescending(p => p.CreatedAt).ToList();
        return Ok(ordered);
    }

    [HttpGet("posts/{post_id:int}")]
    [ProducesResponseType(typeof(PostEntity), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(MessageDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(MessageDto), StatusCodes.Status404NotFound)]
    public IActionResult GetPostById(int post_id)
    {
        if (GetCurrentUserId() == null)
            return StatusCode(403, new MessageDto { Message = "Доступ запрещен" });

        var post = InMemoryStore.Posts.FirstOrDefault(p => p.Id == post_id);
        if (post == null)
            return NotFound(new MessageDto { Message = "Такого поста не существует" });

        return Ok(post);
    }
}
