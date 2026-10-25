using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PMC
{
    public class CompProperties_UnitColors : CompProperties
    {
        /// <summary>Overlay drawn over the building with an additive glow, tinted the company's color.</summary>
        public string glowTexPath;

        /// <summary>How much more saturated the glow is than the (muted, uniform-dye) company color.</summary>
        public float glowSaturationFactor = 1.8f;

        /// <summary>Ticks for one slow pulse of the glow, and the dimmest point of the pulse (1 = no pulse).</summary>
        public int glowPulseTicks = 180;
        public float glowMinBrightness = 0.6f;

        /// <summary>
        /// Optional untinted layer drawn over the glow so the star cores burn white while the halo keeps the company
        /// color (made from the glow art with tools/scale-texture.ps1 -AlphaPower), and how strong it is.
        /// </summary>
        public string glowCoreTexPath;
        public float glowCoreStrength = 1f;

        public CompProperties_UnitColors()
        {
            compClass = typeof(CompUnitColors);
        }
    }

    [StaticConstructorOnStartup]
    public static class UnitColorsTextures
    {
        public static readonly Texture2D RequestBoard = ContentFinder<Texture2D>.Get("UI/Icons/Rituals/BestowCeremony");
    }

    /// <summary>The unit colors: where the unit asks HQ for a promotion board. Its lights glow in the company's color.</summary>
    [StaticConstructorOnStartup]   // GlowPropertyBlock is a Unity object, so it must be created on the main thread
    public class CompUnitColors : ThingComp
    {
        private static readonly MaterialPropertyBlock GlowPropertyBlock = new MaterialPropertyBlock();

        private Material glowMat;
        private Material glowCoreMat;

        public CompProperties_UnitColors Props => (CompProperties_UnitColors)props;

        /// <summary>
        /// Like a long-range scanner, the colors only work under open sky: no drops, board, ceremonies or drill while
        /// any cell is roofed.
        /// </summary>
        public AcceptanceReport CanUseNow
        {
            get
            {
                if (!parent.Spawned)
                    return false;
                if (RoofUtility.IsAnyCellUnderRoof(parent))
                    return "PMC_ColorsRoofed".Translate();
                return true;
            }
        }

        /// <summary>Whether <paramref name="thing"/> is a set of colors that can be used now (false for anything else).</summary>
        public static bool Usable(Thing thing) => thing?.TryGetComp<CompUnitColors>()?.CanUseNow.Accepted == true;

        /// <summary>The untinted hot-core material, or null if the def has none.</summary>
        public Material GlowCoreMaterial
        {
            get
            {
                if (glowCoreMat == null && !Props.glowCoreTexPath.NullOrEmpty())
                    glowCoreMat = MaterialPool.MatFrom(Props.glowCoreTexPath, ShaderDatabase.MoteGlow);
                return glowCoreMat;
            }
        }

        /// <summary>The additive glow material (white; tinted per draw), or null if the def has no glow.</summary>
        public Material GlowMaterial
        {
            get
            {
                if (glowMat == null && !Props.glowTexPath.NullOrEmpty())
                    glowMat = MaterialPool.MatFrom(Props.glowTexPath, ShaderDatabase.MoteGlow);
                return glowMat;
            }
        }

        /// <summary>
        /// The light the colors give off: the company's hue, more saturated and at full brightness. The palette is
        /// muted uniform dye, and an additive glow that dark barely shows on the ground.
        /// </summary>
        public Color GlowColor
        {
            get
            {
                Color.RGBToHSV(CompanyColors.Of(PMCFaction.Faction), out float h, out float s, out float _);
                return Color.HSVToRGB(h, Mathf.Clamp01(s * Props.glowSaturationFactor), 1f);
            }
        }

        public override void PostDraw()
        {
            base.PostDraw();
            Material mat = GlowMaterial;
            if (mat == null || !CanUseNow.Accepted)
                return;
            // A slow pulse, offset per building so several colors don't beat in step. Pauses with the game.
            float brightness = 1f;
            if (Props.glowPulseTicks > 0 && Props.glowMinBrightness < 1f)
            {
                float phase = (Find.TickManager.TicksGame + parent.thingIDNumber * 37) % Props.glowPulseTicks / (float)Props.glowPulseTicks;
                brightness = Mathf.Lerp(Props.glowMinBrightness, 1f, 0.5f + 0.5f * Mathf.Cos(phase * 2f * Mathf.PI));
            }
            // Drawn by hand, so apply the building's drawOffset to line up with the base.
            Vector3 drawPos = parent.DrawPos + parent.def.graphicData.DrawOffsetForRot(parent.Rotation);
            drawPos.y += Altitudes.AltInc;
            Vector2 size = parent.def.graphicData.drawSize;
            Matrix4x4 matrix = Matrix4x4.TRS(drawPos, Quaternion.identity, new Vector3(size.x, 1f, size.y));

            DrawGlowLayer(mat, matrix, GlowColor * brightness, brightness);
            // Additive, so the white core adds to the tint: the bright centers saturate to white, the halo stays colored.
            Material core = GlowCoreMaterial;
            if (core != null)
                DrawGlowLayer(core, matrix, Color.white * (Props.glowCoreStrength * brightness), brightness);
        }

        private static void DrawGlowLayer(Material mat, Matrix4x4 matrix, Color color, float alpha)
        {
            color.a = alpha;
            GlowPropertyBlock.SetColor(ShaderPropertyIDs.Color, color);
            Graphics.DrawMesh(MeshPool.plane10, matrix, mat, 0, null, 0, GlowPropertyBlock);
        }

        /// <summary>Also runs for a packed set: a burning minified thing destroys what's inside it.</summary>
        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            UnitColors.Notify_Destroyed(parent);
        }

        public override string CompInspectStringExtra()
        {
            AcceptanceReport can = CanUseNow;
            return parent.Spawned && !can.Accepted && !can.Reason.NullOrEmpty() ? can.Reason : null;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra())
                yield return gizmo;
            if (parent.Faction == null || !parent.Faction.IsPlayer)
                yield break;
            var request = new Command_Action
            {
                defaultLabel = "PMC_CommandRequestBoard".Translate(),
                defaultDesc = "PMC_CommandRequestBoardDesc".Translate(PMC_DefOf.PMC_Command.boardCooldownDays.ToString("0").Named("DAYS")),
                icon = UnitColorsTextures.RequestBoard,
                action = () => Board.Request(parent.Map)
            };
            AcceptanceReport can = CanUseNow;
            if (can.Accepted)
                can = Board.CanRequest();
            if (!can.Accepted)
                request.Disable(can.Reason);
            yield return request;
        }
    }
}
