using HarmonyLib;
using RimWorld;
using Verse;

namespace AirstrikeMod.Patches
{
    [HarmonyPatch(typeof(Targeter), nameof(Targeter.TargeterOnGUI))]
    public static class Targeter_TargeterOnGUI_Patch
    {
        public static void Postfix() => CursorLabel.Draw();
    }

    [HarmonyPatch(typeof(Vehicles.LandingTargeter), nameof(Vehicles.LandingTargeter.TargeterOnGUI))]
    public static class LandingTargeter_TargeterOnGUI_Patch
    {
        public static void Postfix()
        {
            CursorLabel.Draw();
            // Null icon → text-only attachment, stacks below VF's arrow already drawn this frame.
            if (!string.IsNullOrEmpty(CompAirstrikeLocalFlight.PendingMouseLabel))
                GenUI.DrawMouseAttachment(null, CompAirstrikeLocalFlight.PendingMouseLabel);
        }
    }
}
