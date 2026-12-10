namespace AbyssFirstPersonController
{
    public static class WeaponTypeExtensions
    {
        public static MasteryType ToMasteryType(this WeaponType weapon)
        {
            switch (weapon)
            {
                case WeaponType.Sword: return MasteryType.Sword;
                case WeaponType.Bow: return MasteryType.Bow;
                default: return MasteryType.None;
            }
        }
    }
}