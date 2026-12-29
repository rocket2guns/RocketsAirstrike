using RimWorld;
using Vehicles;
using Verse;

namespace AirstrikeMod
{
    /// <summary>True while the pawn pilots a vehicle marked in-sortie; drives RocketsAirstrike_TimeFlown through RecordsTickInterval, pumped by SortieTimeComponent because pawns inside a VehiclePawn do not tick.</summary>
    public class RecordWorker_OnSortie : RecordWorker
    {
        public override bool ShouldMeasureTimeNow(Pawn pawn)
        {
            foreach (var vehicle in BombingSpeedManager.Active)
            {
                if (vehicle.PawnsByHandlingType[HandlingType.Movement].Contains(pawn))
                    return true;
            }
            return false;
        }
    }
}
