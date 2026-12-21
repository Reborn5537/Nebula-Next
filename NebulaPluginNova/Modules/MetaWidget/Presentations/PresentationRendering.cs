using Nebula.Modules.Cosmetics;
using TMPro;
using Virial.Media.Presentations;

namespace Nebula.Modules.GUIWidget.Presentations;

internal static class CrewSprites
{
    public record Animation(Sprite[] Frames, float FrameRate)
    {
        public Sprite? GetFrame(float time) => Frames.Length == 0 ? null : Frames[(int)(Math.Max(0f, time) * FrameRate) % Frames.Length];
    }

    private static Dictionary<CrewPose, Animation>? animations = null;

    public static Animation Get(CrewPose pose)
    {
        if (animations == null) Load();
        return animations![pose];
    }

    private static void Load()
    {
        PlayerAnimationGroup group = null!;
        foreach (var g in AmongUsClient.Instance.PlayerPrefab.GetComponentInChildren<PlayerAnimations>(true).animationGroups)
        {
            if (g.BodyType == PlayerBodyTypes.Normal) { group = g; break; }
        }

        var sampler = UnityHelper.CreateObject<SpriteRenderer>("CrewSpriteSampler", null, UnityEngine.Vector3.zero);
        sampler.gameObject.AddComponent<Animator>();
        try
        {
            animations = new()
            {
                [CrewPose.Idle] = Sample(sampler, group.IdleAnim),
                [CrewPose.Run] = Sample(sampler, group.RunAnim),
                [CrewPose.Ghost] = Sample(sampler, group.GhostIdleAnim),
            };
        }
        finally
        {
            GameObject.Destroy(sampler.gameObject);
        }
    }

    private static Animation Sample(SpriteRenderer sampler, AnimationClip clip)
    {
        float frameRate = clip.frameRate;
        int count = Mathn.Max(1, Mathn.RoundToInt(clip.length * frameRate));

        var frames = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            clip.SampleAnimation(sampler.gameObject, (i + 0.5f) / frameRate);
            frames[i] = sampler.sprite;
        }
        return new(frames, frameRate);
    }
}

internal static class KillBackgroundSprite
{
    private static Sprite? sprite = null;

    public static Sprite? Get()
    {
        if (sprite) return sprite;

        KillOverlay? overlay = HudManager.InstanceExists ? HudManager.Instance.KillOverlay : null;
        if (!overlay)
        {
            foreach (var obj in UnityEngine.Resources.FindObjectsOfTypeAll(Il2CppType.Of<KillOverlay>()))
            {
                overlay = obj.TryCast<KillOverlay>();
                if (overlay) break;
            }
        }
        if (!overlay || !overlay!.flameParent || overlay.flameParent.transform.childCount == 0) return null;

        sprite = overlay.flameParent.transform.GetChild(0).GetComponent<SpriteRenderer>()?.sprite;
        return sprite;
    }
}

//Presentationの各要素を画面上のオブジェクトとして生成する。
internal static class PresentationRenderer
{
    private const int VerticesPerCorner = 3;
    private const float CrewBaseScale = 0.27f;
    private const float KillBackgroundWidth = 1.2f;
    private static Virial.Text.TextAttribute MaskedTextAttribute => Virial.NebulaAPI.GUI.GetAttribute(Virial.Text.AttributeAsset.DocumentBold);
    private static Virial.Text.TextAttribute BaredTextAttribute => new(GUI.Instance.GetAttribute(Virial.Text.AttributeParams.StandardBaredBoldLeft)) { FontSize = new(1.2f, 0.6f, 1.2f), Size = new(5f, 6f) };

    public static PresentationElementInstance Instantiate(PresentationElement element, Transform parent, bool isMasked) => element switch
    {
        ImageElement e => InstantiateImage(e, parent, isMasked),
        RectangleElement e => InstantiateRectangle(e, parent, isMasked),
        TextElement e => InstantiateText(e, parent, isMasked),
        CrewElement e => InstantiateCrew(e, parent, isMasked),
        ArrowElement e => InstantiateArrow(e, parent, isMasked),
        _ => throw new NotSupportedException($"{element.GetType().Name} is not supported.")
    };

    private static PresentationElementInstance InstantiateImage(ImageElement element, Transform parent, bool isMasked)
    {
        var root = PresentationHelpers.CreateRoot("Image", parent);
        var sprite = element.Image.GetSprite();
        var renderer = PresentationHelpers.CreateRenderer("Renderer", root.transform, sprite, isMasked);
        renderer.flipX = element.FlipX;
        float imageScale = PresentationHelpers.SpriteScale(sprite, 0f, element.Height);
        renderer.transform.localScale = new(imageScale, imageScale, 1f);

        return new(element, root, (time, alpha) => renderer.color = element.Color.Evaluate(time).AlphaMultiplied(alpha).ToUnityColor());
    }

    private static PresentationElementInstance InstantiateRectangle(RectangleElement element, Transform parent, bool isMasked)
    {
        var root = PresentationHelpers.CreateRoot("Rectangle", parent);
        var renderer = PresentationHelpers.CreateRenderer("Renderer", root.transform, PresentationHelpers.WhiteSprite, isMasked);
        renderer.transform.localScale = new(element.Size.x, element.Size.y, 1f);

        return new(element, root, (time, alpha) => renderer.color = element.Color.Evaluate(time).AlphaMultiplied(alpha).ToUnityColor());
    }

    private static PresentationElementInstance InstantiateText(TextElement element, Transform parent, bool isMasked)
    {
        var root = PresentationHelpers.CreateRoot("Text", parent);
        var tmp = UnityEngine.Object.Instantiate(VanillaAsset.StandardTextPrefab, root.transform);
        tmp.transform.localPosition = UnityEngine.Vector3.zero;
        tmp.gameObject.layer = LayerExpansion.GetUILayer();
        NoSGUIText.ReflectAttribute(element.Attribute ?? (isMasked ? MaskedTextAttribute : BaredTextAttribute), tmp, element.Width);
        tmp.enableAutoSizing = false;
        tmp.fontSize = element.FontSize;
        tmp.enableWordWrapping = element.WordWrap;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.rectTransform.sizeDelta = new(element.Width, element.FontSize * 0.2f);
        tmp.sortingOrder = 10;

        string? lastText = null;
        return new(element, root, (time, alpha) =>
        {
            var text = element.Content.Evaluate(time);
            if (text != lastText)
            {
                lastText = text;
                tmp.text = text;
                tmp.ForceMeshUpdate();
            }
            tmp.color = element.Color.Evaluate(time).AlphaMultiplied(alpha).ToUnityColor();
        }, localBounds: () =>
        {
            var bounds = tmp.textBounds;
            UnityEngine.Vector3 min = bounds.min, max = bounds.max;
            return (new VVector2(min.x, min.y), new VVector2(max.x, max.y));
        });
    }

    private static PresentationElementInstance InstantiateCrew(CrewElement element, Transform parent, bool isMasked)
    {
        var root = PresentationHelpers.CreateRoot("Crew", parent);
        var renderer = PresentationHelpers.CreateRenderer("Body", root.transform, CrewSprites.Get(CrewPose.Idle).GetFrame(0f), isMasked);
        renderer.transform.localScale = new(element.Size * CrewBaseScale, element.Size * CrewBaseScale, 1f);
        renderer.material = new(NebulaAsset.TransColorGameShader);
        int colorId = element.ColorId < DynamicPalette.VanillaColorsPalette.Length ? element.ColorId : 0;
        renderer.material.SetColor(PlayerMaterial.BodyColor, DynamicPalette.VanillaColorsPalette[colorId].ToUnityColor());
        renderer.material.SetColor(PlayerMaterial.BackColor, DynamicPalette.VanillaShadowColorsPalette[colorId].ToUnityColor());
        renderer.material.SetColor(PlayerMaterial.VisorColor, DynamicPalette.VanillaVisorColor.ToUnityColor());

        var killBackground = PresentationHelpers.CreateRenderer("KillBackground", root.transform, KillBackgroundSprite.Get(), isMasked, 0.01f);
        float killBackgroundScale = PresentationHelpers.SpriteScale(killBackground.sprite, element.Size * KillBackgroundWidth, 0f);
        killBackground.sortingOrder = 9;
        killBackground.gameObject.SetActive(false);

        CrewPose? lastPose = null;
        float poseStartTime = 0f;
        bool lastKillBackground = false;
        float killBackgroundStartTime = 0f;

        return new(element, root, (time, alpha) =>
        {
            var pose = element.Pose.Evaluate(time);
            if (lastPose != pose)
            {
                lastPose = pose;
                poseStartTime = time;
            }

            renderer.sprite = CrewSprites.Get(pose).GetFrame(time - poseStartTime);

            bool showKillBackground = element.KillBackground.Evaluate(time) && killBackground.sprite;
            if (showKillBackground != lastKillBackground)
            {
                lastKillBackground = showKillBackground;
                killBackgroundStartTime = time;
                killBackground.gameObject.SetActive(showKillBackground);
            }
            if (showKillBackground)
            {
                //バニラのキル演出と同じく、縦に広がりながら傾きを戻して現れ、最後に縦に縮んで消える。
                float t = time - killBackgroundStartTime;
                float remaining = CrewElement.KillBackgroundDuration - t;
                (float yScale, float angle) = t switch
                {
                    < 0.083f => (0.3f, 25f),
                    < 0.167f => (0.5f, -15f),
                    _ => (Mathn.Clamp01(remaining / 0.167f), 0f)
                };
                killBackground.transform.localScale = new(killBackgroundScale, killBackgroundScale * yScale, 1f);
                killBackground.transform.localEulerAngles = new(0f, 0f, angle);
                killBackground.color = new(1f, 1f, 1f, alpha);
            }

            renderer.flipX = element.FlipX.Evaluate(time);
            renderer.color = new(1f, 1f, 1f, alpha);
        }, () => { lastPose = null; lastKillBackground = false; killBackground.gameObject.SetActive(false); });
    }

    private static PresentationElementInstance InstantiateArrow(ArrowElement element, Transform parent, bool isMasked)
    {
        var direction = element.Direction;
        var root = PresentationHelpers.CreateRoot("Arrow", parent);
        var mesh = UnityHelper.CreateMeshRenderer("Mesh", root.transform, UnityEngine.Vector3.zero, LayerExpansion.GetUILayer(), null, isMasked ? UnityHelper.GetMeshRendererMaskedMaterial() : UnityHelper.GetMeshRendererMaterial());
        mesh.renderer.sharedMaterial.mainTexture = Texture2D.whiteTexture;
        mesh.renderer.sortingOrder = 10;
        mesh.filter.transform.localEulerAngles = new(0f, 0f, Mathn.Atan2(direction.y, direction.x).RadToDeg());

        float length = direction.Magnitude;
        (float, float, float, float, float)? lastShape = null;

        return new(element, root, (time, alpha) =>
        {
            var shape = (length * Mathn.Clamp01(element.Progress.Evaluate(time)), element.Thickness.Evaluate(time), element.HeadLength.Evaluate(time), element.HeadWidth.Evaluate(time), element.CornerRadius.Evaluate(time));
            if (lastShape != shape)
            {
                lastShape = shape;
                BuildMesh(mesh.filter.mesh, shape.Item1, shape.Item2, shape.Item3, shape.Item4, shape.Item5);
            }
            mesh.renderer.sharedMaterial.color = element.Color.Evaluate(time).AlphaMultiplied(alpha).ToUnityColor();
        });
    }

    private static void BuildMesh(Mesh mesh, float length, float thickness, float headLength, float headWidth, float cornerRadius)
    {
        mesh.Clear();
        if (length <= 0.0001f) return;

        if (headLength > length)
        {
            headWidth *= length / headLength;
            headLength = length;
        }

        float neck = length - headLength;
        float halfThickness = Mathn.Min(thickness, headWidth) * 0.5f;
        float halfHead = headWidth * 0.5f;

        List<VVector2> outline = [];
        if (neck > 0.0001f)
        {
            outline.Add(new(0f, -halfThickness));
            outline.Add(new(neck, -halfThickness));
        }
        outline.Add(new(neck, -halfHead));
        outline.Add(new(length, 0f));
        outline.Add(new(neck, halfHead));
        if (neck > 0.0001f)
        {
            outline.Add(new(neck, halfThickness));
            outline.Add(new(0f, halfThickness));
        }

        var rounded = RoundCorners(outline, cornerRadius);

        var vertices = new UnityEngine.Vector3[rounded.Count + 1];
        var uvs = new UnityEngine.Vector2[rounded.Count + 1];
        vertices[0] = new(neck + headLength * 0.35f, 0f, 0f);
        uvs[0] = new(0.5f, 0.5f);
        for (int i = 0; i < rounded.Count; i++)
        {
            vertices[i + 1] = new(rounded[i].x, rounded[i].y, 0f);
            uvs[i + 1] = new(0.5f, 0.5f);
        }

        var triangles = new int[rounded.Count * 3];
        for (int i = 0; i < rounded.Count; i++)
        {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = (i + 1) % rounded.Count + 1;
            triangles[i * 3 + 2] = i + 1;
        }

        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
    }

    //多角形の各頂点を、両側の辺に接する円弧上の頂点に置き換える
    private static List<VVector2> RoundCorners(List<VVector2> outline, float radius)
    {
        List<VVector2> result = [];
        int count = outline.Count;
        for (int i = 0; i < count; i++)
        {
            var prev = outline[(i + count - 1) % count];
            var corner = outline[i];
            var next = outline[(i + 1) % count];

            var toPrev = prev - corner;
            var toNext = next - corner;
            float prevLength = toPrev.Magnitude, nextLength = toNext.Magnitude;
            if (radius <= 0f || prevLength < 0.0001f || nextLength < 0.0001f)
            {
                for (int j = 0; j < VerticesPerCorner; j++) result.Add(corner);
                continue;
            }
            toPrev /= prevLength;
            toNext /= nextLength;

            float halfAngle = Mathn.Acos(Mathn.Clamp(VVector2.Dot(toPrev, toNext), -1f, 1f)) * 0.5f;
            if (halfAngle < 0.0001f || halfAngle > Mathn.PI * 0.5f - 0.0001f)
            {
                for (int j = 0; j < VerticesPerCorner; j++) result.Add(corner);
                continue;
            }

            float tangentDistance = Mathn.Min(radius / Mathn.Tan(halfAngle), Mathn.Min(prevLength, nextLength) * 0.5f);
            float actualRadius = tangentDistance * Mathn.Tan(halfAngle);
            var arcCenter = corner + (toPrev + toNext).Normalized * (actualRadius / Mathn.Sin(halfAngle));
            var start = corner + toPrev * tangentDistance;
            var end = corner + toNext * tangentDistance;

            float startAngle = Mathn.Atan2(start.y - arcCenter.y, start.x - arcCenter.x);
            float endAngle = Mathn.Atan2(end.y - arcCenter.y, end.x - arcCenter.x);
            float delta = endAngle - startAngle;
            if (delta > Mathn.PI) delta -= Mathn.PI2;
            else if (delta < -Mathn.PI) delta += Mathn.PI2;
            for (int j = 0; j < VerticesPerCorner; j++)
            {
                float angle = startAngle + delta * j / (VerticesPerCorner - 1);
                result.Add(arcCenter + new VVector2(Mathn.Cos(angle), Mathn.Sin(angle)) * actualRadius);
            }
        }
        return result;
    }
}

internal class PresentationElementInstance
{
    public GameObject Root { get; }
    public PresentationElement Element { get; }
    private readonly Action<float, float>? onApply;
    private readonly Action? onShown;
    private readonly Func<(VVector2 min, VVector2 max)>? localBounds;
    private VVector2 position;
    private float scale = 1f;

    /// <summary>
    /// 追従先の要素の描画です。描画の生成後に設定されます。
    /// </summary>
    public PresentationElementInstance? AnchorInstance { get; set; } = null;

    public PresentationElementInstance(PresentationElement element, GameObject root, Action<float, float>? onApply, Action? onShown = null, Func<(VVector2 min, VVector2 max)>? localBounds = null)
    {
        this.Element = element;
        this.Root = root;
        this.onApply = onApply;
        this.onShown = onShown;
        this.localBounds = localBounds;
    }

    /// <summary>
    /// 表示範囲の基準点を、キャンバス上の座標で返します。表示範囲が分からない場合は要素の位置を返します。
    /// </summary>
    public VVector2 GetCorner(ElementCorner corner)
    {
        if (localBounds == null) return position;

        var (min, max) = localBounds.Invoke();
        var local = corner switch
        {
            ElementCorner.TopLeft => new VVector2(min.x, max.y),
            ElementCorner.TopRight => new VVector2(max.x, max.y),
            ElementCorner.BottomLeft => new VVector2(min.x, min.y),
            ElementCorner.BottomRight => new VVector2(max.x, min.y),
            _ => (min + max) * 0.5f
        };
        return position + local * scale;
    }

    public void Apply(float time, float z)
    {
        if (!Root) return;

        float alpha = Element.Alpha.Evaluate(time);
        bool visible = alpha > 0f;
        if (Root.activeSelf != visible)
        {
            Root.SetActive(visible);
            if (visible) onShown?.Invoke();
        }
        if (!visible) return;

        position = Element.Position.Evaluate(time);
        if (AnchorInstance != null) position += AnchorInstance.GetCorner(Element.AnchorCorner);
        scale = Element.Scale.Evaluate(time);
        Root.transform.localPosition = new(position.x, position.y, z);
        Root.transform.localScale = new(scale, scale, 1f);
        Root.transform.localEulerAngles = new(0f, 0f, Element.Rotation.Evaluate(time));
        onApply?.Invoke(time, alpha);
    }
}

internal static class PresentationHelpers
{
    private static Sprite? whiteSprite = null;

    // 1x1の大きさの白い四角
    public static Sprite WhiteSprite
    {
        get
        {
            if (!whiteSprite)
            {
                var texture = Texture2D.whiteTexture;
                whiteSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new(0.5f, 0.5f), texture.width);
                whiteSprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            }
            return whiteSprite!;
        }
    }

    public static GameObject CreateRoot(string name, Transform parent)
    {
        var obj = UnityHelper.CreateObject(name, parent, UnityEngine.Vector3.zero, LayerExpansion.GetUILayer());
        return obj;
    }

    public static SpriteRenderer CreateRenderer(string name, Transform parent, Sprite? sprite, bool isMasked, float z = 0f)
    {
        var renderer = UnityHelper.CreateObject<SpriteRenderer>(name, parent, new(0f, 0f, z), LayerExpansion.GetUILayer());
        renderer.sprite = sprite;
        SetUpRenderer(renderer, isMasked);
        return renderer;
    }

    public static void SetUpRenderer(SpriteRenderer renderer, bool isMasked)
    {
        renderer.sortingOrder = 10;
        renderer.maskInteraction = isMasked ? SpriteMaskInteraction.VisibleInsideMask : SpriteMaskInteraction.None;
    }

    public static float SpriteScale(Sprite? sprite, float width, float height)
    {
        if (sprite == null) return 1f;
        var size = sprite.bounds.size;
        return Mathn.Min(width > 0f ? width / size.x : float.MaxValue, height > 0f ? height / size.y : float.MaxValue);
    }
}
