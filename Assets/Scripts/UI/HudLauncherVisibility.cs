using UnityEngine;

namespace ResortEmpire.UI
{
    public class HudLauncherVisibility : MonoBehaviour
    {
        [Header("Launcher buttons (created at runtime by GemShopPanel / RewardedVideoPanel)")]
        [SerializeField] private string[] launcherNames =
        {
            "GemShopHudButton",
            "RewardedAdsHudButton"
        };

        [Header("Panels from the scene: launchers are hidden while any of them is active")]
        [SerializeField] private GameObject[] panels;

        [Header("Overlays created at runtime (looked up by name under the Canvas)")]
        [SerializeField] private string[] overlayNames =
        {
            "GemShopOverlay",
            "RewardedVideoOverlay",
            "RewardedConfirmOverlay",
            "StubAdPlaybackOverlay",
            "WaveCompleteOverlay",
            "VipCompleteOverlay"
        };

        private const float ResolveInterval = 0.5f;

        private Transform canvasRoot;
        private GameObject[] launchers;
        private GameObject[] overlays;
        private bool launchersVisible = true;
        private float nextResolveTime;

        private void Start()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
            canvasRoot = canvas != null ? canvas.transform : null;

            launchers = new GameObject[launcherNames != null ? launcherNames.Length : 0];
            overlays = new GameObject[overlayNames != null ? overlayNames.Length : 0];
            ResolveMissing();
        }

        private void LateUpdate()
        {
            if (canvasRoot == null) return;
            if (Time.unscaledTime >= nextResolveTime)
            {
                nextResolveTime = Time.unscaledTime + ResolveInterval;
                ResolveMissing();
            }

            bool anyOpen = IsAnyActive(panels) || IsAnyActive(overlays);
            SetLaunchersVisible(!anyOpen);
        }

        private void ResolveMissing()
        {
            ResolveMissing(launcherNames, launchers);
            ResolveMissing(overlayNames, overlays);
        }

        private void ResolveMissing(string[] names, GameObject[] cache)
        {
            if (names == null || cache == null) return;

            for (int i = 0; i < names.Length && i < cache.Length; i++)
            {
                if (cache[i] != null) continue;
                cache[i] = FindByName(names[i]);
            }
        }

        private GameObject FindByName(string objectName)
        {
            if (canvasRoot == null || string.IsNullOrEmpty(objectName)) return null;

            Transform direct = canvasRoot.Find(objectName);
            if (direct != null) return direct.gameObject;

            Transform[] all = canvasRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == objectName)
                    return all[i].gameObject;
            }
            return null;
        }

        private void SetLaunchersVisible(bool visible)
        {
            if (visible == launchersVisible) return;
            launchersVisible = visible;

            if (launchers == null) return;
            for (int i = 0; i < launchers.Length; i++)
            {
                if (launchers[i] != null)
                    launchers[i].SetActive(visible);
            }
        }

        private static bool IsAnyActive(GameObject[] objects)
        {
            if (objects == null) return false;

            for (int i = 0; i < objects.Length; i++)
            {
                if (objects[i] != null && objects[i].activeInHierarchy)
                    return true;
            }
            return false;
        }
    }
}