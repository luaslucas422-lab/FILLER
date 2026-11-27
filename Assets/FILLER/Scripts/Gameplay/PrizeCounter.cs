#if PHOTON_UNITY_NETWORKING
using UnityEngine;

namespace Filler.Gameplay
{
    /// <summary>
    /// The Prize Counter bin (LOOT RUN's drop-off). Any prize you own that sits in this box and isn't
    /// in your hand turns into tickets for the team pot.
    /// </summary>
    public class PrizeCounter : MonoBehaviour
    {
        public Vector3 size = new(1.4f, 1f, 1.4f);
        public TextMesh potLabel;

        void Update()
        {
            var b = new Bounds(transform.position, size);
            foreach (var item in LootItem.All)
            {
                if (item.Deposited || item.Held || item.isKeycard || !item.photonView.IsMine) continue;
                if (b.Contains(item.transform.position)) item.Deposit();
            }
            if (potLabel && Modes.RoundManager.Instance)
                potLabel.text = "PRIZE COUNTER\n" + Modes.RoundManager.Instance.Pot + " TICKETS";
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(transform.position, size);
        }
    }
}
#endif
