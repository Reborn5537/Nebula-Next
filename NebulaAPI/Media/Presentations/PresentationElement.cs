using System;
using System.Collections.Generic;
using System.Linq;

namespace Virial.Media.Presentations;

/// <summary>
/// 要素の表示範囲上の基準点です。
/// </summary>
public enum ElementCorner
{
    Center,
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,
}

/// <summary>
/// プレゼンテーション内の表示物の定義です。
/// 位置・拡大率・回転・不透明度を時刻ごとに持ちます。不透明度が0の間は非表示になります。
/// </summary>
public abstract class PresentationElement
{
    public Track<Virial.Compat.Vector2> Position { get; }
    public Track<float> Scale { get; } = Tracks.Float(1f);
    public Track<float> Rotation { get; } = Tracks.Float(0f);
    public Track<float> Alpha { get; } = Tracks.Float(1f);

    /// <summary>
    /// 次に追加するアニメーションの開始時刻です。アニメーションを追加すると、その長さだけ進みます。
    /// </summary>
    public TimePoint Cursor { get; set; } = 0f;

    internal List<(int stage, TimePoint arrival)> SyncPoints { get; } = [];

    internal PresentationElement? AnchorTarget { get; set; } = null;
    internal ElementCorner AnchorCorner { get; set; } = ElementCorner.Center;

    internal IEnumerable<IPresentationTrack> AllTracks => GetType().GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)
        .Where(p => typeof(IPresentationTrack).IsAssignableFrom(p.PropertyType))
        .Select(p => p.GetValue(this) as IPresentationTrack)
        .OfType<IPresentationTrack>();

    protected PresentationElement(Virial.Compat.Vector2 position)
    {
        Position = Tracks.Vector(position);
    }
}

public static class PresentationElementExtensions
{
    public static T At<T>(this T element, float time) where T : PresentationElement
    {
        element.Cursor = time;
        return element;
    }

    /// <summary>
    /// 別の要素の表示範囲の角に追従させます。以降、Positionはその角からのずれを表します。
    /// 表示範囲は描画時に決まるため、テキストのように大きさが内容で変わる要素にも追従できます。
    /// </summary>
    public static T AttachTo<T>(this T element, PresentationElement target, ElementCorner corner) where T : PresentationElement
    {
        element.AnchorTarget = target;
        element.AnchorCorner = corner;
        return element;
    }

    public static T Wait<T>(this T element, float duration) where T : PresentationElement
    {
        element.Cursor += duration;
        return element;
    }

    /// <summary>
    /// 同期段階stageに到達するまで待ちます。
    /// 段階stageへの到達は、Sync(stage)を持つすべての要素がそこまで進み、かつ段階stage-1に到達するまで保留されます。
    /// </summary>
    public static T Sync<T>(this T element, int stage) where T : PresentationElement
    {
        if (stage <= element.Cursor.Stage) throw new ArgumentException($"Sync({stage}) must be greater than the current stage ({element.Cursor.Stage}).");
        element.SyncPoints.Add((stage, element.Cursor));
        element.Cursor = new(stage, 0f);
        return element;
    }

    public static T MoveTo<T>(this T element, Virial.Compat.Vector2 position, float duration, Easing easing = Easing.InOut) where T : PresentationElement
    {
        element.Position.Add(element.Cursor, duration, position, easing);
        element.Cursor += duration;
        return element;
    }

    public static T ScaleTo<T>(this T element, float scale, float duration, Easing easing = Easing.InOut) where T : PresentationElement
    {
        element.Scale.Add(element.Cursor, duration, scale, easing);
        element.Cursor += duration;
        return element;
    }

    public static T RotateTo<T>(this T element, float angle, float duration, Easing easing = Easing.InOut) where T : PresentationElement
    {
        element.Rotation.Add(element.Cursor, duration, angle, easing);
        element.Cursor += duration;
        return element;
    }

    public static T FadeTo<T>(this T element, float alpha, float duration) where T : PresentationElement
    {
        element.Alpha.Add(element.Cursor, duration, alpha);
        element.Cursor += duration;
        return element;
    }

    public static T FadeIn<T>(this T element, float duration) where T : PresentationElement => element.FadeTo(1f, duration);
    public static T FadeOut<T>(this T element, float duration) where T : PresentationElement => element.FadeTo(0f, duration);
    public static T Show<T>(this T element) where T : PresentationElement => element.FadeTo(1f, 0f);
    public static T Hide<T>(this T element) where T : PresentationElement => element.FadeTo(0f, 0f);

    /// <summary>
    /// 最初は非表示にします。
    /// </summary>
    public static T Hidden<T>(this T element) where T : PresentationElement
    {
        element.Alpha.Initial = 0f;
        return element;
    }
}
