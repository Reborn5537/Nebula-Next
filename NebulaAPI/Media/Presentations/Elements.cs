using System;
using Virial.Utilities;
using Virial.Text;

namespace Virial.Media.Presentations;

/// <summary>
/// プレゼンテーションで使用できる画像要素。
/// </summary>
public class ImageElement : PresentationElement
{
    public Image Image { get; }
    public float Height { get; }
    public bool FlipX { get; init; } = false;
    public Track<Virial.Color> Color { get; } = Tracks.Color(Virial.Color.White);

    public ImageElement(Image image, Virial.Compat.Vector2 position, float height) : base(position)
    {
        Image = image;
        Height = height;
    }
}

/// <summary>
/// プレゼンテーションで使用できる矩形要素。
/// </summary>
public class RectangleElement : PresentationElement
{
    public Virial.Compat.Vector2 Size { get; }
    public Track<Virial.Color> Color { get; }

    public RectangleElement(Virial.Compat.Vector2 center, Virial.Compat.Vector2 size, Virial.Color color) : base(center)
    {
        Size = size;
        Color = Tracks.Color(color);
    }
}

public enum MarkType
{
    Cross,
    Exclamation,
    Question,
    Check,
}

/// <summary>
/// プレゼンテーションで使用できる文字列要素。
/// </summary>
public class TextElement : PresentationElement
{
    /// <summary>
    /// 表示する文字列。
    /// </summary>
    public Track<string> Content { get; }
    public float FontSize { get; }
    public float Width { get; }

    /// <summary>
    /// trueの場合、Widthで折り返します。
    /// </summary>
    public bool WordWrap { get; init; } = false;
    public TextAttribute? Attribute { get; init; } = null;
    public Track<Virial.Color> Color { get; }

    public TextElement(string text, Virial.Compat.Vector2 position, float fontSize, Virial.Color color, float width = 3f) : base(position)
    {
        Content = Tracks.Discrete(text);
        FontSize = fontSize;
        Width = width;
        Color = Tracks.Color(color);
    }

    /// <summary>
    /// 表示する文字列を書き換えます。
    /// </summary>
    public TextElement SetText(string text)
    {
        Content.Add(Cursor, 0f, text);
        return this;
    }

    internal static string GetMarkText(MarkType type) => type switch
    {
        MarkType.Cross => "×",
        MarkType.Exclamation => "!",
        MarkType.Question => "?",
        MarkType.Check => "✓",
        _ => ""
    };
}

public enum CrewPose
{
    Idle,
    Run,
    Ghost,
}

/// <summary>
/// プレゼンテーションで使用できるクルーメイト要素。
/// </summary>
public class CrewElement : PresentationElement
{
    public int ColorId { get; }
    public float Size { get; }
    public Track<CrewPose> Pose { get; } = Tracks.Discrete(CrewPose.Idle);
    public Track<bool> FlipX { get; } = Tracks.Discrete(false);

    /// <summary>
    /// キル演出の背景をクルーの後ろに表示する場合、true。
    /// </summary>
    public Track<bool> KillBackground { get; } = Tracks.Discrete(false);

    internal const float KillBackgroundDuration = 0.8f;

    public CrewElement(int colorId, Virial.Compat.Vector2 position, float size) : base(position)
    {
        ColorId = colorId;
        Size = size;
    }

    public CrewElement RunTo(Virial.Compat.Vector2 position, float duration)
    {
        var from = Position.LastValue;
        bool isGhost = Pose.LastValue == CrewPose.Ghost;
        if (Mathn.Abs(position.x - from.x) > 0.001f) FlipX.Add(Cursor, 0f, position.x < from.x);
        if (!isGhost) Pose.Add(Cursor, 0f, CrewPose.Run);
        Position.Add(Cursor, duration, position, Easing.Linear);
        Cursor += duration;
        if (!isGhost) Pose.Add(Cursor, 0f, CrewPose.Idle);
        return this;
    }

    /// <summary>
    /// 幽霊になります。カーソルは進みません。
    /// </summary>
    /// <param name="withKillBackground">trueの場合、死亡の瞬間にキル演出の背景を表示。</param>
    public CrewElement Die(bool withKillBackground = false)
    {
        Pose.Add(Cursor, 0f, CrewPose.Ghost);
        if (withKillBackground)
        {
            KillBackground.Add(Cursor, 0f, true);
            KillBackground.Add(Cursor + KillBackgroundDuration, 0f, false);
        }
        return this;
    }
}

/// <summary>
/// プレゼンテーションで使用できる矢印の要素。
/// </summary>
public class ArrowElement : PresentationElement
{
    public Virial.Compat.Vector2 Direction { get; }
    public Track<Virial.Color> Color { get; }

    /// <summary>
    /// 矢印の伸び具合です。1で終点まで伸びた状態を表します。
    /// </summary>
    public Track<float> Progress { get; } = Tracks.Float(1f);
    public Track<float> Thickness { get; }
    public Track<float> HeadLength { get; }
    public Track<float> HeadWidth { get; }
    public Track<float> CornerRadius { get; }

    public ArrowElement(Virial.Compat.Vector2 from, Virial.Compat.Vector2 to, Virial.Color color, float thickness) : base(from)
    {
        Direction = new(to.x - from.x, to.y - from.y);
        Color = Tracks.Color(color);
        Thickness = Tracks.Float(thickness);
        HeadLength = Tracks.Float(thickness * 3.5f);
        HeadWidth = Tracks.Float(thickness * 3.5f);
        CornerRadius = Tracks.Float(thickness * 0.3f);
    }

    /// <summary>
    /// 始点から伸び始めます。
    /// </summary>
    public ArrowElement Grow(float duration, Easing easing = Easing.Out)
    {
        Progress.Add(Cursor, 0f, 0f);
        Progress.Add(Cursor, duration, 1f, easing);
        Alpha.Add(Cursor, 0f, 1f);
        Cursor += duration;
        return this;
    }

    /// <summary>
    /// 矢印の太さを変えます。頭の大きさと角の丸みも同じ比率で変わります。
    /// </summary>
    public ArrowElement ResizeTo(float thickness, float duration, Easing easing = Easing.InOut)
    {
        float ratio = thickness / Mathn.Max(0.0001f, Thickness.LastValue);
        HeadLength.Add(Cursor, duration, HeadLength.LastValue * ratio, easing);
        HeadWidth.Add(Cursor, duration, HeadWidth.LastValue * ratio, easing);
        CornerRadius.Add(Cursor, duration, CornerRadius.LastValue * ratio, easing);
        Thickness.Add(Cursor, duration, thickness, easing);
        Cursor += duration;
        return this;
    }
}

