using RimWorld;
using UnityEngine;
using Verse;

namespace PMC
{
    public class CompProperties_PMCColorsGlower : CompProperties_Glower
    {
        /// <summary>Light strength, as a fraction of 255 per channel of the glow color (vanilla lamps are ~0.7-0.85).</summary>
        public float lightIntensity = 0.85f;

        public CompProperties_PMCColorsGlower()
        {
            compClass = typeof(CompPMCColorsGlower);
        }
    }

    /// <summary>
    /// Lights the ground around the unit colors in the company's color (the same hue as CompUnitColors' glow). The glow
    /// grid copies a light's color when it registers, so a change of company color re-registers the light.
    /// Needs the def to tick (Rare) to notice the change.
    /// </summary>
    public class CompPMCColorsGlower : CompGlower
    {
        private ColorInt registeredColor;

        public new CompProperties_PMCColorsGlower Props => (CompProperties_PMCColorsGlower)props;

        public override ColorInt GlowColor
        {
            get
            {
                CompUnitColors colors = parent.GetComp<CompUnitColors>();
                if (colors == null)
                    return base.GlowColor;
                Color c = colors.GlowColor * (255f * Props.lightIntensity);
                return new ColorInt(Mathf.RoundToInt(c.r), Mathf.RoundToInt(c.g), Mathf.RoundToInt(c.b), 0);
            }
            set { }   // the company decides the color; there is no color picker
        }

        /// <summary>Dark while roofed: the colors don't work under a roof.</summary>
        protected override bool ShouldBeLitNow => base.ShouldBeLitNow && CompUnitColors.Usable(parent);

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            registeredColor = GlowColor;
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            // A roof built or removed over the colors turns the light off or on.
            if (ShouldBeLitNow != Glows)
                UpdateLit(parent.Map);
            ColorInt color = GlowColor;
            if (color == registeredColor)
                return;
            registeredColor = color;
            if (Glows)
                ForceRegister(parent.Map);
        }
    }
}
