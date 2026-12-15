using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortEmpire.Core;

namespace ResortEmpire.UI
{
    public class GemShopPanel : MonoBehaviour
    {
        [Serializable]
        public struct GemPackRowUI
        {
            public GameObject rowRoot;
            public TMP_Text nameText;
            public TMP_Text descriptionText;
            public Button buyButton;
            public TMP_Text buyButtonLabel;
        }

        [Header("Services")]
        [SerializeField] private GemShopService gemShopService;

        [Header("HUD Launcher")]
        [SerializeField] private Button hudOpenButton;

        [Header("Main Modal")]
        [SerializeField] private GameObject modalRoot;
        [SerializeField] private TMP_Text gemsHeaderText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button bottomCloseButton;
        [SerializeField] private GemPackRowUI[] packRows = new GemPackRowUI[3];

        private GemPackDefinition[] cachedPacks;

        private void Awake()
        {
            cachedPacks = GemShopCatalog.GetAll();

            if (hudOpenButton != null)
                hudOpenButton.onClick.AddListener(Open);
            if (closeButton != null)
                closeButton.onClick.AddListener(Close);
            if (bottomCloseButton != null)
                bottomCloseButton.onClick.AddListener(Close);

            for (int i = 0; i < packRows.Length; i++)
            {
                if (i < cachedPacks.Length)
                {
                    GemPackDefinition pack = cachedPacks[i];
                    if (packRows[i].rowRoot != null)
                        packRows[i].rowRoot.SetActive(true);
                    if (packRows[i].nameText != null)
                        packRows[i].nameText.text = pack.DisplayName;
                    if (packRows[i].descriptionText != null)
                        packRows[i].descriptionText.text = pack.Description;
                    if (packRows[i].buyButton != null)
                        packRows[i].buyButton.onClick.AddListener(() => OnBuyClicked(pack.Id));
                }
                else if (packRows[i].rowRoot != null)
                {
                    packRows[i].rowRoot.SetActive(false);
                }
            }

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
            RefreshUI();
            if (statusText != null)
                statusText.text = "Permanent upgrades only - never exceeds Worker cap, no temporary speed-ups.";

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

            int count = Mathf.Min(packRows.Length, cachedPacks.Length);
            for (int i = 0; i < count; i++)
            {
                GemPackDefinition pack = cachedPacks[i];
                GemPurchaseResult check = gemShopService.ValidatePurchase(pack);

                if (packRows[i].buyButton != null)
                    packRows[i].buyButton.interactable = (check == GemPurchaseResult.Success);

                if (packRows[i].buyButtonLabel != null)
                {
                    switch (check)
                    {
                        case GemPurchaseResult.Success:
                            packRows[i].buyButtonLabel.text = $"BUY ({pack.GemCost} GEMS)";
                            break;
                        case GemPurchaseResult.AlreadyOwned:
                            packRows[i].buyButtonLabel.text = "OWNED";
                            break;
                        case GemPurchaseResult.ExceedsWorkerCap:
                            packRows[i].buyButtonLabel.text = "WORKER CAP";
                            break;
                        case GemPurchaseResult.NotEnoughGems:
                            packRows[i].buyButtonLabel.text = $"NEED {pack.GemCost} GEMS";
                            break;
                        default:
                            packRows[i].buyButtonLabel.text = "UNAVAILABLE";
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
    }
}