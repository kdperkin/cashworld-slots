using System.Collections.Generic;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Placeholder. The character prefabs were copied from Galaxy Raid, where this script drives the fish.
    /// CashWorld Slots only uses the models, so this keeps the same script ID (the prefabs load cleanly)
    /// without bringing in any Galaxy Raid game logic. The shared GalaxyFx helper asks for the live fish;
    /// slots has none, so the list stays empty.
    /// </summary>
    public class FishCreature : MonoBehaviour
    {
        public static readonly List<FishCreature> Active = new List<FishCreature>();
        public bool IsDead => true;
    }
}
