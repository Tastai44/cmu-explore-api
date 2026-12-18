using System.Text;

namespace CmuExplore.Infrastructure.Persistence.Seed;

/// <summary>The seed's images, drawn as in the frontend's <c>seed.ts</c> (initials avatars and gradient banners).</summary>
internal static class SeedImages
{
    public const string ContentType = "image/svg+xml";

    public static readonly IReadOnlyList<(string Name, string Svg)> All =
    [
        ("seed-alice_avatar.svg", Avatar("A", "#7E57C2")),
        ("seed-bob_avatar.svg", Avatar("B", "#26A69A")),
        ("seed-chai_avatar.svg", Avatar("C", "#EF6C00")),
        ("seed-admin_avatar.svg", Avatar("AD", "#455A64")),
        ("seed_cover.svg", Banner("CMU Explore", "#5E35B1", "#1E88E5")),
        ("post_seed_sunset.svg", Banner("Sunset 🌅", "#FF7043", "#7E57C2")),
        ("event_seed_art.svg", Banner("Art Exhibition", "#EC407A", "#FFA726")),
        ("group_seed_football.svg", Banner("Football Club", "#43A047", "#1E88E5")),
    ];

    public static byte[] Bytes(string svg) => Encoding.UTF8.GetBytes(svg);

    private static string Svg(string body, int w = 400, int h = 400) =>
        $"""<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}">{body}</svg>""";

    private static string Avatar(string initials, string color) => Svg(
        $"""<rect width="400" height="400" fill="{color}"/><text x="200" y="250" font-family="Arial, sans-serif" font-size="150" fill="#fff" text-anchor="middle">{initials}</text>""");

    private static string Banner(string title, string from, string to) => Svg(
        $"""<defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="{from}"/><stop offset="1" stop-color="{to}"/></linearGradient></defs><rect width="800" height="450" fill="url(#g)"/><text x="400" y="245" font-family="Arial, sans-serif" font-size="48" fill="#fff" text-anchor="middle">{title}</text>""",
        800, 450);
}
