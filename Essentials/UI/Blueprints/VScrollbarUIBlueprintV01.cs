using UnityEngine.UI;

namespace Starlight.UI.Blueprints;

public class VScrollbarUIBlueprintV01 : UIBlueprint
{
    public Sprite BackgroundSprite;
    public Sprite HandleSprite;
    public UIColor Color = UIColor.Accent;
    public Color? CustomColor = null;
    public bool InvertDirection = false;

    private static Sprite _whiteSprite;

    private static Sprite WhiteSprite
    {
        get
        {
            if (_whiteSprite == null)
            {
                _whiteSprite = Sprite.Create(
                    Texture2D.whiteTexture,
                    new Rect(0, 0, 1, 1),
                    new Vector2(0.5f, 0.5f)
                );
            }

            return _whiteSprite;
        }
    }

    protected override void OnRender(
        UITheme theme,
        FontTheme fontTheme,
        RectTransform obj)
    {
        var rootImage = obj.AddComponent<Image>();
        rootImage.color = UnityEngine.Color.clear;
        rootImage.raycastTarget = false;

        var scrollbar = obj.AddComponent<Scrollbar>();
        scrollbar.direction = InvertDirection
            ? Scrollbar.Direction.TopToBottom
            : Scrollbar.Direction.BottomToTop;

        scrollbar.transition = Selectable.Transition.ColorTint;
        scrollbar.interactable = true;
        scrollbar.navigation = new Navigation
        {
            mode = Navigation.Mode.None
        };

        var backgroundArea = new GameObject("Background");
        backgroundArea.transform.SetParent(obj, false);

        var backgroundRect = backgroundArea.AddComponent<RectTransform>();
        backgroundRect.anchorMin = new Vector2(0.5f, 0);
        backgroundRect.anchorMax = new Vector2(0.5f, 1);
        backgroundRect.pivot = new Vector2(0.5f, 0.5f);
        backgroundRect.sizeDelta = new Vector2(5 * ScaleFactorX, 0);
        backgroundRect.anchoredPosition = Vector2.zero;

        var backgroundImage = backgroundArea.AddComponent<Image>();
        backgroundImage.sprite = WhiteSprite;
        backgroundImage.type = Image.Type.Simple;
        backgroundImage.color = CustomColor ??
                                theme.GetColor(UIColor.Secondary);
        backgroundImage.raycastTarget = false;

        var slidingArea = new GameObject("Sliding Area");
        slidingArea.transform.SetParent(obj, false);

        var slidingRect = slidingArea.AddComponent<RectTransform>();
        slidingRect.anchorMin = Vector2.zero;
        slidingRect.anchorMax = Vector2.one;
        slidingRect.offsetMin = new Vector2(6 * ScaleFactorX, 0);
        slidingRect.offsetMax = new Vector2(-6 * ScaleFactorX, 0);

        var handle = new GameObject("Handle");
        handle.transform.SetParent(slidingArea.transform, false);

        var handleRect = handle.AddComponent<RectTransform>();
        handleRect.anchorMin = Vector2.zero;
        handleRect.anchorMax = Vector2.one;
        handleRect.offsetMin = Vector2.zero;
        handleRect.offsetMax = Vector2.zero;

        var handleImage = handle.AddComponent<Image>();
        handleImage.sprite = WhiteSprite;
        handleImage.type = Image.Type.Simple;
        handleImage.color = UnityEngine.Color.white;
        handleImage.raycastTarget = true;

        scrollbar.handleRect = handleRect;
        scrollbar.targetGraphic = handleImage;
        scrollbar.colors = theme.ScrollbarColors;
    }
}