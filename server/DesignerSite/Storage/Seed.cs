using System.Net;
using System.Text;

namespace DesignerSite.Storage;

/// <summary>Creates sample content on first run. Sample images are generated SVG placeholders.</summary>
public static class Seed
{
    private record Sample(string Id, string Title, string Desc, string Cat, string[] Tags, string C1, string C2, int H);

    public static async Task EnsureAsync(ContentStores s)
    {
        if (!s.Profile.Exists)
        {
            await s.Profile.WriteAsync(new Profile
            {
                Name = "נועה לוי - עיצוב אירועים",
                Tagline = "מעצבת רגעים שנשארים בלב",
                About = "אני מעצבת אירועים כבר למעלה מעשור, ומלווה זוגות, משפחות וחברות מהרעיון הראשון ועד הרגע שבו האורחים נכנסים לאולם. " +
                        "כל אירוע מתחיל בשיחה, ממשיך בהדמיה וגמר בעיצוב שמרגיש בדיוק כמוך. (טקסט לדוגמה, ניתן לעריכה בפאנל הניהול)",
                Phone = "050-0000000",
                Email = "hello@example.com",
                Whatsapp = "972500000000",
                Instagram = "https://instagram.com/",
                City = "תל אביב והמרכז",
                StylePrompt = "elegant modern event design, soft natural light, fresh flowers, warm candlelight, luxurious details, professional event photography"
            });
        }

        if (!s.Categories.Exists)
        {
            await s.Categories.WriteAsync(new List<Category>
            {
                new() { Id = "weddings", Name = "חתונות", PromptKeyword = "wedding ceremony and reception", Keywords = { "חתונה", "חתונות", "כלה", "חתן", "חופה" } },
                new() { Id = "bar-bat-mitzvah", Name = "בר/בת מצווה", PromptKeyword = "bar mitzvah or bat mitzvah party", Keywords = { "בר מצווה", "בת מצווה", "בר מצוה", "בת מצוה", "בר-מצווה" } },
                new() { Id = "brit", Name = "בריתות", PromptKeyword = "baby naming and brit celebration", Keywords = { "ברית", "בריתה", "זבד הבת", "שלום זכר" } },
                new() { Id = "corporate", Name = "אירועי חברה", PromptKeyword = "corporate event gala", Keywords = { "חברה", "עסקי", "כנס", "השקה", "עובדים", "חברה" } },
                new() { Id = "birthdays", Name = "ימי הולדת", PromptKeyword = "birthday party", Keywords = { "יום הולדת", "יומולדת", "מסיבה" } },
                new() { Id = "henna", Name = "חינה", PromptKeyword = "henna party with colorful moroccan decor", Keywords = { "חינה", "חנה" } }
            });
        }

        if (!s.Works.Exists)
        {
            var samples = new[]
            {
                new Sample("w1", "חופה בגן ורדים", "חופה רכה בגוני ורוד ושמנת, עם קשת פרחים טבעית.", "weddings", new[] { "גן", "ורוד", "פרחים", "חופה" }, "#f3c9d2", "#e9a9b8", 1000),
                new Sample("w2", "חתונת ערב בלבן וזהב", "אולם אלגנטי עם נברשות, שולחנות ארוכים ונרות.", "weddings", new[] { "לבן", "זהב", "אולם", "נרות" }, "#f7efe0", "#c9a36b", 800),
                new Sample("w3", "חתונה בחוף הים", "טקס בשקיעה, בד לבן ופרחי בר על החול.", "weddings", new[] { "חוף", "ים", "שקיעה", "לבן" }, "#bfe0e8", "#f6d9b8", 900),
                new Sample("w4", "בת מצווה בסגנון בוהו", "פינות ישיבה נמוכות, מקרמה, פמפס ופרחי יבשים.", "bar-bat-mitzvah", new[] { "בוהו", "פמפס", "טבעי" }, "#e8d3bd", "#b98a63", 850),
                new Sample("w5", "בר מצווה בכחול וכסף", "עיצוב גברי ונקי עם בלונים, שלטי נאון וגרפיקה.", "bar-bat-mitzvah", new[] { "כחול", "כסף", "בלונים" }, "#b9cce6", "#5b7bb0", 950),
                new Sample("w6", "ברית בגוני פסטל", "פינת קבלת פנים רכה עם קשת בלונים ופרחים.", "brit", new[] { "פסטל", "בלונים", "תינוק" }, "#d8e8dc", "#f3dfc6", 800),
                new Sample("w7", "ערב השקה לחברת הייטק", "במה, תאורה דרמטית ועיצוב בשפה המותגית של החברה.", "corporate", new[] { "תאורה", "מותג", "במה", "כחול" }, "#2b2f4a", "#6c63ff", 900),
                new Sample("w8", "כנס שנתי", "קבלת פנים, עמדות עיצוב ושילוט מעוצב לאלפי משתתפים.", "corporate", new[] { "כנס", "שילוט", "עמדות" }, "#2f4858", "#86bbd8", 800),
                new Sample("w9", "יום הולדת 40 בגן", "שולחן ארוך תחת עצי זית, אורות ופרחי שדה.", "birthdays", new[] { "גן", "אורות", "שולחן ארוך" }, "#d9e6c3", "#9bb86f", 1000),
                new Sample("w10", "מסיבת יום הולדת לילדים", "עולם קסום של בלונים, צבעים וממתקים.", "birthdays", new[] { "ילדים", "צבעוני", "בלונים" }, "#ffd6a5", "#ff8fab", 850),
                new Sample("w11", "ערב חינה מרוקאי", "כריות צבעוניות, פנסים, מגשי נחושת ושטיחים.", "henna", new[] { "מרוקאי", "פנסים", "צבעוני" }, "#e07a5f", "#f2cc8f", 900),
                new Sample("w12", "חינה בגוני בורדו וזהב", "אווירה חמה ועשירה עם בדים כבדים ונרות.", "henna", new[] { "בורדו", "זהב", "נרות" }, "#7b2d3b", "#d4a95e", 800)
            };

            var works = new List<Work>();
            var now = DateTime.UtcNow;
            for (var i = 0; i < samples.Length; i++)
            {
                var x = samples[i];
                var file = x.Id + ".svg";
                await File.WriteAllTextAsync(Path.Combine(s.SeedDir, file), BuildSvg(x.Title, x.C1, x.C2, x.H), Encoding.UTF8);
                works.Add(new Work
                {
                    Id = x.Id, Title = x.Title, Description = x.Desc, CategoryId = x.Cat,
                    Tags = x.Tags.ToList(), ImageUrl = "/uploads/seed/" + file, CreatedAt = now.AddMinutes(-i)
                });
            }
            await s.Works.WriteAsync(works);
        }
    }

    private static string BuildSvg(string title, string c1, string c2, int h)
    {
        var t = WebUtility.HtmlEncode(title);
        return $"""
        <svg xmlns="http://www.w3.org/2000/svg" width="800" height="{h}" viewBox="0 0 800 {h}">
          <defs>
            <linearGradient id="g" x1="0" y1="0" x2="1" y2="1">
              <stop offset="0" stop-color="{c1}"/><stop offset="1" stop-color="{c2}"/>
            </linearGradient>
            <radialGradient id="r" cx="0.3" cy="0.25" r="0.7">
              <stop offset="0" stop-color="#fff" stop-opacity="0.45"/><stop offset="1" stop-color="#fff" stop-opacity="0"/>
            </radialGradient>
          </defs>
          <rect width="800" height="{h}" fill="url(#g)"/>
          <rect width="800" height="{h}" fill="url(#r)"/>
          <circle cx="620" cy="{h * 0.3:0}" r="180" fill="#fff" fill-opacity="0.12"/>
          <circle cx="170" cy="{h * 0.75:0}" r="230" fill="#fff" fill-opacity="0.10"/>
          <text x="400" y="{h * 0.52:0}" text-anchor="middle" font-family="Arial, sans-serif" font-size="46" font-weight="700" fill="#ffffff" fill-opacity="0.92" direction="rtl">{t}</text>
        </svg>
        """;
    }
}
