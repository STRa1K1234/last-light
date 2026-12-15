using System;

namespace LastLight.Core
{
    /// <summary>Топливо, гавань и счётчики итога. Значения всегда в пределах 0–100.</summary>
    [Serializable]
    public class ResourceState
    {
        public float Fuel = Rules.StartFuel;
        public float Harbor = Rules.StartHarbor;
        public int RescuedVessels;   // человеческие суда, дошедшие до гавани (порог исхода)
        public int RescuedPeople;    // груз «Люди» — для отчётов
        public int Incidents;        // сработавшие инциденты подражателей
        public int LostVessels;      // отказ, туман или потеря в темноте

        public void AddFuel(float amount) => Fuel = Clamp(Fuel + amount);
        public void AddHarbor(float amount) => Harbor = Clamp(Harbor + amount);

        /// <summary>Списывает топливо, но не ниже нуля. Возвращает реально списанное.</summary>
        public float SpendFuel(float amount)
        {
            if (amount <= 0) return 0;
            float spent = Math.Min(amount, Fuel);
            Fuel = Clamp(Fuel - spent);
            return spent;
        }

        public bool CanAfford(CheckType type) => Fuel >= Rules.CheckFuelCost(type);
        public bool CanStartGuide => Fuel >= Rules.GuideMinFuel;

        public void ApplyPrep(PrepChoice choice)
        {
            if (choice == PrepChoice.Refuel) AddFuel(Rules.RefuelAmount);
            else AddHarbor(Rules.FortifyAmount);
        }

        public ResourceState Clone() => (ResourceState)MemberwiseClone();

        static float Clamp(float v) => v < 0 ? 0 : v > 100 ? 100 : v;
    }
}
