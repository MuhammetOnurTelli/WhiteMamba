namespace Snake3D
{
    public enum WildlifeFaction
    {
        SmallPrey,
        MidPrey,
        HeavyPrey,
        PackPredator,
        AmbushPredator,
        ApexBear,
        PlayerSnake
    }

    public enum InteractionDisposition
    {
        Neutral,
        Hunt,
        Deter,
        Yield,
        FlankWeak
    }

    /// <summary>
    /// Sıfır-tahsisli (zero-alloc) ekoloji fraksiyon matrisi ve boğma/yutma (constriction) kuralları.
    /// Kurt/Puma ayılardan uzak durur, küçük/orta avları avlar; ayı bölgesini korur.
    /// </summary>
    public static class EcologyRules
    {
        public static WildlifeFaction GetFaction(PreyArchetype prey)
        {
            switch (prey)
            {
                case PreyArchetype.Rabbit:
                case PreyArchetype.RiverFrog:
                    return WildlifeFaction.SmallPrey;
                case PreyArchetype.Deer:
                case PreyArchetype.GoldenStag:
                    return WildlifeFaction.MidPrey;
                case PreyArchetype.Boar:
                case PreyArchetype.Ibex:
                    return WildlifeFaction.HeavyPrey;
                default:
                    return WildlifeFaction.SmallPrey;
            }
        }

        public static WildlifeFaction GetFaction(PredatorArchetype pred)
        {
            switch (pred)
            {
                case PredatorArchetype.Wolf:
                    return WildlifeFaction.PackPredator;
                case PredatorArchetype.Cougar:
                    return WildlifeFaction.AmbushPredator;
                case PredatorArchetype.Bear:
                    return WildlifeFaction.ApexBear;
                default:
                    return WildlifeFaction.PackPredator;
            }
        }

        /// <summary>Kurt ve puma küçük/orta avları avlar; puma sırtlarda dağ keçisi de avlayabilir; ayı görmezden gelir.</summary>
        public static bool CanPredatorHuntPrey(PredatorArchetype pred, PreyArchetype prey)
        {
            if (pred == PredatorArchetype.Bear) return false;
            if (pred == PredatorArchetype.Cougar && prey == PreyArchetype.Ibex) return true;
            return prey == PreyArchetype.Rabbit
                || prey == PreyArchetype.RiverFrog
                || prey == PreyArchetype.Deer;
        }

        public static InteractionDisposition GetPredatorVsPredator(PredatorArchetype actor, PredatorArchetype other)
        {
            if (actor == PredatorArchetype.Bear && (other == PredatorArchetype.Wolf || other == PredatorArchetype.Cougar))
                return InteractionDisposition.Deter;
            if ((actor == PredatorArchetype.Wolf || actor == PredatorArchetype.Cougar) && other == PredatorArchetype.Bear)
                return InteractionDisposition.Yield;
            return InteractionDisposition.Neutral;
        }

        public static float GetBearStandoffRadius(PredatorArchetype pred)
        {
            if (pred == PredatorArchetype.Wolf) return 18f;
            if (pred == PredatorArchetype.Cougar) return 20f;
            return 0f;
        }

        public static float GetPlayerAggroMultiplier(
            PredatorArchetype pred,
            int snakeLength,
            float snakeHunger,
            float snakeStamina,
            bool playerConstricting)
        {
            if (pred == PredatorArchetype.Wolf)
            {
                bool weak = snakeLength < 14 || snakeHunger < 0.45f || snakeStamina < 0.35f;
                return (weak || playerConstricting) ? 1.28f : 1.0f;
            }
            if (pred == PredatorArchetype.Cougar)
                return playerConstricting ? 1.24f : 1.0f;
            return 1.0f;
        }

        /// <summary>Canlı orta/büyük avlar (Geyik, Yaban Domuzu, Altın Geyik) boğma/sıkma döngüsü gerektirir.</summary>
        public static bool RequiresConstriction(PreyArchetype prey, bool isDowned)
        {
            if (isDowned) return false;
            if (prey == PreyArchetype.Rabbit || prey == PreyArchetype.RiverFrog) return false;
            return true;
        }

        public static float GetConstrictionDuration(PreyArchetype prey)
        {
            switch (prey)
            {
                case PreyArchetype.Deer:
                    return 1.35f;
                case PreyArchetype.GoldenStag:
                    return 1.65f;
                case PreyArchetype.Ibex:
                    return 1.72f;
                case PreyArchetype.Boar:
                    return 1.90f;
                default:
                    return 1.20f;
            }
        }

        /// <summary>Sindirim şişkinliği (bolus) yoğunluğu.</summary>
        public static float GetBolusStrength(PreyArchetype prey)
        {
            switch (prey)
            {
                case PreyArchetype.Rabbit:
                    return 0.44f;
                case PreyArchetype.RiverFrog:
                    return 0.42f;
                case PreyArchetype.Deer:
                    return 0.74f;
                case PreyArchetype.GoldenStag:
                    return 0.92f;
                case PreyArchetype.Ibex:
                    return 0.84f;
                case PreyArchetype.Boar:
                    return 0.96f;
                default:
                    return 0.45f;
            }
        }
    }
}
