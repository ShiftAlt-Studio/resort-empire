
using System.Collections;
using UnityEngine;
using ResortEmpire.Core;
using ResortEmpire.Analytics;

namespace ResortEmpire.UI
{
    public class TutorialManager : MonoBehaviour
    {
        [Header("Tutorial")]
        [SerializeField] private TutorialUI tutorialUI;
        [SerializeField] private TutorialStep[] steps;

        [Header("Game Services")]
        [SerializeField] private WaveRewardService waveRewardService;
        [SerializeField] private WorkerAllocation workerAllocation;
        [SerializeField] private BottleneckDetector bottleneckDetector;
        [SerializeField] private SpeedUpService speedUpService;
        [SerializeField] private AreaActivationService areaActivationService;
        [SerializeField]
        private PersistentProgressService persistentProgressService;
        private int currentStep;
        private bool completed;
        private bool initialized;
        private bool stepVisible;

        private GameState gameState;
        private Building[] buildings;

        public int CurrentStep => currentStep;
        public bool IsCompleted => completed;


        private IEnumerator Start()
        {
            tutorialUI.Hide();

            yield return null;

            yield return new WaitUntil(
                () => AnalyticsConsentController.HasDecision
            );

            gameState = GameState.Instance;

            if (gameState == null)
                yield break;

            if (persistentProgressService == null)
            {
                persistentProgressService =
                    FindAnyObjectByType<PersistentProgressService>();
            }

            buildings = FindObjectsByType<Building>(
                FindObjectsInactive.Include
            );

            if (persistentProgressService != null)
            {
                if (persistentProgressService.HasTutorialProgress)
                {
                    currentStep = Mathf.Max(
                        0,
                        persistentProgressService.SavedTutorialStep
                    );

                    completed =
                        persistentProgressService.SavedTutorialCompleted;
                }
                else
                {
                    currentStep = 0;

                    completed =
                        gameState.CurrentWaveNumber > 1 ||
                        gameState.CurrentState != ResortState.AWAITING_WAVE;
                }
            }

            if (!completed &&
                gameState.CurrentState != ResortState.AWAITING_WAVE)
            {
                while (steps != null &&
                       currentStep < steps.Length &&
                       steps[currentStep].maxWave == 1 &&
                       steps[currentStep].requireState &&
                       steps[currentStep].requiredState ==
                           ResortState.AWAITING_WAVE)
                {
                    currentStep++;
                }
            }

            SubscribeEvents();

            initialized = true;

            SaveProgress();
            ShowCurrentStep();
        }


        private void SubscribeEvents()
        {
            tutorialUI.NextButton.onClick.AddListener(OnNext);
            tutorialUI.SkipButton.onClick.AddListener(SkipTutorial);

            gameState.OnStateChanged += OnStateChanged;

            if (waveRewardService != null)
                waveRewardService.RewardsClaimed += OnRewardsClaimed;

            if (workerAllocation != null)
                workerAllocation.WorkerMoved += OnWorkerMoved;

            if (bottleneckDetector != null)
                bottleneckDetector.StatusChanged += OnStatusChanged;

            if (speedUpService != null)
                speedUpService.SpeedUpChanged += OnSpeedUpChanged;

            if (areaActivationService != null)
                areaActivationService.AreaActivated += OnAreaActivated;

            foreach (Building building in buildings)
            {
                if (building != null)
                    building.LevelChanged += OnBuildingUpgraded;
            }
        }

        private void OnDestroy()
        {
            if (!initialized)
                return;

            tutorialUI.NextButton.onClick.RemoveListener(OnNext);
            tutorialUI.SkipButton.onClick.RemoveListener(SkipTutorial);

            if (gameState != null)
                gameState.OnStateChanged -= OnStateChanged;

            if (waveRewardService != null)
                waveRewardService.RewardsClaimed -= OnRewardsClaimed;

            if (workerAllocation != null)
                workerAllocation.WorkerMoved -= OnWorkerMoved;

            if (bottleneckDetector != null)
                bottleneckDetector.StatusChanged -= OnStatusChanged;

            if (speedUpService != null)
                speedUpService.SpeedUpChanged -= OnSpeedUpChanged;

            if (areaActivationService != null)
                areaActivationService.AreaActivated -= OnAreaActivated;

            foreach (Building building in buildings)
            {
                if (building != null)
                    building.LevelChanged -= OnBuildingUpgraded;
            }
        }

        private void ShowCurrentStep()
        {
            if (!initialized)
                return;

            if (completed || steps == null ||
                currentStep >= steps.Length)
            {
                FinishTutorial();
                return;
            }

            TutorialStep step = steps[currentStep];
            if (step.maxWave > 0 &&
                gameState.CurrentWaveNumber > step.maxWave)
            {
                Advance();
                return;
            }

            if (gameState.CurrentWaveNumber < step.minWave)
            {
                HideStep();
                return;
            }

            if (step.requireState &&
                gameState.CurrentState != step.requiredState)
            {
                HideStep();
                return;
            }

            if (step.target != null &&
                !step.target.gameObject.activeInHierarchy)
            {
                HideStep();
                return;
            }

            stepVisible = true;

            tutorialUI.Show(
                step,
                currentStep,
                steps.Length
            );
        }

        private void HideStep()
        {
            stepVisible = false;
            tutorialUI.Hide();
        }

        private void Update()
        {
            if (!initialized || completed)
                return;

            if (steps == null || currentStep >= steps.Length)
                return;

            TutorialStep step = steps[currentStep];

            if (step.maxWave > 0 &&
                gameState.CurrentWaveNumber > step.maxWave)
            {
                Advance();
                return;
            }

            if (step.maxWave > 0 &&
                step.requireState &&
                step.requiredState == ResortState.WAVE_ACTIVE &&
                gameState.CurrentWaveNumber == step.maxWave &&
                (gameState.CurrentState == ResortState.WAVE_RESOLVING ||
                 gameState.CurrentState == ResortState.WAVE_COMPLETE ||
                 gameState.CurrentState == ResortState.UPGRADE))
            {
                Advance();
                return;
            }

            if (stepVisible &&
                step.target != null &&
                !step.target.gameObject.activeInHierarchy)
            {
                HideStep();
            }

            if (!stepVisible)
                ShowCurrentStep();
        }

        private void Advance()
        {
            if (completed)
                return;

            currentStep++;

            if (currentStep >= steps.Length)
            {
                FinishTutorial();
                return;
            }

            SaveProgress();

            ShowCurrentStep();
        }

        private void HandleTrigger(TutorialTrigger trigger)
        {
            if (!initialized || completed || !stepVisible)
                return;

            if (steps == null || currentStep >= steps.Length)
                return;

            if (steps[currentStep].trigger == trigger)
                Advance();
        }

        private void OnNext()
        {
            if (!initialized || completed || !stepVisible)
                return;

            TutorialStep step = steps[currentStep];

            if (step.trigger == TutorialTrigger.Next || step.allowNext)
                Advance();
        }

        private void OnStateChanged(ResortState state)
        {
            switch (state)
            {
                case ResortState.WAVE_INCOMING:
                    HandleTrigger(TutorialTrigger.WaveStarted);
                    break;

                case ResortState.WAVE_ACTIVE:
                    HandleTrigger(TutorialTrigger.WaveActive);
                    break;

                case ResortState.WAVE_COMPLETE:
                    HandleTrigger(TutorialTrigger.WaveCompleted);
                    break;
            }

            ShowCurrentStep();
        }

        private void OnRewardsClaimed(WaveRewardSummary summary)
        {
            HandleTrigger(TutorialTrigger.RewardsClaimed);
        }

        private void OnWorkerMoved(
            GuestNeedType from,
            GuestNeedType to)
        {
            HandleTrigger(TutorialTrigger.WorkerMoved);
        }

        private void OnStatusChanged(
            GuestNeedType need,
            NeedStatus status)
        {
            if (status == NeedStatus.BOTTLENECK)
                HandleTrigger(TutorialTrigger.BottleneckDetected);
        }

        private void OnSpeedUpChanged(GuestNeedType need)
        {
            if (speedUpService.GetState(need) ==
                SpeedUpState.Active)
            {
                HandleTrigger(TutorialTrigger.EnergyUsed);
            }
        }

        private void OnBuildingUpgraded(
            Building building,
            int level)
        {
            HandleTrigger(TutorialTrigger.BuildingUpgraded);
        }

        private void OnAreaActivated(AreaType area)
        {
            HandleTrigger(TutorialTrigger.AreaUnlocked);
        }

        public void SkipTutorial()
        {
            FinishTutorial();
        }

        private void FinishTutorial()
        {
            completed = true;

            HideStep();

            SaveProgress();
        }

        public void RestoreProgress(int step, bool isCompleted)
        {
            currentStep = Mathf.Max(0, step);
            completed = isCompleted;

            if (initialized)
            {
                SaveProgress();
                ShowCurrentStep();
            }
        }
        private void SaveProgress()
        {
            if (!initialized ||
                persistentProgressService == null)
                return;

            persistentProgressService.SaveTutorialProgress(
                currentStep,
                completed
            );
        }

    }
}
