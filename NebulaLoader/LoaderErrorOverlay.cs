using UnityEngine;
using UnityEngine.UI;

namespace NebulaLoader;

//Among Usのコードに依存せず、Unityの機能だけで画面左上にエラーを表示し続ける。
public class LoaderErrorOverlay : MonoBehaviour
{
    static public string Message = "";

    public LoaderErrorOverlay(IntPtr ptr) : base(ptr) { }

    private bool built = false;

    void Update()
    {
        if (built) return;
        built = true;
        try
        {
            Build();
        }
        catch (Exception ex)
        {
            NebulaLoader.LogError(ex);
        }
    }

    static private Font? CreateFont(int size)
    {
        try
        {
            var font = Font.CreateDynamicFontFromOSFont(new string[] { "Yu Gothic UI", "Meiryo", "MS Gothic" }, size);
            if (font) return font;
        }
        catch (Exception ex)
        {
            NebulaLoader.LogError(ex);
        }
        return null;
    }

    static private void Build()
    {
        const int FontSize = 26;
        const float Padding = 12f;

        var root = new GameObject("NebulaLoaderError");
        GameObject.DontDestroyOnLoad(root);

        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var background = new GameObject("Background");
        background.transform.SetParent(root.transform, false);
        var image = background.AddComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0.7f);
        image.raycastTarget = false;
        var backgroundRect = background.GetComponent<RectTransform>();
        backgroundRect.anchorMin = backgroundRect.anchorMax = backgroundRect.pivot = new Vector2(0f, 1f);
        backgroundRect.anchoredPosition = new Vector2(10f, -10f);

        var textObject = new GameObject("Text");
        textObject.transform.SetParent(background.transform, false);
        var text = textObject.AddComponent<Text>();
        var font = CreateFont(FontSize);
        if (font) text.font = font;
        text.fontSize = FontSize;
        text.color = new Color(1f, 0.45f, 0.45f);
        text.alignment = TextAnchor.UpperLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.text = Message;
        var textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = textRect.anchorMax = textRect.pivot = new Vector2(0f, 1f);
        textRect.anchoredPosition = new Vector2(Padding, -Padding);

        float width = text.preferredWidth;
        float height = text.preferredHeight;
        textRect.sizeDelta = new Vector2(width, height);
        backgroundRect.sizeDelta = new Vector2(width + Padding * 2f, height + Padding * 2f);
    }
}
