namespace LastLight.Core
{
    /// <summary>Все числа правил из презентации в одном месте.</summary>
    public static class Rules
    {
        public const float StartFuel = 100f;
        public const float StartHarbor = 100f;
        public const float MaxFuel = 100f;
        public const float MaxHarbor = 100f;

        public const float DecisionTime = 150f;
        public const int ChecksPerContact = 2;

        public const float RegistryDuration = 10f;
        public const float LampDuration = 10f;
        public const float InspectionDuration = 5f;
        public const float InspectionFuelCost = 5f;

        public const float GuideMinFuel = 20f;
        public const float BeamFuelPerSecond = 2f;
        public const float GuideMaxTime = 30f;
        public const float GuideRequiredLight = 10f;
        public const float GuideDarknessLimit = 5f;

        public const float RefuelAmount = 50f;
        public const float FortifyAmount = 20f;
        public const float CargoFuel = 30f;
        public const float CargoMaterials = 15f;
        public const float MimicDamage = 40f;

        public const int EvacuationThreshold = 4;
        public const int Nights = 3;
        public const int VesselsPerNight = 3;

        public static float CheckDuration(CheckType type)
        {
            switch (type)
            {
                case CheckType.Registry: return RegistryDuration;
                case CheckType.Lamp: return LampDuration;
                default: return InspectionDuration;
            }
        }

        public static float CheckFuelCost(CheckType type)
        {
            return type == CheckType.Inspection ? InspectionFuelCost : 0f;
        }
    }
}
