using System;
using Virial.Utilities;
using System.Collections.Generic;
using System.Linq;

namespace Virial.Media.Presentations;

/// <summary>
/// PresentationViewで再生する図示やアニメーションの定義です。
/// 座標はキャンバスの中心を原点とします。後から追加した要素ほど手前に表示されます。
/// </summary>
public class Presentation
{
    public Virial.Compat.Vector2 CanvasSize { get; }
    public float Duration { get; set; }
    public bool Loop { get; set; } = true;

    /// <summary>
    /// ループする際、最後の状態のまま待機する時間です。
    /// </summary>
    public float LoopInterval { get; set; } = 1f;
    internal List<PresentationElement> Elements { get; } = [];

    /// <summary>
    /// 実際の再生時間です。Durationと、最後のアニメーションが終わる時刻のうち長い方になります。Resolveの後に確定します。
    /// </summary>
    public float ActualDuration { get; private set; }

    public Presentation(Virial.Compat.Vector2 canvasSize, float duration = 0f)
    {
        CanvasSize = canvasSize;
        Duration = duration;
    }

    /// <summary>
    /// 各同期段階への到達時刻を求め、すべてのアニメーションの時刻を確定させます。
    /// </summary>
    internal void Resolve()
    {
        var syncPoints = Elements.SelectMany(e => e.SyncPoints).ToArray();
        int maxStage = syncPoints.Length > 0 ? syncPoints.Max(s => s.stage) : 0;
        float[] stageTimes = new float[maxStage + 1];
        for (int stage = 1; stage <= maxStage; stage++)
        {
            float time = stageTimes[stage - 1];
            foreach (var point in syncPoints) if (point.stage == stage) time = Mathn.Max(time, point.arrival.Resolve(stageTimes));
            stageTimes[stage] = time;
        }

        float end = Duration;
        foreach (var track in Elements.SelectMany(e => e.AllTracks))
        {
            track.Resolve(stageTimes);
            end = Mathn.Max(end, track.EndTime);
        }
        ActualDuration = end;
    }

    public T Add<T>(T element) where T : PresentationElement
    {
        Elements.Add(element);
        return element;
    }

    public ImageElement Image(Image image, Virial.Compat.Vector2 position, float height) => Add(new ImageElement(image, position, height));
    public CrewElement Crew(int colorId, Virial.Compat.Vector2 position, float size = 1f) => Add(new CrewElement(colorId, position, size));
    public ArrowElement Arrow(Virial.Compat.Vector2 from, Virial.Compat.Vector2 to, Virial.Color? color = null, float thickness = 0.05f) => Add(new ArrowElement(from, to, color ?? Virial.Color.White, thickness));
    public TextElement Text(string text, Virial.Compat.Vector2 position, float fontSize = 1.5f, Virial.Color? color = null) => Add(new TextElement(text, position, fontSize, color ?? Virial.Color.White));
    public TextElement WrappedText(string text, Virial.Compat.Vector2 position, float width, float fontSize = 1.5f, Virial.Color? color = null) => Add(new TextElement(text, position, fontSize, color ?? Virial.Color.White, width) { WordWrap = true });
    public TextElement Mark(MarkType type, Virial.Compat.Vector2 position, float fontSize = 4f, Virial.Color? color = null) => Add(new TextElement(TextElement.GetMarkText(type), position, fontSize, color ?? Virial.Color.Red));
    public RectangleElement Rectangle(Virial.Compat.Vector2 center, Virial.Compat.Vector2 size, Virial.Color? color = null) => Add(new RectangleElement(center, size, color ?? new Virial.Color(1f, 1f, 1f, 0.25f)));
}
