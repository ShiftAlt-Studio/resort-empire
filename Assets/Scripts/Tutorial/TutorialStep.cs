
using System;
using UnityEngine;
using ResortEmpire.Core;

namespace ResortEmpire.UI
{
    public enum TutorialTrigger
    {
        Next,
        WaveStarted,
        WaveActive,
        WaveCompleted,
        RewardsClaimed,
        BuildingUpgraded,
        BottleneckDetected,
        WorkerMoved,
        EnergyUsed,
        AreaUnlocked
    }

    [Serializable]
    public class TutorialStep
    {
        public string title;

        [TextArea(2, 5)]
        public string description;

        [Header("Conditions")]
        [Min(1)] public int minWave = 1;
        public int maxWave;
        public bool requireState;
        public ResortState requiredState;

        [Header("Interaction")]
        public TutorialTrigger trigger;
        public bool allowNext;
        public RectTransform target;

        [Header("Visuals")]
        public bool showHighlight;
        public bool showArrow;
        public bool showHand;
        public bool dimBackground;
    }
}
