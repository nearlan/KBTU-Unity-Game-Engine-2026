using RUSH.Players.Animation;
using RUSH.Players.Movement;
using UnityEngine;

namespace RUSH.Items.Definitions
{
    [CreateAssetMenu(menuName = "RUSH/Items/Energy Drink")]
    public sealed class EnergyDrinkDefinition : ItemDefinition
    {
        [SerializeField, Min(1f)] private float multiplier = 1.3f;
        [SerializeField, Min(0f)] private float duration = 30f;
        [SerializeField] private AudioClip drinkClip;

        public float Duration => duration;
        public override bool IsUsable => true;

        public override bool Use(GameObject user)
        {
            if (user == null || !user.TryGetComponent(out PlayerMovement movement))
                return false;

            movement.BoostSprint(multiplier, duration);
            if (drinkClip != null)
                user.GetComponentInChildren<PlayerArms>()?.PlayClip(drinkClip);
            return true;
        }
    }
}
