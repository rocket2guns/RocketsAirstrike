using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;
using Verse.Sound;

namespace AirstrikeMod
{
    public class ITab_Vehicle_Paradrop : ITab
    {
        private const float TOP_PADDING = 30f;
        private const float ROW_HEIGHT = 28f;
        private const float CHECK_SIZE = 20f;
        private const float CHECK_COLUMN_WIDTH = 28f;
        private const float HEADER_HEIGHT = 26f;
        private const float BUTTON_HEIGHT = 24f;
        private const float BUTTON_GAP = 6f;

        private Vector2 scrollPosition;
        private float scrollViewHeight;

        private readonly Dictionary<VehicleRoleHandler, SeatLabel> seatLabels = new();
        private LanguageKey labelLanguage;
        private VehiclePawn labelVehicle;

        public ITab_Vehicle_Paradrop()
        {
            size = new Vector2(340f, 420f);
            labelKey = "ROCKET_TabParadrop";
        }

        private CompAirstrikeParadrop FindComp()
        {
            if (SelPawn is not VehiclePawn vehicle) return null;
            var comps = vehicle.AllComps;
            for (var i = 0; i < comps.Count; i++)
                if (comps[i] is CompAirstrikeParadrop comp)
                    return comp;
            return null;
        }

        public override bool IsVisible => FindComp() != null;

        protected override void FillTab()
        {
            var comp = FindComp();
            if (comp == null) return;
            comp.PruneJumpers();
            ResetLabels(comp.Vehicle);

            using var textBlock = new TextBlock(GameFont.Small);

            var outer = new Rect(0f, TOP_PADDING, size.x, size.y - TOP_PADDING).ContractedBy(10f);
            Widgets.BeginGroup(outer);

            var curY = 0f;
            DrawSelectionButtons(ref curY, outer.width, comp);
            Widgets.ListSeparator(ref curY, outer.width, "ROCKET_TabParadrop_Header".Translate());

            var outRect = new Rect(0f, curY, outer.width, outer.height - curY);
            var viewRect = new Rect(0f, 0f, outer.width - 16f, scrollViewHeight);
            Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect, true);

            var rowY = 0f;
            var handlers = comp.Vehicle.handlers;
            for (var h = 0; h < handlers.Count; h++)
            {
                var handler = handlers[h];
                var seated = handler.thingOwner;
                DrawSeatHeader(ref rowY, viewRect.width, handler, seated.Count);
                for (var i = 0; i < seated.Count; i++)
                    DrawPawnRow(ref rowY, viewRect.width, comp, handler, seated[i]);
            }

            if (Event.current.type is EventType.Layout)
                scrollViewHeight = rowY + 4f;

            Widgets.EndScrollView();
            Widgets.EndGroup();
        }

        private static void DrawSelectionButtons(ref float curY, float width, CompAirstrikeParadrop comp)
        {
            var buttonWidth = (width - BUTTON_GAP) * 0.5f;
            if (Widgets.ButtonText(new Rect(0f, curY, buttonWidth, BUTTON_HEIGHT), "ROCKET_TabParadrop_All".Translate()))
                comp.SetAllJumpers(true);
            if (Widgets.ButtonText(new Rect(buttonWidth + BUTTON_GAP, curY, buttonWidth, BUTTON_HEIGHT),
                    "ROCKET_TabParadrop_None".Translate()))
                comp.SetAllJumpers(false);
            curY += BUTTON_HEIGHT + BUTTON_GAP;
        }

        private void DrawSeatHeader(ref float y, float width, VehicleRoleHandler handler, int seatedCount)
        {
            var rect = new Rect(0f, y, width, HEADER_HEIGHT);
            using (new TextBlock(GameFont.Small, TextAnchor.MiddleLeft))
            {
                GUI.color = new Color(0.65f, 0.65f, 0.65f, 1f);
                Widgets.Label(rect, SeatText(handler, seatedCount));
                GUI.color = Color.white;
            }
            y += HEADER_HEIGHT;
        }

        private static void DrawPawnRow(ref float y, float width, CompAirstrikeParadrop comp,
            VehicleRoleHandler handler, Pawn pawn)
        {
            var rect = new Rect(0f, y, width, ROW_HEIGHT);
            var canJump = CompAirstrikeParadrop.CanJump(handler, pawn);
            var jumping = canJump && comp.IsJumper(pawn);

            if (jumping)
            {
                GUI.color = new Color(0.3f, 0.5f, 0.3f, 0.35f);
                GUI.DrawTexture(rect, TexUI.HighlightTex);
                GUI.color = Color.white;
            }
            else if (canJump && Mouse.IsOver(rect))
            {
                GUI.DrawTexture(rect, TexUI.HighlightTex);
            }

            Widgets.CheckboxDraw(rect.x + (CHECK_COLUMN_WIDTH - CHECK_SIZE) * 0.5f,
                rect.y + (ROW_HEIGHT - CHECK_SIZE) * 0.5f, jumping, !canJump, CHECK_SIZE);

            var labelX = CHECK_COLUMN_WIDTH + 6f;
            var labelRect = new Rect(labelX, y, width - labelX - 4f, ROW_HEIGHT);
            using (new TextBlock(TextAnchor.MiddleLeft))
            {
                GUI.color = canJump ? Color.white : new Color(0.7f, 0.7f, 0.7f, 0.6f);
                Widgets.Label(labelRect, pawn.LabelShortCap);
                GUI.color = Color.white;
            }

            if (!canJump)
            {
                TooltipHandler.TipRegion(rect, handler.RequiredForMovement
                    ? "ROCKET_ParadropPilotTip".Translate()
                    : "ROCKET_ParadropDownedTip".Translate());
            }
            else if (Widgets.ButtonInvisible(rect))
            {
                (jumping ? SoundDefOf.Checkbox_TurnedOff : SoundDefOf.Checkbox_TurnedOn).PlayOneShotOnCamera();
                comp.SetJumper(pawn, !jumping);
            }
            y += ROW_HEIGHT;
        }

        private void ResetLabels(VehiclePawn vehicle)
        {
            var language = LanguageKey.Current;
            if (vehicle == labelVehicle && language.Equals(labelLanguage)) return;
            labelVehicle = vehicle;
            labelLanguage = language;
            seatLabels.Clear();
        }

        private string SeatText(VehicleRoleHandler handler, int seatedCount)
        {
            if (seatLabels.TryGetValue(handler, out var cached) && cached.count == seatedCount)
                return cached.text;
            var label = handler.role.label.CapitalizeFirst();
            var size = label.Length + 24;
            var sb = new SpanBuilder(size <= CharBuffer._256 ? stackalloc char[CharBuffer._256] : new char[size]);
            sb.Append(label);
            sb.Append(" (");
            sb.Append(seatedCount);
            sb.Append('/');
            sb.Append(handler.role.Slots);
            sb.Append(')');
            var text = sb.ToString();
            seatLabels[handler] = new SeatLabel { count = seatedCount, text = text };
            return text;
        }

        private struct SeatLabel
        {
            public int count;
            public string text;
        }
    }
}
