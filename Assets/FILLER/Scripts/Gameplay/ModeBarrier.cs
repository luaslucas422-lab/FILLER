#if PHOTON_UNITY_NETWORKING
using UnityEngine;
using Filler.Core;

namespace Filler.Gameplay
{
    /// <summary>A shutter that drops down while certain modes are playing (locks the front gate in ESCAPE RUN and BE FILLER).</summary>
    public class ModeBarrier : MonoBehaviour
    {
        public GameModeId[] closedDuring = { GameModeId.EscapeRun, GameModeId.PlayAsMonster };
        public float raiseHeight = 5f;
        public float speed = 3f;
        Vector3 down;

        void Start() => down = transform.localPosition;

        void Update()
        {
            bool closed = false;
            foreach (var m in closedDuring) if (Modes.RoundManager.IsPlaying(m)) closed = true;
            Vector3 target = closed ? down : down + Vector3.up * raiseHeight;
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, target, speed * Time.deltaTime);
        }
    }
}
#endif
