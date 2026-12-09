using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortEmpire.Core;

namespace ResortEmpire.UI
{
    public class GemShopPanel : MonoBehaviour
    {
        [SerializeField] private GemShopService gemShopService;

        [Header("Fonts")]
        [SerializeField] private TMP_FontAsset titleFontAsset;
        [SerializeField] private TMP_FontAsset bodyFontAsset;

        [Header("Optional Sprites")]
        [SerializeField] private Sprite cardSprite;
        [SerializeField] private Sprite pillSprite;

        [Header("HUD Launcher")]
        [SerializeField] private bool createHudButton = true;
        [SerializeField] private Vector2 hudButtonAnchoredPosition = new Vector2(-305f, 54f);

        private GameObject modalRoot;
        private TMP_Text gemsHeaderText;
        private TMP_Text statusText;

        private GemPackDefinition[] cachedPacks;
        private Button[] buyButtons;
        private TMP_Text[] buyButtonLabels;

        private void Awake()
        {
            cachedPacks = GemShopCatalog.GetAll();
            EnsureUI();
            if (modalRoot != null) modalRoot.SetActive(false);
        }

        private void Start()
        {
            if (gemShopService == null)
                gemShopService = FindAnyObjectByType<GemShopService>();

            if (gemShopService != null)
                gemShopService.ShopChanged += RefreshUI;
        }

        private void OnDestroy()
        {
            if (gemShopService != null)
                gemShopService.ShopChanged -= RefreshUI;
        }

        public void Open()
        {
            EnsureUI();
            RefreshUI();
            if (statusText != null)
                statusText.text = "Permanent upgrades only — never exceeds Worker cap, no temporary speed-ups.";

            if (modalRoot != null)
            {
                modalRoot.transform.SetAsLastSibling();
                modalRoot.SetActive(true);
            }
        }

        public void Close()
        {
            if (modalRoot != null) modalRoot.SetActive(false);
        }

        private void OnBuyClicked(GemPackId packId)
        {
            if (gemShopService == null) return;

            GemPurchaseResult result = gemShopService.TryPurchase(packId);
            if (statusText != null)
                statusText.text = FormatResultMessage(result);

            RefreshUI();
        }

        private void RefreshUI()
        {
            if (gemShopService == null || cachedPacks == null) return;

            int gems = GameState.Instance != null ? GameState.Instance.Gems : 0;
            int workers = gemShopService.GetCurrentWorkerCount();
            int cap = gemShopService.GetMaxAllowedWorkers();

            if (gemsHeaderText != null)
                gemsHeaderText.text = $"Your Gems: {gems:N0}   |   Workers: {workers}/{cap} (Max Cap)";

            for (int i = 0; i < cachedPacks.Length; i++)
            {
                GemPackDefinition pack = cachedPacks[i];
                GemPurchaseResult check = gemShopService.ValidatePurchase(pack);

                if (buyButtons[i] != null)
                    buyButtons[i].interactable = (check == GemPurchaseResult.Success);

                if (buyButtonLabels[i] != null)
                {
                    switch (check)
                    {
                        case GemPurchaseResult.Success:
                            buyButtonLabels[i].text = $"BUY ({pack.GemCost} GEMS)";
                            break;
                        case GemPurchaseResult.AlreadyOwned:
                            buyButtonLabels[i].text = "OWNED";
                            break;
                        case GemPurchaseResult.ExceedsWorkerCap:
                            buyButtonLabels[i].text = "WORKER CAP";
                            break;
                        case GemPurchaseResult.NotEnoughGems:
                            buyButtonLabels[i].text = $"NEED {pack.GemCost} GEMS";
                            break;
                        default:
                            buyButtonLabels[i].text = "UNAVAILABLE";
                            break;
                    }
                }
            }
        }

        private static string FormatResultMessage(GemPurchaseResult result)
        {
            switch (result)
            {
                case GemPurchaseResult.Success: return "Permanent pack purchased and applied!";
                case GemPurchaseResult.AlreadyOwned: return "This permanent pack is already owned.";
                case GemPurchaseResult.NotEnoughGems: return "Not enough Gems for this pack.";
                case GemPurchaseResult.ExceedsWorkerCap: return "Blocked: purchase cannot exceed the maximum allowed Worker cap.";
                case GemPurchaseResult.TemporarySpeedUpForbidden: return "Blocked: temporary speed-ups are not permitted in the Gem shop.";
                default: return "Purchase unavailable.";
            }
        }

        private void ResolveFonts(Canvas canvas, out TMP_FontAsset headerFont, out TMP_FontAsset bodyFont)
        {
            headerFont = titleFontAsset;
            bodyFont = bodyFontAsset;
            if (headerFont == null && canvas != null)
            {
                TMP_Text existing = canvas.GetComponentInChildren<TMP_Text>(true);
                if (existing != null && existing.font != null)
                    headerFont = existing.font;
            }
            if (bodyFont == null) bodyFont = headerFont;
            if (headerFont == null) headerFont = bodyFont;
        }

        private void EnsureUI()
        {
            if (modalRoot != null) return;

            Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
            if (canvas == null) return;

            ResolveFonts(canvas, out TMP_FontAsset headerFont, out TMP_FontAsset bodyFont);

            Color teal = new Color(0.06f, 0.30f, 0.36f, 1f);
            Color blueGem = new Color(0.08f, 0.52f, 0.88f, 1f);
            Color darkText = new Color(0.15f, 0.17f, 0.20f, 1f);
            Color mutedText = new Color(0.40f, 0.43f, 0.48f, 1f);
            Color grayBtn = new Color(0.45f, 0.48f, 0.53f, 1f);

            if (createHudButton)
            {
                GameObject hudBtn = CreateButton(
                    canvas.transform,
                    "GemShopHudButton",
                    "GEM SHOP",
                    new Vector2(170f, 54f),
                    blueGem,
                    Color.white,
                    18,
                    headerFont,
                    Open);
                RectTransform hudRt = hudBtn.GetComponent<RectTransform>();
                hudRt.anchorMin = new Vector2(1f, 0f);
                hudRt.anchorMax = new Vector2(1f, 0f);
                hudRt.anchoredPosition = hudButtonAnchoredPosition;
            }

            modalRoot = new GameObject("GemShopOverlay", typeof(RectTransform), typeof(Image));
            modalRoot.transform.SetParent(canvas.transform, false);
            RectTransform rootRt = modalRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            modalRoot.GetComponent<Image>().color = new Color(0.04f, 0.14f, 0.20f, 0.72f);

            GameObject card = CreateBox(modalRoot.transform, "GemShopCard", Vector2.zero, new Vector2(900f, 610f), Color.white, cardSprite);
            CreateLabel(card.transform, "Title", "PERMANENT GEM SHOP", 34, new Vector2(0f, 250f), new Vector2(820f, 48f), teal, headerFont, FontStyles.Bold, TextAlignmentOptions.Center);

            gemsHeaderText = CreateLabel(card.transform, "GemsHeader", "Your Gems: 0", 21, new Vector2(0f, 206f), new Vector2(820f, 34f), blueGem, headerFont, FontStyles.Bold, TextAlignmentOptions.Center);
            statusText = CreateLabel(card.transform, "StatusText", string.Empty, 18, new Vector2(0f, 172f), new Vector2(820f, 30f), mutedText, bodyFont, FontStyles.Normal, TextAlignmentOptions.Center);

            buyButtons = new Button[cachedPacks.Length];
            buyButtonLabels = new TMP_Text[cachedPacks.Length];

            float startY = 85f;
            float stepY = 122f;
            for (int i = 0; i < cachedPacks.Length; i++)
            {
                GemPackDefinition pack = cachedPacks[i];
                GameObject row = CreateBox(card.transform, $"Pack_{pack.Id}", new Vector2(0f, startY - i * stepY), new Vector2(820f, 106f), new Color(0.95f, 0.96f, 0.98f, 1f), cardSprite);

                CreateLabel(row.transform, "PackName", pack.DisplayName, 24, new Vector2(-135f, 22f), new Vector2(510f, 32f), darkText, headerFont, FontStyles.Bold, TextAlignmentOptions.Left);
                CreateLabel(row.transform, "PackDesc", pack.Description, 17, new Vector2(-135f, -18f), new Vector2(510f, 44f), mutedText, bodyFont, FontStyles.Normal, TextAlignmentOptions.Left);

                GameObject buyBtnObj = CreateButton(row.transform, "BuyBtn", $"BUY ({pack.GemCost} GEMS)", new Vector2(215f, 58f), blueGem, Color.white, 19, headerFont, () => OnBuyClicked(pack.Id));
                buyBtnObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(280f, 0f);
                buyButtons[i] = buyBtnObj.GetComponent<Button>();
                buyButtonLabels[i] = buyBtnObj.GetComponentInChildren<TMP_Text>();
            }

            GameObject closeBtn = CreateButton(card.transform, "CloseBtn", "CLOSE", new Vector2(240f, 56f), grayBtn, Color.white, 21, headerFont, Close);
            closeBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -248f);
        }

        private static GameObject CreateBox(Transform parent, string name, Vector2 pos, Vector2 size, Color color, Sprite sprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sprite != null && sprite.border.sqrMagnitude > 0.001f ? Image.Type.Sliced : Image.Type.Simple;
            return go;
        }

        private GameObject CreateButton(Transform parent, string name, string label, Vector2 size, Color bgColor, Color textColor, int fontSize, TMP_FontAsset font, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = CreateBox(parent, name, Vector2.zero, size, bgColor, pillSprite != null ? pillSprite : cardSprite);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            btn.onClick.AddListener(onClick);
            CreateLabel(go.transform, "Text", label, fontSize, Vector2.zero, size - new Vector2(14f, 8f), textColor, font, FontStyles.Bold, TextAlignmentOptions.Center);
            return go;
        }

        private static TMP_Text CreateLabel(Transform parent, string name, string text, int fontSize, Vector2 pos, Vector2 size, Color color, TMP_FontAsset font, FontStyles style, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}