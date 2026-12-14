using RUSH.Core.Combat;

namespace RUSH.Core.Interfaces
{
    public interface IDamageable
    {
        bool IsDead { get; }

        void TakeDamage(DamageInfo damage);
    }
}
