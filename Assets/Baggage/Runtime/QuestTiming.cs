using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR.Features.Meta;

namespace Baggage
{
    public static class QuestTiming
    {
        public static IEnumerator Request(float rate)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var displays = new List<XRDisplaySubsystem>();
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline)
            {
                SubsystemManager.GetSubsystems(displays);
                foreach (var display in displays)
                {
                    if (!display.running)
                        continue;
                    bool accepted = display.TryRequestDisplayRefreshRate(rate);
                    yield return null;
                    if (display.TryGetDisplayRefreshRate(out float actual))
                        Debug.Log($"[BAGGAGE] XR refresh requested {rate} Hz, accepted={accepted}, current={actual} Hz.");
                    yield break;
                }
                yield return null;
            }
            Debug.LogWarning("[BAGGAGE] XR display unavailable for the refresh-rate request.");
#endif
            yield break;
        }
    }
}
