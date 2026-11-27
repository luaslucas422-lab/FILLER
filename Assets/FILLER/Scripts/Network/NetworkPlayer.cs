#if PHOTON_UNITY_NETWORKING
using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Filler.Core;
using Filler.Gameplay;
using Filler.Movement;

namespace Filler.Network
{
    /// <summary>
    /// The lemur everyone else sees. The owner copies their VR rig into it; other clients smooth toward
    /// the received poses. Lives in Resources/NetworkLemur (built by FILLER &gt; Build Greybox Park).
    /// </summary>
    public class NetworkPlayer : MonoBehaviourPun, IPunObservable
    {
        public static readonly List<NetworkPlayer> All = new();
        public static NetworkPlayer LocalPlayer { get; private set; }

        public Transform head, leftHand, rightHand, body;
        public Light handLight;
        public TextMesh nameTag;
        public Transform hatAnchor;
        public Renderer[] furRenderers;
        public GameObject monsterLook;   // Filler costume shown in BE FILLER mode
        public GameObject lemurLook;     // normal lemur parts

        public Player Owner => photonView.Owner;
        public int Actor => Owner != null ? Owner.ActorNumber : -1;
        public bool IsCaught => GetBool(Props.Caught);
        public bool IsMonster => GetBool(Props.Monster);
        public bool IsEscaped => GetBool(Props.Escaped);
        public bool IsFinished => GetBool(Props.Finished);
        public bool LightOn => GetBool(Props.Light);
        public bool CanBeHunted => !IsCaught && !IsMonster && !IsEscaped;

        Vector3 hp, lp, rp;
        Quaternion hr = Quaternion.identity, lr = Quaternion.identity, rr = Quaternion.identity;
        string shownHat = null, shownSkin = null;
        bool shownMonster;
        MaterialPropertyBlock mpb;

        public static NetworkPlayer Find(int actor)
        {
            foreach (var p in All) if (p.Actor == actor) return p;
            return null;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            mpb = new MaterialPropertyBlock();
            hp = head.position; lp = leftHand.position; rp = rightHand.position;
            if (photonView.IsMine)
            {
                LocalPlayer = this;
                // you never see your own avatar - you have your VR hands instead
                foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                if (handLight) handLight.enabled = false;
                var src = GetComponentInChildren<AudioSource>();
                if (src) src.mute = true;
            }
            if (nameTag && Owner != null) nameTag.text = Owner.NickName;
            RefreshLook(true);
        }

        bool GetBool(string key) => Owner != null && Owner.CustomProperties.TryGetValue(key, out var v) && v is bool b && b;
        string GetString(string key) => Owner != null && Owner.CustomProperties.TryGetValue(key, out var v) && v is string s ? s : "";

        void LateUpdate()
        {
            if (photonView.IsMine)
            {
                var rig = LocalRig.Instance;
                if (!rig) return;
                head.SetPositionAndRotation(rig.head.position, rig.head.rotation);
                leftHand.SetPositionAndRotation(rig.leftHand.position, rig.leftHand.rotation);
                rightHand.SetPositionAndRotation(rig.rightHand.position, rig.rightHand.rotation);
            }
            else
            {
                float t = 1f - Mathf.Exp(-18f * Time.deltaTime);
                bool snap = (hp - head.position).sqrMagnitude > 25f;
                head.position = snap ? hp : Vector3.Lerp(head.position, hp, t);
                leftHand.position = snap ? lp : Vector3.Lerp(leftHand.position, lp, t);
                rightHand.position = snap ? rp : Vector3.Lerp(rightHand.position, rp, t);
                head.rotation = Quaternion.Slerp(head.rotation, hr, t);
                leftHand.rotation = Quaternion.Slerp(leftHand.rotation, lr, t);
                rightHand.rotation = Quaternion.Slerp(rightHand.rotation, rr, t);
                if (handLight) handLight.enabled = LightOn;

                if (nameTag && Camera.main)
                {
                    nameTag.transform.position = head.position + Vector3.up * 0.35f;
                    nameTag.transform.rotation = Quaternion.LookRotation(nameTag.transform.position - Camera.main.transform.position);
                    nameTag.gameObject.SetActive(!IsCaught);
                }
            }

            if (body)
            {
                body.position = head.position + Vector3.down * 0.42f;
                body.rotation = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
            }

            RefreshLook(false);
        }

        void RefreshLook(bool force)
        {
            string hat = GetString(Props.Hat), skin = GetString(Props.Skin);
            bool monster = IsMonster;
            if (!force && hat == shownHat && skin == shownSkin && monster == shownMonster) return;
            shownHat = hat; shownSkin = skin; shownMonster = monster;

            if (monsterLook) monsterLook.SetActive(monster);
            if (lemurLook) lemurLook.SetActive(!monster);
            if (hatAnchor) CosmeticVisuals.ShowHat(hatAnchor, monster ? "" : hat);

            Color fur = CosmeticCatalog.SkinColor(skin);
            if (furRenderers != null && mpb != null)
                foreach (var r in furRenderers)
                {
                    if (!r) continue;
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_BaseColor", fur);
                    r.SetPropertyBlock(mpb);
                }

            // hidden again for the local player
            if (photonView.IsMine)
                foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
        {
            if (stream.IsWriting)
            {
                stream.SendNext(head.position); stream.SendNext(head.rotation);
                stream.SendNext(leftHand.position); stream.SendNext(leftHand.rotation);
                stream.SendNext(rightHand.position); stream.SendNext(rightHand.rotation);
            }
            else
            {
                hp = (Vector3)stream.ReceiveNext(); hr = (Quaternion)stream.ReceiveNext();
                lp = (Vector3)stream.ReceiveNext(); lr = (Quaternion)stream.ReceiveNext();
                rp = (Vector3)stream.ReceiveNext(); rr = (Quaternion)stream.ReceiveNext();
            }
        }

        /// <summary>Closest distance from a point to this lemur's head, body or hands.</summary>
        public float DistanceTo(Vector3 p)
        {
            float d = Vector3.Distance(p, head.position);
            if (body) d = Mathf.Min(d, Vector3.Distance(p, body.position));
            d = Mathf.Min(d, Vector3.Distance(p, leftHand.position));
            d = Mathf.Min(d, Vector3.Distance(p, rightHand.position));
            return d;
        }
    }
}
#endif
