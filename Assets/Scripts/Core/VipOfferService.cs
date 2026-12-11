using System;
using System.Collections.Generic;
using UnityEngine;

namespace ResortEmpire.Core
{
    public interface IVipReadinessEvaluator
    {
        VipReadiness Evaluate(VipGuestDefinition guest, GuestNeedType need);
    }

    [Serializable]
    public class VipOfferSnapshot
    {
        public bool hasOffer;
        public VipGuestType guestType;
        public float totalSeconds;
        public float remainingSeconds;
        public VipOfferStatus status;
        public int nextGuestIndex;
        public int lastOfferWave = -1;
    }

    public class VipOfferService : MonoBehaviour
    {
        [SerializeField] private int firstOfferAfterWave = VipTable.FirstOfferAfterWave;
        [SerializeField] private float availableSeconds = VipTable.OfferAvailableSeconds;

        public VipOffer Current { get; private set; }
        public IVipReadinessEvaluator Evaluator { get; set; }

        public event Action<VipOffer> OfferChanged;
        public event Action<VipOffer> OfferAccepted;
        public event Action<VipOffer> OfferDeferred;
        public event Action<VipOffer> OfferDeclined;
        public event Action<VipOffer> OfferExpired;

        public bool HasAvailableOffer => Current != null && Current.Status == VipOfferStatus.Available;

        private int nextGuestIndex;
        private int lastOfferWave = -1;
        private bool subscribed;

        private void Start()
        {
            Initialize();
        }

        public void Initialize()
        {
            if (!subscribed && GameState.Instance != null)
            {
                GameState.Instance.OnStateChanged += HandleStateChanged;
                subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (subscribed && GameState.Instance != null)
            {
                GameState.Instance.OnStateChanged -= HandleStateChanged;
                subscribed = false;
            }
        }

        public VipOfferSnapshot GetSnapshot()
        {
            var snap = new VipOfferSnapshot
            {
                hasOffer = Current != null,
                nextGuestIndex = nextGuestIndex,
                lastOfferWave = lastOfferWave
            };

            if (Current != null)
            {
                snap.guestType = Current.Guest.Type;
                snap.totalSeconds = Current.TotalSeconds;
                snap.remainingSeconds = Current.RemainingSeconds;
                snap.status = Current.Status;
            }

            return snap;
        }

        public void RestoreSnapshot(VipOfferSnapshot snap)
        {
            if (snap == null) return;

            nextGuestIndex = Mathf.Max(0, snap.nextGuestIndex);
            lastOfferWave = snap.lastOfferWave;

            if (!snap.hasOffer ||
                snap.status == VipOfferStatus.Declined ||
                snap.status == VipOfferStatus.Expired ||
                (snap.status == VipOfferStatus.Available && snap.remainingSeconds <= 0f))
            {
                Current = null;
                OfferChanged?.Invoke(null);
                return;
            }

            VipGuestDefinition guest = VipTable.Get(snap.guestType);
            float total = snap.totalSeconds > 0f ? snap.totalSeconds : availableSeconds;
            var restored = new VipOffer(guest, total)
            {
                RemainingSeconds = Mathf.Clamp(snap.remainingSeconds, 0f, total),
                Status = snap.status
            };
            restored.Readiness = BuildReadiness(guest);
            Current = restored;
            OfferChanged?.Invoke(Current);
        }

        private void Update()
        {
            if (!HasAvailableOffer) return;
            if (GameState.Instance != null && GameState.Instance.CurrentState == ResortState.WAVE_PAUSED) return;

            Current.RemainingSeconds -= Time.deltaTime;
            if (Current.RemainingSeconds > 0f) return;

            Current.RemainingSeconds = 0f;
            Current.Status = VipOfferStatus.Expired;
            VipOffer expired = Current;
            Current = null;
            Debug.Log($"[VipOfferService] Offer expired: {expired.Guest.GuestName}");
            OfferExpired?.Invoke(expired);
            OfferChanged?.Invoke(expired);
        }

        public bool Accept()
        {
            if (!HasAvailableOffer) return false;

            Current.Status = VipOfferStatus.Accepted;
            Debug.Log($"[VipOfferService] Accepted: {Current.Guest.GuestName}");
            OfferAccepted?.Invoke(Current);
            OfferChanged?.Invoke(Current);
            return true;
        }

        public bool Defer()
        {
            if (!HasAvailableOffer) return false;

            Debug.Log($"[VipOfferService] Deferred: {Current.Guest.GuestName}");
            OfferDeferred?.Invoke(Current);
            return true;
        }

        public bool Decline()
        {
            if (!HasAvailableOffer) return false;

            VipOffer declined = Current;
            declined.Status = VipOfferStatus.Declined;
            Current = null;
            Debug.Log($"[VipOfferService] Declined: {declined.Guest.GuestName}");
            OfferDeclined?.Invoke(declined);
            OfferChanged?.Invoke(declined);
            return true;
        }

        public void FinishVisit()
        {
            if (Current == null || Current.Status != VipOfferStatus.Accepted) return;

            VipOffer finished = Current;
            Current = null;
            OfferChanged?.Invoke(finished);
        }

        public void RefreshReadiness()
        {
            if (Current == null) return;

            Current.Readiness = BuildReadiness(Current.Guest);
            OfferChanged?.Invoke(Current);
        }

        public bool TryRefreshGuestOffer(out VipOffer refreshedOffer)
        {
            refreshedOffer = null;
            if (Current != null && Current.Status == VipOfferStatus.Accepted)
                return false;

            CreateOffer();
            refreshedOffer = Current;
            return refreshedOffer != null;
        }

        private void HandleStateChanged(ResortState state)
        {
            if (state != ResortState.AWAITING_WAVE) return;
            if (Current != null) return;

            if (GameState.Instance.IsResumingFromPause) return;

            int completed = GameState.Instance.CompletedWaves;
            if (completed < firstOfferAfterWave || completed == lastOfferWave) return;

            lastOfferWave = completed;
            CreateOffer();
        }

        private void CreateOffer()
        {
            VipGuestDefinition guest = VipTable.Get(nextGuestIndex++);
            var offer = new VipOffer(guest, availableSeconds);
            offer.Readiness = BuildReadiness(guest);
            Current = offer;

            Debug.Log($"[VipOfferService] New offer: {guest.GuestName} ({guest.Type})");
            OfferChanged?.Invoke(offer);
        }

        private List<VipNeedReadiness> BuildReadiness(VipGuestDefinition guest)
        {
            var list = new List<VipNeedReadiness>();
            foreach (GuestNeedType need in guest.Needs)
                list.Add(new VipNeedReadiness(need, EvaluateNeed(guest, need)));
            return list;
        }

        private VipReadiness EvaluateNeed(VipGuestDefinition guest, GuestNeedType need)
        {
            if (Evaluator != null)
                return Evaluator.Evaluate(guest, need);

            bool unlocked = GameState.Instance != null && GameState.Instance.IsNeedUnlocked(need);
            return unlocked ? VipReadiness.Good : VipReadiness.Risky;
        }
    }
}