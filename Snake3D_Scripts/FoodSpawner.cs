using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Eski GameManager/FoodSpawner giriş noktasını korur; arka planda havuzlanmış
    /// PreySpawner yaban hayatı av sistemini yönetir.
    /// </summary>
    public class FoodSpawner : MonoBehaviour
    {
        private PreySpawner preySpawner;

        public IReadOnlyList<PreyAI> ActivePrey
        {
            get { return preySpawner != null ? preySpawner.ActivePrey : System.Array.Empty<PreyAI>(); }
        }

        public Vector3 NearestFoodPosition
        {
            get { return preySpawner != null ? preySpawner.NearestPreyPosition : Vector3.zero; }
        }

        public PreyAI GoldenPrey
        {
            get { return preySpawner != null ? preySpawner.GoldenPrey : null; }
        }

        public PreySpawner Spawner { get { return preySpawner; } }

        public void Init(
            ArenaBuilder arenaRef,
            SnakeController snakeRef,
            Action<Vector3> onDust = null,
            Action<Vector3, bool> onScent = null,
            Action onAlert = null,
            Action<Vector3> onLeafBurst = null,
            GameObject rabbitPrefab = null,
            GameObject deerPrefab = null,
            GameObject boarPrefab = null,
            GameObject goldenStagPrefab = null,
            Action<Vector3> onWaterRipple = null,
            GameObject frogPrefab = null,
            Action<Vector3> onVenomScent = null,
            Action<Vector3> onInjuryDrop = null,
            GameObject ibexPrefab = null,
            Action<Vector3> onThermalPrint = null,
            Action<Vector3, bool> onVibration = null)
        {
            preySpawner = GetComponent<PreySpawner>();
            if (preySpawner == null) preySpawner = gameObject.AddComponent<PreySpawner>();
            preySpawner.Init(arenaRef, snakeRef, onDust, onScent, onAlert, onLeafBurst, rabbitPrefab, deerPrefab, boarPrefab, goldenStagPrefab, onWaterRipple, frogPrefab, onVenomScent, onInjuryDrop, ibexPrefab, onThermalPrint, onVibration);
        }

        public void SpawnMigrationWave(Vector3 start, Vector3 end)
        {
            if (preySpawner != null) preySpawner.SpawnMigrationWave(start, end);
        }

        public void ResetFood()
        {
            if (preySpawner != null) preySpawner.ResetWildlife();
        }

        public void TickHunt(
            float dt,
            float strikeCaptureBonus,
            out PreySpawner.CaptureResult capture,
            bool playerBusy = false,
            IReadOnlyList<PredatorAI> predators = null,
            float stealthDetectMult = 1f,
            bool isNight = false,
            bool snakeInWater = false,
            float thermalAmount = 0f,
            bool venomStyle = false)
        {
            if (preySpawner != null)
            {
                preySpawner.Tick(dt, strikeCaptureBonus, out capture, playerBusy, predators, stealthDetectMult, isNight, snakeInWater, thermalAmount, venomStyle);
                return;
            }
            capture = default(PreySpawner.CaptureResult);
        }
    }
}
