using UnityEngine;

namespace Filler.Gameplay
{
    /// <summary>Big message that floats in front of your face for a few seconds ("YOU WERE CAUGHT", "+40 TICKETS").</summary>
    public class Toast : MonoBehaviour
    {
        public static Toast Instance { get; private set; }
        public TextMesh text;
        float hideAt;

        void Awake()
        {
            Instance = this;
            if (text) text.text = "";
        }

        public static void Show(string message, float seconds = 3f)
        {
            if (!Instance || !Instance.text) { Debug.Log("[FILLER] " + message); return; }
            Instance.text.text = message;
            Instance.hideAt = Time.time + seconds;
        }

        void Update()
        {
            if (text && text.text.Length > 0 && Time.time > hideAt) text.text = "";
        }
    }
}
