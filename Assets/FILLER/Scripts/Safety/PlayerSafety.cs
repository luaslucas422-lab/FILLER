#if PHOTON_UNITY_NETWORKING
using System;
using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Networking;
using Filler.Network;

namespace Filler.Safety
{
    /// <summary>
    /// Mute and report other players (wrist menu SAFETY page).
    /// Mute is local and instant. Report also mutes, saves a log on the device, and - if you fill in
    /// <see cref="reportWebhookUrl"/> - posts it to your moderation endpoint.
    /// </summary>
    public class PlayerSafety : MonoBehaviour
    {
        public static PlayerSafety Instance { get; private set; }

        [Tooltip("Optional. Your own moderation server URL that accepts a JSON POST. " +
                 "Don't ship a Discord webhook in a public build - anyone can extract it. Use a small server in front.")]
        public string reportWebhookUrl = "";

        static readonly HashSet<string> muted = new();

        void Awake() => Instance = this;

        public static bool IsMuted(NetworkPlayer p) => p && p.Owner != null && muted.Contains(p.Owner.UserId ?? p.Owner.ActorNumber.ToString());

        public static void ToggleMute(NetworkPlayer p)
        {
            if (!p || p.Owner == null) return;
            string id = p.Owner.UserId ?? p.Owner.ActorNumber.ToString();
            if (!muted.Remove(id)) muted.Add(id);
            Apply(p);
        }

        static void Apply(NetworkPlayer p)
        {
            bool m = IsMuted(p);
            foreach (var src in p.GetComponentsInChildren<AudioSource>(true)) src.mute = m || p.photonView.IsMine;
        }

        void Update()
        {
            // re-apply to voice speakers that spawn late
            foreach (var p in NetworkPlayer.All) if (IsMuted(p)) Apply(p);
        }

        public static void Report(NetworkPlayer p, string reason)
        {
            if (!p || p.Owner == null) return;
            if (!IsMuted(p)) ToggleMute(p);

            string entry = $"{DateTime.UtcNow:u} | room {PhotonNetwork.CurrentRoom?.Name} | {p.Owner.NickName} ({p.Owner.UserId}) | {reason} | by {PhotonNetwork.LocalPlayer.NickName}";
            string log = PlayerPrefs.GetString("filler_reports", "");
            PlayerPrefs.SetString("filler_reports", (log + "\n" + entry).Trim());
            PlayerPrefs.Save();
            Debug.Log("[FILLER REPORT] " + entry);

            if (Instance && !string.IsNullOrEmpty(Instance.reportWebhookUrl))
                Instance.StartCoroutine(Instance.Post(entry));
        }

        IEnumerator Post(string entry)
        {
            string json = "{\"content\":\"" + entry.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"}";
            using var req = new UnityWebRequest(reportWebhookUrl, "POST");
            req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            yield return req.SendWebRequest();
        }
    }
}
#endif
