
using UnityEngine;

namespace ResortEmpire.UI
{
    public class TutorialAdaptivePanel : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RectTransform overlay;
        [SerializeField] private RectTransform dialogPanel;

        [Header("Layout")]
        [SerializeField] private float screenMargin = 30f;
        [SerializeField] private float targetGap = 60f;

        [SerializeField, Range(0.3f, 1f)]
        private float minScale = 0.6f;

        [SerializeField, Range(0.5f, 1.5f)]
        private float maxScale = 1f;

        [SerializeField] private float moveSpeed = 12f;

        private RectTransform currentTarget;

        private Vector3 originalScale;
        private Vector2 originalPosition;

        private Vector3 desiredPosition;
        private Vector3 desiredScale;

        private bool hasTarget;

        private readonly Vector3[] corners = new Vector3[4];

        private void Awake()
        {
            originalScale = dialogPanel.localScale;
            originalPosition = dialogPanel.anchoredPosition;

            desiredPosition = dialogPanel.localPosition;
            desiredScale = originalScale;
        }

        public void SetTarget(RectTransform target)
        {
            currentTarget = target;

            hasTarget = target != null;

            if (!hasTarget)
            {
                ResetPanel();
                return;
            }

            CalculateLayout();

            dialogPanel.localPosition = desiredPosition;
            dialogPanel.localScale = desiredScale;
        }

        private void LateUpdate()
        {
            if (!hasTarget ||
                currentTarget == null ||
                !currentTarget.gameObject.activeInHierarchy ||
                !overlay.gameObject.activeInHierarchy)
                return;

            CalculateLayout();

            float t = 1f - Mathf.Exp(
                -moveSpeed * Time.unscaledDeltaTime
            );

            dialogPanel.localPosition = Vector3.Lerp(
                dialogPanel.localPosition,
                desiredPosition,
                t
            );

            dialogPanel.localScale = Vector3.Lerp(
                dialogPanel.localScale,
                desiredScale,
                t
            );
        }

        private void CalculateLayout()
        {
            Rect screen = overlay.rect;

            Rect safeArea = Rect.MinMaxRect(
                screen.xMin + screenMargin,
                screen.yMin + screenMargin,
                screen.xMax - screenMargin,
                screen.yMax - screenMargin
            );

            Rect target = GetTargetRect();

            float left = Mathf.Clamp(
                target.xMin - targetGap,
                safeArea.xMin,
                safeArea.xMax
            );

            float right = Mathf.Clamp(
                target.xMax + targetGap,
                safeArea.xMin,
                safeArea.xMax
            );

            float bottom = Mathf.Clamp(
                target.yMin - targetGap,
                safeArea.yMin,
                safeArea.yMax
            );

            float top = Mathf.Clamp(
                target.yMax + targetGap,
                safeArea.yMin,
                safeArea.yMax
            );

            Rect[] areas =
            {
                Rect.MinMaxRect(
                    safeArea.xMin,
                    safeArea.yMin,
                    safeArea.xMax,
                    bottom
                ),

                Rect.MinMaxRect(
                    safeArea.xMin,
                    top,
                    safeArea.xMax,
                    safeArea.yMax
                ),

                Rect.MinMaxRect(
                    safeArea.xMin,
                    safeArea.yMin,
                    left,
                    safeArea.yMax
                ),

                Rect.MinMaxRect(
                    right,
                    safeArea.yMin,
                    safeArea.xMax,
                    safeArea.yMax
                )
            };

            Bounds panelBounds =
                RectTransformUtility
                    .CalculateRelativeRectTransformBounds(
                        dialogPanel
                    );

            Vector2 panelSize = new Vector2(
                panelBounds.size.x * Mathf.Abs(originalScale.x),
                panelBounds.size.y * Mathf.Abs(originalScale.y)
            );

            float bestScale = 0f;
            Rect bestArea = safeArea;

            foreach (Rect area in areas)
            {
                if (area.width <= 0f ||
                    area.height <= 0f)
                    continue;

                float scale = Mathf.Min(
                    area.width / Mathf.Max(1f, panelSize.x),
                    area.height / Mathf.Max(1f, panelSize.y),
                    maxScale
                );

                if (scale > bestScale + 0.01f)
                {
                    bestScale = scale;
                    bestArea = area;
                }
            }

            if (bestScale <= 0f)
            {
                bestArea = safeArea;

                bestScale = Mathf.Min(
                    safeArea.width / Mathf.Max(1f, panelSize.x),
                    safeArea.height / Mathf.Max(1f, panelSize.y),
                    minScale
                );
            }

            float finalScale = Mathf.Max(0.01f, bestScale);

            desiredScale = originalScale * finalScale;

            Vector3 centerOffset = Vector3.Scale(
                panelBounds.center,
                desiredScale
            );

            desiredPosition = new Vector3(
                bestArea.center.x - centerOffset.x,
                bestArea.center.y - centerOffset.y,
                dialogPanel.localPosition.z
            );
        }

        private Rect GetTargetRect()
        {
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
                Vector3 local =
                    overlay.InverseTransformPoint(corners[i]);

                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }

            return Rect.MinMaxRect(
                min.x,
                min.y,
                max.x,
                max.y
            );
        }

        public void ResetPanel()
        {
            currentTarget = null;
            hasTarget = false;

            dialogPanel.localScale = originalScale;
            dialogPanel.anchoredPosition = originalPosition;
        }
    }
}
