
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    public class TutorialUI : MonoBehaviour
    {
        [Header("Main UI")]
        [SerializeField] private GameObject overlay;
        [SerializeField] private GameObject dimBackground;
        [SerializeField] private RectTransform dialogPanel;
        [SerializeField] private TutorialAdaptivePanel adaptivePanel;

        [Header("Spotlight")]
        [SerializeField] private RectTransform dimTop;
        [SerializeField] private RectTransform dimBottom;
        [SerializeField] private RectTransform dimLeft;
        [SerializeField] private RectTransform dimRight;

        [SerializeField] private float dimAlpha = 0.7f;

        [SerializeField]
        private Vector2 spotlightPadding =
            new Vector2(22f, 16f);

        [SerializeField] private float focusSpeed = 10f;

        [Header("Texts")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text stepCounter;

        [Header("Buttons")]
        [SerializeField] private Button nextButton;
        [SerializeField] private Button skipButton;

        [Header("Indicators")]
        [SerializeField] private RectTransform highlight;
        [SerializeField] private RectTransform arrow;
        [SerializeField] private RectTransform hand;

        [Header("Focus Animation")]
        [SerializeField] private float targetScaleMultiplier = 1.12f;
        [SerializeField] private float targetScaleSpeed = 8f;

        [SerializeField] private float highlightPulseSpeed = 4f;
        [SerializeField] private float highlightPulseAmount = 0.055f;

        [SerializeField] private float arrowMoveAmount = 18f;
        [SerializeField] private float handMoveAmount = 14f;

        public Button NextButton => nextButton;
        public Button SkipButton => skipButton;

        private RectTransform overlayRect;
        private RectTransform dimRect;
        private RectTransform currentTarget;

        private Vector3 targetOriginalScale;

        private readonly Vector3[] corners = new Vector3[4];

        private Vector2 focusMin;
        private Vector2 focusMax;

        private float currentAlpha;

        private bool hasFocus;
        private bool useDimming;
        private bool useHighlight;
        private bool useArrow;
        private bool useHand;

        private void Awake()
        {
            overlayRect = overlay.GetComponent<RectTransform>();

            dimRect =
                dimBackground.GetComponent<RectTransform>();

            SetDimAlpha(0f);
        }

        public void Show(TutorialStep step, int index, int total)
        {
            bool wasVisible = overlay.activeInHierarchy;

            overlay.SetActive(true);

            titleText.text = step.title;
            descriptionText.text = step.description;
            stepCounter.text = $"{index + 1} / {total}";

            nextButton.gameObject.SetActive(
                step.trigger == TutorialTrigger.Next || step.allowNext
            );

            skipButton.gameObject.SetActive(true);

            SetTarget(step.target);

            useDimming = step.dimBackground;
            useHighlight = step.showHighlight;
            useArrow = step.showArrow;
            useHand = step.showHand;

            dimBackground.SetActive(useDimming);

            Canvas.ForceUpdateCanvases();
            if (adaptivePanel != null)
                adaptivePanel.SetTarget(step.target);

            if (!wasVisible)
            {
                currentAlpha = 0f;
                hasFocus = false;

                SetDimAlpha(0f);
            }

            UpdateFocus(true);
        }

        public void Hide()
        {
            if (adaptivePanel != null)
                adaptivePanel.ResetPanel();
            RestoreTarget();

            currentTarget = null;
            hasFocus = false;
            currentAlpha = 0f;

            overlay.SetActive(false);
        }

        private void OnDisable()
        {
            RestoreTarget();
            currentTarget = null;
            hasFocus = false;
        }

        private void SetTarget(RectTransform target)
        {
            if (currentTarget == target)
                return;

            RestoreTarget();

            currentTarget = target;

            if (currentTarget != null)
                targetOriginalScale = currentTarget.localScale;
        }

        private void RestoreTarget()
        {
            if (currentTarget != null)
                currentTarget.localScale = targetOriginalScale;
        }

        private void LateUpdate()
        {
            if (!overlay.activeInHierarchy)
                return;

            AnimateTarget();

            UpdateFocus(false);

            float t = 1f - Mathf.Exp(
                -focusSpeed * Time.unscaledDeltaTime
            );

            currentAlpha = Mathf.Lerp(
                currentAlpha,
                useDimming ? dimAlpha : 0f,
                t
            );

            SetDimAlpha(currentAlpha);
        }

        private void AnimateTarget()
        {
            if (currentTarget == null ||
                !currentTarget.gameObject.activeInHierarchy)
                return;

            float multiplier = useHighlight
                ? targetScaleMultiplier
                : 1f;

            float t = 1f - Mathf.Exp(
                -targetScaleSpeed * Time.unscaledDeltaTime
            );

            currentTarget.localScale = Vector3.Lerp(
                currentTarget.localScale,
                targetOriginalScale * multiplier,
                t
            );
        }

        private void UpdateFocus(bool immediate)
        {
            bool targetAvailable =
                currentTarget != null &&
                currentTarget.gameObject.activeInHierarchy;

            highlight.gameObject.SetActive(
                targetAvailable && useHighlight
            );

            arrow.gameObject.SetActive(
                targetAvailable && useArrow
            );

            hand.gameObject.SetActive(
                targetAvailable && useHand
            );

            if (!targetAvailable)
            {
                hasFocus = false;

                DrawFullDim();

                return;
            }

            currentTarget.GetWorldCorners(corners);

            Vector2 min = new Vector2(
                float.MaxValue,
                float.MaxValue
            );

            Vector2 max = new Vector2(
                float.MinValue,
                float.MinValue
            );

            for (int i = 0; i < 4; i++)
            {
                Vector3 point =
                    dimRect.InverseTransformPoint(corners[i]);

                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            min -= spotlightPadding;
            max += spotlightPadding;

            Rect bounds = dimRect.rect;

            min.x = Mathf.Clamp(min.x, bounds.xMin, bounds.xMax);
            min.y = Mathf.Clamp(min.y, bounds.yMin, bounds.yMax);

            max.x = Mathf.Clamp(max.x, bounds.xMin, bounds.xMax);
            max.y = Mathf.Clamp(max.y, bounds.yMin, bounds.yMax);

            if (!hasFocus)
            {
                focusMin = min;
                focusMax = max;
                hasFocus = true;
            }
            else if (!immediate)
            {
                float t = 1f - Mathf.Exp(
                    -focusSpeed * Time.unscaledDeltaTime
                );

                focusMin = Vector2.Lerp(focusMin, min, t);
                focusMax = Vector2.Lerp(focusMax, max, t);
            }

            DrawSpotlight(bounds);

            UpdateIndicators(bounds);
        }

        private void DrawSpotlight(Rect bounds)
        {
            Vector2 min = focusMin - bounds.min;
            Vector2 max = focusMax - bounds.min;

            float width = bounds.width;
            float height = bounds.height;

            SetPanel(
                dimTop,
                0f,
                max.y,
                width,
                height - max.y
            );

            SetPanel(
                dimBottom,
                0f,
                0f,
                width,
                min.y
            );

            SetPanel(
                dimLeft,
                0f,
                min.y,
                min.x,
                max.y - min.y
            );

            SetPanel(
                dimRight,
                max.x,
                min.y,
                width - max.x,
                max.y - min.y
            );
        }

        private void DrawFullDim()
        {
            Rect bounds = dimRect.rect;

            SetPanel(
                dimTop,
                0f,
                0f,
                bounds.width,
                bounds.height
            );

            SetPanel(dimBottom, 0f, 0f, 0f, 0f);
            SetPanel(dimLeft, 0f, 0f, 0f, 0f);
            SetPanel(dimRight, 0f, 0f, 0f, 0f);
        }

        private void SetPanel(
            RectTransform panel,
            float x,
            float y,
            float width,
            float height)
        {
            panel.anchoredPosition = new Vector2(x, y);

            panel.sizeDelta = new Vector2(
                Mathf.Max(0f, width),
                Mathf.Max(0f, height)
            );
        }

        private void SetDimAlpha(float alpha)
        {
            Color color = new Color(0f, 0f, 0f, alpha);

            dimTop.GetComponent<Image>().color = color;
            dimBottom.GetComponent<Image>().color = color;
            dimLeft.GetComponent<Image>().color = color;
            dimRight.GetComponent<Image>().color = color;
        }

        private void UpdateIndicators(Rect bounds)
        {
            Vector2 localCenter = (focusMin + focusMax) / 2f;

            Vector3 worldCenter =
                dimRect.TransformPoint(localCenter);

            Vector2 center =
                overlayRect.InverseTransformPoint(worldCenter);

            Vector2 size = focusMax - focusMin;

            float pulse = 1f +
                Mathf.Sin(Time.unscaledTime * highlightPulseSpeed)
                * highlightPulseAmount;

            if (highlight.gameObject.activeSelf)
            {
                highlight.anchoredPosition = center;

                highlight.sizeDelta =
                    size + new Vector2(24f, 24f);

                highlight.localScale =
                    new Vector3(pulse, pulse, 1f);
            }

            float movement =
                Mathf.Sin(Time.unscaledTime * 5f);

            if (arrow.gameObject.activeSelf)
            {
                bool nearTop =
                    focusMax.y + 150f > bounds.yMax;

                float direction = nearTop ? -1f : 1f;

                arrow.localRotation = Quaternion.Euler(
                    0f,
                    0f,
                    nearTop ? 180f : 0f
                );

                arrow.anchoredPosition = center +
                    Vector2.up * direction *
                    (
                        size.y / 2f +
                        70f +
                        movement * arrowMoveAmount
                    );
            }

            if (hand.gameObject.activeSelf)
            {
                hand.anchoredPosition = center +
                    new Vector2(
                        size.x / 2f + 25f,
                        -size.y / 2f - 15f
                    ) +
                    Vector2.one * movement * handMoveAmount;
            }
        }
    }
}
