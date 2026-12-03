using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR.Features.Meta;

namespace Baggage
{
    public sealed class BeamLab : MonoBehaviour
    {
        [SerializeField] private BeamSystem beams;
        [SerializeField] private BeamHandInput restartHand;
        [SerializeField] private BaggageItem[] bags;
        [SerializeField] private Transform[] outlets;
        [SerializeField] private GameObject[] cues;
        [SerializeField] private AudioSource cueSource;
        [SerializeField, Min(0)] private float warningSeconds = 0.7f;
        [SerializeField, Min(0)] private float firstDropSeconds = 1.5f;
        [SerializeField, Min(0)] private float dropSpacingSeconds = 1.5f;
        [SerializeField, Min(1)] private float displayHz = 72f;
        [SerializeField] private WorkshopPath path;
        [SerializeField] private BeltLoader loader;
        private Coroutine dropRoutine;
        private AudioClip cueClip;

        public void Configure(BeamSystem system, BeamHandInput rightHand, BaggageItem[] pool,
            Transform[] dropOutlets, GameObject[] indicators, AudioSource sound)
        {
            beams = system;
            restartHand = rightHand;
            bags = pool;
            outlets = dropOutlets;
            cues = indicators;
            cueSource = sound;
        }

        public void ConfigureWorkshop(WorkshopPath route, BeltLoader belt)
        {
            path = route;
            loader = belt;
        }

        private void Start()
        {
            Application.targetFrameRate = Mathf.RoundToInt(displayHz);
            cueClip = CreateCue();
            Restart();
#if UNITY_ANDROID && !UNITY_EDITOR
            StartCoroutine(RequestDisplayRate());
#endif
        }

        private void Update()
        {
            if (restartHand.RestartPressed)
                Restart();
        }

        public void Restart()
        {
            if (dropRoutine != null)
                StopCoroutine(dropRoutine);
            cueSource.Stop();
            beams.ResetGrips();
            path?.ResetPosition();
            loader?.ResetLoader();
            for (int index = 0; index < bags.Length; index++)
            {
                var outlet = outlets[index];
                bags[index].Park(index + 1, 1, new Pose(outlet.position, outlet.rotation));
                bags[index].gameObject.SetActive(false);
                cues[index].SetActive(false);
            }
            dropRoutine = StartCoroutine(DropBags());
        }

        private IEnumerator DropBags()
        {
            yield return new WaitForSecondsRealtime(firstDropSeconds);
            for (int index = 0; index < bags.Length; index++)
            {
                cues[index].SetActive(true);
                cueSource.transform.position = outlets[index].position;
                cueSource.PlayOneShot(cueClip);
                yield return new WaitForSecondsRealtime(warningSeconds);

                cues[index].SetActive(false);
                bags[index].gameObject.SetActive(true);
                bags[index].Drop(Vector3.zero);
                if (index + 1 < bags.Length)
                    yield return new WaitForSecondsRealtime(dropSpacingSeconds);
            }
            dropRoutine = null;
        }

        private static AudioClip CreateCue()
        {
            const int rate = 16000;
            const float duration = 0.12f;
            var samples = new float[(int)(rate * duration)];
            for (int index = 0; index < samples.Length; index++)
            {
                float time = (float)index / rate;
                float envelope = Mathf.Sin(Mathf.PI * index / samples.Length);
                samples[index] = 0.28f * envelope * Mathf.Sin(2f * Mathf.PI * 620f * time);
            }
            var clip = AudioClip.Create("Chute warning", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private IEnumerator RequestDisplayRate()
        {
            var displays = new List<XRDisplaySubsystem>();
            float deadline = Time.realtimeSinceStartup + 10f;
            do
            {
                SubsystemManager.GetSubsystems(displays);
                foreach (var display in displays)
                {
                    if (!display.running)
                        continue;
                    bool accepted = display.TryRequestDisplayRefreshRate(displayHz);
                    yield return null;
                    if (display.TryGetDisplayRefreshRate(out float actual))
                        Debug.Log($"[BAGGAGE] XR refresh requested {displayHz} Hz, accepted={accepted}, current={actual} Hz.");
                    yield break;
                }
                yield return null;
            } while (Time.realtimeSinceStartup < deadline);
            Debug.LogWarning("[BAGGAGE] No running XR display found for the refresh-rate request.");
        }
#endif

        private void OnDestroy()
        {
            if (cueClip != null)
                Destroy(cueClip);
        }
    }
}
