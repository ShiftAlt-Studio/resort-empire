
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Unity.Services.Core;
using Unity.Services.Analytics;
using UnityEngine.UnityConsent;

namespace ResortEmpire.Analytics
{
    public class UnityAnalyticsService : MonoBehaviour
    {
        public static UnityAnalyticsService Instance { get; private set; }

        private bool initialized;

        private static readonly Dictionary<string, string[]> schemas = new()
        {
            { "wave_start", new[] {
                "wave_number"
            }},
            { "wave_complete", new[] {
                "wave_number", "duration_seconds", "rating",
                "satisfaction_percent", "coins", "energy",
                "materials", "resort_value"
            }},
            { "wave_rewards_claimed", new[] {
                "wave_number", "coins", "energy",
                "materials", "resort_value"
            }},
            { "arrival_finished", new[] {
                "wave_number"
            }},
            { "worker_moved", new[] {
                "wave_number", "from", "to"
            }},
            { "energy_used", new[] {
                "wave_number", "need", "energy_cost",
                "boost_seconds"
            }},
            { "building_upgraded", new[] {
                "wave_number", "building", "level", "capacity"
            }},
            { "area_unlocked", new[] {
                "wave_number", "area"
            }},
            { "manager_hired", new[] {
                "wave_number", "building"
            }},
            { "specialist_hired", new[] {
                "wave_number", "specialist"
            }},
            { "bottleneck_detected", new[] {
                "wave_number", "need"
            }},
            { "vip_accepted", new[] {
                "wave_number", "guest"
            }},
            { "vip_declined", new[] {
                "wave_number", "guest"
            }},
            { "vip_deferred", new[] {
                "wave_number", "guest"
            }},
            { "vip_offer_expired", new[] {
                "wave_number", "guest"
            }},
            { "vip_visit_start", new[] {
                "wave_number", "guest"
            }},
            { "vip_visit_complete", new[] {
                "wave_number", "guest", "stars",
                "satisfaction_percent", "perfect"
            }},
            { "vip_rewards_claimed", new[] {
                "wave_number", "guest", "coins", "energy",
                "materials", "gems", "reputation",
                "resort_value"
            }}
        };

        private static readonly HashSet<string> integerParameters = new()
        {
            "wave_number",
            "rating",
            "coins",
            "energy",
            "materials",
            "gems",
            "reputation",
            "resort_value",
            "energy_cost",
            "level",
            "capacity",
            "stars"
        };

        private static readonly HashSet<string> floatParameters = new()
        {
            "duration_seconds",
            "satisfaction_percent",
            "boost_seconds"
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
        }


        private async void Start()
        {
            try
            {
                AnalyticsConsentController.ApplySavedConsent();

                await UnityServices.InitializeAsync();

                if (this == null)
                    return;

                initialized = true;

                Debug.Log("[Unity Analytics] Initialized");

                Debug.Log(
                    "[Unity Analytics] Consent: " +
                    AnalyticsConsentController.IsAnalyticsAllowed
                );
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    "[Unity Analytics] " + exception.Message
                );
            }
        }


        public void TrackEvent(
            string eventType,
            int waveNumber,
            Dictionary<string, string> parameters)
        {
            if (!initialized)
                return;
            if (!AnalyticsConsentController.IsAnalyticsAllowed)
                return;

            if (EndUserConsent.GetConsentState().AnalyticsIntent
                != ConsentStatus.Granted)
                return;

            if (!schemas.TryGetValue(
                eventType, out string[] allowedParameters))
                return;

            try
            {
                CustomEvent analyticsEvent =
                    new CustomEvent("resort_" + eventType);

                foreach (string key in allowedParameters)
                {
                    if (key == "wave_number")
                    {
                        int number = waveNumber;

                        if (parameters != null &&
                            parameters.TryGetValue(key, out string savedWave) &&
                            int.TryParse(savedWave, out int parsedWave))
                        {
                            number = parsedWave;
                        }

                        analyticsEvent.Add(key, number);
                        continue;
                    }

                    if (parameters == null ||
                        !parameters.TryGetValue(key, out string value))
                        continue;

                    if (integerParameters.Contains(key))
                    {
                        if (int.TryParse(
                            value,
                            NumberStyles.Integer,
                            CultureInfo.InvariantCulture,
                            out int intValue))
                        {
                            analyticsEvent.Add(key, intValue);
                        }
                    }
                    else if (floatParameters.Contains(key))
                    {
                        if (float.TryParse(
                            value,
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out float floatValue))
                        {
                            analyticsEvent.Add(key, floatValue);
                        }
                    }
                    else if (key == "perfect")
                    {
                        if (bool.TryParse(value, out bool boolValue))
                        {
                            analyticsEvent.Add(key, boolValue);
                        }
                    }
                    else
                    {
                        analyticsEvent.Add(key, value);
                    }
                }

                AnalyticsService.Instance.RecordEvent(
                    analyticsEvent
                );

                Debug.Log(
                    "[Unity Analytics] Recorded: resort_" + eventType
                );

                if (eventType == "wave_complete" ||
                    eventType == "wave_rewards_claimed" ||
                    eventType == "vip_visit_complete" ||
                    eventType == "vip_rewards_claimed")
                {
                    AnalyticsService.Instance.Flush();
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    "[Unity Analytics] " + exception.Message
                );
            }
        }

        [ContextMenu("Send Test Event")]
        private void SendTestEvent()
        {
            TrackEvent(
                "wave_start",
                1,
                new Dictionary<string, string>()
            );

            FlushEvents();
        }

        [ContextMenu("Flush Analytics Events")]
        public void FlushEvents()
        {
            if (!initialized)
                return;
            if (!AnalyticsConsentController.IsAnalyticsAllowed)
                return;

            if (EndUserConsent.GetConsentState().AnalyticsIntent
                != ConsentStatus.Granted)
                return;

            try
            {
                AnalyticsService.Instance.Flush();
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    "[Unity Analytics] " + exception.Message
                );
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                FlushEvents();
        }

        private void OnApplicationQuit()
        {
            FlushEvents();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                FlushEvents();
                Instance = null;
            }
        }
    }
}
