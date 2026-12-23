using System;
using UnityEngine;

namespace RUSH.Weapons.Attachments
{
    [DisallowMultipleComponent]
    public sealed class AttachmentView : MonoBehaviour
    {
        [SerializeField] private GameObject[] heldParts = Array.Empty<GameObject>();
        [SerializeField] private GameObject[] aimingParts = Array.Empty<GameObject>();
        [SerializeField] private Renderer lens;
        [SerializeField] private Material clearLens;

        private Material solidLens;
        private bool isAiming;

        public void SetHeld(bool held)
        {
            foreach (GameObject part in heldParts)
                part.SetActive(held);

            if (!held)
                SetAiming(false);
        }

        public void SetAiming(bool aiming)
        {
            if (aiming == isAiming)
                return;

            isAiming = aiming;
            foreach (GameObject part in aimingParts)
                part.SetActive(aiming);

            if (lens == null)
                return;

            if (solidLens == null)
                solidLens = lens.sharedMaterial;
            lens.sharedMaterial = aiming ? clearLens : solidLens;
        }
    }
}
