using System;
using UnityEngine;

namespace Filler.Core
{
    /// <summary>Per-device settings saved in PlayerPrefs.</summary>
    public static class LocalSettings
    {
        public static event Action Changed;

        public static bool MicOn
        {
            get => PlayerPrefs.GetInt("filler_mic", 1) == 1;
            set { PlayerPrefs.SetInt("filler_mic", value ? 1 : 0); Changed?.Invoke(); }
        }

        /// <summary>Lantern Night Light: brighter park, no jumpscares. For younger / nervous players.</summary>
        public static bool NightLight
        {
            get => PlayerPrefs.GetInt("filler_nightlight", 0) == 1;
            set { PlayerPrefs.SetInt("filler_nightlight", value ? 1 : 0); Changed?.Invoke(); }
        }

        public static bool SnapTurn
        {
            get => PlayerPrefs.GetInt("filler_snap", 1) == 1;
            set { PlayerPrefs.SetInt("filler_snap", value ? 1 : 0); Changed?.Invoke(); }
        }

        public static float Volume
        {
            get => PlayerPrefs.GetFloat("filler_volume", 0.8f);
            set { PlayerPrefs.SetFloat("filler_volume", Mathf.Clamp01(value)); AudioListener.volume = Volume; Changed?.Invoke(); }
        }

        public static string PlayerName
        {
            get
            {
                var n = PlayerPrefs.GetString("filler_name", "");
                if (string.IsNullOrEmpty(n))
                {
                    n = "LEMUR" + UnityEngine.Random.Range(1000, 9999);
                    PlayerPrefs.SetString("filler_name", n);
                }
                return n;
            }
            set { PlayerPrefs.SetString("filler_name", value); Changed?.Invoke(); }
        }
    }
}
