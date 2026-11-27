#if PHOTON_UNITY_NETWORKING
using UnityEngine;
using Filler.Core;
using Filler.Network;
#if PHOTON_VOICE_DEFINED
using Photon.Voice.Unity;
#endif

namespace Filler.Gameplay
{
    /// <summary>
    /// Talking makes noise. Louder voice = the Filler hears you from further away.
    /// Uses the Photon Voice recorder level when Photon Voice 2 is installed, otherwise reads the mic directly.
    /// </summary>
    public class VoiceNoise : MonoBehaviour
    {
        [Tooltip("Mic level below this is ignored (breathing, fans).")]
        public float threshold = 0.035f;
        [Tooltip("Metres of hearing radius per unit of mic level. Normal talking ~12m, shouting ~30m.")]
        public float radiusPerLevel = 120f;
        public float maxRadius = 32f;
        public float sendInterval = 0.3f;
        public Transform head;

        /// <summary>0..1 mic level this frame, for the wrist "noise meter".</summary>
        public static float CurrentLevel { get; private set; }

#if PHOTON_VOICE_DEFINED
        public Recorder recorder;
#endif
        AudioClip micClip;
        string micDevice;
        readonly float[] samples = new float[512];
        float timer;

        void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
#endif
#if PHOTON_VOICE_DEFINED
            if (!recorder) recorder = FindFirstObjectByType<Recorder>();
            if (recorder) return;
#endif
            if (Microphone.devices.Length > 0)
            {
                micDevice = Microphone.devices[0];
                micClip = Microphone.Start(micDevice, true, 1, 16000);
            }
        }

        float ReadLevel()
        {
            if (!LocalSettings.MicOn) return 0f;
#if PHOTON_VOICE_DEFINED
            if (recorder)
            {
                if (!recorder.TransmitEnabled || recorder.LevelMeter == null) return 0f;
                return recorder.LevelMeter.CurrentPeakAmp;
            }
#endif
            if (!micClip) return 0f;
            int pos = Microphone.GetPosition(micDevice) - samples.Length;
            if (pos < 0) return 0f;
            micClip.GetData(samples, pos);
            float peak = 0f;
            foreach (var s in samples) peak = Mathf.Max(peak, Mathf.Abs(s));
            return peak;
        }

        void Update()
        {
#if PHOTON_VOICE_DEFINED
            if (recorder) recorder.TransmitEnabled = LocalSettings.MicOn;
#endif
            CurrentLevel = ReadLevel();
            timer -= Time.deltaTime;
            if (timer > 0f || CurrentLevel < threshold || !head) return;
            timer = sendInterval;
            float radius = Mathf.Min(maxRadius, CurrentLevel * radiusPerLevel);
            NoiseSystem.Emit(head.position, radius, NoiseKind.Voice);
        }

        void OnDestroy()
        {
            if (micClip && Microphone.IsRecording(micDevice)) Microphone.End(micDevice);
        }
    }
}
#endif
