using Il2CppInterop.Runtime.Injection;

namespace Nebula.Behavior;

//画面上部から降りてきて、しばらくすると引っ込む通知。
public class UpperNotice : MonoBehaviour
{
    static UpperNotice() => ClassInjector.RegisterTypeInIl2Cpp<UpperNotice>();

    static private readonly SpriteLoader backgroundSprite = SpriteLoader.FromResource("Nebula.Resources.UpperBackground.png", 100f);
    static private UpperNotice? instance = null;

    public const float DefaultDuration = 2.4f;
    private const float ShownY = 2.6f;
    private const float HiddenY = 4f;

    private MetaScreen myScreen = null!;
    private float time = 0f;

    static public void Show(IMetaWidgetOld widget, float duration = DefaultDuration)
    {
        if (!instance.AsBoolFast())
        {
            if (!HudManager.InstanceExists) return;
            instance = UnityHelper.CreateObject<UpperNotice>("UpperNotice", HudManager.Instance.transform, new UnityEngine.Vector3(0f, HiddenY, -400f));
        }
        instance!.myScreen.SetWidget(widget);
        instance.time = duration;
    }

    void Awake()
    {
        gameObject.AddComponent<SpriteRenderer>().sprite = backgroundSprite.GetSprite();
        myScreen = MetaScreen.GenerateScreen(new(2f, 0.45f), transform, new(0f, 0f, -1f), false, false, false);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Update()
    {
        var localPos = transform.localPosition;
        float y = localPos.y;
        if (time > 0f)
        {
            time -= Time.deltaTime;
            y -= (y - ShownY) * Mathn.Clamp01(Time.deltaTime * 5.1f);
        }
        else
        {
            y -= (y - HiddenY) * Mathn.Clamp01(Time.deltaTime * 7f);
        }
        transform.localPosition = new(0f, y, localPos.z);
    }

    public static TextAttributeOld TextAttribute { get; private set; } = new(TextAttributeOld.BoldAttr) { Size = new(1.2f, 0.4f), Alignment = TMPro.TextAlignmentOptions.Center, FontMaxSize = 1.8f, FontMinSize = 1f, FontSize = 1.8f };
    public static TextAttributeOld SmallTextAttribute { get; private set; } = new(TextAttributeOld.BoldAttr) { Size = new(1.2f, 0.15f), Alignment = TMPro.TextAlignmentOptions.Center, FontMaxSize = 1.2f, FontMinSize = 0.7f, FontSize = 1.2f };

    //アイコンと、見出しつきの文字列を並べた通知を作ります。
    static public IMetaWidgetOld IconWidget(Sprite? icon, string headerTranslationKey, string localizedText)
    {
        return new MetaWidgetOld().Append(
            new ParallelWidgetOld(
                new(new MetaWidgetOld.Image(icon)
                {
                    Width = 0.42f,
                    Alignment = IMetaWidgetOld.AlignmentOption.Center
                }, 0.35f),
                new(new MetaWidgetOld()
                    .Append(new MetaWidgetOld.VerticalMargin(0.015f))
                    .Append(new MetaWidgetOld.Text(SmallTextAttribute) { Alignment = IMetaWidgetOld.AlignmentOption.Center, TranslationKey = headerTranslationKey })
                    .Append(new MetaWidgetOld.VerticalMargin(-0.07f))
                    .Append(new MetaWidgetOld.Text(TextAttribute) { Alignment = IMetaWidgetOld.AlignmentOption.Center, RawText = localizedText })
                , 1.6f))
            { Alignment = IMetaWidgetOld.AlignmentOption.Center });
    }
}
