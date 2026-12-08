using UnityEngine;
using UnityEngine.UI;

// Updates existing controls and creates one clean rewarded-ad button at runtime.
public class BunkerPlatformUI : MonoBehaviour
{
    GameCore game;
    Button foodUpgrade;
    Text foodLabel;
    Button rewardedCoins;
    Text rewardedLabel;
    Button rewardFood;
    Text rewardFoodLabel;
    static Sprite rewardedVideoIcon;

    public void Initialize(GameCore value)
    {
        if (game != null) return;
        game = value;
        foreach (Button button in game.menuPanel.transform.root.GetComponentsInChildren<Button>(true))
        {
            if (button.gameObject.tag == "FoodButton")
            {
                foodUpgrade = button;
                foodLabel = button.GetComponentInChildren<Text>(true);
            }
            if (button.gameObject.name == "RewardFood")
            {
                rewardFood = button;
                rewardFoodLabel = button.GetComponentInChildren<Text>(true);
            }
            if (IsRemovedPlatformControl(button)) button.gameObject.SetActive(false);
        }
        if (BunkerVariant.WithAds) CreateRewardedButton();
        Refresh();
    }

    void CreateRewardedButton()
    {
        if (game.economy == null || game.economy.moneyView == null) return;
        Transform parent = game.economy.moneyView.transform.parent;
        if (parent == null) return;
        GameObject view = new GameObject("RewardedCoinsButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        view.transform.SetParent(parent, false);
        RectTransform rect = view.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.anchoredPosition = new Vector2(90, -28);
        rect.sizeDelta = new Vector2(179, 54);
        Image background = view.GetComponent<Image>();
        Image source = parent.GetComponent<Image>();
        if (source != null) { background.sprite = source.sprite; background.type = Image.Type.Sliced; }
        background.color = new Color(1f, 0.746f, 0f, 1f);
        rewardedCoins = view.GetComponent<Button>();
        rewardedCoins.onClick.AddListener(game.ShowRewardedCoins);
        CreateRewardedVideoIcon(view.transform);
        GameObject label = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        label.transform.SetParent(view.transform, false);
        RectTransform labelRect = label.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(42, 0);
        labelRect.offsetMax = Vector2.zero;
        rewardedLabel = label.GetComponent<Text>();
        rewardedLabel.font = game.economy.moneyView.font;
        rewardedLabel.fontSize = 18;
        rewardedLabel.alignment = TextAnchor.MiddleCenter;
        rewardedLabel.color = Color.white;
        rewardedLabel.raycastTarget = false;
    }

    void CreateRewardedVideoIcon(Transform parent)
    {
        GameObject icon = new GameObject("VideoIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        icon.transform.SetParent(parent, false);
        RectTransform rect = icon.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 0.5f);
        rect.anchorMax = new Vector2(0, 0.5f);
        rect.anchoredPosition = new Vector2(23, 0);
        rect.sizeDelta = new Vector2(38, 30);
        Image image = icon.GetComponent<Image>();
        image.sprite = RewardedVideoIcon();
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    static Sprite RewardedVideoIcon()
    {
        if (rewardedVideoIcon != null) return rewardedVideoIcon;
        const int width = 48;
        const int height = 38;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        Color clear = new Color(0, 0, 0, 0);
        Color outline = new Color(0.12f, 0.11f, 0.12f, 1);
        Color board = new Color(0.08f, 0.14f, 0.19f, 1);
        Color stripe = new Color(0.96f, 0.91f, 0.7f, 1);
        Color play = new Color(0.91f, 0.96f, 1f, 1);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) texture.SetPixel(x, y, clear);

        FillRect(texture, 3, 4, 44, 27, outline);
        FillRect(texture, 5, 6, 42, 25, board);
        FillRect(texture, 2, 28, 45, 35, outline);
        FillRect(texture, 4, 30, 43, 33, board);
        for (int x = 4; x < 43; x++)
        {
            int stripeIndex = (x + 4) / 8;
            if (stripeIndex % 2 == 0)
                for (int y = 30; y < 34; y++) texture.SetPixel(x, y, stripe);
        }
        DrawCircle(texture, 20, 16, 8, play);
        FillTriangle(texture, 18, 11, 18, 21, 25, 16, board);
        texture.Apply();
        rewardedVideoIcon = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100);
        return rewardedVideoIcon;
    }

    static void FillRect(Texture2D texture, int left, int bottom, int right, int top, Color color)
    {
        for (int y = bottom; y <= top; y++)
            for (int x = left; x <= right; x++) texture.SetPixel(x, y, color);
    }

    static void DrawCircle(Texture2D texture, int centerX, int centerY, int radius, Color color)
    {
        int squaredRadius = radius * radius;
        for (int y = centerY - radius; y <= centerY + radius; y++)
            for (int x = centerX - radius; x <= centerX + radius; x++)
                if ((x - centerX) * (x - centerX) + (y - centerY) * (y - centerY) <= squaredRadius)
                    texture.SetPixel(x, y, color);
    }

    static void FillTriangle(Texture2D texture, int ax, int ay, int bx, int by, int cx, int cy, Color color)
    {
        for (int y = ay; y <= by; y++)
        {
            float t = (y - ay) / (float)(by - ay);
            int right = Mathf.RoundToInt(Mathf.Lerp(ax, cx, t <= 0.5f ? t * 2f : (1f - t) * 2f));
            for (int x = ax; x <= right; x++) texture.SetPixel(x, y, color);
        }
    }

    static bool IsRemovedPlatformControl(Button button)
    {
        string name = button.gameObject.name;
        if (name == "ad_Button" || name == "RewardButton" || name == "RewardExtension" || name == "RewardWeapon"
            || name == "Telegram" || name == "Authorize") return true;
        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
        {
            string method = button.onClick.GetPersistentMethodName(i);
            if (method == "RewardMenuCoins" || method == "RewardCells" || method == "RewardWeapon"
                || method == "Telegram" || method == "Authorize") return true;
        }
        return false;
    }
    void LateUpdate() { if (game != null) Refresh(); }
    void Refresh()
    {
        bool visible = game.initialized && !game.inBattle && (game.menuPanel.activeSelf || game.prepPanel.activeSelf);
        if (foodUpgrade != null)
        {
            foodUpgrade.gameObject.SetActive(game.initialized && game.menuPanel.activeSelf && !game.inBattle);
            int rank = game.economy.data.foodUpgrade;
            bool maxed = rank >= game.balance.foodUpgradeMaxLevel;
            if (foodLabel != null)
                foodLabel.text = " +1 / " + game.economy.FoodInterval().ToString("0.##") + LocalText.Pick(" с", " s")
                    + "\n" + (maxed ? "MAX" : LocalText.Pick("Улучшить: ", "Upgrade: ") + game.balance.FoodCost(rank) + LocalText.Pick(" монет", " coins"));
            foodUpgrade.interactable = game.economy.CanUpgradeFood();
        }
        if (rewardedCoins != null)
        {
            rewardedCoins.gameObject.SetActive(visible);
            rewardedCoins.interactable = game.CanShowRewardedCoins();
            if (rewardedLabel != null)
                rewardedLabel.text = game.platform != null && game.platform.IsAdBusy
                    ? LocalText.Pick("Реклама...", "Loading...")
                    : "+ " + (game.platform != null ? game.platform.RewardCoins : 30) + LocalText.Pick(" монет", " coins");
        }
        if (rewardFood != null)
        {
            bool battleVisible = BunkerVariant.WithAds && game.initialized && game.inBattle
                && game.battlePanel != null && game.battlePanel.activeSelf;
            rewardFood.gameObject.SetActive(battleVisible);
            rewardFood.interactable = game.CanRewardFood();
            if (rewardFoodLabel != null)
                rewardFoodLabel.text = game.platform != null && game.platform.IsAdBusy
                    ? LocalText.Pick("Реклама...", "Loading...")
                    : LocalText.Pick("▶ +15 еды", "▶ +15 food");
        }
    }
}
