using System.Collections.Generic;
using Vehicles;
using Verse;

namespace AirstrikeMod
{
    /// <summary>Vehicles currently flying a sortie, with their pre-launch rotation; owned and saved by SortieTimeComponent.</summary>
    public static class BombingSpeedManager
    {
        private static readonly Dictionary<VehiclePawn, Rot4> ActiveSorties = new();
        private static List<VehiclePawn> _savedVehicles;
        private static List<Rot4> _savedRotations;

        internal static Dictionary<VehiclePawn, Rot4>.KeyCollection Active => ActiveSorties.Keys;

        public static void MarkFast(VehiclePawn vehicle, Rot4 originalRotation)
        {
            if (vehicle != null) ActiveSorties[vehicle] = originalRotation;
        }

        public static bool IsFast(VehiclePawn vehicle)
        {
            return vehicle != null && ActiveSorties.ContainsKey(vehicle);
        }

        public static bool TryGetOriginalRotation(VehiclePawn vehicle, out Rot4 rot)
        {
            if (vehicle != null) return ActiveSorties.TryGetValue(vehicle, out rot);
            rot = default;
            return false;
        }

        public static void UnmarkFast(VehiclePawn vehicle)
        {
            if (vehicle != null) ActiveSorties.Remove(vehicle);
        }

        internal static void Reset()
        {
            ActiveSorties.Clear();
            _savedVehicles = null;
            _savedRotations = null;
        }

        internal static void ExposeData()
        {
            if (Scribe.mode is LoadSaveMode.Saving)
            {
                _savedVehicles = new List<VehiclePawn>(ActiveSorties.Count);
                _savedRotations = new List<Rot4>(ActiveSorties.Count);
                foreach (var pair in ActiveSorties)
                {
                    if (pair.Key.Destroyed) continue;
                    _savedVehicles.Add(pair.Key);
                    _savedRotations.Add(pair.Value);
                }
            }

            Scribe_Collections.Look(ref _savedVehicles, "sortieVehicles", LookMode.Reference);
            Scribe_Collections.Look(ref _savedRotations, "sortieRotations", LookMode.Value);

            if (Scribe.mode is LoadSaveMode.PostLoadInit)
            {
                ActiveSorties.Clear();
                if (_savedVehicles != null && _savedRotations != null)
                {
                    var count = _savedVehicles.Count < _savedRotations.Count
                        ? _savedVehicles.Count
                        : _savedRotations.Count;
                    for (var i = 0; i < count; i++)
                        if (_savedVehicles[i] != null)
                            ActiveSorties[_savedVehicles[i]] = _savedRotations[i];
                }
            }

            if (Scribe.mode is LoadSaveMode.Saving or LoadSaveMode.PostLoadInit)
            {
                _savedVehicles = null;
                _savedRotations = null;
            }
        }

        /// <summary>Drops a vehicle destroyed mid-sortie, which never reaches FinalizeLanding.</summary>
        internal static void PruneDestroyed()
        {
            VehiclePawn stale = null;
            foreach (var vehicle in ActiveSorties.Keys)
            {
                if (!vehicle.Destroyed) continue;
                stale = vehicle;
                break;
            }
            if (stale != null) ActiveSorties.Remove(stale);
        }
    }
}
