namespace AbyssFirstPersonController
{
    using UnityEngine;

    public readonly struct DamageInfo
    {
        public readonly float amount;
        public readonly Vector3 sourcePosition;
        public readonly HitImpact impact;

        public DamageInfo(float amount, Vector3 sourcePosition, HitImpact impact = HitImpact.None)
        {
            this.amount = amount;
            this.sourcePosition = sourcePosition;
            this.impact = impact;
        }
    }
}