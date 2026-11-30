namespace DesignerSite.Images;

/// <summary>Builds an English image prompt from a Hebrew description, using the designer's style.</summary>
public static class PromptBuilder
{
    public const int MaxDescriptionLength = 500;

    private static readonly (string He, string En)[] Words =
    {
        ("ורוד", "pink"), ("לבן", "white"), ("זהב", "gold"), ("כסף", "silver"), ("כחול", "blue"), ("תכלת", "light blue"),
        ("ירוק", "green"), ("אדום", "red"), ("בורדו", "burgundy"), ("סגול", "purple"), ("צהוב", "yellow"), ("כתום", "orange"),
        ("שחור", "black"), ("פסטל", "pastel"), ("שמנת", "cream"),
        ("פרחים", "flowers"), ("ורדים", "roses"), ("נרות", "candles"), ("בלונים", "balloons"), ("נברשות", "chandeliers"),
        ("אורות", "string lights"), ("גן", "garden"), ("חוף", "beach"), ("ים", "sea"), ("אולם", "grand hall"),
        ("חופה", "chuppah"), ("במה", "stage"), ("בוהו", "boho"), ("מודרני", "modern"), ("כפרי", "rustic"),
        ("יוקרתי", "luxurious"), ("מינימליסטי", "minimalist"), ("שולחן", "table setting"), ("קשת", "arch"),
        ("שקיעה", "sunset"), ("יער", "forest"), ("מדבר", "desert"), ("גג", "rooftop"), ("בריכה", "poolside")
    };

    public static Category? DetectCategory(string description, IEnumerable<Category> categories) =>
        categories
            .Select(c => (Cat: c, Hits: c.Keywords.Count(k => description.Contains(k, StringComparison.Ordinal))))
            .Where(x => x.Hits > 0)
            .OrderByDescending(x => x.Hits)
            .Select(x => x.Cat)
            .FirstOrDefault();

    public static string Build(string description, Profile profile, IEnumerable<Category> categories)
    {
        var desc = description.Trim();
        var cat = DetectCategory(desc, categories);
        var hints = Words.Where(w => desc.Contains(w.He, StringComparison.Ordinal)).Select(w => w.En).Distinct();

        var parts = new List<string>
        {
            $"photorealistic event design visualization of a {cat?.PromptKeyword ?? "festive event"}",
            "venue fully decorated, wide shot, no people close up, no text"
        };
        var hintList = hints.ToList();
        if (hintList.Count > 0) parts.Add("featuring " + string.Join(", ", hintList));
        // The model may understand some Hebrew; the original request is kept as extra context.
        parts.Add("client request: " + desc);
        if (!string.IsNullOrWhiteSpace(profile.StylePrompt)) parts.Add(profile.StylePrompt);
        return string.Join(", ", parts);
    }

    public static int StableSeed(string text)
    {
        unchecked
        {
            var h = 17;
            foreach (var c in text) h = h * 31 + c;
            return Math.Abs(h % 1_000_000);
        }
    }
}
