namespace AbyssFirstPersonController
{
    using System;

    public interface IEnemyAttacker
    {
        event Action KilledTarget;
        event Action AttackStarted;
        event Action Stunned;

        void ScaleDamage(float multiplier);
    }
}