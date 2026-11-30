namespace DesignerSite.Storage;

public class StorageOptions
{
    /// <summary>Root folder for data/ and uploads/. Defaults to App_Data under the content root.</summary>
    public string? Root { get; set; }
}

/// <summary>Holds all JSON stores and the folder layout.</summary>
public sealed class ContentStores
{
    public string Root { get; }
    public string UploadsRoot { get; }
    public string WorksDir { get; }
    public string GeneratedDir { get; }
    public string LeadsDir { get; }
    public string SeedDir { get; }

    public JsonFileStore<Profile> Profile { get; }
    public JsonFileStore<List<Category>> Categories { get; }
    public JsonFileStore<List<Work>> Works { get; }
    public JsonFileStore<List<Lead>> Leads { get; }

    public ContentStores(string root)
    {
        Root = Path.GetFullPath(root);
        var data = Path.Combine(Root, "data");
        UploadsRoot = Path.Combine(Root, "uploads");
        WorksDir = Path.Combine(UploadsRoot, "works");
        GeneratedDir = Path.Combine(UploadsRoot, "generated");
        LeadsDir = Path.Combine(UploadsRoot, "leads");
        SeedDir = Path.Combine(UploadsRoot, "seed");
        foreach (var d in new[] { data, WorksDir, GeneratedDir, LeadsDir, SeedDir })
            Directory.CreateDirectory(d);

        Profile = new(Path.Combine(data, "profile.json"), () => new Profile());
        Categories = new(Path.Combine(data, "categories.json"), () => new List<Category>());
        Works = new(Path.Combine(data, "works.json"), () => new List<Work>());
        Leads = new(Path.Combine(data, "leads.json"), () => new List<Lead>());
    }
}
