namespace SpireLegacy;

internal enum NodeState
{
    Future,  // 第二版才开放
    Locked,  // 前置没学
    Ready,   // 可以学
    Learned, // 学了但没满级
    Maxed,   // 满级
}

/// <summary>传承树上的一个天赋节点：圆形底座 + 图标 + 等级小菱形 + 名字。</summary>
internal sealed class NodeView
{
    public TalentDef Def = null!;
    public Control Root = null!;
    public Control Holder = null!;
    public Control Face = null!;
    public float Radius;
    public int Level;
    public NodeState State;

    public static NodeState StateOf(TalentDef t, IReadOnlyDictionary<string, int> levels, out int level, out string? lockReason)
    {
        level = Math.Min(Talents.LevelIn(levels, t.Id), t.MaxLevel);
        lockReason = level < t.MaxLevel ? Talents.LockReason(t, levels) : null;
        if (!t.Implemented) return NodeState.Future;
        if (level >= t.MaxLevel) return NodeState.Maxed;
        if (level > 0) return NodeState.Learned;
        return lockReason != null ? NodeState.Locked : NodeState.Ready;
    }

    public static NodeView Build(TalentDef t, LegacySaveData data, Func<bool> isSelected, Action<TalentDef> onClick,
        Action<NodeView> onHover, Action onUnhover)
    {
        var state = StateOf(t, data.Levels, out var lv, out var reason);
        var canBuyNext = state is NodeState.Ready or NodeState.Learned && reason == null && lv < t.MaxLevel &&
                         data.Embers >= t.Costs[lv];
        var size = t.Capstone ? 76f : 64f;

        var root = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            CustomMinimumSize = new Vector2(140, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
        };
        root.AddThemeConstantOverride("separation", 1);

        var holder = new Control
        {
            CustomMinimumSize = new Vector2(size + 16, size + 16),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var halo = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        halo.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var face = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        face.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        holder.AddChild(halo);
        holder.AddChild(face);
        root.AddChild(holder);

        var view = new NodeView { Def = t, Root = root, Holder = holder, Face = face, Radius = size / 2, Level = lv, State = state };

        // 可以学/升级时，外圈有一圈呼吸的光
        halo.Draw += () =>
        {
            if (!canBuyNext) return;
            var c = halo.Size / 2;
            for (var i = 0; i < 5; i++)
                halo.DrawArc(c, size / 2 + 4 + i * 2.4f, 0, Mathf.Tau, 56, Pal.A(Pal.Ember, 0.34f - i * 0.06f), 3f, true);
        };
        if (canBuyNext)
        {
            var tw = LgUi.Anim(halo);
            if (tw != null)
            {
                tw.SetLoops();
                tw.TweenProperty(halo, "modulate:a", 0.3, 0.9).SetTrans(Tween.TransitionType.Sine);
                tw.TweenProperty(halo, "modulate:a", 1.0, 0.9).SetTrans(Tween.TransitionType.Sine);
            }
        }

        face.Draw += () => DrawFace(face, t, state, lv, isSelected(), size / 2);

        // 等级小菱形
        var pips = new Control { CustomMinimumSize = new Vector2(0, 14), MouseFilter = Control.MouseFilterEnum.Ignore };
        if (t.MaxLevel > 1) pips.Draw += () => DrawPips(pips, t.MaxLevel, lv, 4.5f, 15);
        root.AddChild(pips);

        var nameColor = state switch
        {
            NodeState.Future => Pal.Faint,
            NodeState.Locked => Pal.Dim,
            NodeState.Ready => Pal.Cream,
            NodeState.Learned => Pal.Gold,
            _ => Pal.GoldBright,
        };
        var name = LgUi.Txt(t.Name, 19, nameColor, true);
        name.HorizontalAlignment = Godot.HorizontalAlignment.Center;
        root.AddChild(name);

        root.MouseEntered += () =>
        {
            LgUi.Pop(holder, 1.07f);
            onHover(view);
        };
        root.MouseExited += () =>
        {
            LgUi.Pop(holder, 1f);
            onUnhover();
        };
        root.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) onClick(t);
        };
        return view;
    }

    /// <summary>画节点的圆形底座和图标（详情卡片里的大图标也用它）。</summary>
    public static void DrawFace(CanvasItem ci, TalentDef t, NodeState state, int lv, bool selected, float r)
    {
        var c = ci is Control ctl ? ctl.Size / 2 : Vector2.Zero;
        if (selected) ci.DrawArc(c, r + 8, 0, Mathf.Tau, 64, Pal.A(Pal.GoldBright, 0.95f), 2.5f, true);

        ci.DrawCircle(c, r, Pal.Socket);
        if (lv > 0) ci.DrawCircle(c, r - 2, Pal.A(Pal.Gold, state == NodeState.Maxed ? 0.2f : 0.12f));

        var ring = state switch
        {
            NodeState.Future => Pal.A(Pal.Faint, 0.7f),
            NodeState.Locked => Pal.BronzeDim,
            NodeState.Ready => Pal.Bronze,
            NodeState.Learned => Pal.Gold,
            _ => Pal.GoldBright,
        };
        ci.DrawArc(c, r, 0, Mathf.Tau, 72, ring, state >= NodeState.Learned ? 3.5f : 2.5f, true);
        if (t.Capstone)
        {
            ci.DrawArc(c, r - 6, 0, Mathf.Tau, 72, Pal.A(ring, 0.55f), 1.5f, true);
            for (var k = 0; k < 4; k++)
            {
                var a = k * Mathf.Pi / 2;
                LgUi.Diamond(ci, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, 5.5f, ring);
            }
        }

        var glyph = state switch
        {
            NodeState.Future => Pal.A(Pal.Faint, 0.85f),
            NodeState.Locked => Pal.Dim,
            NodeState.Ready => Pal.Cream,
            _ => Pal.GoldBright,
        };
        var gs = r * 1.15f;
        Glyphs.Draw(ci, t.Glyph, new Rect2(c - new Vector2(gs, gs) / 2, new Vector2(gs, gs)), glyph, Math.Max(1.8f, r * 0.07f));

        if (state is NodeState.Future or NodeState.Locked)
        {
            var lc = c + new Vector2(r * 0.66f, r * 0.66f);
            ci.DrawCircle(lc, r * 0.3f, Pal.Socket);
            ci.DrawArc(lc, r * 0.3f, 0, Mathf.Tau, 32, ring, 1.5f, true);
            var ls = r * 0.36f;
            Glyphs.Draw(ci, "lock", new Rect2(lc - new Vector2(ls, ls) / 2, new Vector2(ls, ls)), Pal.Dim, 1.4f);
        }
    }

    /// <summary>等级小菱形：实心 = 已学的级数。</summary>
    public static void DrawPips(Control c, int max, int lv, float r, float gap)
    {
        var total = (max - 1) * gap;
        var start = new Vector2(c.Size.X / 2 - total / 2, c.Size.Y / 2);
        for (var i = 0; i < max; i++)
        {
            var p = start + new Vector2(i * gap, 0);
            if (i < lv)
            {
                LgUi.Diamond(c, p, r, Pal.Gold);
            }
            else
            {
                var pts = new[] { p + new Vector2(0, -r), p + new Vector2(r, 0), p + new Vector2(0, r), p + new Vector2(-r, 0), p + new Vector2(0, -r) };
                c.DrawPolyline(pts, Pal.Faint, 1.2f, true);
            }
        }
    }
}
