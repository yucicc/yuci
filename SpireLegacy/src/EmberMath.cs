namespace SpireLegacy;

/// <summary>余烬怎么算（纯计算，方便单独检查）。</summary>
internal static class EmberMath
{
    public const int PerFloor = 2;
    public const int PerElite = 5;
    public const int PerBoss = 15;
    public const int PerAct = 10;
    public const int Victory = 30;
    public const int FirstWin = 50;

    public static int Base(int floors, int elites, int bosses, int acts, bool victory, bool firstWin) =>
        Math.Max(0, floors) * PerFloor + Math.Max(0, elites) * PerElite + Math.Max(0, bosses) * PerBoss +
        Math.Max(0, acts) * PerAct + (victory ? Victory : 0) + (firstWin ? FirstWin : 0);

    /// <summary>进阶每级 +10%；本局关闭传承 ×1.3；中途放弃 ×0.5。三者相乘。</summary>
    public static double Multiplier(int ascension, bool talentsOn, bool abandoned) =>
        (1.0 + 0.1 * Math.Max(0, ascension)) * (talentsOn ? 1.0 : 1.3) * (abandoned ? 0.5 : 1.0);

    public static int Total(int baseTotal, double multiplier) =>
        (int)Math.Round(baseTotal * multiplier, MidpointRounding.AwayFromZero);
}
