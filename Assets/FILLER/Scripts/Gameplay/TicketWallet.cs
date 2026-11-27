using System;
using System.Collections.Generic;
using UnityEngine;

namespace Filler.Gameplay
{
    /// <summary>
    /// Tickets you earn from rounds, spent on cosmetics. Saved on the device with PlayerPrefs.
    /// NOTE: for a real release move this to a server (e.g. PlayFab) so it can't be edited.
    /// </summary>
    public static class TicketWallet
    {
        public static event Action Changed;

        public static int Tickets
        {
            get => PlayerPrefs.GetInt("filler_tickets", 50);
            private set { PlayerPrefs.SetInt("filler_tickets", Mathf.Max(0, value)); PlayerPrefs.Save(); Changed?.Invoke(); }
        }

        public static void Add(int amount) { if (amount > 0) Tickets += amount; }

        public static bool TrySpend(int amount)
        {
            if (Tickets < amount) return false;
            Tickets -= amount;
            return true;
        }

        static HashSet<string> Owned()
        {
            var set = new HashSet<string>(PlayerPrefs.GetString("filler_owned", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            set.Add("skin_ash"); // default skin
            return set;
        }

        public static bool IsOwned(string id) => Owned().Contains(id);

        public static void Unlock(string id)
        {
            var set = Owned();
            set.Add(id);
            PlayerPrefs.SetString("filler_owned", string.Join(",", set));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static string EquippedHat
        {
            get => PlayerPrefs.GetString("filler_hat", "");
            set { PlayerPrefs.SetString("filler_hat", value); Changed?.Invoke(); }
        }

        public static string EquippedSkin
        {
            get => PlayerPrefs.GetString("filler_skin", "skin_ash");
            set { PlayerPrefs.SetString("filler_skin", value); Changed?.Invoke(); }
        }
    }
}
