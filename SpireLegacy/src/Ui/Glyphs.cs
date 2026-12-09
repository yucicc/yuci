namespace SpireLegacy;

/// <summary>
/// MOD 自己画的线条小图标（心、硬币、药瓶、书……），用在天赋节点、余烬数字、提示条上。
/// 都是简单的几何图形，按 0~1 的坐标画，再缩放到需要的大小。
/// </summary>
internal static class Glyphs
{
    /// <summary>做一个显示图标的小控件。</summary>
    public static Control Icon(string kind, float size, Color color, float stroke = 0)
    {
        var c = new Control { CustomMinimumSize = new Vector2(size, size), MouseFilter = Control.MouseFilterEnum.Ignore };
        c.Draw += () =>
        {
            var w = stroke > 0 ? stroke : Math.Max(1.6f, c.Size.X * 0.05f);
            Draw(c, kind, new Rect2(Vector2.Zero, c.Size), color, w);
        };
        return c;
    }

    public static void Draw(CanvasItem ci, string kind, Rect2 r, Color col, float w)
    {
        var p = new Pen(ci, r, col, w);
        switch (kind)
        {
            case "heart": p.Heart(0.5f, 0.52f, 0.36f); break;
            case "flame": p.Flame(new Rect2(0, 0, 1, 1)); break;
            case "campfire": Campfire(p); break;
            case "flask": p.Flask(new Rect2(0.12f, 0.04f, 0.76f, 0.92f)); break;
            case "flasks":
                p.Flask(new Rect2(0.0f, 0.02f, 0.6f, 0.72f));
                p.Flask(new Rect2(0.4f, 0.26f, 0.6f, 0.72f));
                break;
            case "revive": p.Heart(0.5f, 0.6f, 0.28f); p.Ellipse(0.5f, 0.2f, 0.22f, 0.07f, false); break;
            case "coin": Coin(p, 0.5f, 0.5f, 0.36f); break;
            case "tag": Tag(p); break;
            case "cardx": p.Card(); p.Line(0.2f, 0.86f, 0.8f, 0.14f, 1.6f); break;
            case "cardminus": p.Card(); p.Line(0.38f, 0.5f, 0.62f, 0.5f, 2.2f); break;
            case "cardstar": p.Card(); p.Star(0.5f, 0.5f, 0.15f, 0.065f); break;
            case "coins": Coins(p); break;
            case "gift": Gift(p); break;
            case "cycle": Cycle(p); break;
            case "eye": Eye(p); break;
            case "book": Book(p); break;
            case "scale": Scale(p); break;
            case "gem": Gem(p); break;
            case "bow": Bow(p); break;
            case "note": Note(p); break;
            case "notes": Notes(p); break;
            case "arrowback": ArrowBack(p); break;
            case "drop": p.Drop(0.5f, 0.6f, 0.24f); break;
            case "sword": p.Sword(new Rect2(0.2f, 0.04f, 0.6f, 0.92f), 0); break;
            case "dropsword":
                p.Sword(new Rect2(0.04f, 0.04f, 0.56f, 0.92f), 0);
                p.Drop(0.74f, 0.66f, 0.15f);
                break;
            case "dagger": p.Sword(new Rect2(0.25f, 0.18f, 0.5f, 0.66f), 0); break;
            case "daggers":
                p.Sword(new Rect2(0.28f, 0.12f, 0.44f, 0.6f), -0.55f);
                p.Sword(new Rect2(0.28f, 0.12f, 0.44f, 0.6f), 0);
                p.Sword(new Rect2(0.28f, 0.12f, 0.44f, 0.6f), 0.55f);
                break;
            case "skull": Skull(p); break;
            case "snowflake": Snowflake(p); break;
            case "bolt": p.Shape(true, 0.56f, 0.06f, 0.24f, 0.54f, 0.46f, 0.54f, 0.38f, 0.94f, 0.76f, 0.42f, 0.53f, 0.42f, 0.64f, 0.06f); break;
            case "orbs":
                foreach (var (x, y) in new[] { (0.5f, 0.3f), (0.28f, 0.68f), (0.72f, 0.68f) })
                {
                    p.Circle(x, y, 0.16f);
                    p.Disc(x, y, 0.06f, 0.9f);
                }

                break;
            case "gear": Gear(p); break;
            case "star": p.Star(0.5f, 0.52f, 0.38f, 0.16f); break;
            case "hammer":
                p.Line(0.26f, 0.88f, 0.58f, 0.38f, 1.5f);
                p.Shape(true, 0.46f, 0.14f, 0.86f, 0.4f, 0.74f, 0.58f, 0.34f, 0.32f);
                break;
            case "sun":
                p.Circle(0.5f, 0.5f, 0.17f);
                p.Disc(0.5f, 0.5f, 0.17f, 0.25f);
                for (var i = 0; i < 8; i++)
                {
                    var a = i * Mathf.Tau / 8;
                    p.Line(0.5f + 0.26f * Mathf.Cos(a), 0.5f + 0.26f * Mathf.Sin(a), 0.5f + 0.4f * Mathf.Cos(a), 0.5f + 0.4f * Mathf.Sin(a));
                }

                break;
            case "crown":
                p.Shape(true, 0.14f, 0.74f, 0.18f, 0.3f, 0.36f, 0.5f, 0.5f, 0.2f, 0.64f, 0.5f, 0.82f, 0.3f, 0.86f, 0.74f);
                p.Line(0.14f, 0.84f, 0.86f, 0.84f);
                foreach (var (x, y) in new[] { (0.18f, 0.27f), (0.5f, 0.17f), (0.82f, 0.27f) }) p.Disc(x, y, 0.04f, 1f);
                break;
            case "bone":
                p.Line(0.3f, 0.7f, 0.7f, 0.3f, 2.4f);
                foreach (var (x, y) in new[] { (0.22f, 0.7f), (0.3f, 0.78f), (0.7f, 0.22f), (0.78f, 0.3f) })
                {
                    p.Disc(x, y, 0.085f, 0.3f);
                    p.Circle(x, y, 0.085f);
                }

                break;
            case "ghost": Ghost(p); break;
            case "link":
                p.Circle(0.38f, 0.5f, 0.19f);
                p.Circle(0.62f, 0.5f, 0.19f);
                break;
            case "lock": Lock(p); break;
            default: p.Star(0.5f, 0.52f, 0.38f, 0.16f); break;
        }
    }

    // ---------- 组合图形 ----------

    private static void Campfire(Pen p)
    {
        p.Flame(new Rect2(0.2f, 0.02f, 0.6f, 0.68f));
        p.Line(0.16f, 0.9f, 0.84f, 0.7f, 2.2f);
        p.Line(0.16f, 0.7f, 0.84f, 0.9f, 2.2f);
    }

    private static void Coin(Pen p, float x, float y, float r)
    {
        p.Disc(x, y, r, 0.22f);
        p.Circle(x, y, r);
        p.Circle(x, y, r * 0.78f, 0.6f, 0.6f);
        var h = r * 0.2f;
        p.Shape(false, x - h, y - h, x + h, y - h, x + h, y + h, x - h, y + h);
        foreach (var a in new[] { 0f, 0.5f, 1f, 1.5f })
        {
            var ang = a * Mathf.Pi;
            p.Disc(x + r * 0.52f * Mathf.Cos(ang), y + r * 0.52f * Mathf.Sin(ang), r * 0.07f, 1f);
        }
    }

    private static void Tag(Pen p)
    {
        p.Shape(true, 0.16f, 0.34f, 0.6f, 0.34f, 0.84f, 0.5f, 0.6f, 0.66f, 0.16f, 0.66f);
        p.Circle(0.29f, 0.5f, 0.05f);
        p.Line(0.44f, 0.58f, 0.6f, 0.42f, 0.8f);
        p.Disc(0.45f, 0.43f, 0.025f, 1f);
        p.Disc(0.59f, 0.57f, 0.025f, 1f);
    }

    private static void Coins(Pen p)
    {
        foreach (var y in new[] { 0.78f, 0.66f, 0.54f })
        {
            p.Ellipse(0.42f, y, 0.26f, 0.08f, true);
            p.Line(0.16f, y, 0.16f, y + 0.06f, 0.8f);
            p.Line(0.68f, y, 0.68f, y + 0.06f, 0.8f);
        }

        Coin(p, 0.66f, 0.32f, 0.2f);
    }

    private static void Gift(Pen p)
    {
        p.Shape(true, 0.24f, 0.46f, 0.76f, 0.46f, 0.76f, 0.86f, 0.24f, 0.86f);
        p.Shape(true, 0.18f, 0.34f, 0.82f, 0.34f, 0.82f, 0.46f, 0.18f, 0.46f);
        p.Line(0.5f, 0.34f, 0.5f, 0.86f, 1.4f);
        p.Ellipse(0.39f, 0.25f, 0.11f, 0.07f, false);
        p.Ellipse(0.61f, 0.25f, 0.11f, 0.07f, false);
    }

    private static void Cycle(Pen p)
    {
        p.Arc(0.5f, 0.5f, 0.3f, Mathf.DegToRad(200), Mathf.DegToRad(330));
        p.Arc(0.5f, 0.5f, 0.3f, Mathf.DegToRad(20), Mathf.DegToRad(150));
        p.ArrowHead(0.5f, 0.5f, 0.3f, Mathf.DegToRad(330));
        p.ArrowHead(0.5f, 0.5f, 0.3f, Mathf.DegToRad(150));
    }

    private static void Eye(Pen p)
    {
        var upper = new List<float>();
        var lower = new List<float>();
        for (var i = 0; i <= 16; i++)
        {
            var t = i / 16f;
            var x = 0.12f + 0.76f * t;
            upper.Add(x);
            upper.Add(0.5f - 0.24f * Mathf.Sin(Mathf.Pi * t));
            lower.Add(x);
            lower.Add(0.5f + 0.24f * Mathf.Sin(Mathf.Pi * t));
        }

        p.Open(upper.ToArray());
        p.Open(lower.ToArray());
        p.Circle(0.5f, 0.5f, 0.14f);
        p.Disc(0.5f, 0.5f, 0.06f, 1f);
    }

    private static void Book(Pen p)
    {
        p.Shape(true, 0.1f, 0.26f, 0.48f, 0.33f, 0.48f, 0.82f, 0.1f, 0.75f);
        p.Shape(true, 0.9f, 0.26f, 0.52f, 0.33f, 0.52f, 0.82f, 0.9f, 0.75f);
        for (var i = 0; i < 3; i++)
        {
            var y = 0.44f + i * 0.1f;
            p.Line(0.18f, y - 0.02f, 0.4f, y + 0.02f, 0.7f);
            p.Line(0.6f, y + 0.02f, 0.82f, y - 0.02f, 0.7f);
        }
    }

    private static void Scale(Pen p)
    {
        p.Line(0.5f, 0.16f, 0.5f, 0.84f);
        p.Line(0.34f, 0.84f, 0.66f, 0.84f, 1.4f);
        p.Line(0.18f, 0.28f, 0.82f, 0.28f);
        p.Disc(0.5f, 0.2f, 0.04f, 1f);
        foreach (var x in new[] { 0.2f, 0.8f })
        {
            p.Line(x, 0.28f, x - 0.1f, 0.56f, 0.7f);
            p.Line(x, 0.28f, x + 0.1f, 0.56f, 0.7f);
            p.Arc(x, 0.56f, 0.11f, 0, Mathf.Pi);
            p.Line(x - 0.11f, 0.56f, x + 0.11f, 0.56f, 0.8f);
        }
    }

    private static void Gem(Pen p)
    {
        p.Shape(true, 0.3f, 0.24f, 0.7f, 0.24f, 0.86f, 0.42f, 0.5f, 0.88f, 0.14f, 0.42f);
        p.Line(0.14f, 0.42f, 0.86f, 0.42f, 0.8f);
        p.Line(0.3f, 0.24f, 0.4f, 0.42f, 0.7f);
        p.Line(0.7f, 0.24f, 0.6f, 0.42f, 0.7f);
        p.Line(0.5f, 0.24f, 0.4f, 0.42f, 0.7f);
        p.Line(0.5f, 0.24f, 0.6f, 0.42f, 0.7f);
        p.Line(0.4f, 0.42f, 0.5f, 0.88f, 0.7f);
        p.Line(0.6f, 0.42f, 0.5f, 0.88f, 0.7f);
    }

    private static void Bow(Pen p)
    {
        p.Arc(0.16f, 0.5f, 0.44f, -1.15f, 1.15f);
        var top = new Vector2(0.16f + 0.44f * Mathf.Cos(-1.15f), 0.5f + 0.44f * Mathf.Sin(-1.15f));
        var bottom = new Vector2(top.X, 1f - top.Y);
        p.Line(top.X, top.Y, bottom.X, bottom.Y, 0.6f);
        p.Line(0.1f, 0.5f, 0.84f, 0.5f);
        p.Shape(true, 0.92f, 0.5f, 0.8f, 0.43f, 0.8f, 0.57f);
        p.Line(0.1f, 0.5f, 0.04f, 0.43f, 0.8f);
        p.Line(0.1f, 0.5f, 0.04f, 0.57f, 0.8f);
        p.Line(0.17f, 0.5f, 0.11f, 0.43f, 0.8f);
        p.Line(0.17f, 0.5f, 0.11f, 0.57f, 0.8f);
    }

    private static void Note(Pen p)
    {
        p.Ellipse(0.4f, 0.74f, 0.11f, 0.08f, true);
        p.Line(0.5f, 0.74f, 0.5f, 0.16f);
        p.Open(0.5f, 0.16f, 0.62f, 0.26f, 0.68f, 0.38f, 0.63f, 0.5f);
    }

    private static void Notes(Pen p)
    {
        p.Ellipse(0.3f, 0.76f, 0.1f, 0.075f, true);
        p.Ellipse(0.66f, 0.7f, 0.1f, 0.075f, true);
        p.Line(0.39f, 0.76f, 0.39f, 0.26f);
        p.Line(0.75f, 0.7f, 0.75f, 0.2f);
        p.Line(0.39f, 0.26f, 0.75f, 0.2f, 2.2f);
        p.Line(0.39f, 0.36f, 0.75f, 0.3f, 1.2f);
    }

    private static void ArrowBack(Pen p)
    {
        var a0 = Mathf.DegToRad(150);
        var a1 = Mathf.DegToRad(420);
        p.Arc(0.5f, 0.52f, 0.3f, a0, a1);
        p.ArrowHead(0.5f, 0.52f, 0.3f, a1);
    }

    private static void Skull(Pen p)
    {
        p.Disc(0.5f, 0.44f, 0.28f, 0.2f);
        p.Arc(0.5f, 0.44f, 0.28f, Mathf.DegToRad(150), Mathf.DegToRad(390));
        p.Shape(true, 0.36f, 0.62f, 0.64f, 0.62f, 0.62f, 0.82f, 0.38f, 0.82f);
        p.Disc(0.4f, 0.46f, 0.07f, 1f);
        p.Disc(0.6f, 0.46f, 0.07f, 1f);
        p.Shape(true, 0.5f, 0.55f, 0.46f, 0.62f, 0.54f, 0.62f);
        p.Line(0.46f, 0.7f, 0.46f, 0.82f, 0.7f);
        p.Line(0.54f, 0.7f, 0.54f, 0.82f, 0.7f);
    }

    private static void Snowflake(Pen p)
    {
        for (var i = 0; i < 3; i++)
        {
            var a = Mathf.Pi / 2 + i * Mathf.Pi / 3;
            float X(float rr, float da = 0) => 0.5f + rr * Mathf.Cos(a + da);
            float Y(float rr, float da = 0) => 0.5f + rr * Mathf.Sin(a + da);
            p.Line(X(-0.38f), Y(-0.38f), X(0.38f), Y(0.38f));
            foreach (var s in new[] { 1f, -1f })
            {
                var c = 0.24f * s;
                p.Line(0.5f + c * Mathf.Cos(a), 0.5f + c * Mathf.Sin(a), 0.5f + c * Mathf.Cos(a) + 0.09f * s * Mathf.Cos(a + 0.8f), 0.5f + c * Mathf.Sin(a) + 0.09f * s * Mathf.Sin(a + 0.8f), 0.8f);
                p.Line(0.5f + c * Mathf.Cos(a), 0.5f + c * Mathf.Sin(a), 0.5f + c * Mathf.Cos(a) + 0.09f * s * Mathf.Cos(a - 0.8f), 0.5f + c * Mathf.Sin(a) + 0.09f * s * Mathf.Sin(a - 0.8f), 0.8f);
            }
        }
    }

    private static void Gear(Pen p)
    {
        p.Disc(0.5f, 0.5f, 0.24f, 0.2f);
        p.Circle(0.5f, 0.5f, 0.24f);
        p.Circle(0.5f, 0.5f, 0.09f);
        for (var i = 0; i < 8; i++)
        {
            var a = i * Mathf.Tau / 8;
            p.Line(0.5f + 0.26f * Mathf.Cos(a), 0.5f + 0.26f * Mathf.Sin(a), 0.5f + 0.38f * Mathf.Cos(a), 0.5f + 0.38f * Mathf.Sin(a), 2.4f);
        }
    }

    private static void Ghost(Pen p)
    {
        var pts = new List<float>();
        for (var i = 0; i <= 12; i++)
        {
            var a = Mathf.Pi + i * Mathf.Pi / 12;
            pts.Add(0.5f + 0.26f * Mathf.Cos(a));
            pts.Add(0.44f + 0.26f * Mathf.Sin(a));
        }

        pts.AddRange(new[] { 0.76f, 0.82f, 0.67f, 0.72f, 0.59f, 0.84f, 0.5f, 0.74f, 0.41f, 0.84f, 0.33f, 0.72f, 0.24f, 0.82f });
        p.Shape(true, pts.ToArray());
        p.Disc(0.42f, 0.44f, 0.045f, 1f);
        p.Disc(0.58f, 0.44f, 0.045f, 1f);
    }

    private static void Lock(Pen p)
    {
        p.Shape(true, 0.24f, 0.46f, 0.76f, 0.46f, 0.76f, 0.88f, 0.24f, 0.88f);
        p.Arc(0.5f, 0.46f, 0.18f, Mathf.Pi, Mathf.Tau);
        p.Disc(0.5f, 0.64f, 0.05f, 1f);
        p.Line(0.5f, 0.66f, 0.5f, 0.76f, 1f);
    }

    /// <summary>画笔：把 0~1 的坐标换算到实际区域里，统一线宽和颜色。</summary>
    private sealed class Pen
    {
        private readonly CanvasItem _ci;
        private readonly Rect2 _r;
        private readonly Color _c;
        private readonly float _w;
        private Rect2 _sub = new(0, 0, 1, 1);
        private float _rot;

        public Pen(CanvasItem ci, Rect2 r, Color c, float w)
        {
            _ci = ci;
            _r = r;
            _c = c;
            _w = w;
        }

        private Vector2 P(float x, float y)
        {
            // 先放进子区域，再按子区域中心旋转，最后换算到真实坐标
            var local = new Vector2(_sub.Position.X + x * _sub.Size.X, _sub.Position.Y + y * _sub.Size.Y);
            if (_rot != 0)
            {
                var center = _sub.Position + _sub.Size / 2;
                local = center + (local - center).Rotated(_rot);
            }

            return _r.Position + new Vector2(local.X * _r.Size.X, local.Y * _r.Size.Y);
        }

        private float S(float v) => v * Math.Min(_r.Size.X * _sub.Size.X, _r.Size.Y * _sub.Size.Y);

        private Vector2[] Pts(float[] xy)
        {
            var pts = new Vector2[xy.Length / 2];
            for (var i = 0; i < pts.Length; i++) pts[i] = P(xy[i * 2], xy[i * 2 + 1]);
            return pts;
        }

        public void Line(float x1, float y1, float x2, float y2, float weight = 1f) =>
            _ci.DrawLine(P(x1, y1), P(x2, y2), _c, _w * weight, true);

        public void Open(params float[] xy) => _ci.DrawPolyline(Pts(xy), _c, _w, true);

        /// <summary>封闭图形：先淡淡填充，再描边。</summary>
        public void Shape(bool fill, params float[] xy)
        {
            var pts = Pts(xy);
            if (fill && pts.Length >= 3) _ci.DrawColoredPolygon(pts, Pal.A(_c, _c.A * 0.22f));
            var closed = new Vector2[pts.Length + 1];
            pts.CopyTo(closed, 0);
            closed[^1] = pts[0];
            _ci.DrawPolyline(closed, _c, _w, true);
        }

        public void Circle(float x, float y, float r, float weight = 1f, float alpha = 1f) =>
            _ci.DrawArc(P(x, y), S(r), 0, Mathf.Tau, 40, Pal.A(_c, _c.A * alpha), _w * weight, true);

        public void Disc(float x, float y, float r, float alpha) =>
            _ci.DrawCircle(P(x, y), S(r), Pal.A(_c, _c.A * alpha));

        public void Arc(float x, float y, float r, float a0, float a1, float weight = 1f) =>
            _ci.DrawArc(P(x, y), S(r), a0 + _rot, a1 + _rot, 32, _c, _w * weight, true);

        public void Ellipse(float x, float y, float rx, float ry, bool fill)
        {
            var xy = new float[48];
            for (var i = 0; i < 24; i++)
            {
                var a = i * Mathf.Tau / 24;
                xy[i * 2] = x + rx * Mathf.Cos(a);
                xy[i * 2 + 1] = y + ry * Mathf.Sin(a);
            }

            Shape(fill, xy);
        }

        public void ArrowHead(float cx, float cy, float r, float angle)
        {
            var tip = new Vector2(cx + r * Mathf.Cos(angle), cy + r * Mathf.Sin(angle));
            var dir = new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)); // 顺时针切线方向
            var back = tip - dir * 0.12f;
            var side = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.07f;
            var a = back + side;
            var b = back - side;
            Shape(true, tip.X, tip.Y, a.X, a.Y, b.X, b.Y);
        }

        public void Star(float cx, float cy, float outer, float inner)
        {
            var xy = new float[20];
            for (var i = 0; i < 10; i++)
            {
                var a = -Mathf.Pi / 2 + i * Mathf.Pi / 5;
                var rr = i % 2 == 0 ? outer : inner;
                xy[i * 2] = cx + rr * Mathf.Cos(a);
                xy[i * 2 + 1] = cy + rr * Mathf.Sin(a);
            }

            Shape(true, xy);
        }

        public void Heart(float cx, float cy, float size)
        {
            var raw = new List<Vector2>();
            for (var i = 0; i < 40; i++)
            {
                var t = i * Mathf.Tau / 40;
                var x = 16 * Mathf.Pow(Mathf.Sin(t), 3);
                var y = 13 * Mathf.Cos(t) - 5 * Mathf.Cos(2 * t) - 2 * Mathf.Cos(3 * t) - Mathf.Cos(4 * t);
                raw.Add(new Vector2(x, -y));
            }

            var xy = new float[raw.Count * 2];
            for (var i = 0; i < raw.Count; i++)
            {
                xy[i * 2] = cx + raw[i].X / 34f * size * 2;
                xy[i * 2 + 1] = cy + (raw[i].Y - 2.5f) / 34f * size * 2;
            }

            Shape(true, xy);
        }

        public void Flame(Rect2 box)
        {
            float[] outer =
            {
                0.5f, 0.04f, 0.6f, 0.17f, 0.7f, 0.29f, 0.78f, 0.43f, 0.81f, 0.58f, 0.77f, 0.72f, 0.67f, 0.84f, 0.5f, 0.92f,
                0.33f, 0.84f, 0.23f, 0.72f, 0.19f, 0.57f, 0.23f, 0.44f, 0.31f, 0.35f, 0.37f, 0.45f, 0.4f, 0.29f, 0.45f, 0.16f,
            };
            float[] inner = { 0.5f, 0.42f, 0.59f, 0.55f, 0.62f, 0.68f, 0.56f, 0.79f, 0.5f, 0.82f, 0.44f, 0.79f, 0.38f, 0.68f, 0.41f, 0.55f };
            Shape(true, Map(outer, box));
            var innerPts = Pts(Map(inner, box));
            _ci.DrawColoredPolygon(innerPts, Pal.A(_c, _c.A * 0.55f));
        }

        public void Flask(Rect2 box)
        {
            float X(float v) => box.Position.X + v * box.Size.X;
            float Y(float v) => box.Position.Y + v * box.Size.Y;
            var rr = 0.27f * Math.Min(box.Size.X, box.Size.Y);
            Line(X(0.42f), Y(0.16f), X(0.42f), Y(0.4f));
            Line(X(0.58f), Y(0.16f), X(0.58f), Y(0.4f));
            Shape(true, X(0.4f), Y(0.06f), X(0.6f), Y(0.06f), X(0.6f), Y(0.16f), X(0.4f), Y(0.16f));
            var cy = Y(0.64f);
            var cx = X(0.5f);
            var a0 = -Mathf.Pi / 2 + 0.38f;
            var a1 = -Mathf.Pi / 2 - 0.38f + Mathf.Tau;
            Arc(cx, cy, rr, a0, a1);
            // 瓶里的药水
            var xy = new List<float>();
            for (var i = 0; i <= 12; i++)
            {
                var a = 0.15f + i * (Mathf.Pi - 0.3f) / 12;
                xy.Add(cx + rr * 0.86f * Mathf.Cos(a));
                xy.Add(cy + rr * 0.86f * Mathf.Sin(a));
            }

            _ci.DrawColoredPolygon(Pts(xy.ToArray()), Pal.A(_c, _c.A * 0.5f));
            Arc(cx, cy, rr * 0.62f, Mathf.DegToRad(200), Mathf.DegToRad(245), 0.7f);
        }

        public void Card()
        {
            Shape(true, 0.32f, 0.14f, 0.68f, 0.14f, 0.73f, 0.19f, 0.73f, 0.81f, 0.68f, 0.86f, 0.32f, 0.86f, 0.27f, 0.81f, 0.27f, 0.19f);
            Line(0.33f, 0.24f, 0.67f, 0.24f, 0.5f);
            Line(0.33f, 0.76f, 0.67f, 0.76f, 0.5f);
        }

        public void Drop(float cx, float cy, float r)
        {
            var xy = new List<float> { cx, cy - r * 2.1f };
            for (var i = 0; i <= 16; i++)
            {
                var a = -Mathf.Pi / 6 + i * (Mathf.Pi + Mathf.Pi / 3) / 16;
                xy.Add(cx + r * Mathf.Cos(a));
                xy.Add(cy + r * Mathf.Sin(a));
            }

            Shape(true, xy.ToArray());
        }

        public void Sword(Rect2 box, float rotation)
        {
            var oldSub = _sub;
            var oldRot = _rot;
            _sub = new Rect2(_sub.Position + box.Position * _sub.Size, box.Size * _sub.Size);
            _rot = rotation;
            Shape(true, 0.5f, 0.02f, 0.58f, 0.14f, 0.58f, 0.64f, 0.42f, 0.64f, 0.42f, 0.14f);
            Line(0.26f, 0.66f, 0.74f, 0.66f, 1.6f);
            Line(0.5f, 0.68f, 0.5f, 0.88f, 1.4f);
            Disc(0.5f, 0.93f, 0.05f, 1f);
            _sub = oldSub;
            _rot = oldRot;
        }

        private static float[] Map(float[] xy, Rect2 box)
        {
            var o = new float[xy.Length];
            for (var i = 0; i < xy.Length; i += 2)
            {
                o[i] = box.Position.X + xy[i] * box.Size.X;
                o[i + 1] = box.Position.Y + xy[i + 1] * box.Size.Y;
            }

            return o;
        }
    }
}
