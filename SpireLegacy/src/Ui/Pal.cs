namespace SpireLegacy;

/// <summary>配色：深色底、青铜描边、金色高光、余烬橙，和游戏的暗色奇幻风格一致。</summary>
internal static class Pal
{
    public static readonly Color Shade = new(0.01f, 0.012f, 0.02f, 0.8f);
    public static readonly Color Panel = new(0.065f, 0.07f, 0.09f, 0.96f);
    public static readonly Color PanelLight = new(0.1f, 0.1f, 0.125f, 0.97f);
    public static readonly Color Socket = new(0.045f, 0.05f, 0.065f);
    public static readonly Color Bronze = new(0.52f, 0.39f, 0.22f);
    public static readonly Color BronzeDim = new(0.3f, 0.25f, 0.18f);
    public static readonly Color Gold = new(0.93f, 0.77f, 0.42f);
    public static readonly Color GoldBright = new(1f, 0.9f, 0.62f);
    public static readonly Color Cream = new(0.96f, 0.92f, 0.83f);
    public static readonly Color Dim = new(0.66f, 0.62f, 0.55f);
    public static readonly Color Faint = new(0.42f, 0.4f, 0.37f);
    public static readonly Color Ember = new(1f, 0.6f, 0.26f);
    public static readonly Color EmberDeep = new(0.88f, 0.31f, 0.14f);
    public static readonly Color Red = new(0.95f, 0.47f, 0.4f);
    public static readonly Color Green = new(0.63f, 0.87f, 0.52f);
    public static readonly Color Outline = new(0.035f, 0.025f, 0.015f, 0.92f);

    public static Color A(Color c, float alpha) => new(c.R, c.G, c.B, alpha);

    public static string Hex(Color c) => c.ToHtml(false);
}
