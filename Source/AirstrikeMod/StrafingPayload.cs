using Verse;

namespace AirstrikeMod
{
    /// <summary>Per-launch strafing data carried from the comp through ArrivalAction_BombMap to the skyfaller, keeping those fields off the bombing/precision paths.</summary>
    public class StrafingPayload
    {
        public ThingDef projectileDef;
        public int leadCells;
        public ThingDef ammoDef;
        public int ammoCount;
        public SoundDef fireSound;
        public int bulletsPerRound = 1;
        public int spreadCells;
        public int fireOriginOffset = 3;
        public int runWidth = 1;
    }
}
