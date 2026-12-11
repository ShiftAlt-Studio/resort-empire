using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using ResortEmpire.Analytics;

namespace ResortEmpire.Core
{
    [DefaultExecutionOrder(1000)]
    public class GameEventLogger : MonoBehaviour
    {
        private const string LogKey = "ResortEmpire.Analytics.Jsonl.v1";
        private const string WaveKey = "ResortEmpire.Analytics.Wave.v1";
        [SerializeField] private bool printToConsole = true;
        [SerializeField] private int maxCharacters = 400000;

        [Serializable]
        private class Entry
        {
            public string event_type, timestamp_utc, session_id, wave_id, state;
            public int wave_number;
            public float session_elapsed_seconds;
            public Param[] parameters;
        }
        [Serializable]
        private class Param
        {
            public string key, value;
            public Param(string key, object value)
            {
                this.key = key;
                this.value = Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }
        [Serializable]
        private class WaveCheckpoint
        {
            public string id;
            public int number;
            public float elapsed;
            public bool partial;
        }

        private static GameEventLogger instance;
        private GameState game;
        private WaveRewardService waveRewards;
        private WorkerAllocation workers;
        private SpeedUpService speed;
        private AreaActivationService areas;
        private BottleneckDetector bottlenecks;
        private VipOfferService offers;
        private VipVisitService visits;
        private VipRewardService vipRewards;
        private SpecialistService specialists;
        private Building[] buildings;
        private string log = "", sessionId;
        private float sessionStart, vipStart;
        private bool sessionOpen, subscribed, storageWarning, appPaused;
        private WaveCheckpoint wave;
        private ResortState previousState;
        private readonly HashSet<GuestNeedType> activeBoosts = new();

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void ResortDownloadLogs(string filename, string contents);
#endif
        private static Param P(string key, object value) => new Param(key, value);
        private static T Find<T>() where T : UnityEngine.Object => FindAnyObjectByType<T>();
        private static bool Running(ResortState s) => s == ResortState.WAVE_INCOMING ||
            s == ResortState.WAVE_ACTIVE || s == ResortState.WAVE_RESOLVING;

        private void Start()
        {
            if (instance != null && instance != this) { Destroy(this); return; }
            instance = this;
            game = GameState.Instance;
            if (game == null) { Debug.LogWarning("[Analytics] GameState missing"); return; }
            waveRewards = Find<WaveRewardService>(); workers = Find<WorkerAllocation>();
            speed = Find<SpeedUpService>(); areas = Find<AreaActivationService>();
            bottlenecks = Find<BottleneckDetector>(); offers = Find<VipOfferService>();
            visits = Find<VipVisitService>(); vipRewards = Find<VipRewardService>();
            specialists = Find<SpecialistService>();
            buildings = FindObjectsByType<Building>(FindObjectsInactive.Include);
            try { log = PlayerPrefs.GetString(LogKey, ""); } catch (Exception e) { Warn(e.Message); }
            previousState = game.CurrentState;
            OpenSession();
            if (Running(previousState) || previousState == ResortState.WAVE_PAUSED)
            {
                try { wave = JsonUtility.FromJson<WaveCheckpoint>(PlayerPrefs.GetString(WaveKey, "")); } catch (Exception) { wave = null; }
                if (wave == null || wave.number != game.CurrentWaveNumber || string.IsNullOrEmpty(wave.id))
                    wave = NewWave(true);
                Write("wave_restored", P("elapsed_seconds", wave.elapsed), P("partial_duration", wave.partial));
            }
            else { wave = null; SaveCheckpoint(); }
            Subscribe(true);
        }

        private void OpenSession()
        {
            if (sessionOpen) return;
            sessionId = Guid.NewGuid().ToString("N");
            sessionStart = Time.realtimeSinceStartup;
            sessionOpen = true;
            Write("session_start", P("platform", Application.platform), P("version", Application.version));
        }
        private void CloseSession(string reason)
        {
            if (!sessionOpen) return;
            Write("session_end", P("duration_seconds", Time.realtimeSinceStartup - sessionStart), P("reason", reason));
            sessionOpen = false;
            SaveCheckpoint();
        }
        private void OnApplicationPause(bool paused)
        {
            appPaused = paused;
            if (!subscribed) return;
            if (paused) CloseSession("application_pause"); else OpenSession();
        }
        private void OnApplicationQuit() => CloseSession("application_quit");
        private void OnDestroy()
        {
            if (instance != this) return;
            CloseSession("scene_exit");
            if (subscribed) Subscribe(false);
            instance = null;
        }
        private void Update()
        {
            if (sessionOpen && !appPaused && wave != null && game != null && Running(game.CurrentState))
                wave.elapsed += Time.deltaTime;
        }
        private WaveCheckpoint NewWave(bool partial) => new WaveCheckpoint
        { id = Guid.NewGuid().ToString("N"), number = game.CurrentWaveNumber, partial = partial };
        private void StateChanged(ResortState state)
        {
            if (state == ResortState.WAVE_INCOMING && !game.IsResumingFromPause && previousState != ResortState.WAVE_PAUSED)
            {
                if (wave != null) Write("wave_interrupted", P("duration_seconds", wave.elapsed));
                wave = NewWave(false); activeBoosts.Clear();
                Write("wave_start"); SaveCheckpoint();
            }
            else if (state == ResortState.WAVE_ACTIVE && previousState == ResortState.WAVE_INCOMING)
                Write("arrival_finished");
            else if (state == ResortState.WAVE_PAUSED) { Write("wave_paused"); SaveCheckpoint(); }
            else if (previousState == ResortState.WAVE_PAUSED && Running(state)) Write("wave_resumed");
            previousState = state;
        }
        private void WaveGranted(WaveRewardSummary s)
        {
            Write("wave_complete", P("wave_number", s.WaveNumber), P("duration_seconds", wave == null ? -1f : wave.elapsed),
                P("partial_duration", wave == null || wave.partial), P("rating", s.Rating), P("satisfaction_percent", s.SatisfactionPercent),
                P("served_units", s.GuestsServed), P("total_units", s.TotalWaveUnits), P("coins", s.CoinsGranted),
                P("energy", s.EnergyGranted), P("resort_value", s.ResortValueGranted), P("materials", s.MaterialsGranted));
            if (wave != null) SaveCheckpoint();
        }
        private void WaveClaimed(WaveRewardSummary s)
        {
            Write("wave_rewards_claimed", P("wave_number", s.WaveNumber), P("coins", s.CoinsGranted), P("energy", s.EnergyGranted),
                P("materials", s.MaterialsGranted), P("resort_value", s.ResortValueGranted));
            wave = null; SaveCheckpoint();
        }
        private void WorkerMoved(GuestNeedType from, GuestNeedType to)
        { if (from != to) Write("worker_moved", P("from", from), P("to", to)); }
        private void SpeedChanged(GuestNeedType need)
        {
            if (speed.GetState(need) == SpeedUpState.Active)
            { if (activeBoosts.Add(need)) Write("energy_used", P("need", need), P("energy_cost", speed.EnergyCost), P("boost_seconds", speed.DurationSeconds)); }
            else activeBoosts.Remove(need);
        }
        private void LevelChanged(Building b, int level) => Write("building_upgraded", P("building", b.Type), P("level", level), P("capacity", b.Capacity));
        private void ManagerChanged(Building b, bool value) { if (value) Write("manager_hired", P("building", b.Type)); }
        private void AreaActivated(AreaType area) => Write("area_unlocked", P("area", area));
        private void SpecialistHired(SpecialistType type) => Write("specialist_hired", P("specialist", type));
        private void BottleneckChanged(GuestNeedType need, NeedStatus status)
        { if (status == NeedStatus.BOTTLENECK) Write("bottleneck_detected", P("need", need)); }
        private void Accepted(VipOffer o) => Write("vip_accepted", P("guest", o.Guest.Type));
        private void Deferred(VipOffer o) => Write("vip_deferred", P("guest", o.Guest.Type));
        private void Declined(VipOffer o) => Write("vip_declined", P("guest", o.Guest.Type));
        private void Expired(VipOffer o) => Write("vip_offer_expired", P("guest", o.Guest.Type));
        private void VisitStarted() { vipStart = Time.realtimeSinceStartup; Write("vip_visit_start", P("guest", visits.Guest.Type)); }
        private void VisitEnded(VipVisitResult r) => Write("vip_visit_complete", P("guest", r.Guest.Type), P("stars", r.Stars),
            P("satisfaction_percent", r.SatisfactionPercent), P("perfect", r.IsPerfect), P("completed_main", r.CompletedMain),
            P("total_main", r.TotalMain), P("bonus_completed", r.BonusCompleted), P("timed_out", r.TimedOut),
            P("wall_duration_seconds", Time.realtimeSinceStartup - vipStart));
        private void VipGranted(VipRewardSummary s) => VipReward("vip_rewards_granted", s);
        private void VipClaimed(VipRewardSummary s) => VipReward("vip_rewards_claimed", s);
        private void VipReward(string type, VipRewardSummary s) => Write(type, P("guest", s.VisitResult.Guest.Type), P("coins", s.CoinsGranted),
            P("energy", s.EnergyGranted), P("materials", s.MaterialsGranted), P("gems", s.GemsGranted), P("reputation", s.ReputationGranted), P("resort_value", s.ResortValueGranted));

        private void Subscribe(bool add)
        {
            if (add)
            {
                game.OnStateChanged += StateChanged;
                if (waveRewards != null) { waveRewards.RewardsGranted += WaveGranted; waveRewards.RewardsClaimed += WaveClaimed; }
                if (workers != null) workers.WorkerMoved += WorkerMoved;
                if (speed != null) speed.SpeedUpChanged += SpeedChanged;
                if (areas != null) areas.AreaActivated += AreaActivated;
                if (bottlenecks != null) bottlenecks.StatusChanged += BottleneckChanged;
                if (offers != null) { offers.OfferAccepted += Accepted; offers.OfferDeferred += Deferred; offers.OfferDeclined += Declined; offers.OfferExpired += Expired; }
                if (visits != null) { visits.VisitStarted += VisitStarted; visits.VisitEnded += VisitEnded; }
                if (vipRewards != null) { vipRewards.RewardsGranted += VipGranted; vipRewards.RewardsClaimed += VipClaimed; }
                if (specialists != null) specialists.SpecialistHired += SpecialistHired;
                foreach (Building b in buildings) { b.LevelChanged += LevelChanged; b.ManagerChanged += ManagerChanged; }
            }
            else
            {
                if (game != null) game.OnStateChanged -= StateChanged;
                if (waveRewards != null) { waveRewards.RewardsGranted -= WaveGranted; waveRewards.RewardsClaimed -= WaveClaimed; }
                if (workers != null) workers.WorkerMoved -= WorkerMoved;
                if (speed != null) speed.SpeedUpChanged -= SpeedChanged;
                if (areas != null) areas.AreaActivated -= AreaActivated;
                if (bottlenecks != null) bottlenecks.StatusChanged -= BottleneckChanged;
                if (offers != null) { offers.OfferAccepted -= Accepted; offers.OfferDeferred -= Deferred; offers.OfferDeclined -= Declined; offers.OfferExpired -= Expired; }
                if (visits != null) { visits.VisitStarted -= VisitStarted; visits.VisitEnded -= VisitEnded; }
                if (vipRewards != null) { vipRewards.RewardsGranted -= VipGranted; vipRewards.RewardsClaimed -= VipClaimed; }
                if (specialists != null) specialists.SpecialistHired -= SpecialistHired;
                foreach (Building b in buildings) if (b != null) { b.LevelChanged -= LevelChanged; b.ManagerChanged -= ManagerChanged; }
            }
            subscribed = add;
        }

        private void Write(string type, params Param[] parameters)
        {
            if (!sessionOpen)
                return;

            if (!AnalyticsConsentController.IsAnalyticsAllowed)
                return;

            try
            {
                var cloudParameters = new Dictionary<string, string>();

                if (parameters != null)
                {
                    foreach (Param parameter in parameters)
                    {
                        cloudParameters[parameter.key] = parameter.value;
                    }
                }

                if (UnityAnalyticsService.Instance != null)
                {
                    UnityAnalyticsService.Instance.TrackEvent(
                        type,
                        game != null ? game.CurrentWaveNumber : 0,
                        cloudParameters
                    );
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    "[Unity Analytics] " + e.Message
                );
            }

            try
            {
                string line = JsonUtility.ToJson(new Entry
                {
                    event_type = type,
                    timestamp_utc = DateTime.UtcNow.ToString("o"),
                    session_id = sessionId,
                    wave_id = wave?.id ?? "",
                    wave_number = game != null
                        ? game.CurrentWaveNumber : 0,
                    state = game != null
                        ? game.CurrentState.ToString() : "",
                    session_elapsed_seconds =
                        Time.realtimeSinceStartup - sessionStart,
                    parameters = parameters
                });

                if (printToConsole)
                    Debug.Log("[Analytics] " + line);

                if (log.Length + line.Length + 1 > maxCharacters)
                {
                    Warn(
                        "Log limit reached. Export and clear logs before continuing."
                    );
                    return;
                }

                log += line + "\n";

                PlayerPrefs.SetString(LogKey, log);
                PlayerPrefs.Save();
            }
            catch (Exception e)
            {
                Warn(e.Message);
            }
        }

        private void SaveCheckpoint()
        {
            try { if (wave == null) PlayerPrefs.DeleteKey(WaveKey); else PlayerPrefs.SetString(WaveKey, JsonUtility.ToJson(wave)); PlayerPrefs.Save(); }
            catch (Exception e) { Warn(e.Message); }
        }
        private void Warn(string message)
        { if (!storageWarning) { storageWarning = true; Debug.LogWarning("[Analytics] " + message); } }
        public void ExportLogs()
        {
            try
            {
                string name = "resort-events-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".jsonl";
#if UNITY_WEBGL && !UNITY_EDITOR
                ResortDownloadLogs(name, log);
#else
                string path = Path.Combine(Application.persistentDataPath, name);
                File.WriteAllText(path, log); Debug.Log("[Analytics] Exported: " + path);
#endif
            }
            catch (Exception e) { Debug.LogWarning("[Analytics] Export failed: " + e.Message); }
        }
        [ContextMenu("Clear analytics logs")]
        public void ClearLogs()
        {
            try { PlayerPrefs.DeleteKey(LogKey); PlayerPrefs.Save(); log = ""; storageWarning = false; }
            catch (Exception e) { Debug.LogWarning("[Analytics] Clear failed: " + e.Message); }
        }
        [ContextMenu("Export analytics logs")]
        private void ExportFromInspector()
        {
            if (!Application.isPlaying) log = PlayerPrefs.GetString(LogKey, "");
            ExportLogs();
        }
    }
}
