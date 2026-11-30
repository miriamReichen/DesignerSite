namespace DesignerSite;

public class Profile
{
    public string Name { get; set; } = "";
    public string Tagline { get; set; } = "";
    public string About { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Whatsapp { get; set; } = "";
    public string Instagram { get; set; } = "";
    public string City { get; set; } = "";
    /// <summary>Style description in English, appended to image prompts.</summary>
    public string StylePrompt { get; set; } = "";
    public string PrimaryColor { get; set; } = "#2b2230";
    public string AccentColor { get; set; } = "#c9a36b";
}

public class Category
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>English phrase used in image prompts.</summary>
    public string PromptKeyword { get; set; } = "";
    /// <summary>Hebrew words that identify this category in a free-text description.</summary>
    public List<string> Keywords { get; set; } = new();
}

public class Work
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string CategoryId { get; set; } = "";
    public List<string> Tags { get; set; } = new();
    public string ImageUrl { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Lead
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Description { get; set; } = "";
    public string ImageUrl { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool Handled { get; set; }
}

public record LoginRequest(string? Password);
public record VisualizeRequest(string? Description);
public record LeadRequest(string? Name, string? Contact, string? Description, string? ImageUrl);
public record WorkUpdate(string? Title, string? Description, string? CategoryId, string? Tags);
public record HandledUpdate(bool Handled);
