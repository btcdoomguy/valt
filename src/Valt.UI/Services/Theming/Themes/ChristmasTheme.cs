namespace Valt.UI.Services.Theming.Themes;

/// <summary>
/// Christmas theme - Winter-evening evergreen, holly crimson, and fresh snow dark theme
/// </summary>
public static class ChristmasTheme
{
    public static ThemePalette Palette => new(
        "Christmas",
        "Dark",
        new ColorScale("#FFE4E6", "#FEC8CE", "#FB9CA6", "#F06473", "#D92B42", "#B91C32", "#931629", "#6E1120", "#460A14"),
        new ColorScale("#E0F7EC", "#B8ECD4", "#7FDAB2", "#42C28B", "#1FA36B", "#158254", "#106642", "#0C4C32", "#073120"),
        new ColorScale("#FAFDFB", "#ECF4F0", "#D4E2DB", "#B0C4BA", "#8AA396", "#667F73", "#485D53", "#2E3D36", "#18221D"),
        new ColorScale("#7A9688", "#658273", "#526E60", "#415A4D", "#334A3E", "#283C31", "#1F3027", "#16241D", "#0E1914"),
        new ColorScale("#7A9688", "#658273", "#526E60", "#415A4D", "#334A3E", "#283C31", "#1F3027", "#16241D", "#0E1914"),
        new ColorScale("#E6F0EB", "#C6D8CF", "#9FB6AA", "#789184", "#556D61", "#394D43", "#26362E", "#1A2721", "#0D1511"),
        new ColorScale("#FFFFFF", "#F0F7F4", "#DCECE4", "#BDD7CA", "#96BCA9", "#6F9B86", "#4E7764", "#345345", "#1E3329"),
        new ColorScale("#BAE6FD", "#7DD3FC", "#38BDF8", "#0EA5E9", "#0284C7", "#0369A1", "#075985", "#0C4A6E", "#082F49"),
        new ColorScale("#FEE2E2", "#FECACA", "#FCA5A5", "#F87171", "#EF4444", "#DC2626", "#B91C1C", "#991B1B", "#450A0A"),
        new ColorScale("#D1FAE5", "#A7F3D0", "#6EE7B7", "#34D399", "#10B981", "#059669", "#047857", "#065F46", "#064E3B"),
        new ColorScale("#EDE9FE", "#DDD6FE", "#C4B5FD", "#A78BFA", "#8B5CF6", "#7C3AED", "#6D28D9", "#5B21B6", "#2E1065"),
        new ColorScale("#FEF3C7", "#FDE68A", "#FCD34D", "#FBBF24", "#F59E0B", "#D97706", "#B45309", "#92400E", "#451A03"),
        new ThemeSpecificColors(
            "#08100C", "#FAFDFB", "#78DB55", "#FF7D7D", "#FFF866",
            "#FAFDFB", "#16241D", "#D92B42", "#1FA36B", "#1F3027",
            "#45FFFFFF", "#28FFFFFF", "#D92B42", "#415A4D", "#7A9688",
            "#38BDF8", "#F59E0B", "#F43F5E", "#A78BFA", "#FAFDFB",
            "#283C31", "#6E1120", "#931629", "#D92B42", "#FAFDFB",
            "#FFFFFF", "#0E1914", "#FAFDFB"
        )
    );
}
