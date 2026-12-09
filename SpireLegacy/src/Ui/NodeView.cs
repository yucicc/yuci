namespace SpireLegacy;

internal enum NodeState
{
    Future,  // 还在开发
    Locked,  // 前置没学
    Ready,   // 可以学
    Learned, // 学了但没满级
    Maxed,   // 满级
}

/// <summary>
/// 传承树上的一个天赋节点：左边圆形底座 + 图标，右边名字、等级小菱形和下一级花费，
/// 最下面一行是负重和“已带 / 没带”（带着的节点右上角有个绿色对勾）。
/// 名字放在右边，节点之间的连线就不会穿过文字。
/// </summary>
internal sealed class NodeView
{
    public const float HolderWidth = 92;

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
        Action<NodeView> onHover, Action onUnhover, bool equipped = false)
    {
        var state = StateOf(t, data.Levels, out var lv, out var reason);
        var canBuyNext = state is NodeState.Ready or NodeState.Learned && reason == null && lv < t.MaxLevel &&
                         data.Embers >= t.Costs[lv];
        var size = t.Capstone ? 76f : 64f;
        var r = size / 2;

        var root = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            CustomMinimumSize = new Vector2(262, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
        };
        root.AddThemeConstantOverride("separation", 10);

        var holder = new Control
        {
            CustomMinimumSize = new Vector2(HolderWidth, size + 16),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var halo = FullRect();
        var face = FullRect();
        holder.AddChild(halo);
        holder.AddChild(face);
        holder.AddChild(IconControl(t, state, r, new Vector2(HolderWidth, size + 16)));
        var badge = FullRect();
        holder.AddChild(badge);
        root.AddChild(holder);

        var view = new NodeView { Def = t, Root = root, Holder = holder, Face = face, Radius = r, Level = lv, State = state };

        // 现在就能学/升级：外圈一圈呼吸的余烬光
        halo.Draw += () =>
        {
            if (!canBuyNext) return;
            var c = halo.Size / 2;
            for (var i = 0; i < 5; i++)
                halo.DrawArc(c, r + 4 + i * 2.4f, 0, Mathf.Tau, 56, Pal.A(Pal.Ember, 0.34f - i * 0.06f), 3f, true);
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

        face.Draw += () => DrawSocket(face, t, state, lv, isSelected(), r);
        badge.Draw += () => DrawBadges(badge, t, state, r, equipped && lv > 0);

        // 右边：名字 + 等级 + 花费
        var info = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(154, 0),
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        info.AddThemeConstantOverride("separation", 0);
        var nameColor = state switch
        {
            NodeState.Future => Pal.Faint,
            NodeState.Locked => Pal.Dim,
            NodeState.Ready => Pal.Cream,
            NodeState.Learned => Pal.Gold,
            _ => Pal.GoldBright,
        };
        info.AddChild(LgUi.Txt(t.Name, 21, nameColor, true));

        var sub = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        sub.AddThemeConstantOverride("separation", 6);
        if (t.MaxLevel > 1)
        {
            var pips = new Control { CustomMinimumSize = new Vector2(t.MaxLevel * 14, 16), MouseFilter = Control.MouseFilterEnum.Ignore };
            pips.Draw += () => DrawPips(pips, t.MaxLevel, lv, 4.5f, 14);
            sub.AddChild(pips);
        }

        switch (state)
        {
            case NodeState.Future:
                sub.AddChild(LgUi.Txt("开发中", 15, Pal.Faint, outline: 3));
                break;
            case NodeState.Locked:
                sub.AddChild(LgUi.Txt("未解锁", 15, Pal.Dim, outline: 3));
                break;
            case NodeState.Maxed:
                sub.AddChild(LgUi.Txt(t.MaxLevel > 1 ? "满级" : "已学会", 15, Pal.GoldBright, outline: 3));
                break;
            default:
                var cost = t.Costs[lv];
                var fl = Skin.EmberIcon(18);
                if (!canBuyNext) fl.Modulate = new Color(0.6f, 0.6f, 0.6f, 0.8f);
                fl.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
                sub.AddChild(fl);
                sub.AddChild(LgUi.Txt(cost.ToString(), 16, canBuyNext ? Pal.Ember : Pal.Dim, true, 3));
                break;
        }

        info.AddChild(sub);

        // 第三行：负重，以及正在搭配的角色有没有带它
        var loadText = $"负重 {t.Load}" + (lv > 0 ? equipped ? " · 已带" : " · 没带" : "");
        info.AddChild(LgUi.Txt(loadText, 15, lv > 0 ? equipped ? Pal.Green : Pal.Dim : Pal.Faint, outline: 3));
        root.AddChild(info);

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

    private static Control FullRect()
    {
        var c = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        c.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return c;
    }

    /// <summary>
    /// 节点中间的图标：优先用游戏自己的图标（还不能学的会调暗），借不到就用 MOD 画的线条图标。
    /// </summary>
    public static Control IconControl(TalentDef t, NodeState state, float r, Vector2 box)
    {
        var s = r * 1.42f;
        var tex = GameAssets.Icon(t.Icon);
        Control icon;
        if (tex != null)
        {
            icon = new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            icon.Modulate = state switch
            {
                NodeState.Future => new Color(0.4f, 0.4f, 0.43f, 0.7f),
                NodeState.Locked => new Color(0.55f, 0.55f, 0.55f, 0.9f),
                NodeState.Ready => new Color(0.93f, 0.93f, 0.93f),
                _ => Colors.White,
            };
        }
        else
        {
            s = r * 1.15f;
            var color = state switch
            {
                NodeState.Future => Pal.A(Pal.Faint, 0.85f),
                NodeState.Locked => Pal.Dim,
                NodeState.Ready => Pal.Cream,
                _ => Pal.GoldBright,
            };
            icon = Glyphs.Icon(t.Glyph, s, color, Math.Max(1.8f, r * 0.07f));
        }

        icon.Size = new Vector2(s, s);
        icon.Position = (box - new Vector2(s, s)) / 2;
        return icon;
    }

    /// <summary>底座：选中圈、深色圆底、已学的金光、外圈颜色（终极天赋多一圈和四个菱形）。</summary>
    public static void DrawSocket(Control ci, TalentDef t, NodeState state, int lv, bool selected, float r)
    {
        var c = ci.Size / 2;
        if (selected) ci.DrawArc(c, r + 8, 0, Mathf.Tau, 64, Pal.A(Pal.GoldBright, 0.95f), 2.5f, true);

        ci.DrawCircle(c, r, Pal.Socket);
        if (lv > 0) ci.DrawCircle(c, r - 2, Pal.A(Pal.Gold, state == NodeState.Maxed ? 0.2f : 0.12f));

        var ring = RingColor(state);
        ci.DrawArc(c, r, 0, Mathf.Tau, 72, ring, state >= NodeState.Learned ? 3.5f : 2.5f, true);
        if (!t.Capstone) return;
        ci.DrawArc(c, r - 6, 0, Mathf.Tau, 72, Pal.A(ring, 0.55f), 1.5f, true);
        for (var k = 0; k < 4; k++)
        {
            var a = k * Mathf.Pi / 2;
            LgUi.Diamond(ci, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, 5.5f, ring);
        }
    }

    /// <summary>右下角的小锁（还不能学）；右上角的绿色对勾（这一局带着）；大号药包左下角加一个“+”。</summary>
    private static void DrawBadges(Control ci, TalentDef t, NodeState state, float r, bool equipped)
    {
        var c = ci.Size / 2;
        if (equipped)
        {
            var ec = c + new Vector2(r * 0.7f, -r * 0.66f);
            var er = Math.Max(9f, r * 0.3f);
            ci.DrawCircle(ec, er, new Color(0.12f, 0.3f, 0.13f));
            ci.DrawArc(ec, er, 0, Mathf.Tau, 32, Pal.Green, 1.8f, true);
            var k = er * 0.5f;
            ci.DrawPolyline(new[] { ec + new Vector2(-k, 0), ec + new Vector2(-k * 0.25f, k * 0.7f), ec + new Vector2(k, -k * 0.6f) }, Pal.Cream, 2.4f, true);
        }

        if (t.Id == Talents.Pouch)
        {
            var pc = c + new Vector2(-r * 0.68f, r * 0.62f);
            ci.DrawCircle(pc, r * 0.3f, Pal.Socket);
            ci.DrawArc(pc, r * 0.3f, 0, Mathf.Tau, 32, RingColor(state), 1.5f, true);
            var h = r * 0.15f;
            var pcol = state is NodeState.Future or NodeState.Locked ? Pal.Dim : Pal.GoldBright;
            ci.DrawLine(pc + new Vector2(-h, 0), pc + new Vector2(h, 0), pcol, 2.4f, true);
            ci.DrawLine(pc + new Vector2(0, -h), pc + new Vector2(0, h), pcol, 2.4f, true);
        }

        if (state is not (NodeState.Future or NodeState.Locked)) return;
        var lc = c + new Vector2(r * 0.68f, r * 0.62f);
        ci.DrawCircle(lc, r * 0.3f, Pal.Socket);
        ci.DrawArc(lc, r * 0.3f, 0, Mathf.Tau, 32, RingColor(state), 1.5f, true);
        var ls = r * 0.36f;
        Glyphs.Draw(ci, "lock", new Rect2(lc - new Vector2(ls, ls) / 2, new Vector2(ls, ls)), Pal.Dim, 1.4f);
    }

    private static Color RingColor(NodeState state) => state switch
    {
        NodeState.Future => Pal.A(Pal.Faint, 0.7f),
        NodeState.Locked => Pal.BronzeDim,
        NodeState.Ready => Pal.Bronze,
        NodeState.Learned => Pal.Gold,
        _ => Pal.GoldBright,
    };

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
