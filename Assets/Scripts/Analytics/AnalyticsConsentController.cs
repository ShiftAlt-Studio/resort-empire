
using UnityEngine;
using UnityEngine.UnityConsent;

namespace ResortEmpire.Analytics
{
    public class AnalyticsConsentController : MonoBehaviour
    {
        public const string ConsentKey =
            "ResortEmpire.AnalyticsConsent.v1";

        private const int NotAsked = -1;
        private const int Denied = 0;
        private const int Granted = 1;

        [Header("UI")]
        [SerializeField] private GameObject consentPanel;

        [Header("Privacy")]
        [SerializeField]
        private string privacyPolicyUrl =
            "https://unity.com/legal/privacy-policy";

        public static bool HasDecision =>
            PlayerPrefs.GetInt(ConsentKey, NotAsked) != NotAsked;

        public static bool IsAnalyticsAllowed =>
            PlayerPrefs.GetInt(ConsentKey, NotAsked) == Granted;

        public static void ApplySavedConsent()
        {
            ConsentState consent =
                EndUserConsent.GetConsentState();

            consent.AnalyticsIntent = IsAnalyticsAllowed
                ? ConsentStatus.Granted
                : ConsentStatus.Denied;

            EndUserConsent.SetConsentState(consent);
        }

        private void Start()
        {
            consentPanel.SetActive(!HasDecision);
        }

        public void AllowAnalytics()
        {
            SaveDecision(Granted);

            consentPanel.SetActive(false);

            Debug.Log("[Analytics Consent] Allowed");
        }

        public void DeclineAnalytics()
        {
            SaveDecision(Denied);

            consentPanel.SetActive(false);

            Debug.Log("[Analytics Consent] Declined");
        }

        private void SaveDecision(int decision)
        {
            PlayerPrefs.SetInt(ConsentKey, decision);

            ApplySavedConsent();

            PlayerPrefs.Save();
        }

        public void OpenPrivacySettings()
        {
            consentPanel.SetActive(true);
            consentPanel.transform.SetAsLastSibling();
        }

        public void OpenPrivacyPolicy()
        {
            Application.OpenURL(privacyPolicyUrl);
        }

#if UNITY_EDITOR
        [ContextMenu("Reset Analytics Consent")]
        private void ResetAnalyticsConsent()
        {
            PlayerPrefs.DeleteKey(ConsentKey);

            ApplySavedConsent();

            PlayerPrefs.Save();

            if (Application.isPlaying)
                consentPanel.SetActive(true);

            Debug.Log("[Analytics Consent] Reset");
        }
#endif
    }
}