using System;
using UnityEngine;

namespace RUSH.Players.Animation
{
    public class ArmsAnimationEvents : MonoBehaviour
    {
        public event Action CasingEjected;
        public event Action AmmunitionFilled;
        public event Action ReloadEnded;
        public event Action InspectEnded;
        public event Action ReloadCycleEnded;
        public event Action HeldItemUsed;

        private void OnEjectCasing() => CasingEjected?.Invoke();

        private void OnReloadCycleEnded() => ReloadCycleEnded?.Invoke();

        private void OnAmmunitionFill() => AmmunitionFilled?.Invoke();

        private void OnAnimationEndedReload() => ReloadEnded?.Invoke();

        private void OnAnimationEndedInspect() => InspectEnded?.Invoke();

        private void OnHeldItemUsed() => HeldItemUsed?.Invoke();

        private void OnAnimationEndedHolster()
        {
        }

        private void OnSlideBack()
        {
        }
    }
}
