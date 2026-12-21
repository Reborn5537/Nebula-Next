using System;
using Virial.Utilities;
using System.Collections.Generic;
using System.Linq;

namespace Virial.Media.Presentations;

public enum Easing
{
    Linear,
    In,
    Out,
    InOut,
}

/// <summary>
/// プレゼンテーション内の時刻です。同期段階Stageに到達した時刻からOffset秒後を表します。
/// 段階0はプレゼンテーションの開始時刻です。
/// </summary>
public readonly record struct TimePoint(int Stage, float Offset)
{
    public static implicit operator TimePoint(float time) => new(0, time);
    public static TimePoint operator +(TimePoint point, float duration) => new(point.Stage, point.Offset + duration);
    public float Resolve(float[] stageTimes) => (Stage < stageTimes.Length ? stageTimes[Stage] : 0f) + Offset;
}

internal interface IPresentationTrack
{
    void Resolve(float[] stageTimes);
    float EndTime { get; }
}

/// <summary>
/// 時刻に対する値の変化を表すキーフレームの列です。
/// </summary>
public class Track<T> : IPresentationTrack
{
    private record Key(TimePoint Time, float Duration, T Value, Easing Easing);
    private record ResolvedKey(float Time, float Duration, T Value, Easing Easing);
    private readonly List<Key> keys = [];
    private ResolvedKey[]? resolved = null;
    private readonly Func<T, T, float, T> lerp;
    public T Initial { get; set; }

    /// <summary>
    /// 最後に追加したキーフレームの値です。キーフレームが無ければ初期値です。
    /// </summary>
    public T LastValue => keys.Count > 0 ? keys[^1].Value : Initial;

    public Track(T initial, Func<T, T, float, T> lerp)
    {
        Initial = initial;
        this.lerp = lerp;
    }

    public void Add(TimePoint time, float duration, T value, Easing easing = Easing.Linear)
    {
        keys.Add(new Key(time, Mathn.Max(0f, duration), value, easing));
        resolved = null;
    }

    void IPresentationTrack.Resolve(float[] stageTimes)
    {
        resolved = keys.Select(k => new ResolvedKey(k.Time.Resolve(stageTimes), k.Duration, k.Value, k.Easing)).OrderBy(k => k.Time).ToArray();
    }

    float IPresentationTrack.EndTime => resolved == null || resolved.Length == 0 ? 0f : resolved.Max(k => k.Time + k.Duration);

    public T Evaluate(float time)
    {
        if (resolved == null) (this as IPresentationTrack).Resolve([0f]);

        T value = Initial;
        foreach (var key in resolved!)
        {
            if (time < key.Time) break;
            if (key.Duration > 0f && time < key.Time + key.Duration)
                return lerp(value, key.Value, ApplyEasing(key.Easing, (time - key.Time) / key.Duration));
            value = key.Value;
        }
        return value;
    }

    private static float ApplyEasing(Easing easing, float t) => easing switch
    {
        Easing.In => t * t,
        Easing.Out => 1f - (1f - t) * (1f - t),
        Easing.InOut => t < 0.5f ? 2f * t * t : 1f - 2f * (1f - t) * (1f - t),
        _ => t
    };
}

public static class Tracks
{
    public static Track<float> Float(float initial) => new(initial, (a, b, t) => a + (b - a) * t);
    public static Track<Virial.Compat.Vector2> Vector(Virial.Compat.Vector2 initial) => new(initial, (a, b, t) => new(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t));
    public static Track<Virial.Color> Color(Virial.Color initial) => new(initial, Virial.Color.Lerp);
    public static Track<T> Discrete<T>(T initial) => new(initial, (a, b, t) => t < 1f ? a : b);
}
