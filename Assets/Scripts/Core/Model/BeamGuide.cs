using System;

namespace LastLight.Core
{
    /// <summary>
    /// Проводка лучом: 10 с света на судне — дошло; 5 с непрерывной темноты — потеряно;
    /// 30 с — время вышло. Свет стоит 2 топлива/с; при нуле топлива луч гаснет.
    /// Результат фиксируется ровно один раз.
    /// </summary>
    public class BeamGuide
    {
        const float Eps = 1e-3f;

        readonly ResourceState resources;

        public GuideResult Result { get; private set; } = GuideResult.None;
        public float LightTime { get; private set; }
        public float DarkTime { get; private set; }
        public float Elapsed { get; private set; }
        /// <summary>Горел ли луч на последнем тике (ЛКМ зажата и есть топливо).</summary>
        public bool BeamOn { get; private set; }
        /// <summary>Было ли судно освещено на последнем тике.</summary>
        public bool ShipLit { get; private set; }

        public bool IsFinished => Result != GuideResult.None;
        public float Progress => Math.Min(1f, LightTime / Rules.GuideRequiredLight);
        public float TimeLeft => Math.Max(0f, Rules.GuideMaxTime - Elapsed);
        public float DarknessLeft => Math.Max(0f, Rules.GuideDarknessLimit - DarkTime);

        public event Action<GuideResult> Finished;

        public BeamGuide(ResourceState resources)
        {
            this.resources = resources;
        }

        public void Tick(float dt, bool lightHeld, bool shipInBeam)
        {
            if (IsFinished || dt <= 0) return;

            float litFraction = 0f;
            if (lightHeld && resources.Fuel > Eps)
            {
                float need = Rules.BeamFuelPerSecond * dt;
                float spent = resources.SpendFuel(need);
                litFraction = need > 0 ? spent / need : 0f;
                if (resources.Fuel <= Eps) resources.Fuel = 0f;
            }
            BeamOn = litFraction > 0f;
            ShipLit = BeamOn && shipInBeam;

            Elapsed += dt;
            if (ShipLit)
            {
                LightTime += dt * litFraction;
                DarkTime = 0f;
            }
            else
            {
                DarkTime += dt;
            }

            if (LightTime >= Rules.GuideRequiredLight - Eps) Finish(GuideResult.Arrived);
            else if (Elapsed >= Rules.GuideMaxTime - Eps) Finish(GuideResult.TimedOut);
            else if (DarkTime >= Rules.GuideDarknessLimit - Eps) Finish(GuideResult.LostInDarkness);
        }

        void Finish(GuideResult result)
        {
            Result = result;
            BeamOn = false;
            Finished?.Invoke(result);
        }
    }

    /// <summary>Попадание в конус луча: по углу и по дистанции.</summary>
    public static class BeamGeometry
    {
        /// <summary>Наименьшая разница углов в градусах (0–180).</summary>
        public static float AngleDelta(float a, float b)
        {
            float d = (b - a) % 360f;
            if (d < 0) d += 360f;
            return d > 180f ? 360f - d : d;
        }

        public static float AngleTo(float ox, float oy, float x, float y) =>
            (float)(Math.Atan2(y - oy, x - ox) * 180.0 / Math.PI);

        public static bool IsLit(float ox, float oy, float dirDeg, float halfWidthDeg, float range, float x, float y)
        {
            float dx = x - ox, dy = y - oy;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist > range) return false;
            if (dist < 1e-5f) return true;
            return AngleDelta(dirDeg, AngleTo(ox, oy, x, y)) <= halfWidthDeg;
        }
    }
}
