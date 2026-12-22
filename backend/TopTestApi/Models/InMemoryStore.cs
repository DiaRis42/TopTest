namespace TopTestApi.Models;

public class UserEntity
{
    public int Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Username { get; set; } = "";
    public string Phone { get; set; } = "";
    public DateOnly BirthDay { get; set; }
    public string Password { get; set; } = "";
    public string? AvatarUrl { get; set; }
    public string Status { get; set; } = "ACTIVE";
}

public class PostImageDto
{
    public int Id { get; set; }
    public string CdnUrl { get; set; } = "";
}

public class PostEntity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Content { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public PostImageDto? MainImage { get; set; }
}

public static class InMemoryStore
{
    public static List<UserEntity> Users { get; } = new();
    public static Dictionary<string, int> Tokens { get; } = new(); // token -> userId
    public static List<PostEntity> Posts { get; } = new();
    public static int NextUserId = 1;
    public static int NextPostId = 1;
    public static int NextImageId = 1;
}
